namespace Csh.Terminal;

/// <summary>
/// VT100/xterm 이스케이프 시퀀스 파서.
/// Paul Williams 의 DEC ANSI 호환 상태머신(https://vt100.net/emu/dec_ansi_parser)을 그대로 옮긴 것으로,
/// "어떤 바이트가 와도 상태가 무너지지 않는다"는 성질이 중요하다 — SSH 로 들어오는 바이트는 신뢰할 수 없다.
/// </summary>
/// <remarks>
/// 문법만 담당하고 의미 해석은 <see cref="IVtEventSink"/> 구현체가 한다.
/// UTF-8 조립은 Ground 상태에서만 일어나므로(이스케이프 시퀀스는 전부 ASCII) 파서 내부에 포함했다.
/// </remarks>
public sealed class VtParser
{
    private const int MaxParams = 32;
    private const int MaxIntermediates = 4;

    /// <summary>OSC 문자열 상한. 악의적/깨진 출력이 메모리를 무한히 먹는 것을 막는다.</summary>
    private const int MaxOscLength = 8 * 1024;

    private readonly IVtEventSink _sink;

    private readonly int[] _params = new int[MaxParams];
    private readonly bool[] _paramIsSub = new bool[MaxParams];
    private readonly byte[] _intermediates = new byte[MaxIntermediates];
    private readonly List<byte> _oscBuffer = new(64);

    private State _state = State.Ground;
    private int _paramCount;
    private int _intermediateCount;
    private byte _privateMarker;
    private bool _sequenceInvalid;
    private bool _oscOverflowed;

    // Ground 상태의 UTF-8 조립기
    private int _utf8Pending;      // 남은 후속 바이트 수
    private int _utf8Codepoint;    // 지금까지 모은 코드포인트
    private int _utf8Expected;     // 이 문자의 전체 바이트 수 (과잉 인코딩 검사용)

    public VtParser(IVtEventSink sink) => _sink = sink;

    private enum State : byte
    {
        Ground,
        Escape,
        EscapeIntermediate,
        CsiEntry,
        CsiParam,
        CsiIntermediate,
        CsiIgnore,
        OscString,
        DcsIgnore,
        SosPmApcString,
    }

    /// <summary>파서를 초기 상태로 되돌린다 (재연결 등).</summary>
    public void Reset()
    {
        _state = State.Ground;
        _utf8Pending = 0;
        ClearSequence();
        _oscBuffer.Clear();
    }

    /// <summary>바이트 덩어리를 처리한다.</summary>
    public void Advance(ReadOnlySpan<byte> data)
    {
        foreach (byte b in data)
        {
            Advance(b);
        }
    }

    /// <summary>바이트 하나를 처리한다.</summary>
    public void Advance(byte b)
    {
        // ESC / CAN / SUB 는 어느 상태에서든 현재 시퀀스를 끊는다 (OSC 의 ESC 는 ST 후보이므로 예외).
        switch (b)
        {
            case 0x18 or 0x1A:
                AbortStringState();
                _state = State.Ground;
                _utf8Pending = 0;
                _sink.Execute(b);
                return;

            case 0x1B:
                AbortStringState();
                ClearSequence();
                _state = State.Escape;
                _utf8Pending = 0;
                return;
        }

        switch (_state)
        {
            case State.Ground:
                Ground(b);
                break;
            case State.Escape:
                Escape(b);
                break;
            case State.EscapeIntermediate:
                EscapeIntermediate(b);
                break;
            case State.CsiEntry:
                CsiEntry(b);
                break;
            case State.CsiParam:
                CsiParam(b);
                break;
            case State.CsiIntermediate:
                CsiIntermediate(b);
                break;
            case State.CsiIgnore:
                CsiIgnore(b);
                break;
            case State.OscString:
                OscString(b);
                break;
            case State.DcsIgnore:
            case State.SosPmApcString:
                StringIgnore(b);
                break;
        }
    }

    // ── Ground ──────────────────────────────────────────────────────────────

    private void Ground(byte b)
    {
        if (b < 0x20)
        {
            _utf8Pending = 0;
            _sink.Execute(b);
            return;
        }

        if (b < 0x80)
        {
            _utf8Pending = 0;
            if (b != 0x7F) // DEL 은 출력하지 않는다.
            {
                _sink.Print(b);
            }

            return;
        }

        DecodeUtf8(b);
    }

