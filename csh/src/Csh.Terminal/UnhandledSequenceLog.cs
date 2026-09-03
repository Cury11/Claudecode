using System.Globalization;
using System.Text;

namespace Csh.Terminal;

/// <summary>
/// 에뮬레이터가 인식은 했지만 처리하지 않고 버린 시퀀스를 모은다.
/// </summary>
/// <remarks>
/// 지원 범위를 넓힐 때 "어떤 앱이 무엇을 보내는가"를 추측 대신 데이터로 정하기 위한 진단 도구다.
/// 실제 vim/htop/tmux 출력을 먹여보고 여기 쌓인 목록으로 docs/vt-support-matrix.md 를 갱신한다.
/// <para>
/// 같은 시퀀스가 수천 번 와도 항목은 하나이고, 상한을 둬서 악성 출력에 메모리가 늘지 않는다.
/// </para>
/// </remarks>
public sealed class UnhandledSequenceLog
{
    /// <summary>서로 다른 시퀀스 종류의 상한. 넘으면 더 기록하지 않는다.</summary>
    public const int Capacity = 128;

    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);

    /// <summary>기록된 시퀀스 종류 수.</summary>
    public int Count => _counts.Count;

    /// <summary>상한에 걸려 일부를 기록하지 못했는지.</summary>
    public bool Truncated { get; private set; }

    /// <summary>시퀀스 설명 → 등장 횟수. 설명은 사람이 읽을 수 있는 형태다 (예: <c>CSI ?1004h</c>).</summary>
    public IReadOnlyDictionary<string, int> Counts => _counts;

    public void Clear()
    {
        _counts.Clear();
        Truncated = false;
    }

    /// <summary>등장 횟수가 많은 순으로 정렬한 목록.</summary>
    public IReadOnlyList<KeyValuePair<string, int>> ToSortedList()
        => [.. _counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal)];

    internal void Record(string description)
    {
        if (_counts.TryGetValue(description, out int count))
        {
            _counts[description] = count + 1;
            return;
        }

        if (_counts.Count >= Capacity)
        {
            Truncated = true;
            return;
        }

        _counts[description] = 1;
    }

    internal void RecordCsi(VtParams parameters, ReadOnlySpan<byte> intermediates, byte privateMarker, byte final)
    {
        var builder = new StringBuilder("CSI ");

        if (privateMarker != 0)
        {
            builder.Append((char)privateMarker);
        }

        for (int i = 0; i < parameters.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(parameters.IsSubParam(i) ? ':' : ';');
            }

            builder.Append(parameters.Raw(i).ToString(CultureInfo.InvariantCulture));
        }

        foreach (byte intermediate in intermediates)
        {
            builder.Append(' ').Append((char)intermediate);
        }

        builder.Append((char)final);
        Record(builder.ToString());
    }

    internal void RecordEscape(ReadOnlySpan<byte> intermediates, byte final)
    {
        var builder = new StringBuilder("ESC ");

        foreach (byte intermediate in intermediates)
        {
            builder.Append((char)intermediate);
        }

        builder.Append((char)final);
        Record(builder.ToString());
    }

    internal void RecordPrivateMode(int mode, bool enabled) =>
        Record(string.Create(CultureInfo.InvariantCulture, $"CSI ?{mode}{(enabled ? 'h' : 'l')}"));

    internal void RecordOsc(ReadOnlySpan<byte> data)
    {
        int separator = data.IndexOf((byte)';');
        ReadOnlySpan<byte> command = separator < 0 ? data : data[..separator];

        // 내용은 파일 경로나 클립보드일 수 있어 기록하지 않는다. 명령 번호만 남긴다.
        Record($"OSC {Encoding.ASCII.GetString(command)}");
    }
}
