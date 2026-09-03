using System.Globalization;
using System.Text;

namespace Csh.Terminal;

/// <summary>
/// <see cref="VtParser"/> 가 인식한 시퀀스를 <see cref="TerminalScreen"/> 조작으로 옮기는 디스패처.
/// 지원 범위는 docs/vt-support-matrix.md 에 정리한다 — 여기서 처리하지 않는 시퀀스는 조용히 무시된다
/// (모르는 시퀀스를 화면에 그대로 찍어버리면 그게 더 나쁜 결과다).
/// </summary>
public sealed class TerminalEmulator : ITerminalEmulator, IVtEventSink
{
    private const char Esc = '\u001b';

    private readonly VtParser _parser;

    public TerminalEmulator(int columns, int rows, int scrollbackLines = TerminalScreen.DefaultScrollbackLines)
    {
        Screen = new TerminalScreen(columns, rows, scrollbackLines);
        _parser = new VtParser(this);
    }

    public TerminalScreen Screen { get; }

    public TerminalModes Modes { get; } = new();

    /// <summary>
    /// 인식은 했지만 처리하지 않고 버린 시퀀스. 지원 범위를 넓힐 판단의 근거로 쓴다.
    /// </summary>
    public UnhandledSequenceLog Unhandled { get; } = new();

    /// <summary>
    /// OSC 10/11 질의에 답할 기본 전경/배경색. 렌더러(Csh.App)가 자기 테마 값을 넣어준다.
    /// </summary>
    /// <remarks>
    /// vim 은 이 응답으로 배경이 어두운지 밝은지 판단해 색 구성을 고른다.
    /// 답하지 않으면 vim 이 추측하게 되고, 어두운 테마에서 읽기 힘든 색이 나오기도 한다.
    /// <see cref="TerminalColorKind.Rgb"/> 가 아니면 질의에 답하지 않는다.
    /// </remarks>
    public TerminalColor DefaultForeground { get; set; } = TerminalColor.Default;

    /// <inheritdoc cref="DefaultForeground"/>
    public TerminalColor DefaultBackground { get; set; } = TerminalColor.Default;

    /// <summary>
    /// XTWINOPS 22/23 의 창 제목 스택.
    /// vim·less·htop·tmux 가 모두 "들어갈 때 저장, 나올 때 복원"에 쓴다.
    /// 이게 없으면 앱을 끝내도 탭 제목이 그 앱 이름으로 남는다.
    /// </summary>
    private readonly Stack<string> _titleStack = new();

    private string _currentTitle = string.Empty;

    public event EventHandler<ReadOnlyMemory<byte>>? ResponseRequested;

    public event EventHandler<string>? TitleChanged;

    public event EventHandler? Bell;

    public void Feed(ReadOnlySpan<byte> data) => _parser.Advance(data);

    public DamageRegion TakeDamage() => Screen.TakeDamage();

    public void Resize(int columns, int rows) => Screen.Resize(columns, rows);

    // ── IVtEventSink ────────────────────────────────────────────────────────

    public void Print(int codepoint) => Screen.Print(codepoint);

    public void Execute(byte control)
    {
        switch (control)
        {
            case 0x07: // BEL
                Bell?.Invoke(this, EventArgs.Empty);
                break;
            case 0x08: // BS
                Screen.Backspace();
                break;
            case 0x09: // HT
                Screen.Tab();
                break;
            case 0x0A or 0x0B or 0x0C: // LF / VT / FF
                Screen.LineFeed();
                break;
            case 0x0D: // CR
                Screen.CarriageReturn();
                break;
        }
    }

    public void EscapeDispatch(ReadOnlySpan<byte> intermediates, byte final)
    {
        // 문자셋 지정(ESC ( B 등)은 intermediate 가 붙는다. UTF-8 만 다루므로 무시한다.
        if (intermediates.Length > 0)
        {
            Unhandled.RecordEscape(intermediates, final);
            return;
        }

        switch ((char)final)
        {
            case 'D': // IND
                Screen.LineFeed();
                break;
            case 'E': // NEL
                Screen.CarriageReturn();
                Screen.LineFeed();
                break;
            case 'M': // RI
                Screen.ReverseIndex();
                break;
            case 'H': // HTS
                Screen.SetTabStop();
                break;
            case '7': // DECSC
                Screen.SaveCursor();
                break;
            case '8': // DECRC
                Screen.RestoreCursor();
                break;
            case 'c': // RIS
                Screen.Reset();
                Modes.Reset();
                break;

            // ST 와 키패드 모드는 화면에 영향이 없으므로 진단 목록에도 넣지 않는다.
            case '\\' or '=' or '>':
                break;

            default:
                Unhandled.RecordEscape(intermediates, final);
                break;
        }
    }

