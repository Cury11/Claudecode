namespace Csh.Core;

/// <summary>인증 방식.</summary>
public enum AuthMethod
{
    Password,
    PrivateKey,

    /// <summary>OpenSSH / Pageant 에이전트. TODO(M5): 구현.</summary>
    Agent,
}

/// <summary>터미널 관련 세션 설정.</summary>
public sealed record TerminalOptions
{
    /// <summary>원격에 알리는 TERM 값.</summary>
    public string TerminalType { get; init; } = "xterm-256color";

    public int ScrollbackLines { get; init; } = Terminal.TerminalScreen.DefaultScrollbackLines;

    public static TerminalOptions Default { get; } = new();
}

/// <summary>
/// 저장되는 접속 정보. 비밀번호/패스프레이즈는 여기 담지 않는다 —
/// 자격증명은 <see cref="ICredentialProvider"/> 를 통해 접속 시점에만 가져온다.
/// </summary>
public sealed record SessionProfile
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Host { get; init; }

    public int Port { get; init; } = 22;

    public required string Username { get; init; }

    public AuthMethod Auth { get; init; } = AuthMethod.Password;

    /// <summary>세션 트리에서의 폴더 경로 (예: "운영/웹서버"). null 이면 최상위.</summary>
    public string? GroupPath { get; init; }

    public TerminalOptions Terminal { get; init; } = TerminalOptions.Default;

    public static SessionProfile Create(string name, string host, string username, int port = 22)
        => new() { Id = Guid.NewGuid(), Name = name, Host = host, Username = username, Port = port };
}
