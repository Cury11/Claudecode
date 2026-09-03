using System.Threading.Channels;

namespace Csh.Core;

/// <summary>
/// SSH 셸 세션 하나. 세션마다 독립적인 비동기 I/O 루프를 갖는다.
/// </summary>
/// <remarks>
/// SSH.NET 을 직접 쓰지 않고 이 인터페이스로 감싸는 이유는 두 가지다 —
/// 테스트 더블 주입, 그리고 라이브러리 교체 여지 확보.
/// </remarks>
public interface ISshConnection : IAsyncDisposable
{
    SessionProfile Profile { get; }

    ConnectionState State { get; }

    event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>원격에서 받은 바이트. 세션 전용 파서 루프가 소비한다.</summary>
    ChannelReader<ReadOnlyMemory<byte>> Output { get; }

    Task ConnectAsync(int columns, int rows, CancellationToken cancellationToken);

    ValueTask SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken);

    /// <summary>창 크기 변경을 원격에 알린다 (SIGWINCH).</summary>
    ValueTask ResizeAsync(int columns, int rows, CancellationToken cancellationToken);

    Task DisconnectAsync();
}

/// <summary>프로필로부터 연결을 만든다.</summary>
public interface ISshConnectionFactory
{
    ISshConnection Create(SessionProfile profile, ICredentialProvider credentials, IHostKeyVerifier hostKeyVerifier);
}
