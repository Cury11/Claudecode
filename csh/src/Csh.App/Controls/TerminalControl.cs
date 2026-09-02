using System.Windows;
using System.Windows.Media;
using Csh.App.Rendering;
using Csh.Terminal;

namespace Csh.App.Controls;

/// <summary>터미널 크기(칸 수)가 바뀌었음을 알린다. 원격에 SIGWINCH 를 보내는 계기가 된다.</summary>
public sealed class TerminalSizeChangedEventArgs(int columns, int rows) : EventArgs
{
    public int Columns { get; } = columns;

    public int Rows { get; } = rows;
}

/// <summary>
/// 터미널 화면을 그리는 WPF 컨트롤.
/// </summary>
/// <remarks>
/// 설계 요지:
/// - 행마다 <see cref="DrawingVisual"/> 을 하나씩 두고, damage 로 보고된 행만 다시 기록한다.
///   나머지 행은 WPF 합성기가 캐시한 내용을 그대로 쓰므로 전체 화면을 매번 그리지 않는다.
/// - 텍스트는 <see cref="FormattedText"/> 가 아니라 <see cref="GlyphRun"/> 으로 직접 그린다.
///   등폭 그리드에서는 이쪽이 압도적으로 빠르다 (레이아웃/서식 해석 단계가 통째로 없다).
/// - 같은 속성이 이어지는 구간을 하나의 GlyphRun 으로 묶어 호출 횟수를 줄인다.
/// </remarks>
public sealed class TerminalControl : FrameworkElement
{
    private readonly VisualCollection _rowVisuals;

    private ITerminalEmulator? _emulator;
    private GlyphCache? _glyphs;
    private TerminalPalette _palette = TerminalPalette.Dark;

    private string[] _fontFamilies = ["Consolas", "D2Coding", "Malgun Gothic", "Segoe UI Emoji"];
    private double _fontSize = 14;

    private int _columns = 80;
    private int _rows = 24;

    public TerminalControl()
    {
        _rowVisuals = new VisualCollection(this);
        Focusable = true;
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
    }

    /// <summary>표시 가능한 칸 수가 바뀌었을 때.</summary>
    public event EventHandler<TerminalSizeChangedEventArgs>? TerminalSizeChanged;

    /// <summary>이 컨트롤이 그릴 에뮬레이터. 세션 하나당 하나.</summary>
    public ITerminalEmulator? Emulator
    {
        get => _emulator;
        set
        {
            _emulator = value;
            RebuildRowVisuals();
            RenderAllRows();
        }
    }

    public TerminalPalette Palette
    {
        get => _palette;
        set
        {
            _palette = value;
            RenderAllRows();
        }
    }

    /// <summary>폰트 폴백 체인. 앞에서부터 글리프가 있는 폰트를 쓴다 (한글은 보통 뒤쪽 폰트에서 나온다).</summary>
    public IReadOnlyList<string> FontFamilies
    {
        get => _fontFamilies;
        set
        {
            _fontFamilies = [.. value];
            InvalidateGlyphCache();
        }
    }

    public double FontSize
    {
        get => _fontSize;
        set
        {
            if (Math.Abs(_fontSize - value) < 0.01)
            {
                return;
            }

            _fontSize = value;
            InvalidateGlyphCache();
        }
    }

    public int Columns => _columns;

    public int Rows => _rows;

    /// <summary>진단용 — 마지막 전체 다시 그리기에 걸린 시간(ms).</summary>
    public double LastFullRenderMilliseconds { get; private set; }

    protected override int VisualChildrenCount => _rowVisuals.Count;

    /// <summary>
    /// damage 로 보고된 행만 다시 그린다. 렌더 루프(초당 최대 60회)에서 호출한다.
    /// </summary>
    public void Refresh()
    {
        if (_emulator is null)
        {
            return;
        }

        DamageRegion damage = _emulator.TakeDamage();
        if (damage.IsEmpty)
        {
            return;
        }

        EnsureGlyphCache();
        TerminalScreen screen = _emulator.Screen;

        int first = Math.Max(damage.FirstRow, 0);
        int last = Math.Min(damage.LastRow, Math.Min(screen.Rows, _rowVisuals.Count) - 1);

        for (int row = first; row <= last; row++)
        {
            RenderRow(row);
        }

        // 커서는 damage 와 무관하게 움직일 수 있으므로 커서 줄은 항상 갱신한다.
        int cursorRow = screen.CursorY;
        if (cursorRow < _rowVisuals.Count && (cursorRow < first || cursorRow > last))
        {
            RenderRow(cursorRow);
        }
    }

