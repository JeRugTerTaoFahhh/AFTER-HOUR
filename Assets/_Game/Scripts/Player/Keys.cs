using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterHours
{
    public enum Act { Forward, Back, Left, Right, Run, Crouch, Interact, Torch, Phone, Tasks, Noise }

    // Which key does what, chosen in the settings and kept as "W,S,A,…" in the player's preferences. Keys are places on the keyboard, so
    // they work with the Thai layout switched on. Esc, Enter, the mouse and the digits of the two code locks are fixed.
    public static class Keys
    {
        const string Pref = "AH_Keys";
        static readonly Key[] First = { Key.W, Key.S, Key.A, Key.D, Key.LeftShift, Key.LeftCtrl, Key.E, Key.F, Key.Q, Key.Tab, Key.V };
        static Key[] bound;
        public static int Count => First.Length;
        // A menu is waiting for the next key: nobody else may take it.
        public static bool Listening { get; set; }

        static Key[] Bound
        {
            get
            {
                if (bound != null) return bound; bound = (Key[])First.Clone();
                var kept = PlayerPrefs.GetString(Pref, "").Split(','); if (kept.Length != Count) return bound;
                var read = new Key[Count]; for (int i = 0; i < Count; i++) if (!Enum.TryParse(kept[i], out read[i]) || !Allowed(read[i]) || Array.IndexOf(read, read[i]) < i) return bound;
                return bound = read;
            }
        }
        public static Key Of(Act a) => Bound[(int)a];
        public static bool Held(Act a) => !Listening && Keyboard.current != null && Keyboard.current[Of(a)].isPressed;
        public static bool Pressed(Act a) => !Listening && Keyboard.current != null && Keyboard.current[Of(a)].wasPressedThisFrame;
        public static bool Taken(Key k) => Array.IndexOf(Bound, k) >= 0;
        public static bool Allowed(Key k) => k > Key.None && k <= Key.F12 && k != Key.Escape && k != Key.Enter && k != Key.NumpadEnter && k != Key.LeftMeta && k != Key.RightMeta && k != Key.ContextMenu && k != Key.PrintScreen;
        // A key that already does something else changes places with this one, so that nothing is ever left without a key.
        public static void Set(Act a, Key k)
        {
            if (!Allowed(k)) return; int other = Array.IndexOf(Bound, k); if (other >= 0) Bound[other] = Of(a); Bound[(int)a] = k; Save();
        }
        public static void Reset() { bound = (Key[])First.Clone(); Save(); }
        // For the checks: everything as one line, and back.
        public static string Kept { get => string.Join(",", Bound); set { PlayerPrefs.SetString(Pref, value); bound = null; } }
        static void Save() => PlayerPrefs.SetString(Pref, string.Join(",", Bound));

        public static string Name(Act a) => Name(Of(a));
        public static string Name(Key k)
        {
            if (k >= Key.Digit1 && k <= Key.Digit9) return (k - Key.Digit1 + 1).ToString();
            if (k >= Key.Numpad0 && k <= Key.Numpad9) return "Num " + (k - Key.Numpad0);
            switch (k)
            {
                case Key.Digit0: return "0";
                case Key.LeftShift: return Lang.T("Shift ซ้าย", "Left Shift"); case Key.RightShift: return Lang.T("Shift ขวา", "Right Shift");
                case Key.LeftCtrl: return Lang.T("Ctrl ซ้าย", "Left Ctrl"); case Key.RightCtrl: return Lang.T("Ctrl ขวา", "Right Ctrl");
                case Key.LeftAlt: return Lang.T("Alt ซ้าย", "Left Alt"); case Key.RightAlt: return Lang.T("Alt ขวา", "Right Alt");
                case Key.LeftArrow: return Lang.T("ลูกศรซ้าย", "Left arrow"); case Key.RightArrow: return Lang.T("ลูกศรขวา", "Right arrow");
                case Key.UpArrow: return Lang.T("ลูกศรขึ้น", "Up arrow"); case Key.DownArrow: return Lang.T("ลูกศรลง", "Down arrow");
                case Key.Backquote: return "`"; case Key.Minus: return "-"; case Key.Equals: return "="; case Key.LeftBracket: return "["; case Key.RightBracket: return "]";
                case Key.Semicolon: return ";"; case Key.Quote: return "'"; case Key.Comma: return ","; case Key.Period: return "."; case Key.Slash: return "/"; case Key.Backslash: return "\\";
                default: return k.ToString();
            }
        }
    }
}
