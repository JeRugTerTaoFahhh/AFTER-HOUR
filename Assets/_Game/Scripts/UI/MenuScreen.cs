using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Screen = AfterHours.CampaignDirector.Screen;

namespace AfterHours
{
    // Paused, settings, the keys, the page behind Tab (what to do, what is carried, papers), caught and the credits: the same menu as on the title, a big word and plain lines over the darkened picture, no
    // boxes. The pointer and the keyboard move one choice (up/down, Enter; left/right moves a slider). The microphone is switched here
    // and nowhere else. Runs on unscaled time.
    public sealed class MenuScreen : MonoBehaviour
    {
        const float Left = 112, ValueX = 560, Track = 420;
        static readonly Color Ink = new Color(.90f, .91f, .88f), Quiet = new Color(.62f, .65f, .62f), Off = new Color(.62f, .65f, .62f, .38f), Loud = new Color(.86f, .33f, .25f), Rail = new Color(1, 1, 1, .16f);

        sealed class Row
        {
            public string name, cue; public float y; public Button button; public ThaiText label, value; public Func<string> says; public Action press;
            public Func<float> get; public Action<float> set; public float min, max; public RectTransform knob, fill;
        }
        readonly List<Row> rows = new List<Row>();
        CampaignDirector game; RectTransform frame, root; Image rule, voice, limit; ThaiText ear; bool english; Act? asked; int askedAt; int chosen; float step, size; Screen shown;

