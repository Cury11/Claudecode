using Microsoft.Extensions.Logging;

namespace Csh.Data;

/// <summary>
/// Csh.Data 의 로그 메시지를 한 곳에 모은다 (Csh.Core/Logging.cs 와 같은 방침).
/// </summary>
/// <remarks>
/// <b>비밀번호·패스프레이즈·보호 토큰 자체를 인자로 넘기지 말 것.</b>
/// 프로필 식별자와 실패 사실까지만 남긴다 — 그것만으로 문제를 좁힐 수 있고,
/// 로그 파일이 유출되어도 잃을 것이 없다.
/// </remarks>
internal static partial class DataLog
{
    [LoggerMessage(
        EventId = 2001,
        Level = LogLevel.Error,
        Message = "세션 파일을 읽을 수 없어 빈 목록으로 시작합니다. 원본은 그대로 둡니다: {Path}")]
    public static partial void SessionsFileUnreadable(ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = 2002,
        Level = LogLevel.Error,
        Message = "자격증명 파일을 읽을 수 없습니다. 저장된 값이 없는 것으로 처리합니다: {Path}")]
    public static partial void CredentialsFileUnreadable(ILogger logger, Exception exception, string path);

    [LoggerMessage(
        EventId = 2003,
        Level = LogLevel.Warning,
        Message = "저장된 자격증명을 복호화하지 못했습니다 (프로필 {ProfileId}, 방식 {Scheme}). "
                  + "다른 Windows 계정이나 PC 에서 저장한 값일 수 있습니다.")]
    public static partial void CredentialTokenRejected(ILogger logger, Guid profileId, string scheme);

    [LoggerMessage(
        EventId = 2004,
        Level = LogLevel.Information,
        Message = "프로필 {ProfileId} 의 저장된 자격증명을 사용할 수 없어 다시 입력받습니다.")]
    public static partial void CredentialUnprotectFailed(ILogger logger, Guid profileId);

    [LoggerMessage(
        EventId = 2010,
        Level = LogLevel.Warning,
        Message = "known_hosts 의 {LineNumber}번째 줄을 해석할 수 없어 건너뜁니다: {Path}")]
    public static partial void KnownHostsLineSkipped(ILogger logger, int lineNumber, string path);
}
