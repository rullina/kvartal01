using System;
using System.Collections.Generic;

namespace Kvartal.Core.State
{
    /// <summary>
    /// Key codes match Godot 4 (@GlobalScope.Key) to preserve settings.cfg and Godot binding compatibility.
    /// Letters and digits use ASCII (W = 87). Special keys use 1 &lt;&lt; 22 plus the key number.
    /// Values come from Godot 4 documentation and remain unverified in Godot.
    /// </summary>
    public static class K
    {
        const int Special = 1 << 22;
        public const int Space = 32;
        public const int Escape = Special | 0x01;
        public const int Tab = Special | 0x02;
        public const int Backspace = Special | 0x04;
        public const int Enter = Special | 0x05;
        public const int KpEnter = Special | 0x06;
        public const int Insert = Special | 0x07;
        public const int Delete = Special | 0x08;
        public const int Home = Special | 0x0D;
        public const int End = Special | 0x0E;
        public const int Left = Special | 0x0F;
        public const int Up = Special | 0x10;
        public const int Right = Special | 0x11;
        public const int Down = Special | 0x12;
        public const int PageUp = Special | 0x13;
        public const int PageDown = Special | 0x14;
        public const int Shift = Special | 0x15;
        public const int Ctrl = Special | 0x16;
        public const int Meta = Special | 0x17;
        public const int Alt = Special | 0x18;
        public const int CapsLock = Special | 0x19;
        public const int F1 = Special | 0x1C;
        public const int F35 = Special | 0x3E;
        public const int Unknown = (1 << 23) - 1;

        public const int A = 'A', B = 'B', C = 'C', D = 'D', E = 'E', F = 'F', G = 'G', H = 'H', Q = 'Q', R = 'R',
            S = 'S', T = 'T', U = 'U', W = 'W', X = 'X', Y = 'Y', Z = 'Z';
        public const int N1 = '1', N2 = '2', N3 = '3', N4 = '4', N5 = '5';

        static readonly Dictionary<int, string> Names = new Dictionary<int, string>
        {
            { Escape, "Escape" }, { Tab, "Tab" }, { Backspace, "Backspace" }, { Enter, "Enter" }, { KpEnter, "Kp Enter" },
            { Insert, "Insert" }, { Delete, "Delete" }, { Home, "Home" }, { End, "End" }, { Left, "Left" }, { Up, "Up" },
            { Right, "Right" }, { Down, "Down" }, { PageUp, "PageUp" }, { PageDown, "PageDown" }, { Shift, "Shift" },
            { Ctrl, "Ctrl" }, { Meta, "Meta" }, { Alt, "Alt" }, { CapsLock, "CapsLock" }, { Space, "Space" },
        };

        /// <summary>Key name (OS.get_keycode_string) or an empty string if the key is missing.</summary>
        public static string Name(int key)
        {
            if (Names.TryGetValue(key, out string name)) return name;
            if (key >= F1 && key <= F35) return "F" + (key - F1 + 1);
            if (key > 32 && key < 127) return ((char)key).ToString();
            return "";
        }
    }
}
