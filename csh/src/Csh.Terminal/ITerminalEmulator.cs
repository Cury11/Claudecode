namespace Csh.Terminal;

/// <summary>
/// 터미널 에뮬레이터. SSH 로 받은 바이트를 화면 상태로 바꾸는 유일한 통로다.
/// </summary>
/// <remarks>
/// 자체 구현(<see cref="TerminalEmulator"/>)이 기본이지만, 에뮬레이션 정확도가 발목을 잡을 경우
/// 외부 엔진으로 갈아끼울 수 있도록 인터페이스로 분리해 둔다 (계획서 §8 리스크 대응).
/// </remarks>
public interface ITerminalEmulator
{
    TerminalScreen Screen { get; }

    /// <summary>수신 바이트를 먹인다. 세션 전용 백그라운드 루프에서만 호출한다 (스레드 안전하지 않음).</summary>
    void Feed(ReadOnlySpan<byte> data);

    /// <summary>마지막 호출 이후 변경된 행 범위를 가져가고 초기화한다. 렌더러가 호출한다.</summary>
    DamageRegion TakeDamage();

    void Resize(int columns, int rows);

    /// <summary>DA/DSR 등 원격에 되돌려 보내야 하는 응답.</summary>
    event EventHandler<ReadOnlyMemory<byte>>? ResponseRequested;

    /// <summary>OSC 0/2 로 설정된 창 제목.</summary>
    event EventHandler<string>? TitleChanged;

    /// <summary>BEL.</summary>
    event EventHandler? Bell;
}
