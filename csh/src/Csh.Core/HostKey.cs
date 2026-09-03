namespace Csh.Core;

/// <summary>서버가 제시한 호스트키.</summary>
/// <param name="Host">접속 대상 호스트.</param>
/// <param name="Port">포트.</param>
/// <param name="Algorithm">키 알고리즘 (예: ssh-ed25519).</param>
/// <param name="Key">키 원문 바이트.</param>
/// <param name="Sha256Fingerprint">사용자에게 보여줄 SHA256 지문.</param>
public sealed record HostKeyInfo(string Host, int Port, string Algorithm, byte[] Key, string Sha256Fingerprint);

/// <summary>호스트키 검증 결과.</summary>
public enum HostKeyVerdict
{
    /// <summary>known_hosts 에 같은 키가 있다.</summary>
    Known,

    /// <summary>처음 보는 호스트. 사용자에게 물어야 한다 (TOFU).</summary>
    Unknown,

    /// <summary>같은 호스트에 다른 키가 등록돼 있다. 중간자 공격 가능성 — 기본 차단.</summary>
    Changed,

    /// <summary>@revoked 로 표시된 키. 어떤 경우에도 접속하면 안 된다.</summary>
    Revoked,
}

/// <summary>
/// 호스트키 검증. SSH 클라이언트에서 생략하면 안 되는 부분이라 인터페이스로 못박아 둔다.
/// </summary>
public interface IHostKeyVerifier
{
    /// <summary>이 키를 신뢰할지 판단한다. false 를 반환하면 접속이 중단된다.</summary>
    ValueTask<bool> VerifyAsync(HostKeyInfo key, CancellationToken cancellationToken);
}
