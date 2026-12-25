using System.Collections.Generic;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>
    /// Input System physical key (UnityEngine.InputSystem.Key) → Godot 4 code from <see cref="K"/>.
    /// Input System Key identifies a physical position. W stays W on a Russian layout
    /// (like Godot physical_keycode), so settings.cfg bindings work across layouts.
    /// Use Key member names to keep logic independent of UnityEngine. Unity builds the table via Enum.GetNames.
    /// Like K, codes come from Godot 4 documentation and remain unverified in Godot.
    /// </summary>
    public static class PhysicalKeys
    {
        const int Special = 1 << 22;

        static readonly Dictionary<string, int> Table = Build();

        /// <summary>Godot code for a Key name. Return 0 for unsupported keys (OEM, IME, ContextMenu, etc.).</summary>
        public static int FromName(string keyName) =>
            keyName != null && Table.TryGetValue(keyName, out int code) ? code : 0;

        public static IEnumerable<string> Names => Table.Keys;

        static Dictionary<string, int> Build()
        {
            var t = new Dictionary<string, int>();
            for (char c = 'A'; c <= 'Z'; c++) t[c.ToString()] = c;
            for (int i = 0; i <= 9; i++) t["Digit" + i] = '0' + i;
            for (int i = 1; i <= 12; i++) t["F" + i] = K.F1 + i - 1;
            for (int i = 0; i <= 9; i++) t["Numpad" + i] = Special | (0x86 + i);

            t["Space"] = K.Space;
            t["Enter"] = K.Enter;
            t["NumpadEnter"] = K.KpEnter;
            t["Tab"] = K.Tab;
            t["Escape"] = K.Escape;
            t["Backspace"] = K.Backspace;
            t["Insert"] = K.Insert;
            t["Delete"] = K.Delete;
            t["Home"] = K.Home;
            t["End"] = K.End;
            t["PageUp"] = K.PageUp;
            t["PageDown"] = K.PageDown;
            t["LeftArrow"] = K.Left;
            t["UpArrow"] = K.Up;
            t["RightArrow"] = K.Right;
            t["DownArrow"] = K.Down;
            t["Pause"] = Special | 0x09;
            t["PrintScreen"] = Special | 0x0A;
            t["CapsLock"] = K.CapsLock;
            t["NumLock"] = Special | 0x1A;
            t["ScrollLock"] = Special | 0x1B;

            // Godot physical_keycode treats left and right modifiers alike.
            foreach (string n in new[] { "LeftShift", "RightShift" }) t[n] = K.Shift;
            foreach (string n in new[] { "LeftCtrl", "RightCtrl" }) t[n] = K.Ctrl;
            // AltGr aliases RightAlt. Windows/Apple/Command alias Meta.
            foreach (string n in new[] { "LeftAlt", "RightAlt", "AltGr" }) t[n] = K.Alt;
            foreach (string n in new[] { "LeftMeta", "RightMeta", "LeftWindows", "RightWindows", "LeftApple", "RightApple",
                "LeftCommand", "RightCommand" }) t[n] = K.Meta;

            // Punctuation uses ASCII at the corresponding US key position.
            t["Quote"] = '\'';
            t["Comma"] = ',';
            t["Minus"] = '-';
            t["Period"] = '.';
            t["Slash"] = '/';
            t["Semicolon"] = ';';
            t["Equals"] = '=';
            t["LeftBracket"] = '[';
            t["Backslash"] = '\\';
            t["RightBracket"] = ']';
            t["Backquote"] = '`';

            t["NumpadMultiply"] = Special | 0x81;
            t["NumpadDivide"] = Special | 0x82;
            t["NumpadMinus"] = Special | 0x83;
            t["NumpadPeriod"] = Special | 0x84;
            t["NumpadPlus"] = Special | 0x85;
            return t;
        }
    }
}
