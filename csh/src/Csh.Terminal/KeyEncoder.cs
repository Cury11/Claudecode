using System.Globalization;
using System.Text;

namespace Csh.Terminal;

/// <summary>
/// 키 입력을 원격에 보낼 바이트로 바꾼다. xterm 규약을 따른다.
/// </summary>
/// <remarks>
/// 순수 함수라 단위 테스트로 전부 고정할 수 있다. UI 타입을 참조하지 않는다.
/// <para>
/// 인코딩이 조금만 틀려도 증상이 헷갈린다 — 방향키가 화면에 <c>^[[A</c> 로 찍히거나,
/// vim 에서 Ctrl+C 가 안 먹거나, 붙여넣기가 명령으로 실행되는 식이다.
/// 그래서 각 형태를 테스트로 못박아 둔다.
/// </para>
/// </remarks>
public static class KeyEncoder
{
    private const byte Esc = 0x1B;

    /// <summary>괄호 붙여넣기(DEC 2004)의 시작·끝 표시.</summary>
    private const string PasteStart = "\u001b[200~";
    private const string PasteEnd = "\u001b[201~";

    /// <summary>
    /// 특수 키를 인코딩한다. 보낼 것이 없으면 <c>null</c>.
    /// </summary>
    /// <param name="key">누른 키.</param>
    /// <param name="modifiers">함께 눌린 보조키.</param>
    /// <param name="applicationCursorKeys">
    /// DECCKM(<c>CSI ?1h</c>)이 켜져 있는지. 켜지면 방향키가 CSI 대신 SS3 를 쓴다.
    /// vim 이나 셸의 행 편집기가 이 모드를 켠다.
    /// </param>
    public static byte[]? Encode(TerminalKey key, TerminalModifiers modifiers = TerminalModifiers.None, bool applicationCursorKeys = false)
    {
        bool alt = modifiers.HasFlag(TerminalModifiers.Alt);
        bool control = modifiers.HasFlag(TerminalModifiers.Control);
        bool shift = modifiers.HasFlag(TerminalModifiers.Shift);

        switch (key)
        {
            case TerminalKey.None:
                return null;

            case TerminalKey.Enter:
                return Ascii(alt ? "\u001b\r" : "\r");

            case TerminalKey.Escape:
                return Ascii(alt ? "\u001b\u001b" : "\u001b");

            case TerminalKey.Backspace:
                // 기본은 DEL(0x7F). Ctrl 을 누르면 BS(0x08) — bash 의 단어 삭제가 이걸 본다.
                return Ascii((alt ? "\u001b" : string.Empty) + (control ? "\b" : "\u007f"));

            case TerminalKey.Tab:
                if (shift)
                {
                    return Ascii("\u001b[Z"); // 역방향 탭
                }

                return Ascii(alt ? "\u001b\t" : "\t");
        }

        // 방향키·편집키·기능키는 보조키가 붙으면 파라미터가 들어간 CSI 형태로 바뀐다.
        int modifier = ModifierParameter(modifiers);

        return key switch
        {
            TerminalKey.Up => CursorKey('A', modifier, applicationCursorKeys),
            TerminalKey.Down => CursorKey('B', modifier, applicationCursorKeys),
            TerminalKey.Right => CursorKey('C', modifier, applicationCursorKeys),
            TerminalKey.Left => CursorKey('D', modifier, applicationCursorKeys),
            TerminalKey.Home => CursorKey('H', modifier, applicationCursorKeys),
            TerminalKey.End => CursorKey('F', modifier, applicationCursorKeys),

            TerminalKey.Insert => TildeKey(2, modifier),
            TerminalKey.Delete => TildeKey(3, modifier),
            TerminalKey.PageUp => TildeKey(5, modifier),
            TerminalKey.PageDown => TildeKey(6, modifier),

            // F1~F4 는 SS3 계열, F5~F12 는 물결(~) 계열이라는 xterm 의 오래된 구분을 따른다.
            TerminalKey.F1 => FunctionKey('P', modifier),
            TerminalKey.F2 => FunctionKey('Q', modifier),
            TerminalKey.F3 => FunctionKey('R', modifier),
            TerminalKey.F4 => FunctionKey('S', modifier),

            TerminalKey.F5 => TildeKey(15, modifier),
            TerminalKey.F6 => TildeKey(17, modifier),
            TerminalKey.F7 => TildeKey(18, modifier),
            TerminalKey.F8 => TildeKey(19, modifier),
            TerminalKey.F9 => TildeKey(20, modifier),
            TerminalKey.F10 => TildeKey(21, modifier),
            TerminalKey.F11 => TildeKey(23, modifier),
            TerminalKey.F12 => TildeKey(24, modifier),

            _ => null,
        };
    }

