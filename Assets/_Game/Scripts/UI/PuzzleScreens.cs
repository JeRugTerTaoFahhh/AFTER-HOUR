using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AfterHours
{
    // The key cabinet's lock and the server room's breaker panel, seen close up. The pictures are rendered by ArtSource/Blender/puzzle_plates.py
    // (Resources/Puzzle); the pixel positions below are the HOT lines that script prints. Captions are in the game's own face, the cabinet's display in Sarabun (UiFonts).
    public sealed class PuzzleScreens : MonoBehaviour
    {
        // ---- positions in the 1920 x 1080 pictures (x, y from the top left, width, height)
        static readonly Rect[] WheelRects = { new Rect(389, 375, 248, 384), new Rect(653, 375, 248, 384), new Rect(916, 375, 248, 384) };
        static readonly Rect KnobRect = new Rect(1225, 394, 360, 360), GaugeRect = new Rect(77, 82, 368, 308), DisplayRect = new Rect(521, 89, 593, 284), StartRect = new Rect(1572, 512, 286, 318);
        static Rect BreakerRect(int i) => new Rect(38 + i * 184.4f, 494, 184.4f, 381);
        static readonly Vector2[] TickAt = { new Vector2(1273, 192), new Vector2(1272, 237), new Vector2(1272, 281), new Vector2(1271, 326) };
        static readonly int[] TickOf = { 1, 3, 5, 7 };                                                                  // the note's four lines, as breaker numbers

        static readonly Color Soft = new Color(.63f, .68f, .71f), Light = new Color(.90f, .91f, .88f), Phosphor = new Color(.45f, .92f, .58f), Dim = new Color(.25f, .55f, .34f), Alarm = new Color(1f, .42f, .30f), Pen = new Color(.06f, .34f, .12f);

        CampaignDirector game;
        RectTransform frame, root, dynamic;
        CampaignDirector.Screen mode = CampaignDirector.Screen.Game;
        // lock
        readonly RawImage[] wheels = new RawImage[3]; readonly float[] turned = new float[3];
        RawImage knob; Image wheelMark; ThaiText lockText; int selectedWheel; float knobTime = -1; bool knobFits;
        // breaker panel
        RawImage plate, needle, start; readonly RawImage[] breakers = new RawImage[RecoveryRules.Count]; RectTransform loadBar; ThaiText loadText; float amps;

        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public bool KnobBusy => knobTime >= 0;

        public void Init(CampaignDirector director, RectTransform canvasFrame)
        {
            game = director; frame = canvasFrame;
            game.puzzle.ProgressChanged += Refresh;
        }
        void OnDestroy() { if (game != null && game.puzzle != null) game.puzzle.ProgressChanged -= Refresh; }

        public void Open(CampaignDirector.Screen screen)
        {
            if (IsOpen && mode == screen) { Refresh(); return; }
            Close(); mode = screen;
            root = Box(frame, "Puzzle screen", new Rect(0, 0, 1920, 1080)); Solid(root, "Backdrop", new Rect(-2000, -1000, 5920, 3080), Color.black).raycastTarget = true;
            if (screen == CampaignDirector.Screen.Lock) BuildLock(); else BuildPanel();
        }
        public void Close()
        {
            if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            root = null; plate = null; dynamic = null; knobTime = -1; mode = CampaignDirector.Screen.Game;
        }
        void Refresh()
        {
            if (!IsOpen) return;
            if (mode == CampaignDirector.Screen.Lock) lockText.text = game.LockFeedback; else DrawPanel();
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
            Words(root, "Lock keys", new Rect(160, 978, 1300, 70), 26, Soft, TextAnchor.MiddleLeft, Lang.T("คลิกหรือเลื่อนล้อเมาส์ที่ตัวเลขเพื่อหมุน      ปุ่มลูกศร: เลือกและหมุน      Enter: บิดลูกบิด", "Click or scroll on a digit to turn it      Arrows: choose and turn      Enter: turn the knob"));
            Link(root, Lang.T("ถอยออก", "Step back") + "  [Esc]", new Rect(1520, 984, 260, 58), () => game.ClosePanel());
            selectedWheel = 0; ShowLock();
        }
        public void Turn(int wheel, int step)
        {
            if (KnobBusy) return;
            selectedWheel = wheel; game.audioDirector.PlayUI("lock_wheel"); game.CycleLockDigit(wheel, step);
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

        // ================================================================ breaker panel
        void BuildPanel()
        {
            var p = game.puzzle; amps = p.Load;
            plate = Picture(root, "Panel", new Rect(0, 0, 1920, 1080), "Panel_Off_Lit");
            needle = Picture(root, "Needle", GaugeRect, "Needle_Lit");
            for (int i = 0; i < RecoveryRules.Count; i++) { int n = i; var r = BreakerRect(i); breakers[i] = Picture(root, "Breaker on " + i, r, "Panel_On_Lit"); breakers[i].uvRect = Part(r); Press(root, "Breaker " + i, r, () => p.Toggle(n)); }
            start = Picture(root, "Start lit", StartRect, "Panel_On_Lit"); start.uvRect = Part(StartRect); Press(root, "Start", StartRect, () => p.Press());
            dynamic = Box(root, "Contents", new Rect(0, 0, 1920, 1080));
            var d = DisplayRect; loadText = Words(root, "Load", new Rect(d.x + 26, d.y + 14, 540, 50), 31, Phosphor, TextAnchor.MiddleLeft, "", true);
            Solid(root, "Load track", new Rect(d.x + 26, d.y + 72, 541, 12), new Color(.06f, .14f, .09f)); loadBar = Solid(root, "Load bar", new Rect(d.x + 26, d.y + 72, 541, 12), Phosphor).rectTransform;
            Solid(root, "Caption shade", new Rect(0, 1004, 1920, 76), new Color(0, 0, 0, .62f));
            Words(root, "Panel keys", new Rect(60, 1010, 1300, 62), 26, Light, TextAnchor.MiddleLeft, Lang.T("คลิกเบรกเกอร์ หรือกด 1 - 8: เปิด/ปิด          ปุ่มเขียว หรือ Enter: เริ่มระบบ          ตู้ถามรหัส: พิมพ์ตัวเลข", "Click a breaker or press 1 - 8: on/off          Green button or Enter: start          Code: type the digits"));
            Link(root, Lang.T("ถอยออก", "Step back") + "  [Esc]", new Rect(1620, 1012, 260, 58), () => game.ClosePanel());
            // The panel is lettered in Thai: what each breaker feeds is told under it.
            if (Lang.English) for (int i = 0; i < RecoveryRules.Count; i++) { var r = BreakerRect(i); Solid(root, "Label shade", new Rect(r.x + 4, 962, r.width - 8, 38), new Color(0, 0, 0, .72f)); Words(root, "Breaker label", new Rect(r.x, 962, r.width, 38), 22, Light, TextAnchor.MiddleCenter, RecoveryRules.English[i]); }
            DrawPanel(); MovePanel();
        }
        static Rect Part(Rect r) => new Rect(r.x / 1920, 1 - r.yMax / 1080, r.width / 1920, r.height / 1080);
        void DrawPanel()
        {
            if (dynamic == null) return;
            for (int i = dynamic.childCount - 1; i >= 0; i--) { var c = dynamic.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
            var p = game.puzzle; string light = p.RoomLit ? "Lit" : "Dark";
            plate.texture = Plate("Panel_Off_" + light); needle.texture = Plate("Needle_" + light); start.texture = Plate("Panel_On_" + light); foreach (var b in breakers) b.texture = start.texture;
            for (int i = 0; i < TickOf.Length; i++) if (p.On(TickOf[i])) Tick(TickAt[i]);
            var d = DisplayRect;
            if (p.Booting) return;                      // MovePanel writes the start-up lines
            if (p.Solved)
            {
                Words(dynamic, "Done", new Rect(d.x, d.y + 96, d.width, 66), 42, Phosphor, TextAnchor.MiddleCenter, Lang.T("เครือข่ายกลับมาแล้ว", "The network is back"), true);
                Words(dynamic, "Done more", new Rect(d.x, d.y + 170, d.width, 90), 26, Phosphor, TextAnchor.MiddleCenter, Lang.T("Wi-Fi ใช้ได้แล้ว", "Wi-Fi is working"));
                return;
            }
            if (p.Asking)
            {
                // The cabinet's own question: what has been typed on the left, the keys on the right.
                Words(dynamic, "Code asked", new Rect(d.x + 26, d.y + 92, 240, 70), 27, p.Refused ? Alarm : Phosphor, TextAnchor.MiddleLeft, p.Refused ? Lang.T("รหัสผิด\nลองใหม่", "Wrong code\nTry again") : Lang.T("รหัสผู้ดูแล\n3 หลัก", "Admin code\n3 digits"), true);
                for (int i = 0; i < 3; i++)
                {
                    var r = new Rect(d.x + 26 + i * 62, d.y + 176, 54, 72); Solid(dynamic, "Code box", r, new Color(.06f, .14f, .09f));
                    Words(dynamic, "Code digit", r, 46, Phosphor, TextAnchor.MiddleCenter, i < p.Typed.Length ? p.Typed.Substring(i, 1) : i == p.Typed.Length ? "_" : "", true);
                }
                for (int n = 0; n < 11; n++)
                {
                    int key = n; string face = n < 9 ? (n + 1).ToString() : n == 9 ? Lang.T("ลบ", "Del") : "0";
                    var r = new Rect(d.x + 268 + n % 3 * 102, d.y + 92 + n / 3 * 45, 94, 40); Solid(dynamic, "Key face", r, new Color(.08f, .20f, .12f));
                    Words(dynamic, "Key label", r, 28, Phosphor, TextAnchor.MiddleCenter, face, true); Press(dynamic, "Key " + face, r, () => { if (key == 9) p.Erase(); else p.Type(key == 10 ? 0 : key + 1); });
                }
                return;
            }
            Words(dynamic, "Feedback", new Rect(d.x + 26, d.y + 100, 541, 110), 28, p.Tripped >= 0 ? Alarm : Phosphor, TextAnchor.MiddleLeft, p.Feedback);
            Words(dynamic, "Ready", new Rect(d.x + 26, d.y + 222, 541, 46), 26, p.Complete ? Phosphor : Dim, TextAnchor.MiddleLeft, Lang.T("ตามกระดาษโน้ต ติดแล้ว ", "On the note: ") + RecoveryRules.Ready(p.Data.breakers) + Lang.T(" จาก 4", " of 4 on"), true);
        }
        Texture2D Plate(string name) { var t = Resources.Load<Texture2D>("Puzzle/" + name); if (t == null) Debug.LogError("Missing puzzle picture " + name, this); return t; }
        // A tick in green pen in front of a line of the note.
        void Tick(Vector2 at)
        {
            var a = Solid(dynamic, "Tick", new Rect(at.x - 29, at.y + 1, 15, 4), Pen).rectTransform; a.localRotation = Quaternion.Euler(0, 0, -48);
            var b = Solid(dynamic, "Tick", new Rect(at.x - 21, at.y + 11, 32, 4), Pen).rectTransform; b.localRotation = Quaternion.Euler(0, 0, 56);
        }
        // What moves by itself: the needle, a breaker throwing itself back, the start-up lines.
        static readonly (string, string)[] BootLines = { ("พัดลมตู้ ............ ปกติ", "Rack fan ............ OK"), ("สวิตช์หลัก ......... ปกติ", "Main switch ......... OK"), ("เราเตอร์ ............ ปกติ", "Router .............. OK"), ("สัญญาณนอกอาคาร ... เจอแล้ว", "Outside line ........ found") };
        void MovePanel()
        {
            var p = game.puzzle; float dt = Time.unscaledDeltaTime, since = Time.unscaledTime - p.TrippedAt; bool tripping = p.Tripped >= 0 && since < .38f;
            float want = tripping ? Mathf.Min(15, p.Load + RecoveryRules.Amps[p.Tripped]) : p.Load; amps = Mathf.Lerp(amps, want, 1 - Mathf.Exp(-(tripping ? 16 : 9) * dt)); if (Mathf.Abs(amps - want) < .04f) amps = want;
            int f = Mathf.Clamp(Mathf.RoundToInt(amps * 2), 0, 30); needle.uvRect = new Rect(f % 8 / 8f, 1 - (f / 8 + 1) / 4f, 1 / 8f, 1 / 4f);
            for (int i = 0; i < breakers.Length; i++) breakers[i].enabled = p.On(i) || (tripping && p.Tripped == i && since < .24f);
            start.enabled = p.Complete || p.Booting || p.Solved;
            loadText.text = Lang.T("ใช้ไฟ ", "Load ") + (tripping ? p.Load + RecoveryRules.Amps[p.Tripped] : p.Load) + Lang.T(" จาก ", " of ") + RecoveryRules.Capacity + Lang.T(" แอมป์", " amps"); loadText.color = tripping ? Alarm : Phosphor;
            loadBar.sizeDelta = new Vector2(541 * Mathf.Clamp01(amps / RecoveryRules.Capacity), 12); loadBar.GetComponent<Image>().color = tripping ? Alarm : Phosphor;
            if (!p.Booting) return;
            int lines = Mathf.Clamp(Mathf.FloorToInt(p.Boot / ServerPuzzle.BootTime * 5), 0, 4); if (dynamic.Find("Boot " + lines) != null || lines == 0) return;
            Words(dynamic, "Boot " + lines, new Rect(DisplayRect.x + 26, DisplayRect.y + 58 + lines * 42, 541, 42), 26, Phosphor, TextAnchor.MiddleLeft, Lang.T(BootLines[lines - 1]));
        }

        void Update()
        {
            if (IsOpen && mode == CampaignDirector.Screen.Lock && game.CurrentScreen == CampaignDirector.Screen.Lock) UpdateLock();
            if (IsOpen && mode == CampaignDirector.Screen.Puzzle && dynamic != null) MovePanel();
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
            var t = Box(parent, name, at).gameObject.AddComponent<ThaiText>(); bool display = name == "Load" || (dynamic != null && parent == dynamic); t.font = display ? heavy ? UiFonts.DeviceHeavy : UiFonts.Device : heavy ? UiFonts.Heavy : UiFonts.Plain; t.fontSize = size; t.color = colour; t.alignment = align; t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.lineSpacing = .9f; t.raycastTarget = false; t.text = body; return t;
        }
        // An invisible area over the picture. Nothing lights up under the pointer on the lock: the wheels themselves answer.
        // The breakers get a faint neutral sheen.
        Button Press(Transform parent, string name, Rect at, Action act)
        {
            var i = Solid(parent, name, at, Color.white); i.raycastTarget = true; var b = i.gameObject.AddComponent<Button>(); b.targetGraphic = i; var n = b.navigation; n.mode = Navigation.Mode.None; b.navigation = n;
            var c = b.colors; c.normalColor = c.selectedColor = new Color(1, 1, 1, 0); float sheen = mode == CampaignDirector.Screen.Lock ? 0 : .05f; c.highlightedColor = new Color(1, 1, 1, sheen); c.pressedColor = new Color(1, 1, 1, sheen * 1.4f); c.fadeDuration = 0; b.colors = c;
            b.onClick.AddListener(() => act()); return b;
        }
        void Link(Transform parent, string label, Rect at, Action act)
        {
            var b = Press(parent, label, at, act); Words(b.transform, "Label", new Rect(0, 0, at.width, at.height), 27, Light, TextAnchor.MiddleCenter, label, true);
        }
    }
}
