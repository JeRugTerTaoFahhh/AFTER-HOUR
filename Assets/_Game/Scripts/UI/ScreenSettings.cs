using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    // Full screen or a window, how large, and how many pictures a second: the page Display in the settings. Unity itself remembers the
    // window between runs, the frame rate is kept here. Nothing is applied in the Editor, whose own settings it would change.
    public static class ScreenSettings
    {
        const string FramePref = "AH_Frames", WindowPref = "AH_Window";
        static readonly int[] Rates = { 0, 30, 60, 120, -1 };   // 0: as fast as the screen shows them; -1: no limit
        static Vector2Int asked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.isEditor) return; int rate = Frames; QualitySettings.vSyncCount = rate == 0 ? 1 : 0; Application.targetFrameRate = rate <= 0 ? -1 : rate;
        }

        static int Frames { get { int kept = PlayerPrefs.GetInt(FramePref, 0); return System.Array.IndexOf(Rates, kept) < 0 ? 0 : kept; } }
        public static string FrameWords => Frames == 0 ? Lang.T("ตามจอ", "Match screen") : Frames < 0 ? Lang.T("ไม่จำกัด", "Unlimited") : Frames.ToString();
        public static void StepFrames(int by) { PlayerPrefs.SetInt(FramePref, Rates[Wrap(System.Array.IndexOf(Rates, Frames) + by, Rates.Length)]); Apply(); }

        static bool Windowed => Application.isEditor ? PlayerPrefs.GetInt(WindowPref, 0) == 1 : Screen.fullScreenMode == FullScreenMode.Windowed;
        static bool? windowed;   // the change itself comes a frame later
        public static string WindowWords => (windowed ?? Windowed) ? Lang.T("หน้าต่าง", "Windowed") : Lang.T("เต็มจอ", "Full screen");
        public static void FlipWindow()
        {
            bool to = !(windowed ?? Windowed); windowed = to; PlayerPrefs.SetInt(WindowPref, to ? 1 : 0); var whole = Whole;
            // A window as large as the screen would hide its own frame.
            var size = whole; if (to) { size = new Vector2Int(1280, 720); foreach (var s in Sizes()) if (s.x <= whole.x * .85f && s.y <= whole.y * .85f) size = s; }
            Set(size);
        }

        static Vector2Int Now => asked.x > 0 ? asked : new Vector2Int(Screen.width, Screen.height);
        public static string SizeWords => Now.x + " x " + Now.y;
        public static void StepSize(int by)
        {
            var all = Sizes(); if (all.Count == 0) return; int at = all.IndexOf(Now);
            if (at < 0) { at = 0; while (at < all.Count - 1 && all[at].x < Now.x) at++; } else at = Wrap(at + by, all.Count);
            Set(all[at]);
        }
        static void Set(Vector2Int size)
        {
            asked = size; if (!Application.isEditor) Screen.SetResolution(size.x, size.y, windowed ?? Windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow);
        }
        static Vector2Int Whole { get { var d = Screen.mainWindowDisplayInfo; return d.width > 0 ? new Vector2Int(d.width, d.height) : new Vector2Int(1920, 1080); } }
        // What the screen can show, small to large, without the narrow old shapes the menus are not laid out for.
        static List<Vector2Int> Sizes()
        {
            var all = new List<Vector2Int>(); foreach (var r in Screen.resolutions) { var s = new Vector2Int(r.width, r.height); if (s.y >= 720 && s.x >= s.y * 1.55f && !all.Contains(s)) all.Add(s); }
            all.Sort((a, b) => a.x != b.x ? a.x - b.x : a.y - b.y); return all;
        }
        static int Wrap(int i, int n) => (i % n + n) % n;
    }
}
