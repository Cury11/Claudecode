namespace Csh.Terminal;

/// <summary>
/// 터미널 화면 상태: 셀 그리드, 커서, 스크롤 영역, 현재 펜(색/속성), 스크롤백.
/// 순수 로직만 담으므로 단위 테스트로 전부 검증할 수 있다.
/// </summary>
public sealed class TerminalScreen
{
    public const int DefaultScrollbackLines = 5_000;

    private Cell[] _primary;
    private Cell[] _alternate;
    private Cell[] _cells;

    private bool[] _tabStops;

    private SavedCursor _savedPrimary;
    private SavedCursor _savedAlternate;

    private int _scrollTop;
    private int _scrollBottom;

    /// <summary>
    /// 마지막 열에 문자를 찍은 직후 상태. 실제 줄바꿈은 "다음 문자를 찍을 때" 일어난다.
    /// 이 지연 처리를 안 하면 vim 같은 전체화면 앱에서 한 줄씩 밀리는 고전적인 버그가 생긴다.
    /// </summary>
    private bool _pendingWrap;

    /// <summary>
    /// REP(CSI Pn b)가 반복할 직전 출력 문자. htop 은 이걸로 CPU 막대를 그리므로 없으면 막대가 통째로 사라진다.
    /// </summary>
    private int _lastPrintedRune = -1;

