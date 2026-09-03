namespace Csh.Terminal;

/// <summary>
/// <see cref="VtParser"/> 가 인식한 사건을 받는 대상. 화면 상태 변경은 전부 이 인터페이스 구현체가 담당한다.
/// 파서(문법)와 디스패처(의미)를 분리해 두면 지원 시퀀스를 늘릴 때 상태머신을 건드리지 않아도 된다.
/// </summary>
public interface IVtEventSink
{
    /// <summary>출력 가능한 문자 하나.</summary>
    void Print(int codepoint);

    /// <summary>C0 제어 문자 (CR, LF, BS, TAB, BEL 등).</summary>
    void Execute(byte control);

    /// <summary>ESC 로 시작하는 단순 시퀀스 (예: ESC 7 = DECSC).</summary>
    void EscapeDispatch(ReadOnlySpan<byte> intermediates, byte final);

    /// <summary>CSI 시퀀스. <paramref name="privateMarker"/> 는 '?', '&gt;', '&lt;', '=' 중 하나이거나 0.</summary>
    void CsiDispatch(VtParams parameters, ReadOnlySpan<byte> intermediates, byte privateMarker, byte final);

    /// <summary>OSC 문자열 (예: 창 제목 설정). 종료 문자(BEL / ST)는 포함하지 않는다.</summary>
    void OscDispatch(ReadOnlySpan<byte> data);

    /// <summary>
    /// DCS / SOS / PM / APC 처럼 아직 다루지 않는 문자열 시퀀스를 만났다.
    /// 진단용이다 — 실제 앱이 무엇을 보내는지 알아야 지원 범위를 넓힐 판단이 선다.
    /// </summary>
    /// <param name="introducer">시퀀스를 여는 바이트 ('P', 'X', '^', '_').</param>
    void StringSequenceIgnored(byte introducer)
    {
    }
}
