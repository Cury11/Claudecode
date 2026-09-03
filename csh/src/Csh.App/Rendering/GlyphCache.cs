using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Csh.App.Rendering;

/// <summary>
/// 코드포인트 → 글리프 인덱스 조회 캐시와 셀 크기 계산.
/// </summary>
/// <remarks>
/// 등폭 영문 폰트(Consolas 등)에는 한글 글리프가 없다. 폰트를 순서대로 훑어 처음 글리프가 있는
/// 폰트를 쓰는 폴백 체인이 없으면 한글이 통째로 안 보인다 — 한국어 사용자에게는 치명적이라
/// 프로토타입 단계부터 넣는다.
/// </remarks>
public sealed class GlyphCache
{
    /// <summary>없는 글리프 대신 그릴 문자.</summary>
    private const int Replacement = 0xFFFD;

    private readonly GlyphTypeface[] _typefaces;
    private readonly Dictionary<int, GlyphReference> _glyphs = [];

    private GlyphCache(GlyphTypeface[] typefaces, double fontSize, double pixelsPerDip)
    {
        _typefaces = typefaces;
        FontSize = fontSize;
        PixelsPerDip = pixelsPerDip;

        GlyphTypeface primary = typefaces[0];

        // 등폭 폰트이므로 아무 ASCII 글자의 전진폭이 곧 셀 폭이다.
        double advance = primary.CharacterToGlyphMap.TryGetValue('M', out ushort m)
            ? primary.AdvanceWidths[m]
            : 0.6;

        // 셀 크기를 장치 픽셀 경계에 맞춰야 글자가 흐릿해지지 않는다.
        CellWidth = SnapToPixel(advance * fontSize, pixelsPerDip);
        CellHeight = SnapToPixel(primary.Height * fontSize, pixelsPerDip);
        Baseline = SnapToPixel(primary.Baseline * fontSize, pixelsPerDip);
    }

    /// <summary>코드포인트가 어느 폰트의 몇 번 글리프인지.</summary>
    public readonly record struct GlyphReference(int TypefaceIndex, ushort GlyphIndex);

    public double FontSize { get; }

    public double PixelsPerDip { get; }

    public double CellWidth { get; }

    public double CellHeight { get; }

    public double Baseline { get; }

    /// <summary>
    /// 폰트 폴백 체인을 만든다. 앞쪽 이름부터 시도하며, 하나도 못 찾으면 예외를 던진다.
    /// </summary>
    public static GlyphCache Create(IReadOnlyList<string> fontFamilies, double fontSize, double pixelsPerDip)
    {
        var typefaces = new List<GlyphTypeface>(fontFamilies.Count);

        foreach (string family in fontFamilies)
        {
            var typeface = new Typeface(
                new FontFamily(family),
                FontStyles.Normal,
                FontWeights.Normal,
                FontStretches.Normal);

            if (typeface.TryGetGlyphTypeface(out GlyphTypeface? glyphTypeface))
            {
                typefaces.Add(glyphTypeface);
            }
        }

        if (typefaces.Count == 0)
        {
            throw new InvalidOperationException(
                $"사용 가능한 폰트를 찾지 못했습니다: {string.Join(", ", fontFamilies)}");
        }

        return new GlyphCache([.. typefaces], fontSize, pixelsPerDip);
    }

    public GlyphTypeface GetTypeface(int index) => _typefaces[index];

    /// <summary>코드포인트에 해당하는 글리프를 찾는다. 어느 폰트에도 없으면 대체 문자로 떨어진다.</summary>
    public GlyphReference GetGlyph(int codepoint)
    {
        if (_glyphs.TryGetValue(codepoint, out GlyphReference cached))
        {
            return cached;
        }

        GlyphReference reference = Lookup(codepoint) ?? Lookup(Replacement) ?? new GlyphReference(0, 0);
        _glyphs[codepoint] = reference;
        return reference;
    }

    private GlyphReference? Lookup(int codepoint)
    {
        for (int i = 0; i < _typefaces.Length; i++)
        {
            if (_typefaces[i].CharacterToGlyphMap.TryGetValue(codepoint, out ushort glyph))
            {
                return new GlyphReference(i, glyph);
            }
        }

        return null;
    }

    private static double SnapToPixel(double value, double pixelsPerDip)
    {
        double pixels = Math.Round(value * pixelsPerDip, MidpointRounding.AwayFromZero);
        return Math.Max(pixels, 1) / pixelsPerDip;
    }

    /// <summary>진단용 요약 문자열.</summary>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"폰트 {_typefaces.Length}개, 셀 {CellWidth:F2}x{CellHeight:F2} DIP, 크기 {FontSize}");
}
