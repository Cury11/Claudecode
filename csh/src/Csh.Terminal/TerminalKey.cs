namespace Csh.Terminal;

/// <summary>
/// 터미널이 특별한 시퀀스로 바꿔 보내야 하는 키.
/// </summary>
/// <remarks>
/// WPF 의 <c>Key</c> 를 그대로 쓰지 않는 이유는 <c>Csh.Terminal</c> 이 UI 를 몰라야 하기 때문이다.
/// 변환은 <c>Csh.App</c> 이 한다.
/// <para>일반 문자는 여기 없다 — <see cref="KeyEncoder.EncodeCharacter"/> 가 맡는다.</para>
/// </remarks>
public enum TerminalKey
{
    None = 0,

    Enter,
    Escape,
    Backspace,
    Tab,

    Up,
    Down,
    Right,
    Left,

    Home,
    End,
    PageUp,
    PageDown,
    Insert,
    Delete,

    F1,
    F2,
    F3,
    F4,
    F5,
    F6,
    F7,
    F8,
    F9,
    F10,
    F11,
    F12,
}

/// <summary>키와 함께 눌린 보조키.</summary>
[Flags]
public enum TerminalModifiers
{
    None = 0,
    Shift = 1,
    Alt = 2,
    Control = 4,
}
