using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
namespace AfterHours
{
    // The server repair: the building runs on a UPS that gives ten amps. Shut off what nobody needs, so that the four breakers on
    // the technician's note can be on together, then press the green button. One of the things to shut off is the light in the room.
    // With power, the network cabinet asks for its administrator's code: three digits, one blinked on each floor (HiddenCodes).
    // PuzzleScreens draws it. Keep the line breaks of its feedback by hand (ThaiText does not wrap; about 38 letters).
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
        public string Feedback => Lang.T(said);
        (string, string) said = Start0;
        static readonly (string, string) Start0 = ("เน็ตล่มเพราะอุปกรณ์เครือข่ายไม่มีไฟ\nเปิด 4 ตัวตามกระดาษโน้ตให้ครบ", "The network equipment has no power.\nSwitch on the four on the note: fibre,\nrouter, rack fan and main switch."),
            Done = ("เครือข่ายกลับมาแล้ว", "The network is back"), Ready = ("ครบทั้ง 4 ตัวแล้ว\nกดปุ่มเขียวเพื่อเริ่มระบบ", "All four are on.\nPress the green button to start.");
        float boot = -1;
        readonly System.Collections.Generic.List<Light> dark = new System.Collections.Generic.List<Light>();

        public bool On(int i) => RecoveryRules.On(Data.breakers, i);
        public void Toggle(int i)
        {
            if (Solved || Booting || i < 0 || i >= RecoveryRules.Count) return;
            string name = RecoveryRules.Names[i], en = RecoveryRules.English[i]; int amps = RecoveryRules.Amps[i]; bool needed = RecoveryRules.On(RecoveryRules.Needed, i); Tripped = -1;
            if (On(i))
            {
                Data.breakers &= ~(1 << i); Sound("click"); if (needed) { Asking = false; Typed = ""; }
                said = needed ? ("ปิด" + name + "แล้ว\nแต่ตัวนี้อยู่ในกระดาษโน้ต ต้องเปิดไว้", en + ": off.\nBut it is on the note and must stay on.") : ("ปิด" + name + "แล้ว\nตอนนี้เหลือไฟให้ใช้อีก " + (RecoveryRules.Capacity - Load) + " แอมป์", en + ": off.\n" + (RecoveryRules.Capacity - Load) + " amps left to use.");
                if (i == RecoveryRules.RoomLight) { ShowRoomLight(); StartCoroutine(InTheDark()); }
            }
            else if (Load + amps > RecoveryRules.Capacity)
            {
                // It will not hold: the lever jumps up, the needle hits the red and everything snaps back.
                int left = RecoveryRules.Capacity - Load; Tripped = i; TrippedAt = Time.unscaledTime; Data.trips++; Sound("knock");
                said = ("ไฟเกิน! " + name + "ใช้ " + amps + " แอมป์ " + (left > 0 ? "แต่เหลือแค่ " + left : "แต่ไม่เหลือไฟแล้ว") + "\nต้องปิดตัวที่ไม่อยู่ในโน้ตก่อน", "Overload! " + en + " needs " + amps + " A\n" + (left > 0 ? "and only " + left + " A are left." : "and nothing is left.") + "\nSwitch off what is not on the note.");
            }
            else
            {
                Data.breakers |= 1 << i; Sound("click"); if (i == RecoveryRules.RoomLight) ShowRoomLight();
                said = Complete ? Ready : needed ? (name + "ติดแล้ว\nยังขาด " + Missing(RecoveryRules.Names), en + ": on. Still missing:\n" + Missing(RecoveryRules.English)) : (name + "ติดแล้ว\nแต่ตัวนี้ไม่อยู่ในกระดาษโน้ต เปลืองไฟเปล่า", en + ": on.\nIt is not on the note: wasted power.");
            }
            Changed();
        }
        string Missing(string[] names)
        {
            string s = ""; for (int i = 0; i < RecoveryRules.Count; i++) if (RecoveryRules.On(RecoveryRules.Needed, i) && !On(i)) s += (s == "" ? "" : "  ") + names[i]; return s;
        }
        // The green button.
        public bool Press()
        {
            if (Solved || Booting) return true;
            Sound("panel_start"); Tripped = -1;
            if (!Complete) { said = ("เริ่มระบบไม่ได้\nยังขาด " + Missing(RecoveryRules.Names), "Cannot start. Still missing:\n" + Missing(RecoveryRules.English)); Changed(); return false; }
            if (!Asking) { Asking = true; Typed = ""; Refused = false; CampaignDirector.Instance.Collected.Add("pin_asked"); said = ("ไฟมาแล้ว แต่ตู้ขอรหัสผู้ดูแล 3 หลัก", "Power is on. The cabinet wants a code."); Changed(); }
            return false;
        }
        public void Type(int digit)
        {
            if (!Asking || Booting || Solved || Typed.Length >= 3) return;
            Refused = false; Typed += digit; Sound("key_press");
            if (Typed.Length < 3) { ProgressChanged?.Invoke(); return; }
            var game = CampaignDirector.Instance;
            if (Typed == game.codes.Pin) { Asking = false; boot = 0; said = ("กำลังเริ่มระบบ", "Starting"); Sound("fan"); ProgressChanged?.Invoke(); return; }
            // A wrong code beeps, and somebody hears it.
            Typed = ""; Refused = true; Sound("knock"); said = ("รหัสผิด", "Wrong code"); game.GetComponent<GhostEncounterDirector>()?.Attract(20); ProgressChanged?.Invoke();
        }
        public void Erase() { if (Asking && Typed.Length > 0) { Typed = Typed.Substring(0, Typed.Length - 1); Sound("key_press"); ProgressChanged?.Invoke(); } }
        void Finish()
        {
            boot = -1; Data.stage = RecoveryRules.Solved; said = Done; CampaignDirector.Instance.NetworkRestored(); Changed();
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
            boot = -1; Tripped = -1; Asking = Refused = false; Typed = ""; said = Solved ? Done : Complete ? Ready : Start0;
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