    private void DecodeUtf8(byte b)
    {
        if (_utf8Pending > 0)
        {
            if ((b & 0xC0) != 0x80)
            {
                // 잘린/깨진 시퀀스. 지금까지 모은 것을 버리고 이 바이트를 새 시작으로 재해석한다.
                _utf8Pending = 0;
                EmitReplacement();
                DecodeUtf8(b);
                return;
            }

            _utf8Codepoint = (_utf8Codepoint << 6) | (b & 0x3F);
            if (--_utf8Pending == 0)
            {
                EmitDecoded();
            }

            return;
        }

        if ((b & 0xE0) == 0xC0)
        {
            _utf8Codepoint = b & 0x1F;
            _utf8Pending = 1;
            _utf8Expected = 2;
        }
        else if ((b & 0xF0) == 0xE0)
        {
            _utf8Codepoint = b & 0x0F;
            _utf8Pending = 2;
            _utf8Expected = 3;
        }
        else if ((b & 0xF8) == 0xF0)
        {
            _utf8Codepoint = b & 0x07;
            _utf8Pending = 3;
            _utf8Expected = 4;
        }
        else
        {
            // 0x80~0xBF 단독 또는 0xF8 이상 — UTF-8 이 아니다.
            EmitReplacement();
        }
    }

    private void EmitDecoded()
    {
        int cp = _utf8Codepoint;

        // 과잉 인코딩(overlong)과 서로게이트/범위 초과는 거부한다 — 보안상 중요.
        bool overlong = _utf8Expected switch
        {
            2 => cp < 0x80,
            3 => cp < 0x800,
            4 => cp < 0x10000,
            _ => false,
        };

        if (overlong || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF))
        {
            EmitReplacement();
            return;
        }

