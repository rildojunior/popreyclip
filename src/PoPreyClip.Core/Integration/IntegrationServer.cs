using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using PoPreyClip.Config;

namespace PoPreyClip.Integration;

/// <summary>What other programs can see: <paramref name="Capture"/> is "active", "waiting" or "off".</summary>
public sealed record IntegrationState(string Capture, string? Game, int ClipSeconds);

/// <summary>Outcome of a command. <paramref name="Error"/> is a fixed code; <paramref name="Message"/> is for people.</summary>
public sealed record IntegrationResult(bool Ok, string? Path = null, string? Error = null, string? Message = null)
{
    public static IntegrationResult Fail(string error, string message) => new(false, null, error, message);
}

/// <summary>The app side of the integration: its state and the actions other programs may ask for.</summary>
public interface IIntegrationHost
{
    IntegrationState State { get; }

    Task<IntegrationResult> ExecuteAsync(string command);
}

/// <summary>
/// Optional local WebSocket (off by default) through which other programs, such as a Stream Deck plugin, read what
/// PoPreyClip is doing and, when the user also allows it, ask for clips and screenshots. The protocol is documented
/// in docs/INTEGRACAO.md. It only listens on 127.0.0.1, refuses web pages (by their Origin header) and requires the
/// access key as the first message. While off there is no socket, no thread and no timer.
/// </summary>
public sealed class IntegrationServer : IDisposable
{
    public const int ProtocolVersion = 1;
    public const int WrongKeyCode = 4001;
    private const int MaxClients = 16;
    private const int MaxHeaderBytes = 8192;
    private const int MaxMessageBytes = 4096;
    private const int MaxPendingCommands = 4;
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(1);

    public static readonly IReadOnlyList<string> Commands =
        ["save-clip", "screenshot", "start-capture", "stop-capture", "toggle-capture"];

    private readonly ConfigStore _store;
    private readonly IIntegrationHost _host;
    private readonly string _version;

    /// <summary>Guards the listener. Never held while waiting for the network.</summary>
    private readonly object _gate = new();

    /// <summary>Keeps states in order: a client never gets an older state after a newer one.</summary>
    private readonly object _broadcastGate = new();
    private readonly ConcurrentDictionary<Client, byte> _clients = new();
    private TcpListener? _listener;
    private int _port;
    private string _key = "";
    private string? _lastState;
    private bool _disposed;

    public IntegrationServer(ConfigStore store, IIntegrationHost host, string version)
    {
        _store = store;
        _host = host;
        _version = version;
    }

    /// <summary>Raised when the server starts, stops or fails, or when a program connects or leaves. Any thread.</summary>
    public event Action? StatusChanged;

    public bool IsListening => _listener is not null;

    /// <summary>Why the server could not start, or null.</summary>
    public string? Error { get; private set; }

    /// <summary>Names the connected programs gave themselves (only the ones that sent the right key).</summary>
    public IReadOnlyList<string> ConnectedNames => _clients.Keys.Where(c => c.Ready).Select(c => c.Name).ToList();

    public static string NewKey() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    /// <summary>Follows the configuration from now on: opens the port if the option is on.</summary>
    public void Start()
    {
        _store.Changed += OnConfigChanged;
        Apply();
    }

    /// <summary>Sends the state to every program if it is different from the last one sent. Never blocks.</summary>
    public void PublishState()
    {
        if (!IsListening)
        {
            return;
        }

        lock (_broadcastGate)
        {
            var state = StateMessage();
            if (state == _lastState)
            {
                return;
            }

            _lastState = state;
            Broadcast(state);
        }
    }

    /// <summary>Tells every program that something happened. Never blocks.</summary>
    public void PublishEvent(string name, string? game = null, string? path = null, string? reason = null)
    {
        if (!IsListening)
        {
            return;
        }

        lock (_broadcastGate)
        {
            Broadcast(Serialize(new { type = "event", @event = name, game, path, reason }));
        }
    }

    private void OnConfigChanged(AppConfig config)
    {
        Apply();
        PublishState();
    }

