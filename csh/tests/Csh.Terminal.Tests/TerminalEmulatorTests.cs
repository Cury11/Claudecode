using System.Text;
using Csh.Terminal;
using Xunit;

namespace Csh.Terminal.Tests;

/// <summary>
/// 터미널 엔진의 경계 동작을 고정한다.
/// "실제 서버 출력을 먹였을 때 화면이 어떻게 되는가"가 유일하게 중요한 검증 대상이므로,
/// 화면 상태를 문자열로 뽑아 비교하는 방식을 기본으로 삼는다.
/// </summary>
public class TerminalEmulatorTests
{
    private const string Esc = "\u001b";

    private static TerminalEmulator Create(int columns = 20, int rows = 5, int scrollback = 100)
        => new(columns, rows, scrollback);

    private static void Feed(TerminalEmulator emulator, string text)
        => emulator.Feed(Encoding.UTF8.GetBytes(text));

    /// <summary>지정한 행의 내용을 문자열로. 오른쪽 공백은 잘라낸다.</summary>
    private static string Row(TerminalEmulator emulator, int row)
    {
        var builder = new StringBuilder();
        foreach (Cell cell in emulator.Screen.GetRow(row))
        {
            if (cell.IsWideTrailer)
            {
                continue; // 전각 문자의 오른쪽 절반은 앞 셀에 이미 포함됐다.
            }

            builder.Append(char.ConvertFromUtf32(cell.Rune));
        }

        return builder.ToString().TrimEnd();
    }

    // ── 기본 출력 ───────────────────────────────────────────────────────────

