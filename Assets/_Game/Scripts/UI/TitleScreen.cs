using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AfterHours
{
    // The title: the owner's lettering and a short menu over a photograph of the game itself, the exit corridor of floor 2 at night.
    // There are two pictures from the same spot (Resources/Title, taken by TitlePicture.Make): the empty corridor, and the same with him
    // under the exit sign. Now and then he is there. Runs on unscaled time: the game stands still behind it.
    public sealed class TitleScreen : MonoBehaviour
    {
        const float Alone = 7, There = 11, Round = 31;   // seconds: empty corridor, then him until There + Alone, then empty again
        static readonly Color Ink = new Color(.90f, .91f, .88f), Quiet = new Color(.62f, .65f, .62f), Off = new Color(.62f, .65f, .62f, .38f);

        CampaignDirector game; RectTransform frame, root, picture, menu; RawImage him; Image dip;
        readonly ThaiText[] words = new ThaiText[4]; readonly Button[] items = new Button[4]; Image rule; ThaiText small;
        float opened, shownHim; int chosen;

        public bool IsOpen => root != null;
        public float Presence => shownHim;
        // Behind the settings the photograph stays and the words go.
        public bool MenuShown { get => IsOpen && menu.gameObject.activeSelf; set { if (!IsOpen || menu.gameObject.activeSelf == value) return; menu.gameObject.SetActive(value); if (value) Choose(chosen, true); } }
        public void Init(CampaignDirector director, RectTransform canvasFrame) { game = director; frame = canvasFrame; }
        void OnDestroy() => Close();
        public void Close() { if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); } root = null; }
        // For the check: jump to a moment of the round.
        public void Skip(float seconds) { opened = Time.unscaledTime - seconds; shownHim = Wanted(seconds) ? 1 : 0; }

        public void Open()
        {
            if (IsOpen) { Refresh(); return; }
            opened = Time.unscaledTime; shownHim = 0; chosen = game.HasCheckpoint ? 1 : 0;
            root = Box(frame, "Title screen", new Rect(0, 0, 1920, 1080)); Solid(root, "Backdrop", new Rect(-2000, -1000, 5920, 3080), Color.black).raycastTarget = true;
            picture = Box(root, "Corridor", new Rect(0, 0, 1920, 1080)); picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(.5f, .5f); picture.anchoredPosition = Vector2.zero;
            Photo("Corridor at night", "Night"); him = Photo("Him", "Night_Him");
            dip = Solid(root, "Tube dips", new Rect(-2000, -1000, 5920, 3080), Color.clear);
            menu = Box(root, "Menu", new Rect(0, 0, 1920, 1080));
            var logo = Box(menu, "AFTER HOURS", new Rect(112, 132, 800, 800 * 182f / 1162f)).gameObject.AddComponent<RawImage>(); logo.texture = Load("Logo"); logo.color = Ink; logo.raycastTarget = false;
            rule = Solid(menu, "Chosen", new Rect(112, 0, 30, 3), Ink);
            Item(0, "NEW GAME", "ui_start", () => game.BeginNew()); Item(1, "CONTINUE FROM CHECKPOINT", "ui_press", () => game.Continue());
            Item(2, "SETTINGS", "ui_press", () => game.OpenSettings()); Item(3, "QUIT", "ui_back", () => game.Quit());
            items[1].interactable = game.HasCheckpoint;
            small = Words(menu, "Warning", new Rect(118, 938, 900, 70), 22, Quiet, "", UiFonts.Plain); small.lineSpacing = 1.15f;
            Refresh(); Choose(chosen, true);
        }
        void Refresh()
        {
            string[] text = { Lang.T("เริ่มเกมใหม่", "New game"), Lang.T("เล่นต่อจากจุดบันทึก", "Continue from checkpoint"), Lang.T("ตั้งค่า", "Settings"), Lang.T("ออกจากเกม", "Quit") };
            small.text = Lang.T("เรื่องและตัวละครทั้งหมดแต่งขึ้น มีเสียงดังกะทันหันและภาพความตาย\nถ้าเปิดไมโครโฟนในหน้าตั้งค่า เขาจะได้ยินเสียงจริงของคุณ", "The story and everyone in it are invented. There are sudden loud noises and images of death.\nSwitch the microphone on in the settings and he will hear your real voice.");
            for (int i = 0; i < 4; i++) words[i].text = text[i];
        }
        static Rect At(int i) => new Rect(112, 452 + i * 78, 560, 66);
        void Item(int i, string name, string cue, UnityEngine.Events.UnityAction act)
        {
            var hit = Solid(menu, name, At(i), Color.clear); hit.raycastTarget = true; var b = items[i] = hit.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { game.audioDirector.PlayUI(cue); act(); });
            // The pointer and the keyboard move the same choice, so that only one line is ever marked.
            var events = hit.gameObject.AddComponent<EventTrigger>(); void On(EventTriggerType type, System.Action does) { var e = new EventTrigger.Entry { eventID = type }; e.callback.AddListener(_ => does()); events.triggers.Add(e); }
            On(EventTriggerType.PointerEnter, () => { if (items[i].interactable) Choose(i); }); On(EventTriggerType.Select, () => Choose(i));
            words[i] = Words(hit.transform, "Label " + i, new Rect(0, 0, 560, 66), 36, Quiet, "", UiFonts.Heavy);
        }
        void Choose(int i, bool silent = false)
        {
            if (i != chosen && !silent) game.audioDirector.PlayUI("ui_move"); chosen = i;
            var events = EventSystem.current; if (events != null && events.currentSelectedGameObject != items[i].gameObject && !events.alreadySelecting) events.SetSelectedGameObject(items[i].gameObject);
        }

        static bool Wanted(float t) { t %= Round; return t > Alone && t < Alone + There; }
        void Update()
        {
            if (!IsOpen) return;
            float t = Time.unscaledTime - opened, dt = Time.unscaledDeltaTime;
            // Fills any shape of screen, and is never quite still, as if somebody held the camera.
            var full = ((RectTransform)frame.parent).rect.size; float fill = Mathf.Max(1, full.x / 1920, full.y / 1080) * 1.03f;
            picture.localScale = new Vector3(fill, fill, 1); picture.anchoredPosition = new Vector2(Mathf.Sin(t * .23f) * 9 + Mathf.Sin(t * .61f) * 2, Mathf.Sin(t * .31f + 1) * 6);
            // With reduced flashing he simply is there after a while; otherwise the tube dips and he is.
            bool want = Wanted(t); float left = Mathf.Abs((want ? 1 : 0) - shownHim);
            if (game.ReducedFlashing) { shownHim = Mathf.MoveTowards(shownHim, want ? 1 : 0, dt / 2.4f); dip.color = Color.clear; }
            else { shownHim = Mathf.MoveTowards(shownHim, want ? 1 : 0, dt / .22f); dip.color = new Color(0, 0, 0, left > 0 ? .7f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(left)) : 0); }
            him.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, shownHim)); him.enabled = shownHim > 0;
            if (!MenuShown) return;
            // Clicking beside the menu must not lose the choice for the keyboard.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null) Choose(chosen, true);
            for (int i = 0; i < 4; i++)
            {
                bool on = i == chosen; words[i].color = Color.Lerp(words[i].color, !items[i].interactable ? Off : on ? Ink : Quiet, 1 - Mathf.Exp(-14 * dt));
                var r = words[i].rectTransform; r.anchoredPosition = new Vector2(Mathf.Lerp(r.anchoredPosition.x, on ? 48 : 6, 1 - Mathf.Exp(-14 * dt)), 0);
            }
            var a = At(chosen); rule.rectTransform.anchoredPosition = new Vector2(118, -(a.y + a.height * .5f + 1));
        }

        RawImage Photo(string name, string file)
        {
            var r = Box(picture, name, new Rect(0, 0, 1920, 1080)); var i = r.gameObject.AddComponent<RawImage>(); i.texture = Load(file); i.raycastTarget = false; return i;
        }
        Texture2D Load(string file) { var t = Resources.Load<Texture2D>("Title/" + file); if (t == null) Debug.LogError("Missing title picture " + file, this); return t; }
        // Shared with MenuScreen.
        internal static ThaiText Words(Transform parent, string name, Rect at, int size, Color colour, string body, Font font)
        {
            var t = Box(parent, name, at).gameObject.AddComponent<ThaiText>(); t.font = font; t.fontSize = size; t.color = colour; t.alignment = TextAnchor.MiddleLeft; t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false; t.text = body; return t;
        }
        internal static RectTransform Box(Transform parent, string name, Rect at)
        {
            var o = new GameObject(name, typeof(RectTransform)); o.transform.SetParent(parent, false); var r = (RectTransform)o.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(at.x, -at.y); r.sizeDelta = at.size; return r;
        }
        internal static Image Solid(Transform parent, string name, Rect at, Color colour) { var i = Box(parent, name, at).gameObject.AddComponent<Image>(); i.color = colour; i.raycastTarget = false; return i; }
    }
}