    public TerminalScreen(int columns, int rows, int scrollbackLines = DefaultScrollbackLines)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);

        Columns = columns;
        Rows = rows;
        _primary = CreateBuffer(columns, rows);
        _alternate = CreateBuffer(columns, rows);
        _cells = _primary;
        _tabStops = CreateTabStops(columns);
        _scrollBottom = rows - 1;
        Scrollback = new ScrollbackBuffer(scrollbackLines);
        _damage = new DamageRegion();
    }

    private readonly record struct SavedCursor(int X, int Y, TerminalColor Foreground, TerminalColor Background, CharacterAttributes Attributes);

    public int Columns { get; private set; }

    public int Rows { get; private set; }

    public int CursorX { get; private set; }

    public int CursorY { get; private set; }

    public bool CursorVisible { get; set; } = true;

    /// <summary>DECAWM. 꺼지면 마지막 열에서 문자가 덮어써진다.</summary>
    public bool AutoWrap { get; set; } = true;

    /// <summary>DECCKM. 켜지면 방향키가 CSI 대신 SS3 를 쓴다 (입력 인코딩에서 참조).</summary>
    public bool ApplicationCursorKeys { get; set; }

    /// <summary>
    /// IRM(CSI 4h/4l). 켜지면 문자를 덮어쓰지 않고 밀어 넣는다.
    /// </summary>
    public bool InsertMode { get; set; }

    public bool IsAlternateScreen { get; private set; }

    public ScrollbackBuffer Scrollback { get; }

    private DamageRegion _damage;

    public TerminalColor Foreground { get; set; } = TerminalColor.Default;

    public TerminalColor Background { get; set; } = TerminalColor.Default;

    public CharacterAttributes Attributes { get; set; }

    /// <summary>
    /// 마지막 호출 이후 변경된 행 범위를 가져가고 초기화한다. 렌더러 전용 진입점.
    /// </summary>
    public DamageRegion TakeDamage()
    {
        DamageRegion damage = _damage;
        _damage.Clear();
        return damage;
    }

    /// <summary>지정한 행의 셀들. 렌더러가 읽어가는 진입점.</summary>
    public ReadOnlySpan<Cell> GetRow(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Rows);
        return _cells.AsSpan(row * Columns, Columns);
    }

    // ── 문자 출력 ───────────────────────────────────────────────────────────

    public void Print(int codepoint)
    {
        int width = CharWidth.Measure(codepoint);

        if (width == 0)
        {
            // 결합 문자: 직전 셀에 합쳐야 하지만 현재 Cell 은 코드포인트 하나만 담는다.
            // TODO(M2): Cell 에 grapheme 확장 슬롯을 두고 결합 문자를 붙일 것.
            return;
        }

        if (_pendingWrap)
        {
            WrapLine();
        }

        // 전각 문자가 마지막 열에 걸리면 통째로 다음 줄로 넘긴다.
        if (width == 2 && CursorX == Columns - 1)
        {
            SetCell(CursorX, CursorY, Cell.BlankWith(Foreground, Background, Attributes));
            WrapLine();
        }

        if (InsertMode)
        {
            // 덮어쓰지 않고 뒤를 밀어낸다.
            InsertCharacters(width);
        }

        _lastPrintedRune = codepoint;
        SetCell(CursorX, CursorY, new Cell(codepoint, Foreground, Background, Attributes, (byte)width));

        if (width == 2)
        {
            // 전각 문자의 오른쪽 절반. Width 0 으로 표시해 두면 렌더러가 건너뛰고,
            // 커서 이동/삭제 로직도 "여기는 앞 셀의 일부"라는 것을 알 수 있다.
            SetCell(CursorX + 1, CursorY, new Cell(0, Foreground, Background, Attributes, 0));
        }

        int next = CursorX + width;
        if (next >= Columns)
        {
            if (AutoWrap)
            {
                CursorX = Columns - 1;
                _pendingWrap = true;
            }
            else
            {
                CursorX = Columns - 1;
            }
        }
        else
        {
            CursorX = next;
        }
    }

    /// <summary>
    /// REP — 직전에 출력한 문자를 <paramref name="count"/> 번 더 찍는다.
    /// </summary>
    /// <remarks>
    /// htop 이 막대 그래프를 그릴 때 쓴다 (예: <c>|</c> 하나 찍고 <c>CSI 35 b</c>).
    /// 출력한 문자가 아직 없으면 아무 일도 하지 않는다.
    /// </remarks>
    public void RepeatLastPrinted(int count)
    {
        if (_lastPrintedRune < 0 || count <= 0)
        {
            return;
        }

        // 화면을 통째로 채우는 것보다 많이 요청받을 이유가 없다. 악성 출력에 대한 상한이기도 하다.
        count = Math.Min(count, Columns * Rows);

        int rune = _lastPrintedRune;
        for (int i = 0; i < count; i++)
        {
            Print(rune);
        }
    }

    private void WrapLine()
    {
        _pendingWrap = false;
        CursorX = 0;
        LineFeed();
    }

    // ── C0 제어 ─────────────────────────────────────────────────────────────

    public void CarriageReturn()
    {
        _pendingWrap = false;
        CursorX = 0;
    }

    public void LineFeed()
    {
        _pendingWrap = false;

        if (CursorY == _scrollBottom)
        {
            ScrollUp(1);
        }
        else if (CursorY < Rows - 1)
        {
            CursorY++;
        }
    }

    /// <summary>RI (ESC M) — 위로 한 줄. 맨 위면 아래로 스크롤한다.</summary>
    public void ReverseIndex()
    {
        _pendingWrap = false;

        if (CursorY == _scrollTop)
        {
            ScrollDown(1);
        }
        else if (CursorY > 0)
        {
            CursorY--;
        }
    }

    public void Backspace()
    {
        _pendingWrap = false;

        if (CursorX > 0)
        {
            CursorX--;
        }
    }

    public void Tab()
    {
        _pendingWrap = false;

        for (int x = CursorX + 1; x < Columns; x++)
        {
            if (_tabStops[x])
            {
                CursorX = x;
                return;
            }
        }

        CursorX = Columns - 1;
    }

    public void SetTabStop() => _tabStops[CursorX] = true;

    public void ClearTabStop(bool all)
    {
        if (all)
        {
            Array.Clear(_tabStops);
        }
        else
        {
            _tabStops[CursorX] = false;
        }
    }

    // ── 커서 이동 ───────────────────────────────────────────────────────────

    public void MoveCursor(int deltaX, int deltaY)
        => SetCursor(CursorX + deltaX, CursorY + deltaY);

    public void SetCursor(int x, int y)
    {
        _pendingWrap = false;
        CursorX = Math.Clamp(x, 0, Columns - 1);
        CursorY = Math.Clamp(y, 0, Rows - 1);
    }

    public void SetCursorColumn(int x) => SetCursor(x, CursorY);

    public void SetCursorRow(int y) => SetCursor(CursorX, y);

    public void SaveCursor()
    {
        var saved = new SavedCursor(CursorX, CursorY, Foreground, Background, Attributes);
        if (IsAlternateScreen)
        {
            _savedAlternate = saved;
        }
        else
        {
            _savedPrimary = saved;
        }
    }

    public void RestoreCursor()
    {
        SavedCursor saved = IsAlternateScreen ? _savedAlternate : _savedPrimary;
        Foreground = saved.Foreground;
        Background = saved.Background;
        Attributes = saved.Attributes;
        SetCursor(saved.X, saved.Y);
    }

    // ── 스크롤 ──────────────────────────────────────────────────────────────

    /// <summary>DECSTBM. 인자는 0-기반 포함 범위.</summary>
    public void SetScrollRegion(int top, int bottom)
    {
        top = Math.Clamp(top, 0, Rows - 1);
        bottom = Math.Clamp(bottom, 0, Rows - 1);

        if (top >= bottom)
        {
            // 규격상 무효한 범위는 전체 화면으로 되돌린다.
            top = 0;
            bottom = Rows - 1;
        }

        _scrollTop = top;
        _scrollBottom = bottom;
        SetCursor(0, 0);
    }

    public void ScrollUp(int lines)
    {
        lines = Math.Min(lines, _scrollBottom - _scrollTop + 1);
        if (lines <= 0)
        {
            return;
        }

        // 주 화면에서 화면 전체가 스크롤 영역일 때만 스크롤백에 쌓는다.
        // (전체화면 앱이 만든 부분 스크롤까지 쌓으면 스크롤백이 쓰레기로 찬다.)
        bool archive = !IsAlternateScreen && _scrollTop == 0;

        for (int i = 0; i < lines; i++)
        {
            if (archive)
            {
                Scrollback.Push(_cells.AsSpan(_scrollTop * Columns, Columns));
            }
        }

        int regionRows = _scrollBottom - _scrollTop + 1;
        int moveRows = regionRows - lines;

        if (moveRows > 0)
        {
            Array.Copy(
                _cells,
                (_scrollTop + lines) * Columns,
                _cells,
                _scrollTop * Columns,
                moveRows * Columns);
        }

        FillRows(_scrollBottom - lines + 1, _scrollBottom);
        _damage.MarkRows(_scrollTop, _scrollBottom);
    }

    public void ScrollDown(int lines)
    {
        lines = Math.Min(lines, _scrollBottom - _scrollTop + 1);
        if (lines <= 0)
        {
            return;
        }

        int regionRows = _scrollBottom - _scrollTop + 1;
        int moveRows = regionRows - lines;

        if (moveRows > 0)
        {
            Array.Copy(
                _cells,
                _scrollTop * Columns,
                _cells,
                (_scrollTop + lines) * Columns,
                moveRows * Columns);
        }

        FillRows(_scrollTop, _scrollTop + lines - 1);
        _damage.MarkRows(_scrollTop, _scrollBottom);
    }

    // ── 지우기 / 삽입 / 삭제 ────────────────────────────────────────────────

    /// <summary>ED. 0 = 커서~끝, 1 = 처음~커서, 2 = 전체, 3 = 전체 + 스크롤백.</summary>
    public void EraseInDisplay(int mode)
    {
        switch (mode)
        {
            case 0:
                EraseInLine(0);
                if (CursorY + 1 <= Rows - 1)
                {
                    FillRows(CursorY + 1, Rows - 1);
                }

                break;

            case 1:
                if (CursorY > 0)
                {
                    FillRows(0, CursorY - 1);
                }

                EraseInLine(1);
                break;

            case 2:
                FillRows(0, Rows - 1);
                break;

            case 3:
                FillRows(0, Rows - 1);
                Scrollback.Clear();
                break;
        }

        _damage.MarkRows(0, Rows - 1);
    }

    /// <summary>EL. 0 = 커서~줄끝, 1 = 줄처음~커서, 2 = 줄 전체.</summary>
    public void EraseInLine(int mode)
    {
        (int from, int to) = mode switch
        {
            0 => (CursorX, Columns - 1),
            1 => (0, CursorX),
            2 => (0, Columns - 1),
            _ => (0, -1),
        };

        FillCells(CursorY, from, to);
        _damage.MarkRow(CursorY);
    }

    /// <summary>ECH. 커서 위치부터 n 칸을 지운다 (커서는 안 움직임).</summary>
    public void EraseCharacters(int count)
    {
        FillCells(CursorY, CursorX, Math.Min(CursorX + count - 1, Columns - 1));
        _damage.MarkRow(CursorY);
    }

    /// <summary>ICH. 커서 위치에 빈 칸 n 개를 밀어 넣는다.</summary>
    public void InsertCharacters(int count)
    {
        count = Math.Min(count, Columns - CursorX);
        if (count <= 0)
        {
            return;
        }

        int rowStart = CursorY * Columns;
        int moveCount = Columns - CursorX - count;

        if (moveCount > 0)
        {
            Array.Copy(_cells, rowStart + CursorX, _cells, rowStart + CursorX + count, moveCount);
        }

        FillCells(CursorY, CursorX, CursorX + count - 1);
        _damage.MarkRow(CursorY);
    }

    /// <summary>DCH. 커서 위치의 문자 n 개를 지우고 뒤를 당긴다.</summary>
    public void DeleteCharacters(int count)
    {
        count = Math.Min(count, Columns - CursorX);
        if (count <= 0)
        {
            return;
        }

        int rowStart = CursorY * Columns;
        int moveCount = Columns - CursorX - count;

        if (moveCount > 0)
        {
            Array.Copy(_cells, rowStart + CursorX + count, _cells, rowStart + CursorX, moveCount);
        }

        FillCells(CursorY, Columns - count, Columns - 1);
        _damage.MarkRow(CursorY);
    }

    /// <summary>IL. 커서 줄에 빈 줄 n 개를 밀어 넣는다 (스크롤 영역 안에서만).</summary>
    public void InsertLines(int count)
    {
        if (CursorY < _scrollTop || CursorY > _scrollBottom)
        {
            return;
        }

        int savedTop = _scrollTop;
        _scrollTop = CursorY;
        ScrollDown(count);
        _scrollTop = savedTop;
        CursorX = 0;
    }

    /// <summary>DL. 커서 줄부터 n 줄을 지우고 아래를 당긴다.</summary>
    public void DeleteLines(int count)
    {
        if (CursorY < _scrollTop || CursorY > _scrollBottom)
        {
            return;
        }

        int savedTop = _scrollTop;
        _scrollTop = CursorY;
        ScrollUp(count);
        _scrollTop = savedTop;
        CursorX = 0;
    }

    // ── 대체 화면 / 리셋 / 리사이즈 ─────────────────────────────────────────

    public void UseAlternateScreen(bool useAlternate)
    {
        if (IsAlternateScreen == useAlternate)
        {
            return;
        }

        IsAlternateScreen = useAlternate;
        _cells = useAlternate ? _alternate : _primary;

        if (useAlternate)
        {
            // 대체 화면은 항상 빈 상태로 시작한다 (vim/less 진입 시 이전 내용이 비쳐 보이면 안 됨).
            Array.Fill(_alternate, Cell.Empty);
        }

        _damage.MarkRows(0, Rows - 1);
    }

    public void ResetPen()
    {
        Foreground = TerminalColor.Default;
        Background = TerminalColor.Default;
        Attributes = CharacterAttributes.None;
    }

    /// <summary>RIS 에 준하는 전체 초기화.</summary>
    public void Reset()
    {
        ResetPen();
        Array.Fill(_primary, Cell.Empty);
        Array.Fill(_alternate, Cell.Empty);
        _cells = _primary;
        IsAlternateScreen = false;
        _tabStops = CreateTabStops(Columns);
        _scrollTop = 0;
        _scrollBottom = Rows - 1;
        CursorX = 0;
        CursorY = 0;
        CursorVisible = true;
        AutoWrap = true;
        ApplicationCursorKeys = false;
        InsertMode = false;
        _lastPrintedRune = -1;
        _pendingWrap = false;
        Scrollback.Clear();
        _damage.MarkRows(0, Rows - 1);
    }

    /// <summary>
    /// 창 크기 변경. 내용은 좌상단 기준으로 유지한다.
    /// TODO(M2): 줄바꿈 재계산(reflow)은 미구현 — 폭을 줄이면 긴 줄이 잘린다. 필요해지면 그때 붙일 것.
    /// </summary>
    public void Resize(int columns, int rows)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);

        if (columns == Columns && rows == Rows)
        {
            return;
        }

        _primary = ResizeBuffer(_primary, Columns, Rows, columns, rows);
        _alternate = ResizeBuffer(_alternate, Columns, Rows, columns, rows);
        _cells = IsAlternateScreen ? _alternate : _primary;

        bool[] tabStops = CreateTabStops(columns);
        Array.Copy(_tabStops, tabStops, Math.Min(_tabStops.Length, columns));
        _tabStops = tabStops;

        Columns = columns;
        Rows = rows;
        _scrollTop = 0;
        _scrollBottom = rows - 1;
        _pendingWrap = false;
        CursorX = Math.Min(CursorX, columns - 1);
        CursorY = Math.Min(CursorY, rows - 1);
        _damage.MarkRows(0, rows - 1);
    }

    // ── 내부 헬퍼 ───────────────────────────────────────────────────────────

    private void SetCell(int x, int y, in Cell cell)
    {
        if ((uint)x >= (uint)Columns || (uint)y >= (uint)Rows)
        {
            return;
        }

        _cells[(y * Columns) + x] = cell;
        _damage.MarkRow(y);
    }

    private void FillRows(int firstRow, int lastRow)
    {
        if (firstRow > lastRow)
        {
            return;
        }

        firstRow = Math.Max(firstRow, 0);
        lastRow = Math.Min(lastRow, Rows - 1);
        var blank = Cell.BlankWith(Foreground, Background, Attributes);
        Array.Fill(_cells, blank, firstRow * Columns, (lastRow - firstRow + 1) * Columns);
        _damage.MarkRows(firstRow, lastRow);
    }

    private void FillCells(int row, int firstColumn, int lastColumn)
    {
        if (firstColumn > lastColumn)
        {
            return;
        }

        firstColumn = Math.Max(firstColumn, 0);
        lastColumn = Math.Min(lastColumn, Columns - 1);
        var blank = Cell.BlankWith(Foreground, Background, Attributes);
        Array.Fill(_cells, blank, (row * Columns) + firstColumn, lastColumn - firstColumn + 1);
    }

    private static Cell[] CreateBuffer(int columns, int rows)
    {
        var buffer = new Cell[columns * rows];
        Array.Fill(buffer, Cell.Empty);
        return buffer;
    }

    private static Cell[] ResizeBuffer(Cell[] source, int oldColumns, int oldRows, int newColumns, int newRows)
    {
        Cell[] target = CreateBuffer(newColumns, newRows);
        int copyColumns = Math.Min(oldColumns, newColumns);
        int copyRows = Math.Min(oldRows, newRows);

        for (int y = 0; y < copyRows; y++)
        {
            Array.Copy(source, y * oldColumns, target, y * newColumns, copyColumns);
        }

        return target;
    }

    private static bool[] CreateTabStops(int columns)
    {
        var stops = new bool[columns];
        for (int x = 8; x < columns; x += 8)
        {
            stops[x] = true;
        }

        return stops;
    }
}
