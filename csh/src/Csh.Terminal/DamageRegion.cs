namespace Csh.Terminal;

/// <summary>
/// 마지막 렌더 이후 바뀐 행의 범위. 터미널 출력은 대개 몇 줄에 몰리므로 행 단위 범위만으로 충분하다.
/// </summary>
public struct DamageRegion
{
    private int _firstRow;
    private int _lastRow;

    public DamageRegion()
    {
        _firstRow = int.MaxValue;
        _lastRow = int.MinValue;
    }

    public readonly bool IsEmpty => _firstRow > _lastRow;

    /// <summary>변경된 첫 행 (포함). <see cref="IsEmpty"/> 일 때는 의미 없음.</summary>
    public readonly int FirstRow => _firstRow;

    /// <summary>변경된 마지막 행 (포함). <see cref="IsEmpty"/> 일 때는 의미 없음.</summary>
    public readonly int LastRow => _lastRow;

    public void MarkRow(int row)
    {
        if (row < _firstRow)
        {
            _firstRow = row;
        }

        if (row > _lastRow)
        {
            _lastRow = row;
        }
    }

    public void MarkRows(int first, int last)
    {
        MarkRow(first);
        MarkRow(last);
    }

    public void Clear()
    {
        _firstRow = int.MaxValue;
        _lastRow = int.MinValue;
    }
}
