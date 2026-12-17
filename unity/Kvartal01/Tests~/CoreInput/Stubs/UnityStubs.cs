// Минимальные заглушки ровно тех членов UnityEngine и UnityEngine.InputSystem, которые использует адаптер.
// Это НЕ настоящие типы: сигнатуры набраны по документации Unity 6 / Input System 1.x и в редакторе не сверялись.
// Имена элементов Key совпадают с настоящим перечислением (так проверяется таблица PhysicalKeys).
using System.Collections.Generic;

namespace UnityEngine
{
    public enum CursorLockMode { None, Locked, Confined }

    public static class Time
    {
        public static float timeScale = 1f;
    }

    public static class Cursor
    {
        public static CursorLockMode lockState;
        public static bool visible = true;
    }

    public class MonoBehaviour { }
}

namespace UnityEngine.InputSystem
{
    public enum Key
    {
        None = 0, Space = 1, Enter = 2, Tab = 3, Backquote = 4, Quote = 5, Semicolon = 6, Comma = 7, Period = 8, Slash = 9,
        Backslash = 10, LeftBracket = 11, RightBracket = 12, Minus = 13, Equals = 14,
        A = 15, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        Digit1 = 41, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9, Digit0,
        LeftShift = 51, RightShift = 52, LeftAlt = 53, RightAlt = 54, AltGr = 54,
        LeftCtrl = 55, RightCtrl = 56, LeftMeta = 57, RightMeta = 58,
        LeftWindows = 57, RightWindows = 58, LeftApple = 57, RightApple = 58, LeftCommand = 57, RightCommand = 58,
        ContextMenu = 59, Escape = 60, LeftArrow = 61, RightArrow = 62, UpArrow = 63, DownArrow = 64,
        Backspace = 65, PageDown = 66, PageUp = 67, Home = 68, End = 69, Insert = 70, Delete = 71,
        CapsLock = 72, NumLock = 73, PrintScreen = 74, ScrollLock = 75, Pause = 76,
        NumpadEnter = 77, NumpadDivide = 78, NumpadMultiply = 79, NumpadPlus = 80, NumpadMinus = 81,
        NumpadPeriod = 82, NumpadEquals = 83,
        Numpad0 = 84, Numpad1, Numpad2, Numpad3, Numpad4, Numpad5, Numpad6, Numpad7, Numpad8, Numpad9,
        F1 = 94, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
        OEM1 = 106, OEM2, OEM3, OEM4, OEM5, IMESelected = 111,
    }

    public class ButtonControl
    {
        public bool wasPressedThisFrame;
        public bool wasReleasedThisFrame;
    }

    public class KeyControl : ButtonControl
    {
        public Key keyCode;
    }

    public class Keyboard
    {
        public static Keyboard current;
        public readonly List<KeyControl> allKeys = new List<KeyControl>();
    }

    public class Mouse
    {
        public static Mouse current;
        public readonly ButtonControl leftButton = new ButtonControl();
    }
}