    public void CsiDispatch(VtParams parameters, ReadOnlySpan<byte> intermediates, byte privateMarker, byte final)
    {
        if (intermediates.Length > 0)
        {
            // DECSCUSR(커서 모양, "CSI Ps SP q") 등. TODO(M3): 커서 모양 지원.
            Unhandled.RecordCsi(parameters, intermediates, privateMarker, final);
            return;
        }

        if (privateMarker == (byte)'?')
        {
            switch ((char)final)
            {
                case 'h':
                    SetPrivateModes(parameters, enabled: true);
                    break;
                case 'l':
                    SetPrivateModes(parameters, enabled: false);
                    break;

                default:
                    Unhandled.RecordCsi(parameters, intermediates, privateMarker, final);
                    break;
            }

            return;
        }

        if (privateMarker == (byte)'>')
        {
            if (final == (byte)'c')
            {
                // Secondary DA — 단말 종류와 버전. vim/tmux 가 기능 판단에 쓴다.
                Respond("[>0;10;0c");
                return;
            }

            Unhandled.RecordCsi(parameters, intermediates, privateMarker, final);
            return;
        }

        if (privateMarker != 0)
        {
            // '<' '=' 계열은 아직 다루지 않는다.
            Unhandled.RecordCsi(parameters, intermediates, privateMarker, final);
            return;
        }

        switch ((char)final)
        {
            case 'A': Screen.MoveCursor(0, -parameters.Positive(0)); break;
            case 'B': Screen.MoveCursor(0, parameters.Positive(0)); break;
            case 'C': Screen.MoveCursor(parameters.Positive(0), 0); break;
            case 'D': Screen.MoveCursor(-parameters.Positive(0), 0); break;

            case 'E': // CNL
                Screen.SetCursor(0, Screen.CursorY + parameters.Positive(0));
                break;
            case 'F': // CPL
                Screen.SetCursor(0, Screen.CursorY - parameters.Positive(0));
                break;

            case 'G' or '`': // CHA / HPA
                Screen.SetCursorColumn(parameters.Positive(0) - 1);
                break;
            case 'd': // VPA
                Screen.SetCursorRow(parameters.Positive(0) - 1);
                break;

            case 'H' or 'f': // CUP / HVP
                Screen.SetCursor(parameters.Positive(1) - 1, parameters.Positive(0) - 1);
                break;

            case 'J': Screen.EraseInDisplay(parameters.Raw(0)); break;
            case 'K': Screen.EraseInLine(parameters.Raw(0)); break;
            case 'X': Screen.EraseCharacters(parameters.Positive(0)); break;

            case '@': Screen.InsertCharacters(parameters.Positive(0)); break;
            case 'P': Screen.DeleteCharacters(parameters.Positive(0)); break;
            case 'L': Screen.InsertLines(parameters.Positive(0)); break;
            case 'M': Screen.DeleteLines(parameters.Positive(0)); break;

            case 'S': Screen.ScrollUp(parameters.Positive(0)); break;
            case 'T': Screen.ScrollDown(parameters.Positive(0)); break;

            case 'r': // DECSTBM
                Screen.SetScrollRegion(
                    parameters.Positive(0) - 1,
                    parameters.Count > 1 ? parameters.Positive(1) - 1 : Screen.Rows - 1);
                break;

            case 'b': // REP — 직전 문자 반복 (htop 의 막대 그래프)
                Screen.RepeatLastPrinted(parameters.Positive(0));
                break;

            case 'h': SetAnsiModes(parameters, enabled: true); break;
            case 'l': SetAnsiModes(parameters, enabled: false); break;

            case 't': WindowManipulation(parameters); break;

            case 'g': Screen.ClearTabStop(all: parameters.Raw(0) == 3); break;

            case 's': Screen.SaveCursor(); break;
            case 'u': Screen.RestoreCursor(); break;

            case 'm': ApplyGraphicRendition(parameters); break;

            case 'n': DeviceStatusReport(parameters.Raw(0)); break;

            case 'c': // DA — VT102 로 응답한다.
                Respond("[?6c");
                break;

            default:
                Unhandled.RecordCsi(parameters, intermediates, privateMarker, final);
                break;
        }
    }

    public void OscDispatch(ReadOnlySpan<byte> data)
    {
        // "0;title" (아이콘 + 창 제목) 또는 "2;title" (창 제목)
        int separator = data.IndexOf((byte)';');
        if (separator <= 0)
        {
            return;
        }

        ReadOnlySpan<byte> command = data[..separator];
        ReadOnlySpan<byte> argument = data[(separator + 1)..];

        if (command is not [(byte)'0'] and not [(byte)'2'])
        {
            if (!TryAnswerColorQuery(command, argument))
            {
                Unhandled.RecordOsc(data);
            }

            return;
        }

        SetTitle(Encoding.UTF8.GetString(argument));
    }

