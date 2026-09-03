namespace Csh.Core.Security;

/// <summary>호스트키 확인 창에서 사용자가 고른 결과.</summary>
public enum HostKeyDecision
{
    /// <summary>접속을 중단한다. 어떤 프롬프트에서도 이것이 기본 선택이어야 한다.</summary>
    Reject,

    /// <summary>이번 접속만 허용하고 저장하지 않는다.</summary>
    AcceptOnce,

    /// <summary>허용하고 known_hosts 에 추가한다.</summary>
    AcceptAndSave,
}

/// <summary>
/// 처음 보는 호스트키(TOFU)나 바뀐 호스트키를 사용자에게 확인받는다.
/// WPF 구현은 M4 에서 붙인다.
/// </summary>
public interface IHostKeyPrompt
{
    ValueTask<HostKeyDecision> AskAsync(HostKeyInfo key, HostKeyVerdict verdict, CancellationToken cancellationToken);
}
