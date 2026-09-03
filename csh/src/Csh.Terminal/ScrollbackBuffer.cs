namespace Csh.Terminal;

/// <summary>
/// 화면 위로 밀려난 줄을 보관하는 링 버퍼.
/// 줄마다 오른쪽 공백을 잘라 가변 길이로 저장한다 — 대부분의 줄은 화면 폭보다 훨씬 짧기 때문에
/// 고정 폭으로 잡는 것 대비 메모리가 수 배 절약된다 (세션 20개를 동시에 여는 것이 목표이므로 중요).
/// </summary>
public sealed class ScrollbackBuffer
{
    private readonly Cell[]?[] _lines;
    private int _start;

    public ScrollbackBuffer(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        Capacity = capacity;
        _lines = new Cell[capacity][];
    }

    public int Capacity { get; }

    /// <summary>현재 보관 중인 줄 수.</summary>
    public int Count { get; private set; }

    /// <summary>가장 오래된 줄이 0번. 가장 최근 줄이 <see cref="Count"/> - 1 번.</summary>
    public ReadOnlySpan<Cell> this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return _lines[(_start + index) % Capacity];
        }
    }

    public void Push(ReadOnlySpan<Cell> line)
    {
        int length = line.Length;
        while (length > 0 && IsBlank(line[length - 1]))
        {
            length--;
        }

        Cell[] stored = length == 0 ? [] : line[..length].ToArray();

        if (Count < Capacity)
        {
            _lines[(_start + Count) % Capacity] = stored;
            Count++;
        }
        else
        {
            _lines[_start] = stored;
            _start = (_start + 1) % Capacity;
        }
    }

    public void Clear()
    {
        Array.Clear(_lines);
        _start = 0;
        Count = 0;
    }

    /// <summary>배경색이 지정된 공백은 지워도 화면에 색이 남으므로 "빈 칸"으로 취급하지 않는다.</summary>
    private static bool IsBlank(in Cell cell)
        => cell.Rune == ' '
        && cell.Background.Kind == TerminalColorKind.Default
        && cell.Attributes == CharacterAttributes.None;
}
