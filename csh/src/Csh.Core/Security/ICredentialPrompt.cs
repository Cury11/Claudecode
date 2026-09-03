namespace Csh.Core.Security;

/// <summary>자격증명 입력 창의 결과.</summary>
/// <param name="Credentials">사용자가 입력한 자격증명.</param>
/// <param name="Remember">저장 체크박스를 켰는지.</param>
public sealed record CredentialPromptResult(SshCredentials Credentials, bool Remember);

/// <summary>
/// 저장된 자격증명이 없거나 복호화할 수 없을 때 사용자에게 입력받는다. WPF 구현은 M4.
/// </summary>
public interface ICredentialPrompt
{
    /// <summary>취소하면 <c>null</c>.</summary>
    ValueTask<CredentialPromptResult?> AskAsync(
        SessionProfile profile,
        string? message,
        CancellationToken cancellationToken);
}
