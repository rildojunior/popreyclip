using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using PoPreyClip.Config;
using PoPreyClip.Integration;

namespace PoPreyClip.Tests;

public sealed class IntegrationTests : IDisposable
{
    private static readonly CancellationToken Timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token;
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"popreyclip-{Guid.NewGuid():N}.json");
    private readonly ConfigStore _store;
    private readonly FakeHost _host = new();
    private readonly IntegrationServer _server;
    private readonly int _port = FreePort();

    public IntegrationTests()
    {
        _store = ConfigStore.LoadOrCreate(_path);
        _store.Update(c => c.Integration.Port = _port);
        _server = new IntegrationServer(_store, _host, "9.9.9");
    }

    public void Dispose()
    {
        _server.Dispose();
        _store.Dispose();
        File.Delete(_path);
    }

    [Fact]
    public void Is_off_by_default_and_opens_no_port()
    {
        _server.Start();

        Assert.False(new AppConfig().Integration.Enabled);
        Assert.False(new AppConfig().Integration.AllowCommands);
        Assert.False(_server.IsListening);
        Assert.Empty(_store.Current.Integration.Key);
        using var client = new TcpClient();
        Assert.ThrowsAny<SocketException>(() => client.Connect(IPAddress.Loopback, _port));
    }

    [Fact]
    public async Task Right_key_gets_ready_and_the_current_state()
    {
        Enable();
        using var socket = await ConnectAsync();

        var ready = await AuthenticateAsync(socket);
        var state = await ReceiveAsync(socket);

        Assert.Equal("ready", ready.GetProperty("type").GetString());
        Assert.Equal(1, ready.GetProperty("protocol").GetInt32());
        Assert.Equal("9.9.9", ready.GetProperty("version").GetString());
        Assert.Equal("state", state.GetProperty("type").GetString());
        Assert.Equal("waiting", state.GetProperty("capture").GetString());
        Assert.Equal(JsonValueKind.Null, state.GetProperty("game").ValueKind);
        Assert.False(state.GetProperty("commandsAllowed").GetBoolean());
        Assert.Equal(["Teste"], _server.ConnectedNames);
    }

    [Theory]
    [InlineData("""{"type":"auth","key":"errada"}""")]
    [InlineData("""{"type":"auth"}""")]
    [InlineData("""{"type":"get-state"}""")]
    [InlineData("nada")]
    public async Task Without_the_right_key_the_connection_is_closed(string first)
    {
        Enable();
        using var socket = await ConnectAsync();

        await SendAsync(socket, first);

        Assert.Equal(IntegrationServer.WrongKeyCode, await CloseCodeAsync(socket));
        Assert.Empty(_server.ConnectedNames);
    }

    [Theory]
    [InlineData("https://site.example")]
    [InlineData("http://localhost:3000")]
    [InlineData("null")]
    public async Task Web_pages_are_refused(string origin)
    {
        Enable();
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", origin);
        socket.Options.CollectHttpResponseDetails = true;

        await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(Address, Timeout));
        Assert.Equal(HttpStatusCode.Forbidden, socket.HttpStatusCode);
    }

    [Fact]
    public async Task A_domain_pointed_at_this_pc_is_refused()
    {
        Enable();
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Host", "site.example");

        await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(Address, Timeout));
    }

    [Fact]
    public async Task Changes_and_events_reach_the_client_and_repeated_states_do_not()
    {
        Enable();
        using var socket = await ConnectedAsync();

        _server.PublishState();
        _host.State = new IntegrationState("active", "Jogo é bom", 45);
        _server.PublishState();
        _server.PublishState();
        _server.PublishEvent("clip-saved", "Jogo é bom", @"C:\Clips\a.mp4");

        var state = await ReceiveAsync(socket);
        var saved = await ReceiveAsync(socket);
        Assert.Equal("active", state.GetProperty("capture").GetString());
        Assert.Equal("Jogo é bom", state.GetProperty("game").GetString());
        Assert.Equal(45, state.GetProperty("clipSeconds").GetInt32());
        Assert.Equal("clip-saved", saved.GetProperty("event").GetString());
        Assert.Equal(@"C:\Clips\a.mp4", saved.GetProperty("path").GetString());
        Assert.False(saved.TryGetProperty("reason", out _));
    }

    [Fact]
    public async Task Commands_need_their_own_permission()
    {
        Enable();
        using var socket = await ConnectedAsync();

        await SendAsync(socket, """{"type":"command","id":"1","command":"save-clip"}""");
        var refused = await ReceiveAsync(socket);
        Assert.False(refused.GetProperty("ok").GetBoolean());
        Assert.Equal("commands-disabled", refused.GetProperty("error").GetString());
        Assert.Empty(_host.Executed);

        _store.Update(c => c.Integration.AllowCommands = true);
        Assert.True((await ReceiveAsync(socket)).GetProperty("commandsAllowed").GetBoolean());

        await SendAsync(socket, """{"type":"command","id":"2","command":"save-clip"}""");
        var accepted = await ReceiveAsync(socket);
        Assert.Equal("2", accepted.GetProperty("id").GetString());
        Assert.True(accepted.GetProperty("ok").GetBoolean());
        Assert.Equal(["save-clip"], _host.Executed);
    }

    [Fact]
    public async Task Unknown_commands_and_messages_get_an_error_and_keep_the_connection()
    {
        Enable();
        _store.Update(c => c.Integration.AllowCommands = true);
        using var socket = await ConnectedAsync();

        await SendAsync(socket, """{"type":"command","command":"format-disk"}""");
        Assert.Equal("unknown-command", (await ReceiveAsync(socket)).GetProperty("error").GetString());
        await SendAsync(socket, "[1]");
        Assert.Equal("invalid-message", (await ReceiveAsync(socket)).GetProperty("error").GetString());
        await SendAsync(socket, """{"type":"get-state"}""");
        Assert.Equal("state", (await ReceiveAsync(socket)).GetProperty("type").GetString());
        Assert.Empty(_host.Executed);
    }

    [Fact]
    public async Task A_new_key_disconnects_and_the_old_one_stops_working()
    {
        Enable();
        var oldKey = _store.Current.Integration.Key;
        using var socket = await ConnectedAsync();

        _store.Update(c => c.Integration.Key = IntegrationServer.NewKey());
        Assert.Equal(IntegrationServer.WrongKeyCode, await CloseCodeAsync(socket));

        using var again = await ConnectAsync();
        await SendAsync(again, JsonSerializer.Serialize(new { type = "auth", key = oldKey }));
        Assert.Equal(IntegrationServer.WrongKeyCode, await CloseCodeAsync(again));
    }

    [Fact]
    public async Task Can_be_turned_off_and_on_again_on_the_same_port_with_the_same_key()
    {
        Enable();
        var key = _store.Current.Integration.Key;
        for (var i = 0; i < 3; i++)
        {
            using var socket = await ConnectedAsync();
            _store.Update(c => c.Integration.Enabled = false);
            Assert.Equal(1001, await CloseCodeAsync(socket));
            Assert.False(_server.IsListening);
            Enable();
        }

        Assert.Equal(key, _store.Current.Integration.Key);
    }

    [Fact]
    public void A_busy_port_shows_an_error_and_another_port_fixes_it()
    {
        using var other = new TcpListener(IPAddress.Loopback, _port) { ExclusiveAddressUse = true };
        other.Start();
        _store.Update(c => c.Integration.Enabled = true);
        _server.Start();
        Assert.False(_server.IsListening);
        Assert.Contains("já está em uso", _server.Error);

        _store.Update(c => c.Integration.Port = FreePort());
        Assert.True(_server.IsListening);
        Assert.Null(_server.Error);
    }

    [Fact]
    public async Task A_huge_message_closes_the_connection()
    {
        Enable();
        using var socket = await ConnectedAsync();
        await SendAsync(socket, new string('a', 5000));
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await CloseCodeAsync(socket);
            await ReceiveAsync(socket);
        });
    }

    private Uri Address => new($"ws://127.0.0.1:{_store.Current.Integration.Port}");

    private bool _started;

    private void Enable()
    {
        _store.Update(c => c.Integration.Enabled = true);
        if (!_started)
        {
            _started = true;
            _server.Start();
        }

        Assert.Null(_server.Error);
        Assert.True(_server.IsListening);
        Assert.Equal(32, _store.Current.Integration.Key.Length);
    }

    private async Task<ClientWebSocket> ConnectAsync()
    {
        var socket = new ClientWebSocket();
        await socket.ConnectAsync(Address, Timeout);
        return socket;
    }

    private async Task<ClientWebSocket> ConnectedAsync()
    {
        var socket = await ConnectAsync();
        await AuthenticateAsync(socket);
        await ReceiveAsync(socket);
        return socket;
    }

    private async Task<JsonElement> AuthenticateAsync(ClientWebSocket socket)
    {
        await SendAsync(socket, JsonSerializer.Serialize(new { type = "auth", key = _store.Current.Integration.Key, client = "Teste" }));
        return await ReceiveAsync(socket);
    }

    private static Task SendAsync(ClientWebSocket socket, string text) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, Timeout);

    private static async Task<JsonElement> ReceiveAsync(ClientWebSocket socket)
    {
        var buffer = new byte[8192];
        var result = await socket.ReceiveAsync(buffer, Timeout);
        Assert.Equal(WebSocketMessageType.Text, result.MessageType);
        return JsonDocument.Parse(buffer.AsMemory(0, result.Count)).RootElement;
    }

    private static async Task<int> CloseCodeAsync(ClientWebSocket socket)
    {
        var result = await socket.ReceiveAsync(new byte[8192], Timeout);
        Assert.Equal(WebSocketMessageType.Close, result.MessageType);
        return (int)result.CloseStatus!.Value;
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed class FakeHost : IIntegrationHost
    {
        public IntegrationState State { get; set; } = new("waiting", null, 30);

        public List<string> Executed { get; } = [];

        public Task<IntegrationResult> ExecuteAsync(string command)
        {
            Executed.Add(command);
            return Task.FromResult(new IntegrationResult(true));
        }
    }
}