    private void Apply()
    {
        if (_store.Current.Integration is { Enabled: true, Key.Length: 0 })
        {
            // Turned on for the first time (or by hand in the file). This raises Changed, which applies the rest.
            _store.Update(c =>
            {
                if (c.Integration.Key.Length == 0)
                {
                    c.Integration.Key = NewKey();
                }
            });
            return;
        }

        lock (_gate)
        {
            var config = _store.Current.Integration;
            var enabled = config.Enabled && !_disposed;
            if (_listener is not null && (!enabled || config.Port != _port))
            {
                StopListening();
            }
            else if (_listener is not null && config.Key != _key)
            {
                // A new key locks out whoever connected with the old one.
                DisconnectAll((WebSocketCloseStatus)WrongKeyCode, "A chave de acesso mudou");
            }

            _key = config.Key;
            if (!enabled)
            {
                Error = null;
            }
            else if (_listener is null)
            {
                StartListening(config.Port);
            }
        }

        StatusChanged?.Invoke();
    }

    private void StartListening(int port)
    {
        // Exclusive: no other program can take over the same port while PoPreyClip uses it.
        var listener = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
        try
        {
            listener.Start();
        }
        catch (SocketException ex)
        {
            listener.Dispose();
            _port = 0;
            Error = ex.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied
                ? $"A porta {port} já está em uso por outro programa. Escolha outra porta."
                : $"Não foi possível abrir a porta {port}: {ex.Message}";
            Log.Warn($"Integração: {Error}");
            return;
        }

        _listener = listener;
        _port = port;
        _lastState = null;
        Error = null;
        Log.Info($"Integração com outros aplicativos ligada na porta {port}.");
        _ = Task.Run(() => AcceptAsync(listener));
    }

    private void StopListening()
    {
        _listener?.Dispose();
        _listener = null;
        DisconnectAll(WebSocketCloseStatus.EndpointUnavailable, "Integração desligada");
        Log.Info("Integração com outros aplicativos desligada.");
    }

    private void DisconnectAll(WebSocketCloseStatus status, string reason)
    {
        foreach (var client in _clients.Keys)
        {
            client.Close(status, reason);
        }
    }

    private async Task AcceptAsync(TcpListener listener)
    {
        while (true)
        {
            TcpClient connection;
            try
            {
                connection = await listener.AcceptTcpClientAsync();
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
            {
                return;
            }
            catch (SocketException)
            {
                if (_listener != listener)
                {
                    return;
                }

                // A connection that died before being accepted; the pause avoids a busy loop if it keeps failing.
                await Task.Delay(100);
                continue;
            }

            _ = ServeAsync(listener, connection);
        }
    }

    private async Task ServeAsync(TcpListener listener, TcpClient connection)
    {
        using var client = new Client(connection);
        _clients[client] = 0;
        try
        {
            if (_clients.Count > MaxClients || _listener != listener)
            {
                return;
            }

            using (var timeout = new CancellationTokenSource(HandshakeTimeout))
            {
                if (!await OpenAsync(client, timeout.Token) || !await AuthenticateAsync(client, timeout.Token))
                {
                    return;
                }
            }

            Log.Info($"Integração: {client.Name} conectou.");
            StatusChanged?.Invoke();
            await ReceiveAsync(client);
        }
        catch (Exception ex) when (ex is IOException or SocketException or WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            // The other program closed, crashed or was too slow. Nothing to do besides letting it go.
        }
        finally
        {
            _clients.TryRemove(client, out _);
            await client.FinishAsync();
            if (client.Ready)
            {
                Log.Info($"Integração: {client.Name} desconectou.");
                StatusChanged?.Invoke();
            }
        }
    }

    /// <summary>Reads the HTTP request and turns the connection into a WebSocket.</summary>
    private static async Task<bool> OpenAsync(Client client, CancellationToken cancellation)
    {
        var stream = client.Connection.GetStream();
        var buffer = new byte[MaxHeaderBytes];
        var length = 0;
        int end;
        while ((end = buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8)) < 0)
        {
            if (length == buffer.Length)
            {
                return false;
            }

            var read = await stream.ReadAsync(buffer.AsMemory(length), cancellation);
            if (read == 0)
            {
                return false;
            }

            length += read;
        }

        var lines = Encoding.Latin1.GetString(buffer, 0, end).Split("\r\n");
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines.Skip(1))
        {
            var colon = line.IndexOf(':');
            if (colon > 0)
            {
                headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
            }
        }

        // Browsers always say which page is connecting. Only pages opened from a local file may continue.
        if ((headers.TryGetValue("Origin", out var origin) && origin != "file://") || !IsLocalHost(headers.GetValueOrDefault("Host")))
        {
            await RefuseAsync(stream, "403 Forbidden", cancellation);
            return false;
        }

