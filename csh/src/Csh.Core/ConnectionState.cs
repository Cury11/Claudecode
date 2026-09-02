namespace Csh.Core;

public enum ConnectionState
{
    Disconnected,
    Connecting,
    Authenticating,
    Connected,

    /// <summary>사용자가 끊었거나 원격이 끊음. 오류는 <see cref="Failed"/>.</summary>
    Closed,
    Failed,
}

public sealed class ConnectionStateChangedEventArgs(ConnectionState state, string? message = null, Exception? error = null)
    : EventArgs
{
    public ConnectionState State { get; } = state;

    /// <summary>사용자에게 보여줄 메시지. 비밀정보를 담지 않는다.</summary>
    public string? Message { get; } = message;

    public Exception? Error { get; } = error;
}