    private void SetTitle(string title)
    {
        _currentTitle = title;
        TitleChanged?.Invoke(this, title);
    }

    /// <summary>OSC 10/11 색 질의에 응답한다.</summary>
    private bool TryAnswerColorQuery(ReadOnlySpan<byte> command, ReadOnlySpan<byte> argument)
    {
        if (argument is not [(byte)'?'])
        {
            return false;
        }

        TerminalColor color = command switch
        {
            [(byte)'1', (byte)'0'] => DefaultForeground,
            [(byte)'1', (byte)'1'] => DefaultBackground,
            _ => TerminalColor.Default,
        };

        if (color.Kind != TerminalColorKind.Rgb)
        {
            // 렌더러가 테마 색을 알려주지 않았다. 아무 값이나 지어내는 것보다 침묵이 낫다.
            return false;
        }

        // xterm 형식: rgb:RRRR/GGGG/BBBB (16비트 성분). 8비트 값을 두 번 반복해 채운다.
        string rgb = string.Create(
            CultureInfo.InvariantCulture,
            $"rgb:{color.R:x2}{color.R:x2}/{color.G:x2}{color.G:x2}/{color.B:x2}{color.B:x2}");

        Respond($"]{Encoding.ASCII.GetString(command)};{rgb}\u0007");
        return true;
    }

    /// <summary>XTWINOPS — 지금은 창 제목 스택(22/23)만 다룬다.</summary>
    private void WindowManipulation(VtParams parameters)
    {
        switch (parameters.Raw(0))
        {
            case 22: // 제목 저장
                _titleStack.Push(_currentTitle);
                break;

            case 23: // 제목 복원
                if (_titleStack.TryPop(out string? restored))
                {
                    SetTitle(restored);
                }

                break;

            default:
                // 크기 변경·이동 같은 나머지는 창 관리자 영역이라 다루지 않는다.
                Unhandled.Record($"CSI {parameters.Raw(0)}t");
                break;
        }
    }

    /// <summary>ANSI 표준 모드(물음표 없는 CSI h/l).</summary>
    private void SetAnsiModes(VtParams parameters, bool enabled)
    {
        for (int i = 0; i < parameters.Count; i++)
        {
            switch (parameters.Raw(i))
            {
                case 4: // IRM — 삽입/덮어쓰기 모드
                    Screen.InsertMode = enabled;
                    break;

                default:
                    Unhandled.Record(string.Create(
                        CultureInfo.InvariantCulture,
                        $"CSI {parameters.Raw(i)}{(enabled ? 'h' : 'l')}"));
                    break;
            }
        }
    }

    public void StringSequenceIgnored(byte introducer)
        => Unhandled.Record(introducer switch
        {
            (byte)'P' => "DCS (미지원)",
            (byte)'X' => "SOS (미지원)",
            (byte)'^' => "PM (미지원)",
            _ => "APC (미지원)",
        });

    // ── SGR ─────────────────────────────────────────────────────────────────

    private void ApplyGraphicRendition(VtParams parameters)
    {
        if (parameters.Count == 0)
        {
            Screen.ResetPen();
            return;
        }

        for (int i = 0; i < parameters.Count; i++)
        {
            int code = parameters.Raw(i);

            switch (code)
            {
                case 0: Screen.ResetPen(); break;

                case 1: AddAttribute(CharacterAttributes.Bold); break;
                case 2: AddAttribute(CharacterAttributes.Faint); break;
                case 3: AddAttribute(CharacterAttributes.Italic); break;
                case 4: AddAttribute(CharacterAttributes.Underline); break;
                case 5 or 6: AddAttribute(CharacterAttributes.Blink); break;
                case 7: AddAttribute(CharacterAttributes.Inverse); break;
                case 8: AddAttribute(CharacterAttributes.Hidden); break;
                case 9: AddAttribute(CharacterAttributes.Strikethrough); break;

                case 21 or 22: RemoveAttribute(CharacterAttributes.Bold | CharacterAttributes.Faint); break;
                case 23: RemoveAttribute(CharacterAttributes.Italic); break;
                case 24: RemoveAttribute(CharacterAttributes.Underline); break;
                case 25: RemoveAttribute(CharacterAttributes.Blink); break;
                case 27: RemoveAttribute(CharacterAttributes.Inverse); break;
                case 28: RemoveAttribute(CharacterAttributes.Hidden); break;
                case 29: RemoveAttribute(CharacterAttributes.Strikethrough); break;

                case >= 30 and <= 37: Screen.Foreground = TerminalColor.FromIndex((byte)(code - 30)); break;
                case 39: Screen.Foreground = TerminalColor.Default; break;
                case >= 40 and <= 47: Screen.Background = TerminalColor.FromIndex((byte)(code - 40)); break;
                case 49: Screen.Background = TerminalColor.Default; break;

                case >= 90 and <= 97: Screen.Foreground = TerminalColor.FromIndex((byte)(code - 90 + 8)); break;
                case >= 100 and <= 107: Screen.Background = TerminalColor.FromIndex((byte)(code - 100 + 8)); break;

                case 38:
                    Screen.Foreground = ReadExtendedColor(parameters, ref i) ?? Screen.Foreground;
                    break;
                case 48:
                    Screen.Background = ReadExtendedColor(parameters, ref i) ?? Screen.Background;
                    break;
            }
        }
    }