        if (!lines[0].StartsWith("GET ", StringComparison.Ordinal)
            || !string.Equals(headers.GetValueOrDefault("Upgrade"), "websocket", StringComparison.OrdinalIgnoreCase)
            || headers.GetValueOrDefault("Sec-WebSocket-Version") != "13"
            || headers.GetValueOrDefault("Sec-WebSocket-Key") is not { Length: > 0 } key
            || length != end + 4)
        {
            await RefuseAsync(stream, "400 Bad Request", cancellation);
            return false;
        }

        var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await stream.WriteAsync(Encoding.ASCII.GetBytes(
            $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"), cancellation);
        client.Open(WebSocket.CreateFromStream(stream, new WebSocketCreationOptions
        {
            IsServer = true,
            KeepAliveInterval = TimeSpan.FromSeconds(30),
            KeepAliveTimeout = TimeSpan.FromSeconds(20),
        }));
        return true;
    }

    /// <summary>A page that points its own domain at 127.0.0.1 still sends that domain as the host.</summary>
    private static bool IsLocalHost(string? host)
    {
        var name = host?.Split(':')[0];
        return name is "127.0.0.1" || string.Equals(name, "localhost", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task RefuseAsync(NetworkStream stream, string status, CancellationToken cancellation) =>
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), cancellation);

    /// <summary>The first message must bring the access key; the answer is "ready" followed by the current state.</summary>
    private async Task<bool> AuthenticateAsync(Client client, CancellationToken cancellation)
    {
        using var message = Parse(await client.ReadAsync(cancellation));
        if (message is null || Text(message, "type") != "auth" || !IsRightKey(Text(message, "key")))
        {
            client.Close((WebSocketCloseStatus)WrongKeyCode, "Chave de acesso incorreta");
            return false;
        }

        client.Name = CleanName(Text(message, "client"));
        lock (_broadcastGate)
        {
            client.Send(Serialize(new { type = "ready", protocol = ProtocolVersion, app = "PoPreyClip", version = _version }));
            _lastState = StateMessage();
            // Everybody gets it, in case it changed without a notice since the last one; repeating a state is harmless.
            client.Ready = true;
            Broadcast(_lastState);
        }

        // The key may have changed between the check and now, after the old clients were told to leave.
        if (!IsRightKey(Text(message, "key")))
        {
            client.Close((WebSocketCloseStatus)WrongKeyCode, "A chave de acesso mudou");
        }

        return true;
    }

    private bool IsRightKey(string? key)
    {
        var right = _store.Current.Integration.Key;
        return right.Length > 0 && key is not null
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(right));
    }

    private async Task ReceiveAsync(Client client)
    {
        while (await client.ReadAsync(CancellationToken.None) is { } text)
        {
            using var message = Parse(text);
            switch (message is null ? null : Text(message, "type"))
            {
                case "get-state":
                    lock (_broadcastGate)
                    {
                        client.Send(StateMessage());
                    }

                    break;
                case "command":
                    // Not awaited: saving a clip takes seconds, and the program must still be heard meanwhile.
                    _ = RunCommandAsync(client, Text(message!, "command"), Text(message!, "id"));
                    break;
                default:
                    client.Send(Serialize(new { type = "error", error = "invalid-message", message = "Mensagem não reconhecida." }));
                    break;
            }
        }
    }

    private async Task RunCommandAsync(Client client, string? command, string? id)
    {
        IntegrationResult result;
        if (!_store.Current.Integration.AllowCommands)
        {
            result = IntegrationResult.Fail("commands-disabled", "Os comandos estão desligados em Configurações → Integrações.");
        }
        else if (command is null || !Commands.Contains(command))
        {
            result = IntegrationResult.Fail("unknown-command", "Comando desconhecido.");
        }
        else if (Interlocked.Increment(ref client.PendingCommands) > MaxPendingCommands)
        {
            Interlocked.Decrement(ref client.PendingCommands);
            result = IntegrationResult.Fail("busy", "Muitos comandos ao mesmo tempo. Tente de novo.");
        }
        else
        {
            try
            {
                Log.Info($"Integração: {client.Name} pediu {command}.");
                result = await _host.ExecuteAsync(command);
            }
            catch (Exception ex)
            {
                Log.Error($"Integração: {command} falhou: {ex.Message}");
                result = IntegrationResult.Fail("failed", ex.Message);
            }
            finally
            {
                Interlocked.Decrement(ref client.PendingCommands);
            }
        }

        client.Send(Serialize(new
        {
            type = "result", id, command, ok = result.Ok, path = result.Path, error = result.Error, message = result.Message,
        }));
    }

