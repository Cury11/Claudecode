namespace Csh.Core.Storage;

/// <summary>
/// 신뢰하는 호스트키 목록 (OpenSSH known_hosts 에 해당).
/// </summary>
public interface IKnownHostStore
{
    /// <summary>이 키가 이미 아는 키인지, 바뀌었는지, 폐기된 키인지 판정한다.</summary>
    ValueTask<HostKeyVerdict> CheckAsync(HostKeyInfo key, CancellationToken cancellationToken = default);

    /// <summary>키를 신뢰 목록에 추가한다 (TOFU 수락).</summary>
    ValueTask TrustAsync(HostKeyInfo key, CancellationToken cancellationToken = default);
}
