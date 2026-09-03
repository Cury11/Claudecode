using System.Globalization;
using Csh.Core;
using Csh.Data.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace Csh.Data.Tests;

/// <summary>
/// "로그에 비밀정보를 남기지 않는다"는 규칙이 실제로 지켜지는지 고정한다.
/// 이건 사람이 조심해서 지킬 규칙이 아니라 테스트로 막아야 하는 종류다.
/// </summary>
public class SecretMaskingTests
{
    private const string Secret = "절대로-로그에-남으면-안되는-비밀번호";

    [Fact]
    public void 구조화_로깅으로_찍어도_비밀번호가_남지_않는다()
    {
        // {@Credentials} 는 ToString 을 거치지 않고 속성을 직접 훑는다. 이 경로가 진짜 위험한 곳이다.
        var sink = new CapturingSink();
        using Logger logger = new LoggerConfiguration()
            .Destructure.With<SecretMaskingPolicy>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information("접속 시도 {@Credentials}", SshCredentials.FromPassword(Secret));

        Assert.DoesNotContain(Secret, sink.RenderAll(), StringComparison.Ordinal);
        Assert.Contains(SecretMaskingPolicy.Mask, sink.RenderAll(), StringComparison.Ordinal);
    }

    [Fact]
    public void 패스프레이즈도_가려진다()
    {
        var sink = new CapturingSink();
        using Logger logger = new LoggerConfiguration()
            .Destructure.With<SecretMaskingPolicy>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information("접속 시도 {@Credentials}", SshCredentials.FromPrivateKey("/키/경로", Secret));

        Assert.DoesNotContain(Secret, sink.RenderAll(), StringComparison.Ordinal);
    }

    [Fact]
    public void 마스킹_정책을_빼먹어도_ToString_이_막아준다()
    {
        // 로깅 설정에서 정책 등록을 잊는 실수가 언젠가는 난다. 두 겹으로 막아둔다.
        var sink = new CapturingSink();
        using Logger logger = new LoggerConfiguration()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information("접속 시도 {Credentials}", SshCredentials.FromPassword(Secret));

        Assert.DoesNotContain(Secret, sink.RenderAll(), StringComparison.Ordinal);
    }

    [Fact]
    public void ToString_은_개인키_유무만_알려준다()
    {
        // 진단에 필요한 최소한(어떤 인증 방식인지)은 남기되 값은 남기지 않는다.
        string withKey = SshCredentials.FromPrivateKey("/키/경로", Secret).ToString();
        string withoutKey = SshCredentials.FromPassword(Secret).ToString();

        Assert.DoesNotContain(Secret, withKey, StringComparison.Ordinal);
        Assert.DoesNotContain("/키/경로", withKey, StringComparison.Ordinal);
        Assert.Contains("개인키=있음", withKey, StringComparison.Ordinal);
        Assert.Contains("개인키=없음", withoutKey, StringComparison.Ordinal);
    }

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly List<LogEvent> _events = [];

        public void Emit(LogEvent logEvent) => _events.Add(logEvent);

        /// <summary>메시지와 모든 속성을 한 문자열로 펼친다 — 어디로든 새면 여기서 잡힌다.</summary>
        public string RenderAll()
        {
            using var writer = new StringWriter();

            foreach (LogEvent logEvent in _events)
            {
                logEvent.RenderMessage(writer, CultureInfo.InvariantCulture);
                writer.Write(' ');

                foreach (KeyValuePair<string, LogEventPropertyValue> property in logEvent.Properties)
                {
                    writer.Write(property.Key);
                    writer.Write('=');
                    property.Value.Render(writer, format: null, CultureInfo.InvariantCulture);
                    writer.Write(' ');
                }
            }

            return writer.ToString();
        }
    }
}
