namespace Csh.Core;

/// <summary>
/// 연결 동작을 좌우하는 수치를 한 곳에 모은다.
/// 흩어진 매직 넘버가 되지 않도록 새로운 타임아웃이 필요하면 반드시 여기에 추가할 것.
/// </summary>
public sealed record ConnectionOptions
{
    /// <summary>
    /// SSH keepalive 주기. NAT/방화벽이 유휴 연결을 끊어버리는 것을 막는다.
    /// 0 이면 보내지 않는다.
    /// </summary>
    public TimeSpan KeepAliveInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>접속 시도 타임아웃.</summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>연결이 끊겼을 때의 재시도 정책. 실제 루프 연결은 M5.</summary>
    public ReconnectPolicy Reconnect { get; init; } = ReconnectPolicy.Default;

    public static ConnectionOptions Default { get; } = new();
}
