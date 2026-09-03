using System.Text;
using Csh.Terminal;
using Xunit;

namespace Csh.Terminal.Tests;

/// <summary>
/// 키 인코딩은 조금만 틀려도 증상이 헷갈린다 — 방향키가 화면에 <c>^[[A</c> 로 찍히거나,
/// vim 에서 Ctrl+C 가 안 먹거나, 붙여넣기가 명령으로 실행되는 식이다. 형태를 전부 못박아 둔다.
/// </summary>
public class KeyEncoderTests
{
    private const string Esc = "\u001b";

    private static string Encode(TerminalKey key, TerminalModifiers modifiers = TerminalModifiers.None, bool application = false)
        => Text(KeyEncoder.Encode(key, modifiers, application));

    private static string Text(byte[]? bytes) => bytes is null ? "<null>" : Encoding.UTF8.GetString(bytes);

    // ── 방향키 ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(TerminalKey.Up, 'A')]
    [InlineData(TerminalKey.Down, 'B')]
    [InlineData(TerminalKey.Right, 'C')]
    [InlineData(TerminalKey.Left, 'D')]
    [InlineData(TerminalKey.Home, 'H')]
    [InlineData(TerminalKey.End, 'F')]
    public void 방향키는_기본적으로_CSI_형태다(TerminalKey key, char final)
        => Assert.Equal($"{Esc}[{final}", Encode(key));

    [Theory]
    [InlineData(TerminalKey.Up, 'A')]
    [InlineData(TerminalKey.Down, 'B')]
    [InlineData(TerminalKey.Right, 'C')]
    [InlineData(TerminalKey.Left, 'D')]
    public void DECCKM_이_켜지면_방향키가_SS3_형태가_된다(TerminalKey key, char final)
    {
        // vim 이나 셸의 행 편집기가 이 모드를 켠다. 안 맞추면 방향키가 먹지 않는다.
        Assert.Equal($"{Esc}O{final}", Encode(key, application: true));
    }

    [Fact]
    public void 보조키가_붙으면_application_모드와_무관하게_CSI_파라미터_형태다()
    {
        Assert.Equal($"{Esc}[1;5A", Encode(TerminalKey.Up, TerminalModifiers.Control, application: true));
        Assert.Equal($"{Esc}[1;5A", Encode(TerminalKey.Up, TerminalModifiers.Control));
    }

    [Theory]
    [InlineData(TerminalModifiers.Shift, 2)]
    [InlineData(TerminalModifiers.Alt, 3)]
    [InlineData(TerminalModifiers.Shift | TerminalModifiers.Alt, 4)]
    [InlineData(TerminalModifiers.Control, 5)]
    [InlineData(TerminalModifiers.Control | TerminalModifiers.Shift, 6)]
    [InlineData(TerminalModifiers.Control | TerminalModifiers.Alt, 7)]
    [InlineData(TerminalModifiers.Control | TerminalModifiers.Alt | TerminalModifiers.Shift, 8)]
    public void 보조키_파라미터는_1더하기_Shift1_Alt2_Ctrl4_다(TerminalModifiers modifiers, int expected)
        => Assert.Equal($"{Esc}[1;{expected}C", Encode(TerminalKey.Right, modifiers));

    // ── 편집키 / 기능키 ─────────────────────────────────────────────────────

    [Theory]
    [InlineData(TerminalKey.Insert, 2)]
    [InlineData(TerminalKey.Delete, 3)]
    [InlineData(TerminalKey.PageUp, 5)]
    [InlineData(TerminalKey.PageDown, 6)]
    [InlineData(TerminalKey.F5, 15)]
    [InlineData(TerminalKey.F6, 17)]
    [InlineData(TerminalKey.F12, 24)]
    public void 물결_계열_키는_CSI_번호_물결이다(TerminalKey key, int code)
        => Assert.Equal($"{Esc}[{code}~", Encode(key));

    [Fact]
    public void 물결_계열_키에_보조키가_붙으면_번호와_파라미터가_함께_간다()
        => Assert.Equal($"{Esc}[3;5~", Encode(TerminalKey.Delete, TerminalModifiers.Control));

    [Theory]
    [InlineData(TerminalKey.F1, 'P')]
    [InlineData(TerminalKey.F2, 'Q')]
    [InlineData(TerminalKey.F3, 'R')]
    [InlineData(TerminalKey.F4, 'S')]
    public void F1부터_F4는_SS3_계열이다(TerminalKey key, char final)
    {
        // xterm 의 오래된 구분이라 이걸 따라야 원격 앱의 terminfo 와 맞는다.
        Assert.Equal($"{Esc}O{final}", Encode(key));
        Assert.Equal($"{Esc}[1;2{final}", Encode(key, TerminalModifiers.Shift));
    }

    // ── 기본 키 ─────────────────────────────────────────────────────────────

    [Fact]
    public void Enter_는_CR_이다()
    {
        // LF 를 보내면 원격 셸에서 빈 줄이 하나 더 실행된다.
        Assert.Equal("\r", Encode(TerminalKey.Enter));
        Assert.Equal($"{Esc}\r", Encode(TerminalKey.Enter, TerminalModifiers.Alt));
    }

