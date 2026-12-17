using System.Collections.Generic;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>
    /// Физическая клавиша Input System (UnityEngine.InputSystem.Key) → код Godot 4 из <see cref="K"/>.
    /// Key в Input System задаёт место клавиши на клавиатуре, а не символ: W остаётся W на русской раскладке
    /// (как physical_keycode в Godot), поэтому привязки из settings.cfg работают в любой раскладке.
    /// Ключ — имя элемента Key (его знает чистая логика без UnityEngine); Unity-часть строит из него таблицу по Enum.GetNames.
    /// Коды Godot 4 набраны по документации, в самом Godot не сверялись (как и K).
    /// </summary>
    public static class PhysicalKeys
    {
        const int Special = 1 << 22;

        static readonly Dictionary<string, int> Table = Build();

        /// <summary>Код Godot по имени Key; 0 — клавиша не поддерживается (OEM, IME, ContextMenu и т. п.).</summary>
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

            // Левая и правая клавиши модификаторов в Godot (physical_keycode) не различаются
            foreach (string n in new[] { "LeftShift", "RightShift" }) t[n] = K.Shift;
            foreach (string n in new[] { "LeftCtrl", "RightCtrl" }) t[n] = K.Ctrl;
            // AltGr — псевдоним RightAlt; Windows/Apple/Command — псевдонимы Meta
            foreach (string n in new[] { "LeftAlt", "RightAlt", "AltGr" }) t[n] = K.Alt;
            foreach (string n in new[] { "LeftMeta", "RightMeta", "LeftWindows", "RightWindows", "LeftApple", "RightApple",
                "LeftCommand", "RightCommand" }) t[n] = K.Meta;

            // Знаки: ASCII по месту клавиши на US-раскладке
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