        _sink.Print(cp);
    }

    private void EmitReplacement() => _sink.Print(0xFFFD);

    // ── ESC ─────────────────────────────────────────────────────────────────

    private void Escape(byte b)
    {
        switch (b)
        {
            case < 0x20:
                _sink.Execute(b);
                return;

            case >= 0x20 and <= 0x2F:
                CollectIntermediate(b);
                _state = State.EscapeIntermediate;
                return;

            case 0x50: // DCS
                _state = State.DcsIgnore;
                _sink.StringSequenceIgnored(b);
                return;

            case 0x58 or 0x5E or 0x5F: // SOS / PM / APC
                _state = State.SosPmApcString;
                _sink.StringSequenceIgnored(b);
                return;

            case 0x5B: // CSI
                _state = State.CsiEntry;
                return;

            case 0x5D: // OSC
                _oscBuffer.Clear();
                _oscOverflowed = false;
                _state = State.OscString;
                return;

            case 0x7F:
                return; // 무시

            default:
                _sink.EscapeDispatch(ReadOnlySpan<byte>.Empty, b);
                _state = State.Ground;
                return;
        }
    }

    private void EscapeIntermediate(byte b)
    {
        switch (b)
        {
            case < 0x20:
                _sink.Execute(b);
                return;

            case >= 0x20 and <= 0x2F:
                CollectIntermediate(b);
                return;

            case 0x7F:
                return;

            default:
                _sink.EscapeDispatch(_intermediates.AsSpan(0, _intermediateCount), b);
                _state = State.Ground;
                return;
        }
    }

    // ── CSI ─────────────────────────────────────────────────────────────────

    private void CsiEntry(byte b)
    {
        switch (b)
        {
            case < 0x20:
                _sink.Execute(b);
                return;

            case >= 0x20 and <= 0x2F:
                CollectIntermediate(b);
                _state = State.CsiIntermediate;
                return;

            case >= 0x30 and <= 0x39 or 0x3A or 0x3B:
                _state = State.CsiParam;
                CsiParam(b);
                return;

            case >= 0x3C and <= 0x3F:
                _privateMarker = b;
                _state = State.CsiParam;
                return;

            case 0x7F:
                return;

            default:
                DispatchCsi(b);
                return;
        }
    }

    private void CsiParam(byte b)
    {
        switch (b)
        {
            case < 0x20:
                _sink.Execute(b);
                return;

            case >= 0x30 and <= 0x39:
                AccumulateDigit(b);
                return;

            case 0x3A: // 서브 파라미터 구분자 (예: SGR 38:2::r:g:b)
                PushParam(isSub: true);
                return;

            case 0x3B:
                PushParam(isSub: false);
                return;

            case >= 0x20 and <= 0x2F:
                CollectIntermediate(b);
                _state = State.CsiIntermediate;
                return;

            case >= 0x3C and <= 0x3F:
                // 파라미터 중간의 private 마커는 규격 위반 — 시퀀스 전체를 버린다.
                _state = State.CsiIgnore;
                return;

            case 0x7F:
                return;

            default:
                DispatchCsi(b);
                return;
        }
    }

    private void CsiIntermediate(byte b)
    {
        switch (b)
        {
            case < 0x20:
                _sink.Execute(b);
                return;

            case >= 0x20 and <= 0x2F:
                CollectIntermediate(b);
                return;

            case >= 0x30 and <= 0x3F:
                _state = State.CsiIgnore;
                return;

            case 0x7F:
                return;

            default:
                DispatchCsi(b);
                return;
        }
    }

    private void CsiIgnore(byte b)
    {
        if (b < 0x20)
        {
            _sink.Execute(b);
            return;
        }

        if (b >= 0x40 && b <= 0x7E)
        {
            _state = State.Ground;
            ClearSequence();
        }
    }

    private void DispatchCsi(byte final)
    {
        // 파라미터가 상한을 넘긴 시퀀스는 의미를 신뢰할 수 없으므로 버린다.
        if (!_sequenceInvalid)
        {
            // 마지막 파라미터를 확정한다. 파라미터가 하나도 없는 CSI(예: "CSI m")는 빈 목록으로 넘긴다.
            if (_paramCount > 0 || _hasPendingParam)
            {
                PushParam(isSub: false);
            }

            _sink.CsiDispatch(
                new VtParams(_params.AsSpan(0, _paramCount), _paramIsSub.AsSpan(0, _paramCount)),
                _intermediates.AsSpan(0, _intermediateCount),
                _privateMarker,
                final);
        }

        _state = State.Ground;
        ClearSequence();
    }

    // ── OSC / 문자열 상태 ───────────────────────────────────────────────────

    private void OscString(byte b)
    {
        if (b == 0x07) // BEL 종료
        {
            FlushOsc();
            _state = State.Ground;
            return;
        }

        if (b < 0x20)
        {
            return; // 그 밖의 제어 문자는 무시
        }

        if (_oscBuffer.Count >= MaxOscLength)
        {
            _oscOverflowed = true;
            return;
        }

        _oscBuffer.Add(b);
    }

    /// <summary>DCS / SOS / PM / APC — 내용은 버리고 종료만 기다린다.</summary>
    private void StringIgnore(byte b)
    {
        if (b == 0x07)
        {
            _state = State.Ground;
        }
    }

    /// <summary>
    /// ESC 가 들어와 문자열 상태가 끝날 때 호출된다.
    /// ST(ESC \) 든 다른 시퀀스의 시작이든, 지금까지 모은 OSC 는 여기서 확정한다.
    /// </summary>
    private void AbortStringState()
    {
        if (_state == State.OscString)
        {
            FlushOsc();
        }
    }

    private void FlushOsc()
    {
        if (!_oscOverflowed && _oscBuffer.Count > 0)
        {
            _sink.OscDispatch(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_oscBuffer));
        }

        _oscBuffer.Clear();
        _oscOverflowed = false;
    }

    // ── 시퀀스 버퍼 ─────────────────────────────────────────────────────────

    private bool _hasPendingParam;
    private int _pendingParam;

    private void AccumulateDigit(byte b)
    {
        _hasPendingParam = true;

        // 파라미터 값 상한을 둬서 오버플로를 막는다 (xterm 도 65535 근처에서 자른다).
        if (_pendingParam < 100_000)
        {
            _pendingParam = (_pendingParam * 10) + (b - (byte)'0');
        }
    }

    private void PushParam(bool isSub)
    {
        if (_paramCount >= MaxParams)
        {
            _sequenceInvalid = true;
            _hasPendingParam = false;
            _pendingParam = 0;
            return;
        }

        _params[_paramCount] = _pendingParam;
        _paramIsSub[_paramCount] = isSub && _paramCount > 0;
        _paramCount++;
        _hasPendingParam = false;
        _pendingParam = 0;
    }

    private void CollectIntermediate(byte b)
    {
        if (_intermediateCount < MaxIntermediates)
        {
            _intermediates[_intermediateCount++] = b;
        }
        else
        {
            _sequenceInvalid = true; // 상한 초과 시퀀스는 폐기
        }
    }

    private void ClearSequence()
    {
        _paramCount = 0;
        _intermediateCount = 0;
        _privateMarker = 0;
        _pendingParam = 0;
        _hasPendingParam = false;
        _sequenceInvalid = false;
    }
}