    /// <summary>
    /// SGR 38/48 의 확장 색을 읽는다.
    /// "38;5;n"(256색)과 "38;2;r;g;b"(트루컬러), 그리고 ':' 서브 파라미터 형식을 함께 받는다.
    /// </summary>
    private static TerminalColor? ReadExtendedColor(VtParams parameters, ref int index)
    {
        int mode = parameters.Raw(index + 1);

        switch (mode)
        {
            case 5 when index + 2 < parameters.Count:
                index += 2;
                return TerminalColor.FromIndex((byte)Math.Clamp(parameters.Raw(index), 0, 255));

            case 2 when index + 4 < parameters.Count:
                // "38:2::r:g:b" 형태는 색 공간 자리(빈 값)가 하나 더 붙는다.
                int offset = parameters.Count > index + 5
                             && parameters.IsSubParam(index + 2)
                             && parameters.Raw(index + 2) == 0
                    ? 3
                    : 2;

                byte r = Clamp(parameters.Raw(index + offset));
                byte g = Clamp(parameters.Raw(index + offset + 1));
                byte b = Clamp(parameters.Raw(index + offset + 2));
                index += offset + 2;
                return TerminalColor.FromRgb(r, g, b);

            default:
                return null;
        }

        static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);
    }

    private void AddAttribute(CharacterAttributes attribute) => Screen.Attributes |= attribute;

    private void RemoveAttribute(CharacterAttributes attribute) => Screen.Attributes &= ~attribute;

    // ── DEC private 모드 ────────────────────────────────────────────────────

    private void SetPrivateModes(VtParams parameters, bool enabled)
    {
        for (int i = 0; i < parameters.Count; i++)
        {
            switch (parameters.Raw(i))
            {
                case 1: Screen.ApplicationCursorKeys = enabled; break;
                case 7: Screen.AutoWrap = enabled; break;
                case 25: Screen.CursorVisible = enabled; break;

                case 47 or 1047:
                    Screen.UseAlternateScreen(enabled);
                    break;

                case 1048:
                    if (enabled)
                    {
                        Screen.SaveCursor();
                    }
                    else
                    {
                        Screen.RestoreCursor();
                    }

                    break;

                case 1049:
                    // 대체 화면 진입/복귀 시 커서까지 함께 저장/복원하는 조합 모드. vim/less 가 쓴다.
                    if (enabled)
                    {
                        Screen.SaveCursor();
                        Screen.UseAlternateScreen(true);
                    }
                    else
                    {
                        Screen.UseAlternateScreen(false);
                        Screen.RestoreCursor();
                    }

                    break;

                case 1000: Modes.MouseButtonTracking = enabled; break;
                case 1002: Modes.MouseDragTracking = enabled; break;
                case 1003: Modes.MouseAnyTracking = enabled; break;
                case 12: Modes.CursorBlink = enabled; break;
                case 1004: Modes.FocusReporting = enabled; break;
                case 1006: Modes.SgrMouseEncoding = enabled; break;
                case 2004: Modes.BracketedPaste = enabled; break;

                default:
                    Unhandled.RecordPrivateMode(parameters.Raw(i), enabled);
                    break;
            }
        }
    }

    private void DeviceStatusReport(int mode)
    {
        switch (mode)
        {
            case 5: // 단말 상태 — 정상
                Respond("[0n");
                break;
            case 6: // CPR — 커서 위치 (1-기반)
                Respond($"[{Screen.CursorY + 1};{Screen.CursorX + 1}R");
                break;
        }
    }

    /// <summary><paramref name="sequence"/> 앞에 ESC 를 붙여 원격으로 돌려보낸다.</summary>
    private void Respond(string sequence)
        => ResponseRequested?.Invoke(this, Encoding.ASCII.GetBytes(Esc + sequence));
}
