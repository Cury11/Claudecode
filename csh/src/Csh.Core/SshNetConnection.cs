using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace Csh.Core;

/// <summary>
/// SSH.NET(<see cref="SshClient"/>) 기반 <see cref="ISshConnection"/> 구현.
/// </summary>
/// <remarks>
/// 스레드 모델: 접속 후 읽기 루프 Task 하나가 원격 바이트를 <see cref="Output"/> 채널로 밀어 넣고,
/// 소비자(파서 루프)가 그것을 가져간다. 채널이 가득 차면 읽기 루프가 대기하고,
/// 이는 곧 TCP 수신 윈도가 줄어드는 자연 백프레셔가 된다 — 대용량 출력에 앱이 메모리로 터지지 않는 이유.
/// </remarks>
public sealed class SshNetConnection : ISshConnection
{
    /// <summary>읽기 버퍼 크기. 너무 크면 지연이, 너무 작으면 호출 횟수가 늘어난다.</summary>
    private const int ReadBufferSize = 16 * 1024;

    /// <summary>
    /// 미처리 청크 상한. 소비자가 밀릴 때 여기서 막아 메모리 증가를 끊는다.
    /// </summary>
    private const int OutputCapacity = 256;

    private readonly ICredentialProvider _credentials;
    private readonly IHostKeyVerifier _hostKeyVerifier;
    private readonly ILogger<SshNetConnection> _logger;
    private readonly Channel<ReadOnlyMemory<byte>> _output;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private SshClient? _client;
    private ShellStream? _stream;
    private Task? _readLoop;
    private int _disposed;

    public SshNetConnection(
        SessionProfile profile,
        ICredentialProvider credentials,
        IHostKeyVerifier hostKeyVerifier,
        ILogger<SshNetConnection>? logger = null)
    {
        Profile = profile;
        _credentials = credentials;
        _hostKeyVerifier = hostKeyVerifier;
        _logger = logger ?? NullLogger<SshNetConnection>.Instance;
        _output = Channel.CreateBounded<ReadOnlyMemory<byte>>(new BoundedChannelOptions(OutputCapacity)
        {
            SingleReader = true,
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.Wait,
        });
    }

    public SessionProfile Profile { get; }

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    public ChannelReader<ReadOnlyMemory<byte>> Output => _output.Reader;

    public async Task ConnectAsync(int columns, int rows, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);

        if (State is ConnectionState.Connecting or ConnectionState.Connected)
        {
            return;
        }

