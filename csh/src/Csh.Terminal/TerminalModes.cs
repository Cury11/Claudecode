namespace Csh.Terminal;

/// <summary>DEC private 모드 중 UI/입력 계층이 참조해야 하는 것들.</summary>
public sealed class TerminalModes
{
    /// <summary>?2004 — 붙여넣기를 ESC[200~ ... ESC[201~ 로 감싼다.</summary>
    public bool BracketedPaste { get; set; }

    /// <summary>?1000 — 버튼 누름/뗌 보고.</summary>
    public bool MouseButtonTracking { get; set; }

    /// <summary>?1002 — 드래그 중 이동 보고.</summary>
    public bool MouseDragTracking { get; set; }

    /// <summary>?1003 — 모든 이동 보고.</summary>
    public bool MouseAnyTracking { get; set; }

    /// <summary>?1006 — SGR 확장 좌표 인코딩.</summary>
    public bool SgrMouseEncoding { get; set; }

    /// <summary>?12 — 커서 깜빡임. vim/htop/tmux 가 모두 끄고 켠다. TODO(M3): 렌더링 반영.</summary>
    public bool CursorBlink { get; set; } = true;

    /// <summary>?1004 — 창 포커스 변화 보고. TODO(M3): 창 활성/비활성 시 CSI I / CSI O 전송.</summary>
    public bool FocusReporting { get; set; }

    public bool AnyMouseTracking => MouseButtonTracking || MouseDragTracking || MouseAnyTracking;

    public void Reset()
    {
        BracketedPaste = false;
        MouseButtonTracking = false;
        MouseDragTracking = false;
        MouseAnyTracking = false;
        SgrMouseEncoding = false;
        CursorBlink = true;
        FocusReporting = false;
    }
}
