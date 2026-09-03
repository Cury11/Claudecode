using System.Text;
using Csh.Terminal;
using Xunit;

namespace Csh.Terminal.Tests;

/// <summary>
/// 실제 SSH 세션에서 받은 바이트를 먹여 화면이 어떻게 되는지 고정한다.
/// </summary>
/// <remarks>
/// 손으로 만든 시퀀스 테스트는 "내가 아는 것"만 검증한다. 이 테스트는 vim·htop·less·tmux 가
/// <b>실제로 보내는 것</b>을 검증한다 — REP(CSI Pn b) 미구현으로 htop 의 CPU 막대가 통째로
/// 사라지던 문제도 이 방식으로 찾았다.
/// <para>
/// 픽스처는 <c>Fixtures/*.bin</c> (원시 바이트)와 <c>Fixtures/*.expected.txt</c> (나와야 하는 화면)다.
/// 화면이 바뀌었는데 그것이 의도된 개선이라면, 실패 메시지의 실제 출력을 확인한 뒤
/// expected 파일을 갱신한다. <b>확인 없이 갱신하지 말 것</b> — 그 순간 이 테스트는 의미를 잃는다.
/// </para>
/// </remarks>
public class GoldenScreenTests
{
    private const int Columns = 100;
    private const int Rows = 30;

    public static TheoryData<string> Fixtures =>
    [
        "ls-color",
        "vim",
        "htop",
        "less",
        "tmux",
    ];

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void 실제_앱_출력이_고정된_화면을_만든다(string name)
    {
        TerminalEmulator emulator = Replay(name);
        string actual = Render(emulator.Screen);
        string expectedPath = FixturePath($"{name}.expected.txt");

        Assert.True(
            File.Exists(expectedPath),
            $"기대 화면 파일이 없습니다: {expectedPath}{Environment.NewLine}실제 화면:{Environment.NewLine}{actual}");

        string expected = Normalize(File.ReadAllText(expectedPath));

        Assert.Equal(expected, Normalize(actual));
    }

    [Fact]
    public void htop_의_CPU_막대가_REP_로_그려진다()
    {
        // htop 은 '|' 하나를 찍고 CSI Pn b 로 반복해 막대를 만든다.
        // REP 를 구현하기 전에는 이 막대가 통째로 비어 있었다.
        TerminalEmulator emulator = Replay("htop");
        string screen = Render(emulator.Screen);

        Assert.Contains("||", screen, StringComparison.Ordinal);
        Assert.Contains("Tasks:", screen, StringComparison.Ordinal);
    }

    [Fact]
    public void vim_이_전각_한글을_칸에_맞춰_그린다()
    {
        TerminalEmulator emulator = Replay("vim");

        Assert.True(emulator.Screen.IsAlternateScreen, "vim 은 대체 화면에서 동작해야 한다.");
        Assert.Equal("  1 안녕하세요 vim 테스트", RenderRow(emulator.Screen, 0));
        Assert.Equal("  2 가나다라마바사 ABC", RenderRow(emulator.Screen, 1));

        // 편집 결과(끝에 붙인 한글)까지 반영되어야 한다.
        Assert.Equal("  3 짧은줄 끝줄한글", RenderRow(emulator.Screen, 2));

        // 한글은 두 칸을 차지한다 — 폭이 1이면 뒤 내용이 전부 밀린다.
        ReadOnlySpan<Cell> row = emulator.Screen.GetRow(0);
        Assert.Equal('안', row[4].Rune);
        Assert.Equal(2, row[4].Width);
        Assert.True(row[5].IsWideTrailer);
    }

    [Fact]
    public void 대체_화면을_쓰는_앱은_주_화면을_건드리지_않는다()
    {
        // vim/htop/less 를 끝내고 나면 원래 셸 화면으로 돌아와야 한다.
        TerminalEmulator emulator = Replay("htop");
        Assert.True(emulator.Screen.IsAlternateScreen);

        emulator.Feed("[?1049l"u8);

        Assert.False(emulator.Screen.IsAlternateScreen);
        Assert.Contains("cshtest@", Render(emulator.Screen), StringComparison.Ordinal);
    }

    [Fact]
    public void 실제_앱_출력에_처리하지_못하는_시퀀스가_거의_없다()
    {
        // 새 미처리 시퀀스가 생기면 여기서 걸린다. 늘어났다면 지원할지 판단하고
        // docs/vt-support-matrix.md 를 갱신한 뒤 이 목록을 조정할 것.
        string[] expected =
        [
            "ESC (B",        // 문자셋 지정 — UTF-8 전용이라 의도적으로 무시
            "CSI 0 %m",      // vim 의 단말 능력 질의. 응답이 없어도 vim 이 알아서 넘어간다
            "CSI >4;0m",     // modifyOtherKeys 설정 — 우리가 그 인코딩을 쓰지 않으므로 무시
            "CSI >4;2m",
            "CSI ?4m",       // modifyOtherKeys 질의
            "CSI >q",        // XTVERSION 질의
            "CSI ?1005l",    // 구형 마우스 인코딩 해제
            "CSI ?7727h",    // rxvt application escape 모드
            "DCS (미지원)",
            "OSC 10",        // 기본 전경색 질의 — 렌더러가 색을 알려준 경우에만 응답한다
            "OSC 11",
        ];

        var seen = new SortedSet<string>(StringComparer.Ordinal);

        foreach (string name in new[] { "ls-color", "vim", "htop", "less", "tmux" })
        {
            foreach (string description in Replay(name).Unhandled.Counts.Keys)
            {
                seen.Add(description);
            }
        }

        string[] unexpected = [.. seen.Except(expected, StringComparer.Ordinal)];

        Assert.True(
            unexpected.Length == 0,
            $"처리하지 못하는 새 시퀀스가 나타났습니다: {string.Join(", ", unexpected)}");
    }

    // ── 도우미 ──────────────────────────────────────────────────────────────

    private static TerminalEmulator Replay(string name)
    {
        var emulator = new TerminalEmulator(Columns, Rows);
        emulator.Feed(File.ReadAllBytes(FixturePath($"{name}.bin")));
        return emulator;
    }

    private static string FixturePath(string fileName)
        => Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);

    private static string Render(TerminalScreen screen)
    {
        var builder = new StringBuilder();

        for (int row = 0; row < screen.Rows; row++)
        {
            builder.Append(RenderRow(screen, row)).Append('\n');
        }

        return builder.ToString();
    }

    private static string RenderRow(TerminalScreen screen, int row)
    {
        var builder = new StringBuilder(screen.Columns);

        foreach (Cell cell in screen.GetRow(row))
        {
            if (!cell.IsWideTrailer)
            {
                builder.Append(char.ConvertFromUtf32(cell.Rune));
            }
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>줄바꿈 표기와 끝 공백 차이로 실패하지 않게 한다.</summary>
    private static string Normalize(string text)
        => string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Select(line => line.TrimEnd())).TrimEnd();
}
