namespace Csh.Terminal;

/// <summary>
/// 유니코드 코드포인트의 터미널 표시 폭(wcwidth) 계산.
/// 한글/한자 등 동아시아 전각 문자가 2칸을 차지해야 화면 정렬이 깨지지 않는다.
/// </summary>
public static class CharWidth
{
    /// <summary>표시 폭을 반환한다. 0 = 결합 문자, 1 = 반각, 2 = 전각.</summary>
    public static int Measure(int codepoint)
    {
        if (codepoint == 0)
        {
            return 0;
        }

        if (codepoint < 0x20 || (codepoint >= 0x7F && codepoint < 0xA0))
        {
            return 0; // 제어 문자는 화면을 차지하지 않는다.
        }

        if (codepoint < 0x0300)
        {
            return 1; // ASCII 및 라틴 확장 — 압도적 다수의 경로이므로 먼저 처리.
        }

        if (IsCombining(codepoint))
        {
            return 0;
        }

        return IsWide(codepoint) ? 2 : 1;
    }

    private static bool IsCombining(int cp)
        => (cp >= 0x0300 && cp <= 0x036F)   // Combining Diacritical Marks
        || (cp >= 0x1AB0 && cp <= 0x1AFF)
        || (cp >= 0x1DC0 && cp <= 0x1DFF)
        || (cp >= 0x20D0 && cp <= 0x20FF)   // Combining Diacritical Marks for Symbols
        || (cp >= 0xFE00 && cp <= 0xFE0F)   // Variation Selectors
        || (cp >= 0xFE20 && cp <= 0xFE2F)
        || cp == 0x200B                     // Zero Width Space
        || cp == 0x200D;                    // Zero Width Joiner

    /// <summary>
    /// East Asian Wide / Fullwidth 범위.
    /// TODO(M2): 유니코드 EastAsianWidth.txt 에서 생성한 완전한 테이블로 교체하고 골든 테스트를 붙일 것.
    /// 지금은 실사용에서 압도적으로 자주 나오는 한글/CJK/기호 범위만 다룬다.
    /// </summary>
    private static bool IsWide(int cp)
        => (cp >= 0x1100 && cp <= 0x115F)   // 한글 자모
        || (cp >= 0x2E80 && cp <= 0x303E)   // CJK 부수 보충 ~ CJK 기호
        || (cp >= 0x3041 && cp <= 0x33FF)   // 히라가나/가타카나/한글 호환 자모/CJK 호환
        || (cp >= 0x3400 && cp <= 0x4DBF)   // CJK 통합 한자 확장 A
        || (cp >= 0x4E00 && cp <= 0x9FFF)   // CJK 통합 한자
        || (cp >= 0xA000 && cp <= 0xA4CF)   // 이 문자
        || (cp >= 0xAC00 && cp <= 0xD7A3)   // 한글 음절
        || (cp >= 0xF900 && cp <= 0xFAFF)   // CJK 호환 한자
        || (cp >= 0xFE30 && cp <= 0xFE6F)   // CJK 호환 형태
        || (cp >= 0xFF00 && cp <= 0xFF60)   // 전각 ASCII
        || (cp >= 0xFFE0 && cp <= 0xFFE6)   // 전각 기호
        || (cp >= 0x1F300 && cp <= 0x1F64F) // 이모지
        || (cp >= 0x1F900 && cp <= 0x1F9FF)
        || (cp >= 0x20000 && cp <= 0x3FFFD); // CJK 통합 한자 확장 B 이상
}
