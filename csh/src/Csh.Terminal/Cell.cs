namespace Csh.Terminal;

/// <summary>
/// 화면 그리드의 셀 하나.
/// 스크롤백까지 포함하면 세션당 수백만 개가 생기므로 크기에 민감하다.
/// 현재 레이아웃: Rune(4) + Foreground(4) + Background(4) + Attributes(2) + Width(1) = 16 바이트 내외.
/// </summary>
/// <remarks>
/// TODO(M2): 색을 팔레트 인덱스 중심으로 압축하고 트루컬러는 사이드 테이블로 빼면 8바이트까지 줄일 수 있다.
/// 스크롤백 메모리 목표(§성능 기준)를 못 맞추면 그때 최적화할 것.
/// </remarks>
public readonly record struct Cell(
    int Rune,
    TerminalColor Foreground,
    TerminalColor Background,
    CharacterAttributes Attributes,
    byte Width)
{
    /// <summary>공백으로 채워진 기본 셀.</summary>
    public static readonly Cell Empty = new(' ', TerminalColor.Default, TerminalColor.Default, CharacterAttributes.None, 1);

    /// <summary>전각 문자의 오른쪽 절반(자리만 차지하고 그리지 않는 셀)인지 여부.</summary>
    public bool IsWideTrailer => Width == 0;

    /// <summary>지정한 펜(색/속성)으로 비운 셀. 배경색이 있는 영역을 지울 때 사용한다.</summary>
    public static Cell BlankWith(TerminalColor foreground, TerminalColor background, CharacterAttributes attributes)
        => new(' ', foreground, background, attributes, 1);
}
