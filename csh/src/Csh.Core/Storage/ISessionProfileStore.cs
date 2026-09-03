namespace Csh.Core.Storage;

/// <summary>
/// 세션 프로필 목록의 영속화. 목록 통째로 읽고 쓴다 (세션 수백 개까지는 이걸로 충분하다).
/// </summary>
public interface ISessionProfileStore
{
    ValueTask<IReadOnlyList<SessionProfile>> LoadAsync(CancellationToken cancellationToken = default);

    ValueTask SaveAsync(IReadOnlyList<SessionProfile> profiles, CancellationToken cancellationToken = default);
}
