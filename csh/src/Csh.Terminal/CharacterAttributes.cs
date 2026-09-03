namespace Csh.Terminal;

/// <summary>셀에 적용되는 문자 속성 플래그 (SGR).</summary>
[Flags]
public enum CharacterAttributes : ushort
{
    None = 0,
    Bold = 1 << 0,
    Faint = 1 << 1,
    Italic = 1 << 2,
    Underline = 1 << 3,
    Blink = 1 << 4,
    Inverse = 1 << 5,
    Hidden = 1 << 6,
    Strikethrough = 1 << 7,
}
