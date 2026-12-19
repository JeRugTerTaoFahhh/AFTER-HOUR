using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AfterHours
{
    // The key cabinet's lock and the server rack, seen close up. The pictures are rendered by ArtSource/Blender/puzzle_plates.py
    // (Resources/Puzzle); the pixel positions below are the HOT lines that script prints. Text is Thai, set in Sarabun.
    public sealed class PuzzleScreens : MonoBehaviour
    {
        // ---- positions in the 1920 x 1080 pictures (x, y from the top left, width, height)
        static readonly Rect[] WheelRects = { new Rect(389, 375, 248, 384), new Rect(653, 375, 248, 384), new Rect(916, 375, 248, 384) };
        static readonly Rect KnobRect = new Rect(1225, 394, 360, 360), ScreenRect = new Rect(244, 88, 1432, 798), RockerRect = new Rect(300, 988, 184, 92);
        static readonly Vector2[] PortAt = { new Vector2(1037, 431), new Vector2(1651, 431), new Vector2(423, 431) };   // P07, P11, P03
        static readonly Vector2[] TagAt = { new Vector2(363, 950), new Vector2(752, 953), new Vector2(1152, 958) };      // R17, D12, S04
        public static readonly int[] PortsLeftToRight = { 2, 0, 1 };                                                     // P03, P07, P11

        static readonly Color Accent = new Color(.95f, .6f, .25f), Paper = new Color(.74f, .78f, .80f), Navy = new Color(.07f, .13f, .22f), Dark = new Color(.10f, .13f, .16f),
            Soft = new Color(.63f, .68f, .71f), Good = new Color(.10f, .48f, .22f), Warn = new Color(.78f, .48f, .05f), Bad = new Color(.70f, .10f, .08f), Light = new Color(.90f, .91f, .88f);

        CampaignDirector game;
        RectTransform frame, root, dynamic;
        Font regular, bold;
        Texture2D dot;
        CampaignDirector.Screen mode = CampaignDirector.Screen.Game;
        // lock
        readonly RawImage[] wheels = new RawImage[3]; readonly float[] turned = new float[3];
        RawImage knob; Image wheelMark; ThaiText lockText; int selectedWheel; float knobTime = -1; bool knobFits;
        // server
        RawImage plate; string plateName;

        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public bool KnobBusy => knobTime >= 0;

        public void Init(CampaignDirector director, RectTransform canvasFrame)
        {
            game = director; frame = canvasFrame;
            regular = Resources.Load<Font>("Fonts/Sarabun-Regular"); bold = Resources.Load<Font>("Fonts/Sarabun-Bold");
            if (regular == null || bold == null) { Debug.LogError("Puzzle fonts missing in Resources/Fonts", this); regular = bold = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            game.puzzle.ProgressChanged += Refresh;
        }
        void OnDestroy() { if (game != null && game.puzzle != null) game.puzzle.ProgressChanged -= Refresh; if (dot != null) Destroy(dot); }

        public void Open(CampaignDirector.Screen screen)
        {
            if (IsOpen && mode == screen) { Refresh(); return; }
            Close(); mode = screen;
            root = Box(frame, "Puzzle screen", new Rect(0, 0, 1920, 1080)); Solid(root, "Backdrop", new Rect(-2000, -1000, 5920, 3080), Color.black).raycastTarget = true;
            if (screen == CampaignDirector.Screen.Lock) BuildLock(); else BuildServer();
        }
        public void Close()
        {
            if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            root = null; plate = null; plateName = null; dynamic = null; knobTime = -1; mode = CampaignDirector.Screen.Game;
        }
        void Refresh()
        {
            if (!IsOpen) return;
            if (mode == CampaignDirector.Screen.Lock) lockText.text = game.LockFeedback; else DrawServer();
        }

        // ================================================================ key cabinet lock
        void BuildLock()
        {
            Picture(root, "Lock close-up", new Rect(0, 0, 1920, 1080), "Lock");
            for (int i = 0; i < 3; i++)
            {
                int w = i; var r = WheelRects[i];
                wheels[i] = Picture(root, "Wheel " + i, r, "LockWheel" + i); turned[i] = game.LockDigits[i];
                // Pushing the digit above down into the window turns the wheel back; pulling the one below up turns it on.
                Press(root, "Wheel " + i + " down", new Rect(r.x, r.y, r.width, r.height * .42f), () => Turn(w, -1));
                Press(root, "Wheel " + i + " up", new Rect(r.x, r.y + r.height * .42f, r.width, r.height * .58f), () => Turn(w, 1));
            }
            wheelMark = Solid(root, "Selected wheel", new Rect(0, 0, 208, 4), new Color(.78f, .77f, .73f, .8f)); wheelMark.enabled = false;   // only for players on the arrow keys
            knob = Picture(root, "Knob", KnobRect, "LockKnob"); knob.uvRect = KnobFrame(0);
            Press(root, "Turn knob", KnobRect, TurnKnob);
            Solid(root, "Caption shade", new Rect(0, 900, 1920, 180), new Color(0, 0, 0, .62f));
            lockText = Words(root, "Lock feedback", new Rect(160, 912, 1600, 60), 36, Light, TextAnchor.MiddleCenter, game.LockFeedback);
            Words(root, "Lock keys", new Rect(160, 978, 1300, 70), 26, Soft, TextAnchor.MiddleLeft, "คลิกหรือเลื่อนล้อเมาส์ที่ตัวเลขเพื่อหมุน      ปุ่มลูกศร: เลือกและหมุน      Enter: บิดลูกบิด");
            Link(root, "ถอยออก  [Esc]", new Rect(1520, 984, 260, 58), () => game.ClosePanel());
            selectedWheel = 0; ShowLock();
        }
        public void Turn(int wheel, int step)
        {
            if (KnobBusy) return;
            selectedWheel = wheel; game.audioDirector.PlayUI("click"); game.CycleLockDigit(wheel, step);
        }
        public void TurnKnob()
        {
            if (KnobBusy) return;
            knobFits = game.KeyCodeFits(game.LockDigits[0], game.LockDigits[1], game.LockDigits[2]); knobTime = 0;
            game.audioDirector.PlayUI(knobFits ? "click" : "door_locked");
        }
        static Rect KnobFrame(int f) => new Rect((f % 3) / 3f, 1 - (f / 3 + 1) / 3f, 1 / 3f, 1 / 3f);
        void ShowLock()
        {
            for (int i = 0; i < 3; i++)
            {
                int f = Mathf.RoundToInt(turned[i] * 5); f = (f % 50 + 50) % 50;
                wheels[i].uvRect = new Rect((f / 5) / 10f, 1 - (f % 5 + 1) / 5f, .1f, .2f);
            }
            var r = WheelRects[selectedWheel]; wheelMark.rectTransform.anchoredPosition = new Vector2(r.x + (r.width - 208) / 2, -(r.y + r.height + 4));
        }
        void UpdateLock()
        {
            var k = Keyboard.current; var m = Mouse.current; float dt = Time.unscaledDeltaTime;
            if (!KnobBusy && k != null)
            {
                if (k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame) wheelMark.enabled = true;
                if (k.leftArrowKey.wasPressedThisFrame) selectedWheel = (selectedWheel + 2) % 3;
                if (k.rightArrowKey.wasPressedThisFrame) selectedWheel = (selectedWheel + 1) % 3;
                if (k.upArrowKey.wasPressedThisFrame) Turn(selectedWheel, 1);
                if (k.downArrowKey.wasPressedThisFrame) Turn(selectedWheel, -1);
                if (k.enterKey.wasPressedThisFrame) TurnKnob();
            }
            if (!KnobBusy && m != null && Mathf.Abs(m.scroll.ReadValue().y) > .01f)
                for (int i = 0; i < 3; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(wheels[i].rectTransform, m.position.ReadValue())) Turn(i, m.scroll.ReadValue().y > 0 ? 1 : -1);
            for (int i = 0; i < 3; i++)
            {
                float gap = Mathf.Repeat(game.LockDigits[i] - turned[i] + 5, 10) - 5;
                turned[i] = Mathf.Abs(gap) < .02f ? game.LockDigits[i] : turned[i] + gap * Mathf.Min(1, dt * 16);
            }
            ShowLock();
            if (!KnobBusy) return;
            knobTime += dt;
            if (knobFits)
            {
                knob.uvRect = KnobFrame(Mathf.Clamp(Mathf.FloorToInt(knobTime / .055f), 0, 8));
                if (knobTime > .62f) { knobTime = -1; game.TryKeyCode(game.LockDigits[0], game.LockDigits[1], game.LockDigits[2]); }
            }
            else
            {
                // The latch stops it after a few degrees, twice, then it springs back.
                float p = knobTime / .55f; knob.uvRect = KnobFrame(Mathf.RoundToInt(3 * Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2))));
                if (p >= 1) { knobTime = -1; knob.uvRect = KnobFrame(0); game.TryKeyCode(game.LockDigits[0], game.LockDigits[1], game.LockDigits[2]); }
            }
        }

        // ================================================================ server rack
        void BuildServer()
        {
            plate = Picture(root, "Rack", new Rect(0, 0, 1920, 1080), "Server_Off"); plateName = "Server_Off";
            dynamic = Box(root, "Contents", new Rect(0, 0, 1920, 1080)); DrawServer();
        }
        void Plate(string name)
        {
            if (plateName == name) return;
            var t = Resources.Load<Texture2D>("Puzzle/" + name); if (t == null) { Debug.LogError("Missing puzzle picture " + name, this); return; }
            plate.texture = t; plateName = name;
        }
        void DrawServer()
        {
            if (dynamic == null) return;
            for (int i = dynamic.childCount - 1; i >= 0; i--) { var c = dynamic.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
            var p = game.puzzle;
            if (!p.Power) { Plate("Server_Off"); DrawDark(p); }
            else if (p.Data.stage == 1) { Plate(PatchName(p.Ports)); DrawPatch(p); }
            else { Plate("Server_On"); DrawConsole(p); }
        }
        void DrawDark(ServerPuzzle p)
        {
            Words(dynamic, "Dark caption", new Rect(260, 420, 1400, 130), 38, Light, TextAnchor.MiddleCenter, "จอมืดสนิท ตู้เครือข่ายไม่มีไฟเลี้ยง\nสวิตช์เครื่องสำรองไฟอยู่ด้านล่าง");
            if (p.Data.hints > 0) Words(dynamic, "Feedback", new Rect(260, 600, 1400, 100), 28, Soft, TextAnchor.MiddleCenter, p.Feedback);
            Press(dynamic, "Rocker", RockerRect, () => p.TogglePower(), "เปิดเครื่องสำรองไฟ  [Space]", true);
            Leave(dynamic);
        }
        void Leave(RectTransform parent) => Link(parent, "ถอยออก  [Esc]", new Rect(1650, 1010, 240, 52), () => game.ClosePanel());

        void DrawConsole(ServerPuzzle p)
        {
            var s = Box(dynamic, "Monitor", ScreenRect); Solid(s, "Page", new Rect(0, 0, 1432, 798), Paper);
            Solid(s, "Title bar", new Rect(0, 0, 1432, 64), Navy);
            Words(s, "Title", new Rect(28, 0, 1000, 64), 30, Light, TextAnchor.MiddleLeft, "ระบบเฝ้าดูเครือข่าย   คณะวิศวกรรมศาสตร์", true);
            Words(s, "Clock", new Rect(1032, 0, 372, 64), 24, Soft, TextAnchor.MiddleRight, "ตู้เครือข่าย ชั้น 3     00:18");
            if (p.Solved) DrawSolved(s); else if (p.Data.stage == 0) DrawDiagnosis(s, p); else DrawSettings(s, p);
            var glass = Picture(s, "Glass", new Rect(0, 0, 1432, 798), "ScreenGlass"); glass.raycastTarget = false;
            if (!p.Solved) Press(dynamic, "Rocker", RockerRect, () => p.TogglePower(), p.Data.stage == 0 ? "ปิดเครื่องสำรองไฟ  [Space]" : "ปิดเครื่องสำรองไฟ", true);
            Leave(dynamic);
        }
        void DrawDiagnosis(RectTransform s, ServerPuzzle p)
        {
            Solid(s, "Alarm", new Rect(0, 64, 1432, 54), Bad);
            Words(s, "Alarm text", new Rect(28, 64, 1380, 54), 27, Light, TextAnchor.MiddleLeft, "ออฟไลน์   ไม่มีการตอบกลับจากภายนอกอาคาร ตั้งแต่ 00:18", true);
            Words(s, "Table head", new Rect(28, 130, 800, 44), 25, Navy, TextAnchor.MiddleLeft, "สถานะอุปกรณ์", true);
            var rows = new[] {
                ("พัดลมตู้ ตัวที่ 2", "เตือน", Warn, "หมุนช้ากว่าปกติ ตั้งแต่ 00:12"), ("สำรองข้อมูลระยะไกล", "ปกติ", Good, "ทำเสร็จครบเมื่อ 00:12"),
                ("เครื่องในห้องแล็บ", "ปกติ", Good, "ส่งไฟล์หากันได้"), ("คลังแฟ้มนักศึกษา", "ปกติ", Good, "ตรวจดิสก์แล้ว ไม่พบข้อผิดพลาด"),
                ("Wi-Fi ในอาคาร", "ปกติ", Good, "โทรศัพท์ยังต่อสัญญาณได้"), ("เสียงตอบจากนอกอาคาร", "เงียบ", Bad, "แกนกลางได้ยินแต่เครื่องในอาคาร") };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 178 + i * 74; Solid(s, "Row", new Rect(28, y, 846, 70), i % 2 == 0 ? new Color(.82f, .85f, .87f) : new Color(.78f, .82f, .84f));
                Dot(s, new Rect(46, y + 26, 18, 18), rows[i].Item3);
                Words(s, "Device", new Rect(80, y, 290, 70), 25, Dark, TextAnchor.MiddleLeft, rows[i].Item1, true);
                Words(s, "State", new Rect(372, y, 84, 70), 25, rows[i].Item3, TextAnchor.MiddleLeft, rows[i].Item2, true);
                Words(s, "Detail", new Rect(462, y, 408, 70), 24, Dark, TextAnchor.MiddleLeft, rows[i].Item4);
            }
            Words(s, "Question", new Rect(906, 130, 500, 44), 25, Navy, TextAnchor.MiddleLeft, "ข้อขัดข้องเดียวที่อธิบายได้ทั้งหมด", true);
            string[] faults = { "ข้อมูลในเซิร์ฟเวอร์หาย", "สายที่ออกนอกอาคารหลุด", "ตั้งชื่อ Wi-Fi ผิด", "พัดลมระบายความร้อนเสีย" };
            for (int i = 0; i < 4; i++)
            {
                int n = i; float y = 178 + i * 74; bool on = p.Data.fault == i;
                var b = Press(s, "Fault " + i, new Rect(906, y, 498, 66), () => p.SelectFault(n)); Tint(b, on ? new Color(.60f, .72f, .84f) : new Color(.86f, .88f, .89f));
                Dot(b.transform, new Rect(18, 21, 24, 24), Dark); Dot(b.transform, new Rect(21, 24, 18, 18), on ? new Color(.10f, .32f, .62f) : Paper);
                Words(b.transform, "Label", new Rect(58, 0, 430, 66), 26, Dark, TextAnchor.MiddleLeft, (i + 1) + ".  " + faults[i], on);
            }
            Command(s, "ยืนยันสาเหตุ  [Enter]", new Rect(906, 486, 498, 62), () => p.Validate(), true); Command(s, HintLabel(p), new Rect(906, 560, 498, 56), () => p.Hint(), false);
            Status(s, 1, p.Feedback);
        }
        void DrawSettings(RectTransform s, ServerPuzzle p)
        {
            Solid(s, "Alarm", new Rect(0, 64, 1432, 54), Warn);
            Words(s, "Alarm text", new Rect(28, 64, 1380, 54), 27, Light, TextAnchor.MiddleLeft, "สายครบทุกเส้นแล้ว   รอตั้งค่าอุปกรณ์แกนกลางใหม่", true);
            Words(s, "Form head", new Rect(28, 130, 800, 44), 25, Navy, TextAnchor.MiddleLeft, "ตั้งค่าแกนกลาง", true);
            var rows = new[] { ("วงจัดการระบบ", "วง " + new[] { 10, 20, 30 }[p.Data.management]), ("อุปกรณ์ผู้ควบคุม", new[] { "LAB-17", "CORE-17", "ARCHIVE-17" }[p.Data.device]),
                ("การส่งข้อมูล", p.Data.isolated ? "กักไว้ในอาคารเท่านั้น" : "ส่งออกนอกอาคารได้") };
            for (int i = 0; i < 3; i++)
            {
                int n = i; float y = 184 + i * 112; bool on = p.SelectedRow == i;
                Solid(s, "Row", new Rect(28, y, 846, 98), on ? new Color(.86f, .88f, .89f) : new Color(.79f, .83f, .85f)); if (on) Solid(s, "Row mark", new Rect(28, y, 6, 98), new Color(.10f, .32f, .62f));
                Words(s, "Field", new Rect(58, y, 300, 98), 28, Dark, TextAnchor.MiddleLeft, rows[i].Item1, true);
                var b = Press(s, "Config " + i, new Rect(370, y + 17, 480, 64), () => { p.SelectedRow = n; p.CycleConfig(n); }); Tint(b, new Color(.93f, .94f, .94f));
                Words(b.transform, "Value", new Rect(22, 0, 380, 64), 28, Dark, TextAnchor.MiddleLeft, rows[i].Item2); Solid(b.transform, "Divider", new Rect(418, 8, 2, 48), Soft);
                Arrow(b.transform, new Rect(438, 25, 24, 14), Dark);
            }
            Words(s, "Ports", new Rect(28, 530, 846, 40), 24, Dark, TextAnchor.MiddleLeft, "ทะเบียนช่อง:   P03 เกตเวย์ วง 10      P07 ห้องแล็บ วง 20      P11 คลัง วง 30");
            Solid(s, "Memo", new Rect(906, 184, 498, 290), new Color(.88f, .84f, .66f));
            Words(s, "Memo head", new Rect(928, 192, 460, 48), 25, Dark, TextAnchor.MiddleLeft, "บันทึกผู้ดูแลระบบ", true);
            Words(s, "Memo text", new Rect(928, 244, 460, 226), 24, Dark, TextAnchor.UpperLeft, "วงจัดการใช้วงเดียวกับโต๊ะในห้องแล็บ\n\nผู้ควบคุมเป็นของแกนกลาง\nรหัสลงท้ายด้วย -17\n\nจะขอความช่วยเหลือจากข้างนอก\nต้องยอมให้ข้อมูลออกนอกอาคาร").lineSpacing = .88f;
            Command(s, "บันทึกและทดสอบ  [Enter]", new Rect(906, 486, 498, 62), () => p.Validate(), true);
            Command(s, "กลับไปดูสาย", new Rect(906, 560, 242, 56), () => p.EditWiring(), false); Command(s, HintLabel(p), new Rect(1162, 560, 242, 56), () => p.Hint(), false);
            Status(s, 3, p.Feedback);
        }
        void DrawSolved(RectTransform s)
        {
            Solid(s, "Alarm", new Rect(0, 64, 1432, 54), Good);
            Words(s, "Alarm text", new Rect(28, 64, 1380, 54), 27, Light, TextAnchor.MiddleLeft, "ออนไลน์   ทุกอุปกรณ์ตอบกลับแล้ว", true);
            Words(s, "Done", new Rect(0, 270, 1432, 100), 60, Good, TextAnchor.MiddleCenter, "เครือข่ายกลับมาแล้ว", true);
            Words(s, "Done more", new Rect(0, 390, 1432, 120), 32, Dark, TextAnchor.MiddleCenter, "Wi-Fi ของมหาวิทยาลัยใช้งานได้\nหยิบโทรศัพท์ขึ้นมาส่งข้อความขอความช่วยเหลือ  [Q]");
        }
        void Status(RectTransform s, int step, string feedback)
        {
            Solid(s, "Status bar", new Rect(0, 650, 1432, 148), new Color(.60f, .66f, .70f)); Solid(s, "Status rule", new Rect(0, 650, 1432, 2), Dark);
            Words(s, "Step", new Rect(28, 660, 260, 128), 25, Navy, TextAnchor.MiddleLeft, "ขั้นที่ " + step + " จาก 3", true);
            Words(s, "Feedback", new Rect(230, 660, 960, 128), 27, Dark, TextAnchor.MiddleLeft, feedback);
            Command(s, "เริ่มใหม่  [R]", new Rect(1214, 696, 190, 56), () => game.puzzle.ResetPuzzle(), false);
        }
        static string HintLabel(ServerPuzzle p) => p.Data.hints == 0 ? "ขอคำใบ้  [H]" : "ขอคำใบ้  [H]   " + p.Data.hints + "/3";

        // ---- patch panel
        public static string PatchName(int[] ports)
        {
            var seen = new System.Collections.Generic.HashSet<int>(); string name = "Patch_";
            foreach (int p in ports) name += p >= 0 && seen.Add(p) ? p.ToString() : "x";   // old saves may hold two leads in one port
            return name;
        }
        void DrawPatch(ServerPuzzle p)
        {
            string[] leads = { "R17", "D12", "S04" };
            for (int i = 0; i < 3; i++)
            {
                int n = i; if (p.SelectedRow == i) Outline(dynamic, "Held lead", new Rect(TagAt[i].x - 106, TagAt[i].y - 56, 212, 112), Accent, 5);
                Press(dynamic, "Lead " + leads[i], new Rect(TagAt[i].x - 130, TagAt[i].y - 130, 250, 250), () => p.SelectLead(n));
            }
            for (int i = 0; i < 3; i++) { int port = i; Press(dynamic, "Port " + i, new Rect(PortAt[i].x - 76, PortAt[i].y - 72, 152, 144), () => p.Plug(p.SelectedRow, port), null, false, true); }
            Solid(dynamic, "Top shade", new Rect(0, 0, 1920, 150), new Color(0, 0, 0, .80f));
            Words(dynamic, "Step", new Rect(44, 12, 300, 44), 25, Accent, TextAnchor.MiddleLeft, "ขั้นที่ 2 จาก 3   จับสาย " + leads[p.SelectedRow], true);
            Words(dynamic, "Feedback", new Rect(44, 58, 1080, 84), 27, Light, TextAnchor.UpperLeft, p.Feedback).lineSpacing = .85f;
            Command(dynamic, "ทดสอบสาย  [Enter]", new Rect(1180, 20, 330, 52), () => p.Validate(), true); Command(dynamic, HintLabel(p), new Rect(1524, 20, 352, 52), () => p.Hint(), false);
            Command(dynamic, "เริ่มใหม่  [R]", new Rect(1180, 84, 330, 48), () => p.ResetPuzzle(), false); Command(dynamic, "ถอยออก  [Esc]", new Rect(1524, 84, 352, 48), () => game.ClosePanel(), false);
        }

        void Update()
        {
            if (IsOpen && mode == CampaignDirector.Screen.Lock && game.CurrentScreen == CampaignDirector.Screen.Lock) UpdateLock();
        }

        // ================================================================ small builders
        static RectTransform Box(Transform parent, string name, Rect at)
        {
            var o = new GameObject(name, typeof(RectTransform)); o.transform.SetParent(parent, false); var r = (RectTransform)o.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(at.x, -at.y); r.sizeDelta = at.size; return r;
        }
        static Image Solid(Transform parent, string name, Rect at, Color colour) { var i = Box(parent, name, at).gameObject.AddComponent<Image>(); i.color = colour; i.raycastTarget = false; return i; }
        RawImage Picture(Transform parent, string name, Rect at, string texture)
        {
            var i = Box(parent, name, at).gameObject.AddComponent<RawImage>(); i.raycastTarget = false; i.texture = Resources.Load<Texture2D>("Puzzle/" + texture);
            if (i.texture == null) Debug.LogError("Missing puzzle picture " + texture, this); return i;
        }
        ThaiText Words(Transform parent, string name, Rect at, int size, Color colour, TextAnchor align, string body, bool heavy = false)
        {
            var t = Box(parent, name, at).gameObject.AddComponent<ThaiText>(); t.font = heavy ? bold : regular; t.fontSize = size; t.color = colour; t.alignment = align; t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = .9f; t.raycastTarget = false; t.text = body; return t;
        }
        void Dot(Transform parent, Rect at, Color colour)
        {
            if (dot == null)
            {
                dot = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(31 - Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)))));
                dot.Apply();
            }
            var i = Box(parent, "Dot", at).gameObject.AddComponent<RawImage>(); i.texture = dot; i.color = colour; i.raycastTarget = false;
        }
        static void Arrow(Transform parent, Rect at, Color colour) { for (int k = 0; k < 7; k++) Solid(parent, "Arrow", new Rect(at.x + k * at.width / 14, at.y + k * at.height / 7, at.width * (1 - k / 7f), at.height / 7 + .5f), colour); }
        static void Outline(Transform parent, string name, Rect r, Color c, float t)
        {
            Solid(parent, name, new Rect(r.x, r.y, r.width, t), c); Solid(parent, name, new Rect(r.x, r.yMax - t, r.width, t), c);
            Solid(parent, name, new Rect(r.x, r.y, t, r.height), c); Solid(parent, name, new Rect(r.xMax - t, r.y, t, r.height), c);
        }
        // An invisible area over the picture, with an optional label beside it. Nothing lights up under the pointer on the lock:
        // the wheels themselves answer. The rack's controls get a faint neutral sheen.
        // No fade: the screens are redrawn on every click, and a fresh button would flash white while it faded in.
        Button Press(Transform parent, string name, Rect at, Action act, string tip = null, bool right = false, bool strong = false)
        {
            var i = Solid(parent, name, at, Color.white); i.raycastTarget = true; var b = i.gameObject.AddComponent<Button>(); b.targetGraphic = i; var n = b.navigation; n.mode = Navigation.Mode.None; b.navigation = n;
            var c = b.colors; c.normalColor = c.selectedColor = new Color(1, 1, 1, 0); float sheen = mode == CampaignDirector.Screen.Lock ? 0 : strong ? .16f : .06f; c.highlightedColor = new Color(1, 1, 1, sheen); c.pressedColor = new Color(1, 1, 1, sheen * 1.4f); c.fadeDuration = 0; b.colors = c;
            b.onClick.AddListener(() => { if (mode == CampaignDirector.Screen.Puzzle) game.audioDirector.PlayUI("click"); act(); });
            if (tip != null) { var t = Words(parent, name + " tip", new Rect(right ? at.xMax + 312 : at.x, at.y, 420, at.height), 26, Accent, TextAnchor.MiddleLeft, tip, true); t.raycastTarget = false; }
            return b;
        }
        static void Tint(Button b, Color colour)
        {
            var c = b.colors; c.normalColor = c.selectedColor = colour; c.highlightedColor = Color.Lerp(colour, Color.white, .5f); c.pressedColor = Color.Lerp(colour, Color.black, .15f); b.colors = c;
        }
        void Command(Transform parent, string label, Rect at, Action act, bool primary)
        {
            var b = Press(parent, label, at, act); Tint(b, primary ? new Color(.12f, .34f, .60f) : new Color(.40f, .46f, .51f));
            Words(b.transform, "Label", new Rect(0, 0, at.width, at.height), 25, Color.white, TextAnchor.MiddleCenter, label, true);
        }
        void Link(Transform parent, string label, Rect at, Action act)
        {
            var b = Press(parent, label, at, act); Words(b.transform, "Label", new Rect(0, 0, at.width, at.height), 27, Light, TextAnchor.MiddleCenter, label, true);
        }
    }
}