    /// <summary>
    /// 일반 문자를 인코딩한다. Ctrl 은 제어 문자로, Alt 는 ESC 접두로 바뀐다.
    /// </summary>
    public static byte[]? EncodeCharacter(char character, TerminalModifiers modifiers = TerminalModifiers.None)
    {
        bool alt = modifiers.HasFlag(TerminalModifiers.Alt);

        if (modifiers.HasFlag(TerminalModifiers.Control))
        {
            byte? control = ToControlCode(character);
            if (control is null)
            {
                return null;
            }

            return alt ? [Esc, control.Value] : [control.Value];
        }

        byte[] encoded = Encoding.UTF8.GetBytes(character.ToString());
        if (!alt)
        {
            return encoded;
        }

        byte[] result = new byte[encoded.Length + 1];
        result[0] = Esc;
        encoded.CopyTo(result, 1);
        return result;
    }

    /// <summary>타이핑된 문자열(IME 조합 결과 포함)을 그대로 보낸다.</summary>
    public static byte[] EncodeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>
    /// 붙여넣기를 인코딩한다.
    /// </summary>
    /// <param name="text">붙여넣을 내용.</param>
    /// <param name="bracketed">
    /// 원격이 괄호 붙여넣기(DEC 2004)를 켰는지. 켜져 있으면 내용을 표시로 감싸서
    /// 원격 앱이 "이건 타이핑이 아니라 붙여넣기"임을 알 수 있게 한다.
    /// </param>
    /// <remarks>
    /// 괄호 붙여넣기를 쓸 때는 <b>내용에 든 끝 표시를 반드시 제거해야 한다.</b>
    /// 그러지 않으면 조작된 텍스트가 괄호를 미리 닫고 나머지를 명령처럼 실행시킬 수 있다.
    /// </remarks>
    public static byte[] EncodePaste(string text, bool bracketed)
    {
        ArgumentNullException.ThrowIfNull(text);

        string body = Sanitize(text);

        return Encoding.UTF8.GetBytes(bracketed ? PasteStart + body + PasteEnd : body);
    }

    /// <summary>
    /// 붙여넣기 내용에서 위험한 제어 문자를 걷어낸다.
    /// </summary>
    /// <remarks>
    /// 줄바꿈은 남긴다 — 여러 줄을 붙여넣는 것은 정상적인 사용이다.
    /// 다만 CRLF 는 CR 로 모은다. 원격 셸에 LF 까지 같이 가면 빈 줄이 하나 더 실행된다.
    /// </remarks>
    private static string Sanitize(string text)
    {
        // 괄호를 미리 닫으려는 시도를 막는다.
        string result = text.Replace(PasteEnd, string.Empty, StringComparison.Ordinal);

        var builder = new StringBuilder(result.Length);

        for (int i = 0; i < result.Length; i++)
        {
            char c = result[i];

            if (c == '\r')
            {
                builder.Append('\r');

                // CRLF 는 CR 하나로.
                if (i + 1 < result.Length && result[i + 1] == '\n')
                {
                    i++;
                }

                continue;
            }

            if (c == '\n')
            {
                builder.Append('\r'); // 원격 셸은 Enter 를 CR 로 받는다.
                continue;
            }

            // 그 밖의 C0 제어 문자는 붙여넣기로 들어올 이유가 없다 (탭은 예외).
            if (c == '\t' || !char.IsControl(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    /// <summary>xterm 의 보조키 파라미터: 1 + Shift(1) + Alt(2) + Ctrl(4).</summary>
    private static int ModifierParameter(TerminalModifiers modifiers)
    {
        int value = 1;

        if (modifiers.HasFlag(TerminalModifiers.Shift))
        {
            value += 1;
        }

        if (modifiers.HasFlag(TerminalModifiers.Alt))
        {
            value += 2;
        }

        if (modifiers.HasFlag(TerminalModifiers.Control))
        {
            value += 4;
        }

        return value;
    }

    private static byte[] CursorKey(char final, int modifier, bool applicationMode)
    {
        if (modifier > 1)
        {
            // 보조키가 붙으면 application 모드와 무관하게 CSI 1;mod X 형태다.
            return Ascii(string.Create(CultureInfo.InvariantCulture, $"\u001b[1;{modifier}{final}"));
        }

        return Ascii(applicationMode ? $"\u001bO{final}" : $"\u001b[{final}");
    }

    private static byte[] TildeKey(int code, int modifier)
        => Ascii(modifier > 1
            ? string.Create(CultureInfo.InvariantCulture, $"\u001b[{code};{modifier}~")
            : string.Create(CultureInfo.InvariantCulture, $"\u001b[{code}~"));

    private static byte[] FunctionKey(char final, int modifier)
        => Ascii(modifier > 1
            ? string.Create(CultureInfo.InvariantCulture, $"\u001b[1;{modifier}{final}")
            : $"\u001bO{final}");

    /// <summary>Ctrl 조합을 제어 문자로. 대응이 없으면 <c>null</c>.</summary>
    private static byte? ToControlCode(char character)
    {
        char upper = char.ToUpperInvariant(character);

        if (upper is >= 'A' and <= 'Z')
        {
            return (byte)(upper - 'A' + 1);
        }

        return character switch
        {
            ' ' or '@' => 0x00,
            '[' => 0x1B,
            '\\' => 0x1C,
            ']' => 0x1D,
            '^' => 0x1E,
            '_' or '?' => 0x1F,
            _ => null,
        };
    }

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);
}
