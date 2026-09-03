namespace Csh.Terminal;

/// <summary>
/// 유니코드 코드포인트의 터미널 표시 폭(wcwidth) 계산.
/// </summary>
/// <remarks>
/// 한글/한자 등 동아시아 전각 문자가 2칸을 차지해야 화면 정렬이 깨지지 않는다.
/// 표는 <c>tools/generate-charwidth.py</c> 가 파이썬의 유니코드 데이터에서 뽑아 만든다 —
/// 손으로 범위를 적으면 반드시 빠지는 문자가 생기고, 그러면 한글이 섞인 TUI 화면이 어긋난다.
/// <para>
/// East Asian Width 가 Ambiguous(A) 인 문자는 1칸으로 본다. xterm 과 Windows Terminal 의 기본값이고,
/// 원격이 <c>TERM=xterm-256color</c> 로 가정하는 폭도 이쪽이다.
/// TODO(M6): CJK 환경에서 2칸을 기대하는 사용자를 위해 설정으로 열어줄지 검토.
/// </para>
/// </remarks>
public static class CharWidth
{
    /// <summary>표시 폭을 반환한다. 0 = 결합/제어 문자, 1 = 반각, 2 = 전각.</summary>
    public static int Measure(int codepoint)
    {
        // ASCII 가 압도적 다수의 경로이므로 표를 뒤지기 전에 먼저 걸러낸다.
        if (codepoint >= 0x20 && codepoint < 0x7F)
        {
            return 1;
        }

        // 제어 문자는 화면을 차지하지 않는다.
        if (codepoint < 0x20 || (codepoint >= 0x7F && codepoint < 0xA0))
        {
            return 0;
        }

        if (CharWidthTables.IsZeroWidth(codepoint))
        {
            return 0;
        }

        return CharWidthTables.IsWide(codepoint) ? 2 : 1;
    }
}