        using CancellationTokenSource linked =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);

        try
        {
            SetState(ConnectionState.Connecting);

            SshCredentials credentials = await _credentials
                .GetCredentialsAsync(Profile, linked.Token)
                .ConfigureAwait(false);

            ConnectionInfo connectionInfo = BuildConnectionInfo(credentials);

            _client = new SshClient(connectionInfo);
            _client.HostKeyReceived += OnHostKeyReceived;
            _client.ErrorOccurred += OnErrorOccurred;

            SetState(ConnectionState.Authenticating);
            await _client.ConnectAsync(linked.Token).ConfigureAwait(false);

            _stream = _client.CreateShellStream(
                Profile.Terminal.TerminalType,
                (uint)columns,
                (uint)rows,
                width: 0,
                height: 0,
                ReadBufferSize);

            SetState(ConnectionState.Connected);
            _readLoop = Task.Run(() => ReadLoopAsync(_lifetime.Token), CancellationToken.None);
        }
        catch (Exception ex)
        {
            // 예외 메시지에 자격증명이 섞이지 않도록 라이브러리 메시지를 그대로 쓰지 않는다.
            Log.ConnectFailed(_logger, ex, Profile.Host, Profile.Port);
            SetState(ConnectionState.Failed, $"{Profile.Host}:{Profile.Port} 접속에 실패했습니다.", ex);
            await CleanupAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        ShellStream? stream = _stream;
        if (stream is null || State != ConnectionState.Connected)
        {
            return;
        }

        // 키 입력과 붙여넣기가 겹쳐도 스트림에 쓰기가 섞이지 않게 직렬화한다.
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(data, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public ValueTask ResizeAsync(int columns, int rows, CancellationToken cancellationToken)
    {
        ShellStream? stream = _stream;
        if (stream is null || State != ConnectionState.Connected)
        {
            return ValueTask.CompletedTask;
        }

        try
        {
            // SSH.NET 2025.1.0 에서 다시 들어온 API. 이게 없으면 vim/tmux 가 창 크기를 못 따라온다.
            stream.ChangeWindowSize((uint)columns, (uint)rows, width: 0, height: 0);
        }
        catch (SshException ex)
        {
            Log.ResizeFailed(_logger, ex, columns, rows);
        }

        return ValueTask.CompletedTask;
    }

    public async Task DisconnectAsync()
    {
        if (State is ConnectionState.Disconnected or ConnectionState.Closed)
        {
            return;
        }

        await _lifetime.CancelAsync().ConfigureAwait(false);
        await CleanupAsync().ConfigureAwait(false);
        SetState(ConnectionState.Closed, "연결이 종료되었습니다.");
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        await _lifetime.CancelAsync().ConfigureAwait(false);
        await CleanupAsync().ConfigureAwait(false);
        _lifetime.Dispose();
        _writeLock.Dispose();
    }

    // ── 내부 ────────────────────────────────────────────────────────────────

    private ConnectionInfo BuildConnectionInfo(SshCredentials credentials)
    {
        AuthenticationMethod method = Profile.Auth switch
        {
            AuthMethod.Password => new PasswordAuthenticationMethod(
                Profile.Username,
                credentials.Password ?? throw new InvalidOperationException("비밀번호가 제공되지 않았습니다.")),

            AuthMethod.PrivateKey => new PrivateKeyAuthenticationMethod(
                Profile.Username,
                CreatePrivateKeyFile(credentials)),

            AuthMethod.Agent => throw new NotSupportedException("SSH 에이전트 인증은 아직 지원하지 않습니다 (M5)."),

            _ => throw new NotSupportedException($"알 수 없는 인증 방식: {Profile.Auth}"),
        };

        return new ConnectionInfo(Profile.Host, Profile.Port, Profile.Username, method);
    }

    private static PrivateKeyFile CreatePrivateKeyFile(SshCredentials credentials)
    {
        string path = credentials.PrivateKeyPath
                      ?? throw new InvalidOperationException("개인키 경로가 제공되지 않았습니다.");

        return string.IsNullOrEmpty(credentials.Passphrase)
            ? new PrivateKeyFile(path)
            : new PrivateKeyFile(path, credentials.Passphrase);
    }

    private void OnHostKeyReceived(object? sender, HostKeyEventArgs e)
    {
        var info = new HostKeyInfo(
            Profile.Host,
            Profile.Port,
            e.HostKeyName,
            e.HostKey,
            e.FingerPrintSHA256);

        // HostKeyReceived 는 SSH.NET 이 동기로 부르는 콜백이라 여기서는 블로킹이 불가피하다.
        // 이 콜백은 SSH.NET 의 백그라운드 스레드에서 실행되므로 UI 스레드를 막지 않는다
        // (UI 구현은 Dispatcher 로 프롬프트를 띄우고 그 Task 를 돌려주면 된다).
        e.CanTrust = _hostKeyVerifier
            .VerifyAsync(info, _lifetime.Token)
            .AsTask()
            .GetAwaiter()
            .GetResult();

        if (!e.CanTrust)
        {
            Log.HostKeyRejected(_logger, Profile.Host, Profile.Port, e.HostKeyName);
        }
    }

    private void OnErrorOccurred(object? sender, ExceptionEventArgs e)
        => Log.SessionError(_logger, e.Exception, Profile.Host);

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        ShellStream stream = _stream!;
        byte[] buffer = new byte[ReadBufferSize];

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break; // 원격이 셸을 닫았다.
                }

                // TODO(M3): 청크마다 배열을 새로 잡는다. 프로파일링에서 걸리면 ArrayPool + 반납 규약으로 바꿀 것.
                await _output.Writer
                    .WriteAsync(buffer.AsMemory(0, read).ToArray(), cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // 정상 종료 경로.
        }
        catch (Exception ex)
        {
            Log.ReadLoopFaulted(_logger, ex, Profile.Host);
            SetState(ConnectionState.Failed, "연결이 끊어졌습니다.", ex);
        }
        finally
        {
            _output.Writer.TryComplete();

            if (State == ConnectionState.Connected)
            {
                SetState(ConnectionState.Closed, "연결이 종료되었습니다.");
            }
        }
    }

    private async Task CleanupAsync()
    {
        Task? readLoop = _readLoop;
        _readLoop = null;

        if (_stream is { } stream)
        {
            _stream = null;
            await stream.DisposeAsync().ConfigureAwait(false);
        }

        if (_client is { } client)
        {
            _client = null;
            client.HostKeyReceived -= OnHostKeyReceived;
            client.ErrorOccurred -= OnErrorOccurred;
            client.Dispose();
        }

        if (readLoop is not null)
        {
            try
            {
                await readLoop.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.CleanupFaulted(_logger, ex);
            }
        }

        _output.Writer.TryComplete();
    }

    private void SetState(ConnectionState state, string? message = null, Exception? error = null)
    {
        if (State == state)
        {
            return;
        }

        State = state;
        StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(state, message, error));
    }
}

/// <summary>SSH.NET 기반 연결을 만드는 기본 팩토리.</summary>
public sealed class SshNetConnectionFactory(ILoggerFactory? loggerFactory = null) : ISshConnectionFactory
{
    private readonly ILoggerFactory _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;

    public ISshConnection Create(SessionProfile profile, ICredentialProvider credentials, IHostKeyVerifier hostKeyVerifier)
        => new SshNetConnection(profile, credentials, hostKeyVerifier, _loggerFactory.CreateLogger<SshNetConnection>());
}