    /// <summary>전체 행을 강제로 다시 그린다. 테마/폰트 변경, 탭 전환, 벤치마크에서 사용.</summary>
    public void RenderAllRows()
    {
        if (_emulator is null)
        {
            return;
        }

        EnsureGlyphCache();

        long start = System.Diagnostics.Stopwatch.GetTimestamp();

        int rows = Math.Min(_emulator.Screen.Rows, _rowVisuals.Count);
        for (int row = 0; row < rows; row++)
        {
            RenderRow(row);
        }

        LastFullRenderMilliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    /// <summary>
    /// 진단/벤치마크 전용. 창 크기와 무관하게 격자 크기를 강제한다.
    /// 다음 리사이즈가 오면 창 기준 크기로 되돌아간다.
    /// </summary>
    public void ForceGrid(int columns, int rows)
    {
        if (_emulator is null)
        {
            return;
        }

        _emulator.Resize(columns, rows);
        RebuildRowVisuals();
        RenderAllRows();
    }

    protected override Visual GetVisualChild(int index) => _rowVisuals[index];

    protected override void OnRender(DrawingContext drawingContext)
    {
        // 배경은 컨트롤 자체가 한 번 칠하고, 행 비주얼은 그 위에 얹힌다.
        drawingContext.DrawRectangle(_palette.Background, null, new Rect(RenderSize));
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        UpdateGridSize();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateGlyphCache();
    }

    // ── 크기 계산 ───────────────────────────────────────────────────────────

    private void UpdateGridSize()
    {
        EnsureGlyphCache();
        if (_glyphs is null)
        {
            return;
        }

        int columns = Math.Max(1, (int)(ActualWidth / _glyphs.CellWidth));
        int rows = Math.Max(1, (int)(ActualHeight / _glyphs.CellHeight));

        if (columns == _columns && rows == _rows)
        {
            return;
        }

        _columns = columns;
        _rows = rows;

        _emulator?.Resize(columns, rows);
        RebuildRowVisuals();
        RenderAllRows();

        TerminalSizeChanged?.Invoke(this, new TerminalSizeChangedEventArgs(columns, rows));
    }

    private void RebuildRowVisuals()
    {
        int required = _emulator?.Screen.Rows ?? _rows;

        while (_rowVisuals.Count > required)
        {
            _rowVisuals.RemoveAt(_rowVisuals.Count - 1);
        }

        while (_rowVisuals.Count < required)
        {
            _rowVisuals.Add(new DrawingVisual());
        }
    }

    private void InvalidateGlyphCache()
    {
        _glyphs = null;
        UpdateGridSize();
        RenderAllRows();
        InvalidateVisual();
    }

    private void EnsureGlyphCache()
    {
        _glyphs ??= GlyphCache.Create(_fontFamilies, _fontSize, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }

    // ── 한 행 그리기 ────────────────────────────────────────────────────────

    private void RenderRow(int row)
    {
        if (_emulator is null || _glyphs is null || row >= _rowVisuals.Count)
        {
            return;
        }

        TerminalScreen screen = _emulator.Screen;
        ReadOnlySpan<Cell> cells = screen.GetRow(row);

        var visual = (DrawingVisual)_rowVisuals[row];
        using DrawingContext context = visual.RenderOpen();

        double cellWidth = _glyphs.CellWidth;
        double cellHeight = _glyphs.CellHeight;
        double top = row * cellHeight;

        DrawBackgrounds(context, cells, top, cellWidth, cellHeight);
        DrawGlyphs(context, cells, top, cellWidth);
        DrawDecorations(context, cells, top, cellWidth, cellHeight);

        if (screen.CursorVisible && screen.CursorY == row)
        {
            DrawCursor(context, screen, top, cellWidth, cellHeight);
        }
    }

    private void DrawBackgrounds(DrawingContext context, ReadOnlySpan<Cell> cells, double top, double cellWidth, double cellHeight)
    {
        int index = 0;
        while (index < cells.Length)
        {
            TerminalColor background = Effective(cells[index]).Background;
            int end = index + 1;

            while (end < cells.Length && Effective(cells[end]).Background == background)
            {
                end++;
            }

            // 기본 배경은 컨트롤이 이미 칠했으므로 건너뛴다 — 대부분의 셀이 여기 해당한다.
            if (background.Kind != TerminalColorKind.Default)
            {
                context.DrawRectangle(
                    _palette.Resolve(background, _palette.Background),
                    pen: null,
                    new Rect(index * cellWidth, top, (end - index) * cellWidth, cellHeight));
            }

            index = end;
        }
    }

    private void DrawGlyphs(DrawingContext context, ReadOnlySpan<Cell> cells, double top, double cellWidth)
    {
        GlyphCache glyphs = _glyphs!;
        double baseline = top + glyphs.Baseline;

        int index = 0;
        while (index < cells.Length)
        {
            Cell cell = cells[index];

            // 전각 문자의 오른쪽 절반과 공백은 그릴 것이 없다.
            if (cell.IsWideTrailer || cell.Rune is ' ' or 0)
            {
                index++;
                continue;
            }

            TerminalColor foreground = Effective(cell).Foreground;
            GlyphCache.GlyphReference first = glyphs.GetGlyph(cell.Rune);

            // 같은 색 + 같은 폰트가 이어지는 구간을 한 번에 그린다.
            int start = index;
            var glyphIndices = new List<ushort>();
            var advances = new List<double>();

            while (index < cells.Length)
            {
                Cell current = cells[index];

                if (current.IsWideTrailer || current.Rune is ' ' or 0)
                {
                    break;
                }

                if (Effective(current).Foreground != foreground)
                {
                    break;
                }

                GlyphCache.GlyphReference reference = glyphs.GetGlyph(current.Rune);
                if (reference.TypefaceIndex != first.TypefaceIndex)
                {
                    break;
                }

                glyphIndices.Add(reference.GlyphIndex);

                // 폰트가 가진 전진폭 대신 셀 격자에 맞춘 폭을 강제한다.
                // 이래야 폴백 폰트(한글 등)가 섞여도 칸이 어긋나지 않는다.
                advances.Add(current.Width == 2 ? cellWidth * 2 : cellWidth);
                index++;
            }

            if (glyphIndices.Count == 0)
            {
                index++;
                continue;
            }

            var run = new GlyphRun(
                glyphs.GetTypeface(first.TypefaceIndex),
                bidiLevel: 0,
                isSideways: false,
                renderingEmSize: glyphs.FontSize,
                pixelsPerDip: (float)glyphs.PixelsPerDip,
                glyphIndices: glyphIndices,
                baselineOrigin: new Point(start * cellWidth, baseline),
                advanceWidths: advances,
                glyphOffsets: null,
                characters: null,
                deviceFontName: null,
                clusterMap: null,
                caretStops: null,
                language: null);

            context.DrawGlyphRun(_palette.Resolve(foreground, _palette.Foreground), run);
        }
    }

    private void DrawDecorations(DrawingContext context, ReadOnlySpan<Cell> cells, double top, double cellWidth, double cellHeight)
    {
        const CharacterAttributes Decorated = CharacterAttributes.Underline | CharacterAttributes.Strikethrough;

        int index = 0;
        while (index < cells.Length)
        {
            CharacterAttributes attributes = cells[index].Attributes & Decorated;
            if (attributes == CharacterAttributes.None)
            {
                index++;
                continue;
            }

            TerminalColor foreground = Effective(cells[index]).Foreground;
            int start = index;

            while (index < cells.Length
                   && (cells[index].Attributes & Decorated) == attributes
                   && Effective(cells[index]).Foreground == foreground)
            {
                index++;
            }

            var pen = new Pen(_palette.Resolve(foreground, _palette.Foreground), 1);
            pen.Freeze();

            double left = start * cellWidth;
            double right = index * cellWidth;

            if (attributes.HasFlag(CharacterAttributes.Underline))
            {
                double y = top + cellHeight - 1.5;
                context.DrawLine(pen, new Point(left, y), new Point(right, y));
            }

            if (attributes.HasFlag(CharacterAttributes.Strikethrough))
            {
                double y = top + (cellHeight / 2);
                context.DrawLine(pen, new Point(left, y), new Point(right, y));
            }
        }
    }

    private void DrawCursor(DrawingContext context, TerminalScreen screen, double top, double cellWidth, double cellHeight)
    {
        // TODO(M3): DECSCUSR 로 커서 모양(막대/밑줄/깜빡임)을 받아 반영할 것.
        double left = screen.CursorX * cellWidth;
        double width = screen.CursorX < screen.Columns && screen.GetRow(screen.CursorY)[screen.CursorX].Width == 2
            ? cellWidth * 2
            : cellWidth;

        context.DrawRectangle(
            IsKeyboardFocused ? _palette.Foreground : null,
            IsKeyboardFocused ? null : new Pen(_palette.Foreground, 1),
            new Rect(left, top, width, cellHeight));
    }

    /// <summary>
    /// 반전(SGR 7) / 굵게 / 숨김을 반영한 실제 표시 색.
    /// 반전은 기본색을 명시적 RGB 로 바꿔 놓고 맞바꿔야 한다 — Default 끼리 바꾸면 아무 일도 안 일어난다.
    /// </summary>
    private (TerminalColor Foreground, TerminalColor Background) Effective(in Cell cell)
    {
        TerminalColor foreground = cell.Foreground;
        TerminalColor background = cell.Background;

        // 전통적인 터미널 동작: 굵게는 밝은 색으로 대체한다 (별도 볼드 폰트를 안 써도 구분이 된다).
        // TODO(M3): 실제 볼드 자형을 쓸지 설정으로 열어줄 것.
        if (cell.Attributes.HasFlag(CharacterAttributes.Bold)
            && foreground.Kind == TerminalColorKind.Indexed
            && foreground.Index < 8)
        {
            foreground = TerminalColor.FromIndex((byte)(foreground.Index + 8));
        }

        if (cell.Attributes.HasFlag(CharacterAttributes.Inverse))
        {
            if (foreground.Kind == TerminalColorKind.Default)
            {
                foreground = _palette.DefaultForeground;
            }

            if (background.Kind == TerminalColorKind.Default)
            {
                background = _palette.DefaultBackground;
            }

            (foreground, background) = (background, foreground);
        }

        if (cell.Attributes.HasFlag(CharacterAttributes.Hidden))
        {
            foreground = background;
        }

        return (foreground, background);
    }
}
