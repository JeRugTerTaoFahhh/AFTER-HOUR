using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Screen = AfterHours.CampaignDirector.Screen;

namespace AfterHours
{
    // Paused, settings, the inventory, caught and the credits: the same menu as on the title, a big word and plain lines over the darkened picture, no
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
        CampaignDirector game; RectTransform frame, root; Image rule, voice, limit; ThaiText ear; int chosen; float step, size; Screen shown;

        public bool IsOpen => root != null;
        public static bool Handles(Screen s) => s == Screen.Pause || s == Screen.Settings || s == Screen.Dead || s == Screen.Credits || s == Screen.Inventory;
        public void Init(CampaignDirector director, RectTransform canvasFrame) { game = director; frame = canvasFrame; }
        void OnDestroy() => Close();
        public void Close() { if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); } root = null; shown = Screen.Game; rows.Clear(); rule = voice = limit = null; ear = null; }

        public void Open(Screen screen)
        {
            if (IsOpen && shown == screen) { Refresh(); return; }
            int start = shown == Screen.Settings && screen == Screen.Pause ? 1 : 0;   // back from the settings: on the line that opened them
            Close(); shown = screen; root = TitleScreen.Box(frame, "Menu screen", new Rect(0, 0, 1920, 1080));
            float dark = screen == Screen.Credits ? 1 : screen == Screen.Dead ? .93f : screen == Screen.Settings && game.SettingsFrom == Screen.Title ? .74f : .84f;
            TitleScreen.Solid(root, "Backdrop", new Rect(-2000, -1000, 5920, 3080), new Color(.006f, .009f, .009f, dark)).raycastTarget = true;
            rule = TitleScreen.Solid(root, "Chosen", new Rect(Left, 0, 30, 3), Ink);
            var audio = game.audioDirector;
            switch (screen)
            {
                case Screen.Pause:
                    Heading("หยุดเกม"); Rows(452, 78, 36);
                    Line("RESUME", "เล่นต่อ", null, () => game.ClosePanel()); Line("SETTINGS", "ตั้งค่า", "ui_press", () => game.OpenSettings()); Line("TITLE", "กลับหน้าแรก", "ui_press", () => game.ToTitle());
                    Small("ความคืบหน้าหลังจุดบันทึกล่าสุดจะหายไปเมื่อกลับหน้าแรก", 962); break;
                case Screen.Dead:
                    Heading("เขาหาคุณเจอ"); Rows(452, 78, 36);
                    Line("RETRY", "เล่นต่อจากจุดบันทึก  [R]", "ui_press", () => game.RestartCheckpoint()).interactable = game.HasCheckpoint;
                    Line("NEW GAME", "เริ่มเกมใหม่", "ui_start", () => game.NewRun()); Line("TITLE", "กลับหน้าแรก", "ui_press", () => game.ToTitle()); if (!game.HasCheckpoint) start = 1; break;
                case Screen.Inventory:
                    Heading("ของที่มี"); var things = new List<string>(); foreach (var id in game.Inventory) things.Add(id == "phone" ? "โทรศัพท์" : id == "office_key" ? "กุญแจห้องภาควิชา" : id == "floor3_key" ? "กุญแจชั้น 3" : id);
                    Small(things.Count == 0 ? "ยังไม่มีอะไรติดตัว" : string.Join("      ", things), 214);
                    var papers = new List<CampaignDocument>(); if (game.documents != null) foreach (var d in game.documents) if (d != null && game.Collected.Contains(d.id)) papers.Add(d);
                    float apart = Mathf.Clamp(720f / (papers.Count + 1), 38, 60); Rows(290, apart, apart > 50 ? 30 : 24);
                    foreach (var d in papers) { var paper = d; Line(paper.id, paper.title, null, () => game.OpenJournal(paper)); }
                    Line("BACK", "กลับ", null, () => game.ClosePanel()); break;
                case Screen.Settings:
                    Heading("ตั้งค่า"); Rows(262, 64, 32);
                    Switch("MICROPHONE", "ไมโครโฟน", () => game.microphone.Wanted, () => game.microphone.Toggle()); Ear(rows[0].y);
                    Slide("MIC SENSITIVITY", "ความไวไมโครโฟน", .25f, 4, () => game.microphone.sensitivity, v => game.SetMicSensitivity(v));
                    Slide("MASTER VOLUME", "เสียงทั้งหมด", 0, 1, () => game.MasterVolume, v => game.SetVolume(v));
                    Slide("SFX", "เสียงเอฟเฟกต์", 0, 1, () => audio.sfxVolume, v => audio.SetBusVolumes(v, audio.ambienceVolume, audio.ghostVolume));
                    Slide("AMBIENCE", "เสียงบรรยากาศ", 0, 1, () => audio.ambienceVolume, v => audio.SetBusVolumes(audio.sfxVolume, v, audio.ghostVolume));
                    Slide("GHOST", "เสียงผี", 0, 1, () => audio.ghostVolume, v => audio.SetBusVolumes(audio.sfxVolume, audio.ambienceVolume, v));
                    Slide("MOUSE SENSITIVITY", "ความไวเมาส์", .03f, .3f, () => game.player.sensitivity, v => game.SetMouseSensitivity(v));
                    Switch("REDUCED FLASHING", "ลดแสงกะพริบ", () => game.ReducedFlashing, () => game.SetAccessibility(!game.ReducedFlashing, game.Subtitles));
                    Switch("SUBTITLES", "คำบรรยายเสียง", () => game.Subtitles, () => game.SetAccessibility(game.ReducedFlashing, !game.Subtitles));
                    Line("BACK", "กลับ", null, () => game.ClosePanel()); break;
                case Screen.Credits:
                    var logo = TitleScreen.Box(root, "AFTER HOURS", new Rect(Left, 96, 620, 620 * 182f / 1162f)).gameObject.AddComponent<RawImage>(); logo.texture = Resources.Load<Texture2D>("Title/Logo"); logo.color = Ink; logo.raycastTarget = false;
                    TitleScreen.Words(root, "Last words", new Rect(Left, 262, 1600, 80), 46, Ink, "คุณไม่เคยปลอดภัยเลย", UiFonts.Heavy);
                    var body = TitleScreen.Words(root, "Credits", new Rect(Left, 372, 1700, 380), 27, Quiet, "สร้างโดย Chatchawal Labkim\n\nตัวละคร อุบัติเหตุ และเรื่องเหนือธรรมชาติทั้งหมดแต่งขึ้น\nเสียงจากคลังเสียงเสรี CC0\nฟอนต์นกฮูกและค้างคาว โดย iannnnn จาก f0nt.com\nWalking motion: mocap.cs.cmu.edu, created with funding from NSF EIA-0196217\n\nขอบคุณที่เล่น", UiFonts.Plain);
                    body.alignment = TextAnchor.UpperLeft; body.lineSpacing = 1.15f; Rows(806, 78, 36);
                    Line("PLAY AGAIN", "เล่นอีกครั้ง", "ui_start", () => game.NewRun()); Line("TITLE", "กลับหน้าแรก", "ui_press", () => game.ToTitle()); break;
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
            var hit = TitleScreen.Solid(root, name, new Rect(Left, row.y, shown == Screen.Settings ? 1040 : 640, step - 8), Color.clear); hit.raycastTarget = true;
            row.button = hit.gameObject.AddComponent<Button>(); row.button.transition = Selectable.Transition.None;
            row.button.onClick.AddListener(() => { if (row.press == null) return; if (row.cue != null) game.audioDirector.PlayUI(row.cue); row.press(); if (IsOpen) Refresh(); });
            On(hit.gameObject, EventTriggerType.PointerEnter, _ => { if (row.button.interactable) Choose(i); }); On(hit.gameObject, EventTriggerType.Select, _ => Choose(i));
            row.label = TitleScreen.Words(hit.transform, "Label", new Rect(6, 0, ValueX - 60, step - 8), (int)size, Quiet, words, UiFonts.Heavy); return row;
        }
        Button Line(string name, string words, string cue, Action act) { var r = Add(name, words); r.cue = cue; r.press = act; return r.button; }
        void Switch(string name, string words, Func<bool> on, Action flip)
        {
            var r = Add(name, words); r.cue = "ui_toggle"; r.press = flip; r.says = () => on() ? "เปิด" : "ปิด";
            r.value = TitleScreen.Words(r.button.transform, "Value", new Rect(ValueX, 0, 200, step - 8), (int)size, Quiet, "", UiFonts.Heavy);
            On(r.button.gameObject, EventTriggerType.Move, e => { var d = ((AxisEventData)e).moveDir; if (d == MoveDirection.Left || d == MoveDirection.Right) r.button.onClick.Invoke(); });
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
            if (!IsOpen || rows.Count == 0) return;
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
            ear.text = mic.Wanted ? mic.Status : "ปิดอยู่ เขาไม่ได้ยินเสียงจริงของคุณ  (กด V ค้างในเกมคือส่งเสียงดัง)"; ear.color = mic.Loud ? Loud : Quiet;
            if (open) { voice.rectTransform.sizeDelta = new Vector2(420 * CampaignHUD.Loudness(mic.Level), 6); voice.color = mic.Loud ? Loud : Ink; limit.rectTransform.anchoredPosition = new Vector2(420 * CampaignHUD.Loudness(mic.Threshold), 5); }
        }
    }
}
