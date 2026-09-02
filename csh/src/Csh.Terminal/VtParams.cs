namespace Csh.Terminal;

/// <summary>
/// CSI/DCS 시퀀스의 파라미터 목록. 파서가 소유한 버퍼를 그대로 넘겨주므로 디스패치 호출 범위 밖으로 보관하면 안 된다.
/// </summary>
public readonly ref struct VtParams
{
    private readonly ReadOnlySpan<int> _values;
    private readonly ReadOnlySpan<bool> _subFlags;

    internal VtParams(ReadOnlySpan<int> values, ReadOnlySpan<bool> subFlags)
    {
        _values = values;
        _subFlags = subFlags;
    }

    public int Count => _values.Length;

    /// <summary>파라미터 원본 값. 생략된 자리는 0.</summary>
    public int Raw(int index) => (uint)index < (uint)_values.Length ? _values[index] : 0;

    /// <summary>
    /// 0 또는 생략을 기본값으로 해석해서 반환한다.
    /// 대부분의 커서 이동/삭제 계열 시퀀스는 "생략 시 1" 규칙을 따른다.
    /// </summary>
    public int Positive(int index, int fallback = 1)
    {
        int value = Raw(index);
        return value == 0 ? fallback : value;
    }

    /// <summary>이 값이 바로 앞 파라미터의 서브 파라미터(':' 로 구분)인지 여부.</summary>
    public bool IsSubParam(int index) => (uint)index < (uint)_subFlags.Length && _subFlags[index];
}
