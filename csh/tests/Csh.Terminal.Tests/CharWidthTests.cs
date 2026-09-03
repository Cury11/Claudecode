using Csh.Terminal;
using Xunit;

namespace Csh.Terminal.Tests;

/// <summary>
/// 폭 계산이 틀리면 한글이 섞인 TUI 화면의 칸이 통째로 어긋난다.
/// 표는 생성 스크립트가 만들지만, 실제로 중요한 문자들은 여기서 못박아 둔다.
/// </summary>
public class CharWidthTests
{
    [Theory]
    [InlineData('a')]
    [InlineData('Z')]
    [InlineData('0')]
    [InlineData(' ')]
    [InlineData('~')]
    [InlineData('|')]
    public void ASCII_는_한_칸이다(char character)
        => Assert.Equal(1, CharWidth.Measure(character));

    [Theory]
    [InlineData('가')]   // 한글 음절 시작
    [InlineData('힣')]   // 한글 음절 끝
    [InlineData('한')]
    [InlineData('漢')]   // CJK 통합 한자
    [InlineData('あ')]   // 히라가나
    [InlineData('ア')]   // 가타카나
    [InlineData('，')]   // 전각 쉼표
    [InlineData('Ａ')]   // 전각 라틴
    public void 동아시아_전각은_두_칸이다(char character)
        => Assert.Equal(2, CharWidth.Measure(character));

    [Theory]
    [InlineData(0x0301)]   // 결합 악센트
    [InlineData(0x0300)]
    [InlineData(0x200B)]   // 폭 없는 공백
    [InlineData(0x200D)]   // 폭 없는 접합자
    [InlineData(0xFE0F)]   // 이모지 변이 선택자
    [InlineData(0x1160)]   // 한글 자모 중성
    [InlineData(0x11FF)]   // 한글 자모 종성
    public void 결합_문자와_형식_문자는_폭이_없다(int codepoint)
        => Assert.Equal(0, CharWidth.Measure(codepoint));

    [Theory]
    [InlineData(0x00)]
    [InlineData(0x07)]   // BEL
    [InlineData(0x1B)]   // ESC
    [InlineData(0x7F)]   // DEL
    [InlineData(0x9B)]   // C1
    public void 제어_문자는_자리를_차지하지_않는다(int codepoint)
        => Assert.Equal(0, CharWidth.Measure(codepoint));

    [Theory]
    [InlineData(0x1F600)]  // 😀
    [InlineData(0x1F9E0)]  // 🧠
    public void 이모지는_두_칸이다(int codepoint)
        => Assert.Equal(2, CharWidth.Measure(codepoint));

    [Theory]
    [InlineData('é')]
    [InlineData('─')]   // 박스 그리기
    [InlineData('│')]
    [InlineData('●')]
    public void Ambiguous_문자는_한_칸으로_본다(char character)
    {
        // xterm 과 Windows Terminal 의 기본값이고, 원격이 TERM=xterm-256color 로
        // 가정하는 폭도 이쪽이다. 이 결정을 바꾸면 TUI 앱의 테두리가 전부 어긋난다.
        Assert.Equal(1, CharWidth.Measure(character));
    }

    [Fact]
    public void 한글_자모는_초성만_두_칸이다()
    {
        // 중성/종성은 앞 글자에 합쳐지므로 자리를 차지하지 않는다.
        Assert.Equal(2, CharWidth.Measure(0x1100));  // 초성 ᄀ
        Assert.Equal(0, CharWidth.Measure(0x1161));  // 중성 ᅡ
        Assert.Equal(0, CharWidth.Measure(0x11A8));  // 종성 ᆨ
    }

    [Fact]
    public void 범위_경계를_정확히_가른다()
    {
        // 표가 한 칸이라도 밀리면 여기서 걸린다.
        Assert.Equal(2, CharWidth.Measure(0xAC00));  // 한글 음절 시작
        Assert.Equal(2, CharWidth.Measure(0xD7A3));  // 한글 음절 끝

        // 미할당 코드포인트는 폭을 판단할 근거가 없으므로 한 칸으로 본다.
        // 파이썬이 이것들을 전각으로 보고하는 것을 그대로 믿으면 83만 개가 두 칸이 된다.
        Assert.Equal(1, CharWidth.Measure(0xABFF));  // 한글 음절 바로 앞, 미할당
        Assert.Equal(1, CharWidth.Measure(0xD7A4));  // 한글 음절 바로 뒤, 미할당
        Assert.Equal(1, CharWidth.Measure(0x0378));  // 그리스 블록의 미할당
    }

    [Fact]
    public void 화면에_찍으면_폭만큼_커서가_움직인다()
    {
        // 폭 계산과 화면 배치가 따로 놀면 안 된다.
        var emulator = new TerminalEmulator(20, 3);
        emulator.Feed(System.Text.Encoding.UTF8.GetBytes("a가A"));

        Assert.Equal(4, emulator.Screen.CursorX);
        Assert.Equal(1, emulator.Screen.GetRow(0)[0].Width);
        Assert.Equal(2, emulator.Screen.GetRow(0)[1].Width);
        Assert.True(emulator.Screen.GetRow(0)[2].IsWideTrailer);
        Assert.Equal(1, emulator.Screen.GetRow(0)[3].Width);
    }
}
