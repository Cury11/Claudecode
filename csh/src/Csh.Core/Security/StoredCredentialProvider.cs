using Csh.Core.Storage;

namespace Csh.Core.Security;

/// <summary>
/// 저장소를 먼저 보고, 없으면 사용자에게 묻는 <see cref="ICredentialProvider"/>.
/// </summary>
/// <remarks>
/// 저장된 값이 있어도 복호화에 실패할 수 있다 (다른 PC 로 옮긴 DPAPI 블롭).
/// 그 경우는 오류가 아니라 "다시 물어본다"로 처리한다.
/// </remarks>
public sealed class StoredCredentialProvider(ICredentialStore store, ICredentialPrompt prompt) : ICredentialProvider
{
    public async ValueTask<SshCredentials> GetCredentialsAsync(SessionProfile profile, CancellationToken cancellationToken)
    {
        SshCredentials? stored = await store.TryGetAsync(profile.Id, cancellationToken).ConfigureAwait(false);
        if (stored is not null)
        {
            return stored;
        }

        CredentialPromptResult? result = await prompt
            .AskAsync(profile, message: null, cancellationToken)
            .ConfigureAwait(false);

        if (result is null)
        {
            throw new OperationCanceledException("사용자가 자격증명 입력을 취소했습니다.");
        }

        if (result.Remember)
        {
            await store.SaveAsync(profile.Id, result.Credentials, cancellationToken).ConfigureAwait(false);
        }

        return result.Credentials;
    }
}
