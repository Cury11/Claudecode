namespace Csh.Core;

/// <summary>
/// 접속 시점에 쓰이는 자격증명.
/// 메모리에 오래 남기지 않는 것이 원칙이므로 <see cref="ISshConnection.ConnectAsync"/> 안에서만 들고 있는다.
/// </summary>
public sealed record SshCredentials
{
    public string? Password { get; init; }

    public string? PrivateKeyPath { get; init; }

    public string? Passphrase { get; init; }

    public static SshCredentials FromPassword(string password) => new() { Password = password };

    public static SshCredentials FromPrivateKey(string path, string? passphrase = null)
        => new() { PrivateKeyPath = path, Passphrase = passphrase };

    /// <summary>
    /// 비밀 값을 절대 드러내지 않는다.
    /// </summary>
    /// <remarks>
    /// record 가 자동으로 만들어주는 ToString 은 모든 속성을 그대로 찍는다.
    /// 그대로 두면 <c>logger.LogDebug("{Credentials}", credentials)</c> 한 줄로 비밀번호가
    /// 로그 파일에 남는다 — 실수하기 너무 쉬운 자리라 타입 차원에서 막는다.
    /// </remarks>
    public override string ToString()
    {
        string key = PrivateKeyPath is null ? "없음" : "있음";
        return $"SshCredentials {{ 비밀번호=***, 개인키={key}, 패스프레이즈=*** }}";
    }
}

/// <summary>
/// 저장소에서 꺼내오거나 사용자에게 물어서 자격증명을 준다.
/// 저장소 구현은 Csh.Data, 사용자 프롬프트 구현은 Csh.App 이 담당한다.
/// </summary>
public interface ICredentialProvider
{
    ValueTask<SshCredentials> GetCredentialsAsync(SessionProfile profile, CancellationToken cancellationToken);
}
