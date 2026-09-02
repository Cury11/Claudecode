namespace Csh.Terminal;

/// <summary>색 지정 방식.</summary>
public enum TerminalColorKind : byte
{
    /// <summary>테마의 기본 전경/배경색을 사용.</summary>
    Default = 0,

    /// <summary>256 색 팔레트 인덱스 (0~255). 0~15 는 테마의 ANSI 색.</summary>
    Indexed = 1,

    /// <summary>24비트 트루컬러.</summary>
    Rgb = 2,
}

/// <summary>
/// 셀의 전경/배경색. 팔레트 인덱스와 트루컬러를 한 구조체로 표현한다.
/// 실제 화면 색으로의 변환(팔레트 조회)은 렌더러 책임이며 이 프로젝트에서는 값만 보관한다.
/// </summary>
public readonly record struct TerminalColor(TerminalColorKind Kind, byte R, byte G, byte B)
{
    public static readonly TerminalColor Default = new(TerminalColorKind.Default, 0, 0, 0);

    /// <summary>팔레트 인덱스 색. <see cref="R"/> 에 인덱스를 담는다.</summary>
    public static TerminalColor FromIndex(byte index) => new(TerminalColorKind.Indexed, index, 0, 0);

    public static TerminalColor FromRgb(byte r, byte g, byte b) => new(TerminalColorKind.Rgb, r, g, b);

    /// <summary><see cref="TerminalColorKind.Indexed"/> 일 때의 팔레트 인덱스.</summary>
    public byte Index => R;
}
