using Csh.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Csh.Core.Security;

/// <summary>
/// known_hosts 대조 + TOFU 프롬프트로 호스트키를 검증한다.
/// </summary>
/// <remarks>
/// SSH 클라이언트에서 이 단계를 건너뛰면 중간자 공격을 그대로 허용하는 것이 된다.
/// 그래서 "모르면 물어보고, 바뀌었으면 막는다"를 여기 한 곳에 못박아 둔다.
/// </remarks>
public sealed class KnownHostsVerifier(
    IKnownHostStore store,
    IHostKeyPrompt prompt,
    ILogger<KnownHostsVerifier>? logger = null) : IHostKeyVerifier
{
    private readonly ILogger<KnownHostsVerifier> _logger = logger ?? NullLogger<KnownHostsVerifier>.Instance;

    public async ValueTask<bool> VerifyAsync(HostKeyInfo key, CancellationToken cancellationToken)
    {
        HostKeyVerdict verdict = await store.CheckAsync(key, cancellationToken).ConfigureAwait(false);

        switch (verdict)
        {
            case HostKeyVerdict.Known:
                return true;

            case HostKeyVerdict.Revoked:
                // 폐기된 키는 사용자에게 묻지도 않는다. 물어볼 여지를 두면 결국 누군가는 누른다.
                Log.HostKeyRevoked(_logger, key.Host, key.Port, key.Sha256Fingerprint);
                return false;
        }

        HostKeyDecision decision = await prompt.AskAsync(key, verdict, cancellationToken).ConfigureAwait(false);

        if (decision == HostKeyDecision.Reject)
        {
            Log.HostKeyRejectedByUser(_logger, key.Host, key.Port, verdict.ToString());
            return false;
        }

        if (decision == HostKeyDecision.AcceptAndSave)
        {
            await store.TrustAsync(key, cancellationToken).ConfigureAwait(false);
            Log.HostKeyTrusted(_logger, key.Host, key.Port, key.Sha256Fingerprint);
        }

        return true;
    }
}
