using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AfterHours
{
    // The server repair: the building runs on a UPS that gives ten amps. Shut off what nobody needs, so that the four breakers on
    // the technician's note can be on together, then press the green button. One of the things to shut off is the light in the room.
    // With power, the network cabinet asks for its administrator's code: three digits, one blinked on each floor (HiddenCodes).
    // PuzzleScreens draws it. Feedback is read on screen in Thai; keep line breaks by hand (ThaiText does not wrap).
    public class ServerPuzzle : MonoBehaviour
    {
        public const float BootTime = 2.6f;
        public RecoverySnapshot Data = new RecoverySnapshot();
        public bool Solved => Data.stage == RecoveryRules.Solved;
        public int Load => RecoveryRules.Load(Data.breakers);
        public bool Complete => RecoveryRules.Complete(Data.breakers);
        public bool Booting => boot >= 0;
        public float Boot => boot;
        public int Tripped { get; private set; } = -1;      // the breaker that has just thrown itself back, and when
        public float TrippedAt { get; private set; }
        public bool RoomLit => RecoveryRules.On(Data.breakers, RecoveryRules.RoomLight);
        public bool Asking { get; private set; }
        public string Typed { get; private set; } = "";
        public bool Refused { get; private set; }
        public event Action ProgressChanged;
        public string Feedback { get; private set; } = Start0;
        const string Start0 = "เน็ตล่มเพราะอุปกรณ์เครือข่ายไม่มีไฟ\nเปิด 4 ตัวตามกระดาษโน้ตให้ครบ", Done = "เครือข่ายกลับมาแล้ว";
        float boot = -1;
        readonly System.Collections.Generic.List<Light> dark = new System.Collections.Generic.List<Light>();

        public bool On(int i) => RecoveryRules.On(Data.breakers, i);
        public void Toggle(int i)
        {
            if (Solved || Booting || i < 0 || i >= RecoveryRules.Count) return;
            string name = RecoveryRules.Names[i]; int amps = RecoveryRules.Amps[i]; bool needed = RecoveryRules.On(RecoveryRules.Needed, i); Tripped = -1;
            if (On(i))
            {
                Data.breakers &= ~(1 << i); Sound("click"); if (needed) { Asking = false; Typed = ""; }
                Feedback = needed ? "ปิด" + name + "แล้ว\nแต่ตัวนี้อยู่ในกระดาษโน้ต ต้องเปิดไว้" : "ปิด" + name + "แล้ว\nตอนนี้เหลือไฟให้ใช้อีก " + (RecoveryRules.Capacity - Load) + " แอมป์";
                if (i == RecoveryRules.RoomLight) { ShowRoomLight(); StartCoroutine(InTheDark()); }
            }
            else if (Load + amps > RecoveryRules.Capacity)
            {
                // It will not hold: the lever jumps up, the needle hits the red and everything snaps back.
                int left = RecoveryRules.Capacity - Load; Tripped = i; TrippedAt = Time.unscaledTime; Data.trips++; Sound("knock");
                Feedback = "ไฟเกิน! " + name + "ใช้ " + amps + " แอมป์ " + (left > 0 ? "แต่เหลือแค่ " + left : "แต่ไม่เหลือไฟแล้ว") + "\nต้องปิดตัวที่ไม่อยู่ในโน้ตก่อน";
            }
            else
            {
                Data.breakers |= 1 << i; Sound("click"); if (i == RecoveryRules.RoomLight) ShowRoomLight();
                Feedback = Complete ? "ครบทั้ง 4 ตัวแล้ว\nกดปุ่มเขียวเพื่อเริ่มระบบ" : needed ? name + "ติดแล้ว\nยังขาด " + Missing() : name + "ติดแล้ว\nแต่ตัวนี้ไม่อยู่ในกระดาษโน้ต เปลืองไฟเปล่า";
            }
            Changed();
        }
        string Missing()
        {
            string s = ""; for (int i = 0; i < RecoveryRules.Count; i++) if (RecoveryRules.On(RecoveryRules.Needed, i) && !On(i)) s += (s == "" ? "" : "  ") + RecoveryRules.Names[i]; return s;
        }
        // The green button.
        public bool Press()
        {
            if (Solved || Booting) return true;
            Sound("panel_start"); Tripped = -1;
            if (!Complete) { Feedback = "เริ่มระบบไม่ได้\nยังขาด " + Missing(); Changed(); return false; }
            if (!Asking) { Asking = true; Typed = ""; Refused = false; CampaignDirector.Instance.Collected.Add("pin_asked"); Feedback = "ไฟมาแล้ว แต่ตู้ขอรหัสผู้ดูแล 3 หลัก"; Changed(); }
            return false;
        }
        public void Type(int digit)
        {
            if (!Asking || Booting || Solved || Typed.Length >= 3) return;
            Refused = false; Typed += digit; Sound("key_press");
            if (Typed.Length < 3) { ProgressChanged?.Invoke(); return; }
            var game = CampaignDirector.Instance;
            if (Typed == game.codes.Pin) { Asking = false; boot = 0; Feedback = "กำลังเริ่มระบบ"; Sound("fan"); ProgressChanged?.Invoke(); return; }
            // A wrong code beeps, and somebody hears it.
            Typed = ""; Refused = true; Sound("knock"); Feedback = "รหัสผิด"; game.GetComponent<GhostEncounterDirector>()?.Attract(20); ProgressChanged?.Invoke();
        }
        public void Erase() { if (Asking && Typed.Length > 0) { Typed = Typed.Substring(0, Typed.Length - 1); Sound("key_press"); ProgressChanged?.Invoke(); } }
        void Finish()
        {
            boot = -1; Data.stage = RecoveryRules.Solved; Feedback = Done; CampaignDirector.Instance.NetworkRestored(); Changed();
        }
        IEnumerator InTheDark()
        {
            yield return new WaitForSecondsRealtime(1.4f);
            var game = CampaignDirector.Instance; if (game == null || RoomLit || game.CurrentScreen != CampaignDirector.Screen.Puzzle) yield break;
            game.audioDirector.PlayUI("breath");
        }
        // The tubes in the server room hang on this breaker (the builder hands the same lamps to the H09 event).
        void ShowRoomLight()
        {
            var lamps = CampaignDirector.Instance?.horror?.LightsOf("H09"); if (lamps == null) return;
            if (!RoomLit) { foreach (var l in lamps) if (l != null && l.enabled) { dark.Add(l); l.enabled = false; } }
            else { foreach (var l in dark) if (l != null) l.enabled = true; dark.Clear(); }   // only those this breaker put out
        }
        static void Sound(string name) { var g = CampaignDirector.Instance; if (g != null && g.audioDirector != null) g.audioDirector.PlayUI(name); }

        public RecoverySnapshot Snapshot() => new RecoverySnapshot { stage = Data.stage, breakers = Data.breakers, trips = Data.trips };
        public void Restore(bool solved, RecoverySnapshot saved = null)
        {
            Data = RecoveryRules.Valid(saved) ? new RecoverySnapshot { stage = saved.stage, breakers = saved.breakers, trips = saved.trips } : new RecoverySnapshot();
            if (!solved && Data.stage != RecoveryRules.Solved) Data.stage = 0;
            else { Data.stage = RecoveryRules.Solved; Data.breakers = RecoveryRules.Needed; }
            boot = -1; Tripped = -1; Asking = Refused = false; Typed = ""; Feedback = Solved ? Done : Complete ? "ครบทั้ง 4 ตัวแล้ว\nกดปุ่มเขียวเพื่อเริ่มระบบ" : Start0;
            ShowRoomLight(); ProgressChanged?.Invoke();
        }
        void Changed() { ProgressChanged?.Invoke(); CampaignDirector.Instance?.SaveCheckpoint(); }

        void Update()
        {
            if (Booting) { boot += Time.unscaledDeltaTime; if (boot >= BootTime) Finish(); }
            var g = CampaignDirector.Instance; var k = Keyboard.current; if (g == null || g.CurrentScreen != CampaignDirector.Screen.Puzzle || k == null) return;
            if (Asking)
            {
                for (int d = 0; d < 10; d++) if (k[d == 0 ? Key.Digit0 : Key.Digit1 + (d - 1)].wasPressedThisFrame || k[Key.Numpad0 + d].wasPressedThisFrame) { Type(d); break; }
                if (k.backspaceKey.wasPressedThisFrame) Erase(); return;
            }
            for (int i = 0; i < RecoveryRules.Count; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) Toggle(i);
            if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) Press();
        }
    }
}