        public bool IsOpen => root != null;
        public static bool Handles(Screen s) => s == Screen.Pause || s == Screen.Settings || s == Screen.Controls || s == Screen.Display || s == Screen.Dead || s == Screen.Credits || s == Screen.Inventory;
        public void Init(CampaignDirector director, RectTransform canvasFrame) { game = director; frame = canvasFrame; }
        void OnDestroy() => Close();
        public void Close() { StopAsking(); if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true; if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); } root = null; shown = Screen.Game; rows.Clear(); rule = voice = limit = null; ear = null; }

        public void Open(Screen screen)
        {
            if (IsOpen && shown == screen && english == Lang.English) { Refresh(); return; }
            // Back from the settings or the keys: on the line that opened them. In another language: on the same line.
            int start = IsOpen && shown == screen ? chosen : (shown == Screen.Settings && screen == Screen.Pause) || (shown == Screen.Controls && screen == Screen.Settings) ? 1 : shown == Screen.Display && screen == Screen.Settings ? 2 : 0; english = Lang.English;
            Close(); shown = screen; root = TitleScreen.Box(frame, "Menu screen", new Rect(0, 0, 1920, 1080));
            float dark = screen == Screen.Credits ? 1 : screen == Screen.Dead ? .93f : game.InSettings && game.SettingsFrom == Screen.Title ? .74f : .84f;
            TitleScreen.Solid(root, "Backdrop", new Rect(-2000, -1000, 5920, 3080), new Color(.006f, .009f, .009f, dark)).raycastTarget = true;
            rule = TitleScreen.Solid(root, "Chosen", new Rect(Left, 0, 30, 3), Ink);
            var audio = game.audioDirector;
            switch (screen)
            {
                case Screen.Pause:
                    Heading(Lang.T("หยุดเกม", "Paused")); Rows(452, 78, 36);
                    Line("RESUME", Lang.T("เล่นต่อ", "Resume"), null, () => game.ClosePanel()); Line("SETTINGS", Lang.T("ตั้งค่า", "Settings"), "ui_press", () => game.OpenSettings()); Line("TITLE", Lang.T("กลับหน้าแรก", "Back to title"), "ui_press", () => game.ToTitle());
                    Small(Lang.T("ความคืบหน้าหลังจุดบันทึกล่าสุดจะหายไปเมื่อกลับหน้าแรก", "Anything after the last checkpoint is lost when you go back to the title"), 962); break;
                case Screen.Dead:
                    Heading(Lang.T("เขาหาคุณเจอ", "He found you")); Rows(452, 78, 36);
                    Line("RETRY", Lang.T("เล่นต่อจากจุดบันทึก", "Continue from checkpoint") + "  [R]", "ui_press", () => game.RestartCheckpoint()).interactable = game.HasCheckpoint;
                    Line("NEW GAME", Lang.T("เริ่มเกมใหม่", "New game"), "ui_start", () => game.NewRun()); Line("TITLE", Lang.T("กลับหน้าแรก", "Back to title"), "ui_press", () => game.ToTitle()); if (!game.HasCheckpoint) start = 1; break;
                case Screen.Inventory:
                    Heading(Lang.T("ภารกิจ", "Task")); TitleScreen.Words(root, "Task", new Rect(Left + 6, 220, 1600, 70), 46, Ink, game.Task, UiFonts.Heavy); var things = new List<string>(); foreach (var id in game.Inventory) things.Add(id == "phone" ? Lang.T("โทรศัพท์", "Phone") : id == "office_key" ? Lang.T("กุญแจห้องภาควิชา", "Department office key") : id == "floor3_key" ? Lang.T("กุญแจชั้น 3", "Floor 3 key") : id);
                    Small(things.Count == 0 ? Lang.T("ยังไม่มีอะไรติดตัว", "Nothing carried yet") : Lang.T("ของที่มี", "Carrying") + "      " + string.Join("      ", things), 312);
                    var papers = new List<CampaignDocument>(); if (game.documents != null) foreach (var d in game.documents) if (d != null && game.Collected.Contains(d.id)) papers.Add(d);
                    float apart = Mathf.Clamp(650f / (papers.Count + 1), 38, 60); Rows(384, apart, apart > 50 ? 30 : 24);
                    foreach (var d in papers) { var paper = d; Line(paper.id, paper.Title, null, () => game.OpenJournal(paper)); }
                    Line("BACK", Lang.T("กลับ", "Back"), null, () => game.ClosePanel()); break;
                case Screen.Controls:
                    Heading(Lang.T("ปุ่มควบคุม", "Controls")); Rows(246, 57, 30);
                    foreach (var (act, words) in new[] { (Act.Forward, Lang.T("เดินหน้า", "Forward")), (Act.Back, Lang.T("ถอยหลัง", "Back")), (Act.Left, Lang.T("เดินซ้าย", "Left")), (Act.Right, Lang.T("เดินขวา", "Right")), (Act.Run, Lang.T("วิ่ง", "Run")), (Act.Crouch, Lang.T("ย่อตัว", "Crouch")),
                        (Act.Interact, Lang.T("ใช้ หยิบ อ่าน", "Use, take, read")), (Act.Torch, Lang.T("ไฟฉาย", "Torch")), (Act.Phone, Lang.T("โทรศัพท์", "Phone")), (Act.Tasks, Lang.T("ภารกิจและของที่มี", "Task and things")), (Act.Noise, Lang.T("ส่งเสียง", "Make a noise")) })
                    { var a = act; Choice(act.ToString(), words, "ui_press", () => asked == a ? Lang.T("กดปุ่มที่ต้องการ", "Press a key") : Keys.Name(a), () => Ask(a)); }
                    Line("RESET", Lang.T("คืนค่าเดิมทั้งหมด", "Reset all"), "ui_toggle", () => Keys.Reset()); Line("BACK", Lang.T("กลับ", "Back"), null, () => game.ClosePanel());
                    Small(Lang.T("ปุ่มที่ใช้อยู่แล้วจะสลับที่กัน      Esc ยกเลิก", "A key already in use changes places      Esc cancels"), 1012); break;
                case Screen.Display:
                    Heading(Lang.T("จอภาพ", "Display")); Rows(262, 64, 32);
                    Step("WINDOW", Lang.T("แบบจอ", "Window"), () => ScreenSettings.WindowWords, by => ScreenSettings.FlipWindow());
                    Step("RESOLUTION", Lang.T("ความละเอียด", "Resolution"), () => ScreenSettings.SizeWords, ScreenSettings.StepSize);
                    Step("FRAME RATE", Lang.T("เฟรมเรต", "Frame rate"), () => ScreenSettings.FrameWords, ScreenSettings.StepFrames);
                    Line("BACK", Lang.T("กลับ", "Back"), null, () => game.ClosePanel()); break;
                case Screen.Settings:
                    Heading(Lang.T("ตั้งค่า", "Settings")); Rows(262, 60, 32);
                    Choice("LANGUAGE", "ภาษา / Language", "ui_toggle", () => Lang.T("ไทย", "English"), () => game.SetLanguage(!Lang.English));
                    Line("CONTROLS", Lang.T("ปุ่มควบคุม", "Controls"), "ui_press", () => game.OpenControls());
                    Line("DISPLAY", Lang.T("จอภาพ", "Display"), "ui_press", () => game.OpenDisplay());
                    Switch("MICROPHONE", Lang.T("ไมโครโฟน", "Microphone"), () => game.microphone.Wanted, () => game.microphone.Toggle()); Ear(rows[3].y);
                    Slide("MIC SENSITIVITY", Lang.T("ความไวไมโครโฟน", "Microphone sensitivity"), .25f, 4, () => game.microphone.sensitivity, v => game.SetMicSensitivity(v));
                    Slide("MASTER VOLUME", Lang.T("เสียงทั้งหมด", "Master volume"), 0, 1, () => game.MasterVolume, v => game.SetVolume(v));
                    Slide("SFX", Lang.T("เสียงเอฟเฟกต์", "Effects"), 0, 1, () => audio.sfxVolume, v => audio.SetBusVolumes(v, audio.ambienceVolume, audio.ghostVolume));
                    Slide("AMBIENCE", Lang.T("เสียงบรรยากาศ", "Ambience and music"), 0, 1, () => audio.ambienceVolume, v => audio.SetBusVolumes(audio.sfxVolume, v, audio.ghostVolume));
                    Slide("GHOST", Lang.T("เสียงผี", "Ghost"), 0, 1, () => audio.ghostVolume, v => audio.SetBusVolumes(audio.sfxVolume, audio.ambienceVolume, v));
                    Slide("MOUSE SENSITIVITY", Lang.T("ความไวเมาส์", "Mouse sensitivity"), .03f, .3f, () => game.player.sensitivity, v => game.SetMouseSensitivity(v));
                    Switch("REDUCED FLASHING", Lang.T("ลดแสงกะพริบ", "Reduce flashing"), () => game.ReducedFlashing, () => game.SetReducedFlashing(!game.ReducedFlashing));
                    Line("BACK", Lang.T("กลับ", "Back"), null, () => game.ClosePanel()); break;
                case Screen.Credits:
                    var logo = TitleScreen.Box(root, "AFTER HOURS", new Rect(Left, 96, 620, 620 * 182f / 1162f)).gameObject.AddComponent<RawImage>(); logo.texture = Resources.Load<Texture2D>("Title/Logo"); logo.color = Ink; logo.raycastTarget = false;
                    TitleScreen.Words(root, "Last words", new Rect(Left, 262, 1600, 80), 46, Ink, Lang.T("คุณไม่เคยปลอดภัยเลย", "You were never safe"), UiFonts.Heavy);
                    var body = TitleScreen.Words(root, "Credits", new Rect(Left, 372, 1700, 380), 27, Quiet, Lang.T("สร้างโดย Chatchawal Labkim\n\nตัวละคร อุบัติเหตุ และเรื่องเหนือธรรมชาติทั้งหมดแต่งขึ้น\nเสียงจากคลังเสียงเสรี CC0\nฟอนต์นกฮูกและค้างคาว โดย iannnnn จาก f0nt.com\n", "Created by Chatchawal Labkim\n\nAll characters, accidents and supernatural events are invented\nSounds from free CC0 libraries\nOWL and BAT fonts by iannnnn, f0nt.com\n") + "Walking motion: mocap.cs.cmu.edu, created with funding from NSF EIA-0196217\n\n" + Lang.T("ขอบคุณที่เล่น", "Thank you for playing"), UiFonts.Plain);
                    body.alignment = TextAnchor.UpperLeft; body.lineSpacing = 1.15f; Rows(806, 78, 36);
                    Line("PLAY AGAIN", Lang.T("เล่นอีกครั้ง", "Play again"), "ui_start", () => game.NewRun()); Line("TITLE", Lang.T("กลับหน้าแรก", "Back to title"), "ui_press", () => game.ToTitle()); break;
            }
            Refresh(); Choose(start, true);
        }

        // ---------------------------------------------------------------- lines
        void Heading(string word) => TitleScreen.Words(root, "Heading", new Rect(Left, 84, 1600, 130), 108, Ink, word, UiFonts.Display);
        void Small(string words, float y) => TitleScreen.Words(root, "Small print", new Rect(Left + 6, y, 1500, 40), 22, Quiet, words, UiFonts.Plain);
        void Rows(float from, float apart, int letters) { next = from; step = apart; size = letters; }
        float next;
        Row Add(string name, string words)
        {
            var row = new Row { name = name, y = next }; next += step; int i = rows.Count; rows.Add(row);
            var hit = TitleScreen.Solid(root, name, new Rect(Left, row.y, game.InSettings ? 1040 : 640, step - 8), Color.clear); hit.raycastTarget = true;
            row.button = hit.gameObject.AddComponent<Button>(); row.button.transition = Selectable.Transition.None;
            row.button.onClick.AddListener(() => { if (row.press == null) return; if (row.cue != null) game.audioDirector.PlayUI(row.cue); row.press(); if (IsOpen) Refresh(); });
            On(hit.gameObject, EventTriggerType.PointerEnter, _ => { if (row.button.interactable) Choose(i); }); On(hit.gameObject, EventTriggerType.Select, _ => Choose(i));
            row.label = TitleScreen.Words(hit.transform, "Label", new Rect(6, 0, ValueX - 60, step - 8), (int)size, Quiet, words, UiFonts.Heavy); return row;
        }
        Button Line(string name, string words, string cue, Action act) { var r = Add(name, words); r.cue = cue; r.press = act; return r.button; }
        void Switch(string name, string words, Func<bool> on, Action flip)
        {
            Step(name, words, () => on() ? Lang.T("เปิด", "On") : Lang.T("ปิด", "Off"), by => flip());
        }
        // One of a few values: a press or right goes to the next, left to the one before.
        void Step(string name, string words, Func<string> says, Action<int> go)
        {
            var r = Choice(name, words, "ui_toggle", says, () => go(1));
            On(r.button.gameObject, EventTriggerType.Move, e => { var d = ((AxisEventData)e).moveDir; if (d == MoveDirection.Right) r.button.onClick.Invoke(); else if (d == MoveDirection.Left) { game.audioDirector.PlayUI(r.cue); go(-1); Refresh(); } });
        }
        Row Choice(string name, string words, string cue, Func<string> says, Action press)
        {
            var r = Add(name, words); r.cue = cue; r.press = press; r.says = says;
            r.value = TitleScreen.Words(r.button.transform, "Value", new Rect(ValueX, 0, 290, step - 8), (int)size, Quiet, "", UiFonts.Heavy); return r;
        }
        // A key is waited for: the next one pressed is taken, Esc or a click leaves things as they were. Meanwhile keys must not move the menu.
        void Ask(Act a) { asked = a; askedAt = Time.frameCount; Keys.Listening = true; if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false; }
        void StopAsking() { if (asked == null) return; asked = null; Keys.Listening = false; if (IsOpen) Refresh(); }   // WaitForKey lets the menu have the keys again once they are up
        void WaitForKey()
        {
            var k = Keyboard.current; var events = EventSystem.current; if (k == null) { StopAsking(); return; }
            if (asked == null) { if (events != null && !events.sendNavigationEvents && !k.anyKey.isPressed) events.sendNavigationEvents = true; return; }
            if (Time.frameCount <= askedAt) return;
            if (k.escapeKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) { game.audioDirector.PlayUI("ui_back"); StopAsking(); return; }
            foreach (var key in k.allKeys)
                if (key != null && key.wasPressedThisFrame && Keys.Allowed(key.keyCode)) { Keys.Set(asked.Value, key.keyCode); game.audioDirector.PlayUI("ui_toggle"); StopAsking(); return; }
        }
        void Slide(string name, string words, float min, float max, Func<float> get, Action<float> set)
        {
            var r = Add(name, words); r.min = min; r.max = max; r.get = get; r.set = set; r.says = () => Mathf.RoundToInt(Where(r) * 100).ToString(); float h = step - 8;
            var area = TitleScreen.Solid(r.button.transform, "Track", new Rect(ValueX - 16, 0, Track + 32, h), Color.clear); area.raycastTarget = true;
            TitleScreen.Solid(area.transform, "Rail", new Rect(16, h / 2 - 1, Track, 2), Rail); r.fill = TitleScreen.Solid(area.transform, "Fill", new Rect(16, h / 2 - 1.5f, 0, 3), Ink).rectTransform;
            r.knob = TitleScreen.Solid(area.transform, "Knob", new Rect(16, h / 2 - 12, 5, 24), Ink).rectTransform;
            r.value = TitleScreen.Words(r.button.transform, "Value", new Rect(ValueX + Track + 36, 0, 90, h), (int)size - 4, Quiet, "", UiFonts.Plain);
            void Follow(BaseEventData e)
            {
                var p = (PointerEventData)e; if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area.rectTransform, p.position, p.pressEventCamera, out var at)) Move(r, (at.x - 16) / Track);
            }
            On(area.gameObject, EventTriggerType.PointerDown, e => { Choose(rows.IndexOf(r)); Follow(e); }); On(area.gameObject, EventTriggerType.Drag, Follow);
            On(r.button.gameObject, EventTriggerType.Move, e => { var d = ((AxisEventData)e).moveDir; if (d == MoveDirection.Left || d == MoveDirection.Right) Move(r, Where(r) + (d == MoveDirection.Left ? -.05f : .05f)); });
        }
        static float Where(Row r) => Mathf.InverseLerp(r.min, r.max, r.get());
        // One tick of the dial for every twentieth of the way.
        void Move(Row r, float to)
        {
            int before = Mathf.RoundToInt(Where(r) * 20); r.set(Mathf.Lerp(r.min, r.max, Mathf.Clamp01(to))); if (Mathf.RoundToInt(Where(r) * 20) != before) game.audioDirector.PlayUI("ui_slide"); Refresh();
        }
        // Beside the microphone's switch: what it hears, how loud, and the line from which he hears it too.
        void Ear(float y)
        {
            ear = TitleScreen.Words(root, "Mic status", new Rect(860, y - 8, 1000, 40), 24, Quiet, "", UiFonts.Plain);
            var track = TitleScreen.Solid(root, "Mic track", new Rect(860, y + 42, 420, 6), Rail); voice = TitleScreen.Solid(track.transform, "Mic level", new Rect(0, 0, 0, 6), Ink); limit = TitleScreen.Solid(track.transform, "Mic limit", new Rect(0, -5, 2, 16), Loud);
        }
        static void On(GameObject o, EventTriggerType type, Action<BaseEventData> does)
        {
            var t = o.GetComponent<EventTrigger>(); if (t == null) t = o.AddComponent<EventTrigger>(); var e = new EventTrigger.Entry { eventID = type }; e.callback.AddListener(d => does(d)); t.triggers.Add(e);
        }

        void Refresh() { foreach (var r in rows) if (r.says != null) r.value.text = r.says(); }
        void Choose(int i, bool silent = false)
        {
            if (i != chosen && !silent) game.audioDirector.PlayUI("ui_move"); chosen = i;
            var events = EventSystem.current; if (events != null && events.currentSelectedGameObject != rows[i].button.gameObject && !events.alreadySelecting) events.SetSelectedGameObject(rows[i].button.gameObject);
        }
        void Update()
        {
            if (!IsOpen || rows.Count == 0) return; WaitForKey();
            float ease = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
            // Clicking beside the menu must not lose the choice for the keyboard.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null) Choose(chosen, true);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i]; bool on = i == chosen; r.label.color = Color.Lerp(r.label.color, !r.button.interactable ? Off : on ? Ink : Quiet, ease); if (r.value != null) r.value.color = r.label.color;
                var at = r.label.rectTransform; at.anchoredPosition = new Vector2(Mathf.Lerp(at.anchoredPosition.x, on ? 48 : 6, ease), 0);
                if (r.get == null) continue;
                float w = Where(r) * Track; r.fill.sizeDelta = new Vector2(w, 3); r.knob.anchoredPosition = new Vector2(16 + w - 2.5f, r.knob.anchoredPosition.y); r.fill.GetComponent<Image>().color = r.knob.GetComponent<Image>().color = r.label.color;
            }
            rule.rectTransform.anchoredPosition = new Vector2(Left + 6, -(rows[chosen].y + (step - 8) * .5f + 1));
            if (ear == null) return;
            var mic = game.microphone; bool open = mic.Enabled; voice.transform.parent.gameObject.SetActive(open);
            ear.text = mic.Wanted ? mic.Status : Lang.T("ปิดอยู่ เขาไม่ได้ยินเสียงจริงของคุณ", "Off. He cannot hear your real voice"); ear.color = mic.Loud ? Loud : Quiet;
            if (open) { voice.rectTransform.sizeDelta = new Vector2(420 * CampaignHUD.Loudness(mic.Level), 6); voice.color = mic.Loud ? Loud : Ink; limit.rectTransform.anchoredPosition = new Vector2(420 * CampaignHUD.Loudness(mic.Threshold), 5); }
        }
    }
}