    private string StateMessage()
    {
        var state = _host.State;
        return JsonSerializer.Serialize(new
        {
            type = "state",
            capture = state.Capture,
            game = state.Game,
            clipSeconds = state.ClipSeconds,
            commandsAllowed = _store.Current.Integration.AllowCommands,
        });
    }

    private void Broadcast(string message)
    {
        foreach (var client in _clients.Keys)
        {
            if (client.Ready)
            {
                client.Send(message);
            }
        }
    }

    private static string Serialize(object message) => JsonSerializer.Serialize(message, SkipNulls);

    private static readonly JsonSerializerOptions SkipNulls = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    private static JsonDocument? Parse(string? text)
    {
        if (text is null)
        {
            return null;
        }

        try
        {
            var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                return document;
            }

            document.Dispose();
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static string? Text(JsonDocument message, string property) =>
        message.RootElement.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>The name is shown in the settings and written to the log, so it is kept short and on one line.</summary>
    private static string CleanName(string? name)
    {
        var clean = new string((name ?? "").Where(c => !char.IsControl(c)).Take(40).ToArray()).Trim();
        return clean.Length == 0 ? "Aplicativo sem nome" : clean;
    }

    public void Dispose()
    {
        _store.Changed -= OnConfigChanged;
        lock (_gate)
        {
            _disposed = true;
            if (_listener is not null)
            {
                StopListening();
            }
        }
    }

    /// <summary>One connected program. Messages go through a queue, so publishing never waits for a slow program.</summary>
    private sealed class Client(TcpClient connection) : IDisposable
    {
        private readonly Channel<string> _queue = Channel.CreateBounded<string>(new BoundedChannelOptions(64) { SingleReader = true });
        private readonly object _closeGate = new();
        private WebSocket? _socket;
        private Task _sending = Task.CompletedTask;
        private WebSocketCloseStatus _closeStatus = WebSocketCloseStatus.NormalClosure;
        private string _closeReason = "";
        private bool _closing;
        public int PendingCommands;

        public TcpClient Connection { get; } = connection;

        public string Name { get; set; } = "";

        /// <summary>The right key was received.</summary>
        public volatile bool Ready;

        public void Open(WebSocket socket)
        {
            _socket = socket;
            _sending = Task.Run(SendQueueAsync);
        }

        /// <summary>A program that stopped reading fills its queue and is disconnected.</summary>
        public void Send(string message)
        {
            if (!_queue.Writer.TryWrite(message) && !_closing)
            {
                Connection.Close();
            }
        }

        /// <summary>Says goodbye with a reason after the messages already queued, then drops the connection.</summary>
        public void Close(WebSocketCloseStatus status, string reason)
        {
            lock (_closeGate)
            {
                if (_closing)
                {
                    return;
                }

                _closing = true;
                _closeStatus = status;
                _closeReason = reason;
            }

            _queue.Writer.TryComplete();
            _ = Task.Run(async () =>
            {
                await FinishAsync();
                Connection.Close();
            });
        }

        /// <summary>Next text message, or null when the program closed the connection.</summary>
        public async Task<string?> ReadAsync(CancellationToken cancellation)
        {
            var buffer = new byte[MaxMessageBytes];
            var length = 0;
            while (true)
            {
                var part = await _socket!.ReceiveAsync(buffer.AsMemory(length), cancellation);
                if (part.MessageType == WebSocketMessageType.Close)
                {
                    return null;
                }

                length += part.Count;
                if (part.EndOfMessage)
                {
                    return Encoding.UTF8.GetString(buffer, 0, length);
                }

                if (length == buffer.Length)
                {
                    Close(WebSocketCloseStatus.MessageTooBig, "Mensagem grande demais");
                    return null;
                }
            }
        }

        private async Task SendQueueAsync()
        {
            try
            {
                await foreach (var message in _queue.Reader.ReadAllAsync())
                {
                    await _socket!.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, CancellationToken.None);
                }

                await _socket!.CloseOutputAsync(_closeStatus, _closeReason, CancellationToken.None);
            }
            catch (Exception ex) when (ex is IOException or SocketException or WebSocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
            {
                // The program is gone; the reading side notices it too.
            }
        }

        /// <summary>Lets the queued messages and the goodbye go out, without waiting forever for a stuck program.</summary>
        public async Task FinishAsync()
        {
            _queue.Writer.TryComplete();
            await Task.WhenAny(_sending, Task.Delay(CloseTimeout));
        }

        public void Dispose()
        {
            _socket?.Dispose();
            Connection.Dispose();
        }
    }
}