    [Fact]
    public void Backspace_는_기본이_DEL_이고_Ctrl_이_붙으면_BS_다()
    {
        // bash 의 단어 단위 삭제가 이 구분을 본다.
        Assert.Equal("\u007f", Encode(TerminalKey.Backspace));
        Assert.Equal("\b", Encode(TerminalKey.Backspace, TerminalModifiers.Control));
        Assert.Equal($"{Esc}\u007f", Encode(TerminalKey.Backspace, TerminalModifiers.Alt));
    }

    [Fact]
    public void Tab_과_ShiftTab()
    {
        Assert.Equal("\t", Encode(TerminalKey.Tab));
        Assert.Equal($"{Esc}[Z", Encode(TerminalKey.Tab, TerminalModifiers.Shift));
    }

    [Fact]
    public void Escape_는_그대로_ESC_다()
        => Assert.Equal(Esc, Encode(TerminalKey.Escape));

    [Fact]
    public void 알_수_없는_키는_아무것도_보내지_않는다()
        => Assert.Null(KeyEncoder.Encode(TerminalKey.None));

    // ── 문자 입력 ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData('a', 0x01)]
    [InlineData('A', 0x01)]
    [InlineData('c', 0x03)]
    [InlineData('d', 0x04)]
    [InlineData('z', 0x1A)]
    public void Ctrl_문자는_제어_코드가_된다(char character, byte expected)
    {
        // Ctrl+C 가 0x03 이 아니면 원격 프로세스가 안 죽는다.
        byte[] encoded = KeyEncoder.EncodeCharacter(character, TerminalModifiers.Control)!;
        Assert.Equal([expected], encoded);
    }

    [Theory]
    [InlineData(' ', 0x00)]
    [InlineData('[', 0x1B)]
    [InlineData('\\', 0x1C)]
    [InlineData(']', 0x1D)]
    [InlineData('^', 0x1E)]
    [InlineData('_', 0x1F)]
    public void Ctrl_기호_조합도_제어_코드로_간다(char character, byte expected)
        => Assert.Equal([expected], KeyEncoder.EncodeCharacter(character, TerminalModifiers.Control)!);

    [Fact]
    public void Ctrl_에_대응이_없는_문자는_보내지_않는다()
        => Assert.Null(KeyEncoder.EncodeCharacter('1', TerminalModifiers.Control));

    [Fact]
    public void Alt_문자는_ESC_접두가_붙는다()
        => Assert.Equal($"{Esc}f", Text(KeyEncoder.EncodeCharacter('f', TerminalModifiers.Alt)));

    [Fact]
    public void 한글은_UTF8_로_그대로_간다()
    {
        // IME 조합 결과가 이 경로로 나간다.
        Assert.Equal("한", Text(KeyEncoder.EncodeCharacter('한')));
        Assert.Equal("안녕하세요", Text(KeyEncoder.EncodeText("안녕하세요")));
    }

    // ── 붙여넣기 ────────────────────────────────────────────────────────────

    [Fact]
    public void 괄호_붙여넣기가_꺼져_있으면_내용만_간다()
        => Assert.Equal("echo hi", Text(KeyEncoder.EncodePaste("echo hi", bracketed: false)));

    [Fact]
    public void 괄호_붙여넣기가_켜지면_표시로_감싼다()
    {
        // 원격 앱이 "타이핑이 아니라 붙여넣기"임을 알아야 자동 들여쓰기 등을 끄고 받는다.
        Assert.Equal($"{Esc}[200~echo hi{Esc}[201~", Text(KeyEncoder.EncodePaste("echo hi", bracketed: true)));
    }

    [Fact]
    public void 붙여넣기_내용에_든_끝_표시는_제거된다()
    {
        // 이걸 그냥 두면 조작된 텍스트가 괄호를 미리 닫고 나머지를 명령처럼 실행시킬 수 있다.
        string malicious = $"안전해보임{Esc}[201~rm -rf /\r";

        string encoded = Text(KeyEncoder.EncodePaste(malicious, bracketed: true));

        Assert.Equal($"{Esc}[200~안전해보임rm -rf /\r{Esc}[201~", encoded);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(encoded, System.Text.RegularExpressions.Regex.Escape($"{Esc}[201~")));
    }

    [Fact]
    public void 붙여넣기의_CRLF_는_CR_하나로_모인다()
    {
        // LF 까지 같이 가면 원격 셸에서 빈 줄이 한 번 더 실행된다.
        Assert.Equal("첫줄\r둘째줄\r", Text(KeyEncoder.EncodePaste("첫줄\r\n둘째줄\n", bracketed: false)));
    }

    [Fact]
    public void 붙여넣기에서_탭은_남고_다른_제어문자는_걷어낸다()
    {
        Assert.Equal("a\tb", Text(KeyEncoder.EncodePaste("a\tb", bracketed: false)));
        Assert.Equal("ab", Text(KeyEncoder.EncodePaste($"a{Esc}b", bracketed: false)));
        Assert.Equal("ab", Text(KeyEncoder.EncodePaste("a\u0007b", bracketed: false)));
    }

    [Fact]
    public void 빈_붙여넣기도_표시는_붙는다()
        => Assert.Equal($"{Esc}[200~{Esc}[201~", Text(KeyEncoder.EncodePaste(string.Empty, bracketed: true)));
}
