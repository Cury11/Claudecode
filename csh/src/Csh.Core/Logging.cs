using Microsoft.Extensions.Logging;

namespace Csh.Core;

/// <summary>
/// 로그 메시지를 한 곳에 모은다.
/// 소스 생성기(<c>LoggerMessage</c>)를 쓰면 할당 없이 로깅되고,
/// 무엇보다 "로그에 비밀정보가 들어가지 않는지"를 이 파일만 보고 감사할 수 있다.
/// 비밀번호/패스프레이즈/키 내용은 어떤 인자로도 넘기지 말 것.
/// </summary>
internal static partial class Log
{
    [LoggerMessage(EventId = 1001, Level = LogLevel.Error, Message = "SSH 접속 실패: {Host}:{Port}")]
    public static partial void ConnectFailed(ILogger logger, Exception exception, string host, int port);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Warning, Message = "창 크기 변경 실패 ({Columns}x{Rows})")]
    public static partial void ResizeFailed(ILogger logger, Exception exception, int columns, int rows);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "호스트키 검증 거부: {Host}:{Port} ({Algorithm})")]
    public static partial void HostKeyRejected(ILogger logger, string host, int port, string algorithm);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Warning, Message = "SSH 세션 오류: {Host}")]
    public static partial void SessionError(ILogger logger, Exception exception, string host);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Warning, Message = "읽기 루프 종료: {Host}")]
    public static partial void ReadLoopFaulted(ILogger logger, Exception exception, string host);

    [LoggerMessage(EventId = 1006, Level = LogLevel.Debug, Message = "읽기 루프 정리 중 예외")]
    public static partial void CleanupFaulted(ILogger logger, Exception exception);
}
