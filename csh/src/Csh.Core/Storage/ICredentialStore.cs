namespace Csh.Core.Storage;

/// <summary>
/// 프로필별 자격증명의 영속화. 값은 반드시 <see cref="ISecretProtector"/> 로 보호된 상태로 저장된다.
/// </summary>
public interface ICredentialStore
{
    /// <summary>저장된 자격증명. 없거나 복호화할 수 없으면 <c>null</c>.</summary>
    ValueTask<SshCredentials?> TryGetAsync(Guid profileId, CancellationToken cancellationToken = default);

    ValueTask SaveAsync(Guid profileId, SshCredentials credentials, CancellationToken cancellationToken = default);

    ValueTask DeleteAsync(Guid profileId, CancellationToken cancellationToken = default);
}
