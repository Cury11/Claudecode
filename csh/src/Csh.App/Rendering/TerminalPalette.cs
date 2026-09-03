using System.Windows.Media;
using Csh.Terminal;

namespace Csh.App.Rendering;

/// <summary>
/// 터미널 색 인덱스를 실제 브러시로 바꾼다.
/// 브러시는 전부 Freeze 해서 렌더 스레드가 잠금 없이 쓸 수 있게 한다 (터미널은 매 프레임 수백 번 조회한다).
/// </summary>
public sealed class TerminalPalette
{
    /// <summary>트루컬러 브러시가 프레임마다 새로 생기지 않도록 하는 캐시. UI 스레드 전용.</summary>
    private const int RgbCacheLimit = 4096;

    private readonly SolidColorBrush[] _brushes = new SolidColorBrush[256];
    private readonly Dictionary<int, Brush> _rgbCache = [];

    private TerminalPalette(Color[] ansi, Color foreground, Color background)
    {
        Foreground = Freeze(new SolidColorBrush(foreground));
        Background = Freeze(new SolidColorBrush(background));
        ForegroundColor = foreground;
        BackgroundColor = background;
        DefaultForeground = TerminalColor.FromRgb(foreground.R, foreground.G, foreground.B);
        DefaultBackground = TerminalColor.FromRgb(background.R, background.G, background.B);

        for (int i = 0; i < 16; i++)
        {
            _brushes[i] = Freeze(new SolidColorBrush(ansi[i]));
        }

        // 16~231: 6x6x6 색 큐브
        ReadOnlySpan<byte> levels = [0, 95, 135, 175, 215, 255];
        for (int i = 0; i < 216; i++)
        {
            int r = i / 36;
            int g = (i / 6) % 6;
            int b = i % 6;
            _brushes[16 + i] = Freeze(new SolidColorBrush(Color.FromRgb(levels[r], levels[g], levels[b])));
        }

        // 232~255: 24단계 회색
        for (int i = 0; i < 24; i++)
        {
            byte level = (byte)(8 + (i * 10));
            _brushes[232 + i] = Freeze(new SolidColorBrush(Color.FromRgb(level, level, level)));
        }
    }

    public SolidColorBrush Foreground { get; }

    public SolidColorBrush Background { get; }

    public Color ForegroundColor { get; }

    public Color BackgroundColor { get; }

    /// <summary>
    /// 기본 전경색을 명시적 RGB 로 표현한 값.
    /// 반전(SGR 7) 처리에 필요하다 — Default 끼리 맞바꾸면 아무 변화가 없어서 반전이 먹지 않는다.
    /// </summary>
    public TerminalColor DefaultForeground { get; }

    /// <summary>기본 배경색을 명시적 RGB 로 표현한 값.</summary>
    public TerminalColor DefaultBackground { get; }

    /// <summary>기본 다크 테마. TODO(M6): 테마를 설정으로 뺄 것.</summary>
    public static TerminalPalette Dark { get; } = new(
        [
            Color.FromRgb(0x1E, 0x1E, 0x1E), // 0 black
            Color.FromRgb(0xCD, 0x31, 0x31), // 1 red
            Color.FromRgb(0x0D, 0xBC, 0x79), // 2 green
            Color.FromRgb(0xE5, 0xE5, 0x10), // 3 yellow
            Color.FromRgb(0x24, 0x72, 0xC8), // 4 blue
            Color.FromRgb(0xBC, 0x3F, 0xBC), // 5 magenta
            Color.FromRgb(0x11, 0xA8, 0xCD), // 6 cyan
            Color.FromRgb(0xE5, 0xE5, 0xE5), // 7 white
            Color.FromRgb(0x66, 0x66, 0x66), // 8 bright black
            Color.FromRgb(0xF1, 0x4C, 0x4C), // 9 bright red
            Color.FromRgb(0x23, 0xD1, 0x8B), // 10 bright green
            Color.FromRgb(0xF5, 0xF5, 0x43), // 11 bright yellow
            Color.FromRgb(0x3B, 0x8E, 0xEA), // 12 bright blue
            Color.FromRgb(0xD6, 0x70, 0xD6), // 13 bright magenta
            Color.FromRgb(0x29, 0xB8, 0xDB), // 14 bright cyan
            Color.FromRgb(0xFF, 0xFF, 0xFF), // 15 bright white
        ],
        foreground: Color.FromRgb(0xCC, 0xCC, 0xCC),
        background: Color.FromRgb(0x1E, 0x1E, 0x1E));

    /// <summary>셀 색을 브러시로. 기본색은 <paramref name="fallback"/> 을 쓴다.</summary>
    public Brush Resolve(TerminalColor color, SolidColorBrush fallback) => color.Kind switch
    {
        TerminalColorKind.Indexed => _brushes[color.Index],
        TerminalColorKind.Rgb => GetRgbBrush(color),
        _ => fallback,
    };

    /// <summary>트루컬러는 미리 만들 수 없으므로 만들어 캐시한다.</summary>
    private Brush GetRgbBrush(TerminalColor color)
    {
        int key = (color.R << 16) | (color.G << 8) | color.B;

        if (_rgbCache.TryGetValue(key, out Brush? cached))
        {
            return cached;
        }

        if (_rgbCache.Count >= RgbCacheLimit)
        {
            // 트루컬러를 마구 쓰는 출력에 캐시가 무한히 커지지 않게 한 번씩 비운다.
            _rgbCache.Clear();
        }

        Brush brush = Freeze(new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B)));
        _rgbCache[key] = brush;
        return brush;
    }

    private static SolidColorBrush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }
}