    [Fact]
    public void 문자를_찍으면_커서가_따라_이동한다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, "hello");

        Assert.Equal("hello", Row(emulator, 0));
        Assert.Equal(5, emulator.Screen.CursorX);
        Assert.Equal(0, emulator.Screen.CursorY);
    }

    [Fact]
    public void CR_LF_는_각각_열과_행만_바꾼다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, "ab\r\ncd");

        Assert.Equal("ab", Row(emulator, 0));
        Assert.Equal("cd", Row(emulator, 1));
        Assert.Equal(2, emulator.Screen.CursorX);
        Assert.Equal(1, emulator.Screen.CursorY);
    }

    [Fact]
    public void 탭은_8칸_단위_탭스톱으로_이동한다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, "a\tb");

        Assert.Equal(9, emulator.Screen.CursorX);
        Assert.Equal("a       b", Row(emulator, 0));
    }

    [Fact]
    public void 백스페이스는_0열에서_더_왼쪽으로_가지_않는다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, "\b\b\b");

        Assert.Equal(0, emulator.Screen.CursorX);
    }

    // ── 줄바꿈(지연 wrap) ───────────────────────────────────────────────────

    [Fact]
    public void 마지막_열을_채워도_즉시_줄이_넘어가지_않는다()
    {
        // 이 지연 처리가 없으면 vim 같은 전체화면 앱에서 화면이 한 줄씩 밀린다.
        TerminalEmulator emulator = Create(columns: 5, rows: 3);

        Feed(emulator, "abcde");

        Assert.Equal("abcde", Row(emulator, 0));
        Assert.Equal(0, emulator.Screen.CursorY);
        Assert.Equal(4, emulator.Screen.CursorX);
    }

    [Fact]
    public void 마지막_열_이후_한_글자를_더_찍으면_그때_줄이_넘어간다()
    {
        TerminalEmulator emulator = Create(columns: 5, rows: 3);

        Feed(emulator, "abcdef");

        Assert.Equal("abcde", Row(emulator, 0));
        Assert.Equal("f", Row(emulator, 1));
        Assert.Equal(1, emulator.Screen.CursorY);
    }

    [Fact]
    public void DECAWM_을_끄면_마지막_열에서_덮어쓴다()
    {
        TerminalEmulator emulator = Create(columns: 5, rows: 3);

        Feed(emulator, $"{Esc}[?7l" + "abcdef");

        Assert.Equal("abcdf", Row(emulator, 0));
        Assert.Equal(0, emulator.Screen.CursorY);
    }

    // ── 커서 이동 ───────────────────────────────────────────────────────────

    [Fact]
    public void CUP_는_1기반_좌표를_받는다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[3;5HX");

        Assert.Equal(2, emulator.Screen.CursorY);
        Assert.Equal("    X", Row(emulator, 2));
    }

    [Fact]
    public void 파라미터가_생략된_커서_이동은_1로_해석한다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[3;5H{Esc}[A{Esc}[C");

        Assert.Equal(1, emulator.Screen.CursorY);
        Assert.Equal(5, emulator.Screen.CursorX);
    }

    [Fact]
    public void 커서는_화면_밖으로_나가지_않는다()
    {
        TerminalEmulator emulator = Create(columns: 10, rows: 4);

        Feed(emulator, $"{Esc}[99;99H");

        Assert.Equal(3, emulator.Screen.CursorY);
        Assert.Equal(9, emulator.Screen.CursorX);
    }

    // ── 지우기 ──────────────────────────────────────────────────────────────

    [Fact]
    public void EL0_은_커서부터_줄_끝까지_지운다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"abcdef{Esc}[1;3H{Esc}[0K");

        Assert.Equal("ab", Row(emulator, 0));
    }

    [Fact]
    public void ED2_는_화면_전체를_지운다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"line1\r\nline2{Esc}[2J");

        Assert.Equal(string.Empty, Row(emulator, 0));
        Assert.Equal(string.Empty, Row(emulator, 1));
    }

    [Fact]
    public void DCH_는_뒤_문자를_당겨온다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"abcdef{Esc}[1;2H{Esc}[2P");

        Assert.Equal("adef", Row(emulator, 0));
    }

    [Fact]
    public void ICH_는_빈_칸을_밀어_넣는다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"abcdef{Esc}[1;2H{Esc}[2@");

        Assert.Equal("a  bcdef", Row(emulator, 0));
    }

    // ── 스크롤 / 스크롤백 ───────────────────────────────────────────────────

    [Fact]
    public void 화면_아래에서_개행하면_위_줄이_스크롤백으로_넘어간다()
    {
        TerminalEmulator emulator = Create(columns: 10, rows: 3);

        Feed(emulator, "1\r\n2\r\n3\r\n4");

        Assert.Equal(1, emulator.Screen.Scrollback.Count);
        Assert.Equal('1', emulator.Screen.Scrollback[0][0].Rune);
        Assert.Equal("2", Row(emulator, 0));
        Assert.Equal("4", Row(emulator, 2));
    }

    [Fact]
    public void 스크롤백은_용량을_넘으면_오래된_줄부터_버린다()
    {
        TerminalEmulator emulator = Create(columns: 10, rows: 2, scrollback: 3);

        for (int i = 0; i < 10; i++)
        {
            Feed(emulator, $"{i}\r\n");
        }

        Assert.Equal(3, emulator.Screen.Scrollback.Count);
    }

    [Fact]
    public void 스크롤_영역_안에서만_스크롤된다()
    {
        TerminalEmulator emulator = Create(columns: 10, rows: 5);

        // 2~4행(1기반)을 스크롤 영역으로 지정하고 그 안에서 넘치게 출력한다.
        Feed(emulator, $"{Esc}[2;4r{Esc}[1;1Htop{Esc}[2;1Ha\r\nb\r\nc\r\nd");

        Assert.Equal("top", Row(emulator, 0)); // 영역 밖은 그대로
        Assert.Equal("b", Row(emulator, 1));
        Assert.Equal("d", Row(emulator, 3));
    }

    [Fact]
    public void 전체화면_앱의_부분_스크롤은_스크롤백을_오염시키지_않는다()
    {
        TerminalEmulator emulator = Create(columns: 10, rows: 5);

        Feed(emulator, $"{Esc}[2;4r{Esc}[2;1Ha\r\nb\r\nc\r\nd");

        Assert.Equal(0, emulator.Screen.Scrollback.Count);
    }

    // ── 대체 화면 ───────────────────────────────────────────────────────────

    [Fact]
    public void DEC1049_는_대체_화면과_커서를_함께_보존한다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, "main text");
        Feed(emulator, $"{Esc}[?1049h");

        Assert.True(emulator.Screen.IsAlternateScreen);
        Assert.Equal(string.Empty, Row(emulator, 0)); // 대체 화면은 비어 있어야 한다

        Feed(emulator, "alt");
        Feed(emulator, $"{Esc}[?1049l");

        Assert.False(emulator.Screen.IsAlternateScreen);
        Assert.Equal("main text", Row(emulator, 0));
        Assert.Equal(9, emulator.Screen.CursorX);
    }

    // ── SGR ─────────────────────────────────────────────────────────────────

    [Fact]
    public void SGR_기본색과_속성이_셀에_반영된다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[1;31mA{Esc}[0mB");

        Cell a = emulator.Screen.GetRow(0)[0];
        Cell b = emulator.Screen.GetRow(0)[1];

        Assert.Equal(TerminalColor.FromIndex(1), a.Foreground);
        Assert.True(a.Attributes.HasFlag(CharacterAttributes.Bold));
        Assert.Equal(TerminalColor.Default, b.Foreground);
        Assert.Equal(CharacterAttributes.None, b.Attributes);
    }

    [Fact]
    public void SGR_256색을_읽는다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[38;5;196mX");

        Assert.Equal(TerminalColor.FromIndex(196), emulator.Screen.GetRow(0)[0].Foreground);
    }

    [Fact]
    public void SGR_트루컬러를_읽는다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[38;2;10;20;30m{Esc}[48;2;40;50;60mX");

        Cell cell = emulator.Screen.GetRow(0)[0];
        Assert.Equal(TerminalColor.FromRgb(10, 20, 30), cell.Foreground);
        Assert.Equal(TerminalColor.FromRgb(40, 50, 60), cell.Background);
    }

    [Fact]
    public void SGR_트루컬러의_콜론_서브파라미터_형식도_읽는다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[38:2::10:20:30mX");

        Assert.Equal(TerminalColor.FromRgb(10, 20, 30), emulator.Screen.GetRow(0)[0].Foreground);
    }

    // ── UTF-8 / 전각 ────────────────────────────────────────────────────────

    [Fact]
    public void 한글은_두_칸을_차지한다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, "가나");

        Assert.Equal(4, emulator.Screen.CursorX);
        Assert.Equal(2, emulator.Screen.GetRow(0)[0].Width);
        Assert.True(emulator.Screen.GetRow(0)[1].IsWideTrailer);
        Assert.Equal("가나", Row(emulator, 0));
    }

    [Fact]
    public void 전각_문자가_마지막_열에_걸리면_통째로_다음_줄로_넘어간다()
    {
        TerminalEmulator emulator = Create(columns: 5, rows: 3);

        Feed(emulator, "abcd가");

        Assert.Equal("abcd", Row(emulator, 0));
        Assert.Equal("가", Row(emulator, 1));
    }

    [Fact]
    public void UTF8_시퀀스가_두_청크로_쪼개져_들어와도_복원된다()
    {
        // SSH 로 받는 바이트는 임의 지점에서 잘린다 — 이게 깨지면 한글이 깨져 보인다.
        TerminalEmulator emulator = Create();
        byte[] bytes = Encoding.UTF8.GetBytes("한");

        emulator.Feed(bytes.AsSpan(0, 1));
        emulator.Feed(bytes.AsSpan(1));

        Assert.Equal("한", Row(emulator, 0));
    }

    [Fact]
    public void 깨진_UTF8_은_대체문자로_바뀌고_상태를_망가뜨리지_않는다()
    {
        TerminalEmulator emulator = Create();

        emulator.Feed([0xC3, 0x28]); // 잘못된 후속 바이트
        Feed(emulator, "ok");

        Assert.EndsWith("ok", Row(emulator, 0), StringComparison.Ordinal);
    }

    // ── 응답 / OSC ──────────────────────────────────────────────────────────

    [Fact]
    public void CPR_는_1기반_커서_위치를_돌려준다()
    {
        TerminalEmulator emulator = Create();
        string? response = null;
        emulator.ResponseRequested += (_, data) => response = Encoding.ASCII.GetString(data.Span);

        Feed(emulator, $"{Esc}[3;5H{Esc}[6n");

        Assert.Equal($"{Esc}[3;5R", response);
    }

    [Fact]
    public void OSC_로_창_제목을_설정한다()
    {
        TerminalEmulator emulator = Create();
        string? title = null;
        emulator.TitleChanged += (_, value) => title = value;

        Feed(emulator, $"{Esc}]0;서버-01");

        Assert.Equal("서버-01", title);
    }

    // ── 파서 견고성 ─────────────────────────────────────────────────────────

    [Fact]
    public void 알_수_없는_시퀀스는_화면에_찍히지_않는다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[?9999h{Esc}[99999999;99999999Zok");

        Assert.Equal("ok", Row(emulator, 0));
    }

    [Fact]
    public void 잘린_이스케이프_시퀀스가_와도_다음_출력이_정상_처리된다()
    {
        TerminalEmulator emulator = Create();

        Feed(emulator, $"{Esc}[12");  // 미완성 CSI
        Feed(emulator, $"{Esc}c");    // RIS 로 끊고 초기화
        Feed(emulator, "ok");

        Assert.Equal("ok", Row(emulator, 0));
    }

    [Fact]
    public void 파라미터_상한을_넘긴_시퀀스는_통째로_폐기된다()
    {
        TerminalEmulator emulator = Create();
        string manyParams = string.Join(';', Enumerable.Repeat("1", 64));

        Feed(emulator, $"{Esc}[{manyParams}mX");

        // 시퀀스는 버려지되 그 뒤 문자는 정상 출력되어야 한다.
        Assert.Equal("X", Row(emulator, 0));
        Assert.Equal(CharacterAttributes.None, emulator.Screen.GetRow(0)[0].Attributes);
    }

    // ── damage 추적 ─────────────────────────────────────────────────────────

    [Fact]
    public void 변경된_행만_damage_로_보고된다()
    {
        TerminalEmulator emulator = Create(columns: 10, rows: 5);
        emulator.TakeDamage(); // 초기 상태를 비운다

        Feed(emulator, $"{Esc}[3;1HX");
        DamageRegion damage = emulator.TakeDamage();

        Assert.False(damage.IsEmpty);
        Assert.Equal(2, damage.FirstRow);
        Assert.Equal(2, damage.LastRow);
        Assert.True(emulator.TakeDamage().IsEmpty); // 가져간 뒤에는 비어 있어야 한다
    }

    // ── 리사이즈 ────────────────────────────────────────────────────────────

    [Fact]
    public void 리사이즈해도_좌상단_내용은_유지된다()
    {
        TerminalEmulator emulator = Create(columns: 20, rows: 5);

        Feed(emulator, "hello");
        emulator.Resize(10, 3);

        Assert.Equal("hello", Row(emulator, 0));
        Assert.Equal(10, emulator.Screen.Columns);
        Assert.Equal(3, emulator.Screen.Rows);
    }
}
