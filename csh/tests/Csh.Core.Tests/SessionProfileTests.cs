using Xunit;

namespace Csh.Core.Tests;

public class SessionProfileTests
{
    [Fact]
    public void 기본값은_22번_포트와_비밀번호_인증이다()
    {
        SessionProfile profile = SessionProfile.Create("웹서버", "10.0.0.1", "deploy");

        Assert.Equal(22, profile.Port);
        Assert.Equal(AuthMethod.Password, profile.Auth);
        Assert.NotEqual(Guid.Empty, profile.Id);
        Assert.Null(profile.GroupPath);
    }

    [Fact]
    public void 기본_터미널_타입은_xterm_256color_다()
    {
        // TERM 값이 틀리면 원격 셸이 색을 안 쓰거나 화면이 깨진다.
        SessionProfile profile = SessionProfile.Create("웹서버", "10.0.0.1", "deploy");

        Assert.Equal("xterm-256color", profile.Terminal.TerminalType);
        Assert.Equal(Terminal.TerminalScreen.DefaultScrollbackLines, profile.Terminal.ScrollbackLines);
    }

    [Fact]
    public void 프로필은_값_비교되며_with_로_안전하게_변형된다()
    {
        SessionProfile original = SessionProfile.Create("웹서버", "10.0.0.1", "deploy");
        SessionProfile moved = original with { GroupPath = "운영/웹" };

        Assert.Equal("운영/웹", moved.GroupPath);
        Assert.Null(original.GroupPath);
        Assert.Equal(original.Id, moved.Id);
        Assert.NotEqual(original, moved);
    }

    [Fact]
    public void 자격증명은_프로필에_담기지_않는다()
    {
        // 프로필은 그대로 디스크에 직렬화되므로, 여기에 비밀번호 필드가 생기면 평문 저장이 된다.
        string[] properties = [.. typeof(SessionProfile).GetProperties().Select(p => p.Name)];

        Assert.DoesNotContain(properties, name => name.Contains("Password", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(properties, name => name.Contains("Passphrase", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(properties, name => name.Contains("Secret", StringComparison.OrdinalIgnoreCase));
    }
}
