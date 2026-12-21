using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AfterHours.Editor
{
    // The title screen's photographs, taken in the game with its own night lighting (nothing is added or brightened).
    //   TitlePicture.Make (-quit): the exit corridor of floor 2, empty and with him → Resources/Title/Night.jpg, Night_Him.jpg.
    //     Run it again after the corridor there has changed.
    //   TitlePicture.CheckBatch (WITHOUT -quit): plays the title and photographs it → Logs/Title_*.png, Logs/TitleCheck.txt. Starts no game.
    // The lettering (Logo.png) is the owner's picture, cut out by ArtSource/Blender/title_logo.py.
    public static class TitlePicture
    {
        const string Scene = "Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity", Folder = "Assets/_Game/Resources/Title/";
        public static void Make()
        {
            Directory.CreateDirectory(Folder); Take(false, Folder + "Night.jpg"); Take(true, Folder + "Night_Him.jpg");
            // They are laid over each other: apart from him they must be one picture. He stands in the right quarter.
            Texture2D a = new Texture2D(2, 2), b = new Texture2D(2, 2); a.LoadImage(File.ReadAllBytes(Folder + "Night.jpg")); b.LoadImage(File.ReadAllBytes(Folder + "Night_Him.jpg")); int off = 0, all = 0;
            for (int x = 4; x < 1500; x += 12) for (int y = 4; y < 1080; y += 12) { all++; Color p = a.GetPixel(x, y), q = b.GetPixel(x, y); if (Mathf.Max(Mathf.Abs(p.r - q.r), Mathf.Abs(p.g - q.g), Mathf.Abs(p.b - q.b)) > .06f) off++; }
            Debug.Log($"TITLE PICTURES differ beside him in {off} of {all} places"); if (off > all / 200) throw new Exception($"The two title pictures do not match ({off} of {all})");
        }
        // The scene is opened afresh for each picture: when he came into view between two pictures, the materials of walls and tubes got mixed up.
        static void Take(bool withHim, string path)
        {
            EditorSceneManager.OpenScene(Scene); var game = Object.FindAnyObjectByType<CampaignDirector>(); var cam = game.player.view; float y = BuildingLayout.Y(2);
            foreach (var r in cam.GetComponentsInChildren<Renderer>()) r.enabled = false;
            game.player.flashlight.enabled = false; cam.transform.SetParent(null); cam.nearClipPlane = .03f; cam.fieldOfView = 50;
            cam.transform.SetPositionAndRotation(new Vector3(29.5f, y + 1.25f, .75f), Quaternion.Euler(0, 64, 0));
            // This side of the last tube, so that he is a shape against the green wall and not a lit figure.
            game.sightingFigure.SetActive(withHim); game.sightingFigure.transform.SetPositionAndRotation(new Vector3(40.4f, y, 1.15f), Quaternion.Euler(0, 258, 0));
            Photograph(cam, "Logs/Title_warm_up.jpg"); Photograph(cam, path);   // the first picture only loads the textures
        }
        static void Photograph(Camera cam, string path)
        {
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; bool was = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            cam.targetTexture = rt; cam.Render(); Save(rt, path); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); ShaderUtil.allowAsyncCompilation = was;
        }
        static void Save(RenderTexture rt, string path)
        {
            RenderTexture.active = rt; var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply();
            File.WriteAllBytes(path, path.EndsWith(".jpg") ? t.EncodeToJPG(95) : t.EncodeToPNG()); RenderTexture.active = null; Object.DestroyImmediate(t);
        }

        // ---------------------------------------------------------------- the check
        const string Flag = "AfterHours.TitleCheck", Log = "Logs/TitleCheck.txt";
        public static void CheckBatch() { EditorSceneManager.OpenScene(Scene); File.WriteAllText(Log, ""); SessionState.SetBool(Flag, true); EditorApplication.EnterPlaymode(); }
        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (!SessionState.GetBool(Flag, false)) return;
                if (s == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += () => CampaignDirector.Instance.StartCoroutine(Guard());
                if (s == PlayModeStateChange.EnteredEditMode) { SessionState.EraseBool(Flag); if (Application.isBatchMode) EditorApplication.Exit(File.ReadAllText(Log).Contains("TITLE PASS") ? 0 : 1); }
            };
        }
        static void Note(string s) => File.AppendAllText(Log, s + "\n");
        static void Must(bool ok, string what) { Note((ok ? "ok    " : "FAIL  ") + what); if (!ok) throw new Exception(what); }
        static IEnumerator Guard()
        {
            // The player's own language and keys are put back whatever happens.
            string keys = Keys.Kept; bool english = Lang.English; var run = Run();
            while (true) { bool more; try { more = run.MoveNext(); } catch (Exception e) { Note("STOP " + e.Message); break; } if (!more) break; yield return run.Current; }
            Keys.Listening = false; Keys.Kept = keys; Lang.English = english; PlayerPrefs.Save(); EditorApplication.ExitPlaymode();
        }
        static IEnumerator Run()
        {
            var game = CampaignDirector.Instance; CampaignDirector.KeepSave = true; var hud = game.hud; Keys.Reset(); game.SetLanguage(false); yield return Wait(1);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var board = InputSystem.AddDevice<Keyboard>(); board.MakeCurrent();
            var title = hud.GetComponent<TitleScreen>(); Must(game.CurrentScreen == CampaignDirector.Screen.Title && title != null && title.IsOpen, "the game opens on the title"); var sound = game.audioDirector; yield return Wait(1); Must(sound.Music == "music_title" && sound.MusicSounding, "the title has its music");
            foreach (var i in hud.GetComponentsInChildren<RawImage>()) if (i.transform.IsChildOf(Root(hud))) Must(i.texture != null, i.name + " has its picture");
            foreach (var t in hud.GetComponentsInChildren<Text>()) if (t.transform.IsChildOf(Root(hud))) Must(t.preferredWidth <= t.rectTransform.rect.width, $"\"{t.name}\" fits ({t.preferredWidth:F0} of {t.rectTransform.rect.width:F0})");
            string[] names = { "NEW GAME", "CONTINUE FROM CHECKPOINT", "SETTINGS", "QUIT" };
            for (int i = 0; i < 4; i++) Must(Under(hud, new Vector2(300, 485 + i * 78)).name == names[i], "the pointer reaches " + names[i]);
            Must(Under(hud, new Vector2(300, 563)).GetComponent<Button>().interactable == game.HasCheckpoint, "CONTINUE can be chosen only with a checkpoint");
            Must(title.Presence == 0, "the corridor is empty at first"); Hover(hud, new Vector2(300, 485)); yield return Wait(.6f); Shoot(hud, "Title_1_empty");
            title.Skip(10); yield return Wait(.3f); Must(title.Presence == 1, "after a while he is there"); Hover(hud, new Vector2(300, 719)); yield return Wait(.6f); Shoot(hud, "Title_2_him");
            title.Skip(20); yield return Wait(.3f); Must(title.Presence == 0, "and gone again");
            // The settings, opened from the title: the photograph stays, the microphone is switched there, a slider follows the pointer.
            Click(hud, new Vector2(300, 641)); yield return Wait(.6f); Must(game.CurrentScreen == CampaignDirector.Screen.Settings && title.IsOpen && !title.MenuShown, "the settings open over the photograph"); Must(sound.Music == "music_title" && sound.MusicSounding, "the music plays on behind them"); Fits(hud, "settings");
            bool wanted = game.microphone.Wanted; int kept = PlayerPrefs.GetInt("AH_Mic", 0); Click(hud, Line(3)); yield return Wait(.3f); Must(game.microphone.Wanted != wanted, "the microphone is switched in the settings"); Shoot(hud, "Title_3_settings");
            Click(hud, Line(3)); yield return Wait(.2f); Must(game.microphone.Wanted == wanted, "and back"); PlayerPrefs.SetInt("AH_Mic", kept);
            float loud = game.MasterVolume; Press(hud, new Vector2(112 + 560 + 105, Line(5).y)); yield return Wait(.2f); Must(Mathf.Abs(game.MasterVolume - .25f) < .02f, "the volume slider follows the pointer (" + game.MasterVolume.ToString("F2") + ")"); game.SetVolume(loud);
            // The keys: one is changed by pressing it, a key in use changes places, Esc leaves things as they were, reset brings the old ones back.
            Click(hud, Line(1)); yield return Wait(.6f); Must(game.CurrentScreen == CampaignDirector.Screen.Controls && title.IsOpen && !title.MenuShown && sound.Music == "music_title", "the keys have a page of their own"); Fits(hud, "controls"); Shoot(hud, "Title_10_controls");
            Click(hud, KeyLine(Act.Interact)); yield return Wait(.2f); Must(Keys.Listening, "a key is waited for"); Shoot(hud, "Title_11_waiting"); yield return Tap(board, Key.G); Must(!Keys.Listening && Keys.Of(Act.Interact) == Key.G, "the key pressed is taken");
            Click(hud, KeyLine(Act.Torch)); yield return Wait(.2f); yield return Tap(board, Key.G); Must(Keys.Of(Act.Torch) == Key.G && Keys.Of(Act.Interact) == Key.F, "two keys change places"); Must(EventSystem.current.sendNavigationEvents, "the menu has its keys back");
            Click(hud, KeyLine(Act.Run)); yield return Wait(.2f); yield return Tap(board, Key.Escape); Must(!Keys.Listening && Keys.Of(Act.Run) == Key.LeftShift && game.CurrentScreen == CampaignDirector.Screen.Controls, "Esc leaves the key as it was, and the page open");
            string memory = Keys.Kept; Keys.Kept = memory; Must(Keys.Of(Act.Torch) == Key.G, "the keys are remembered"); Keys.Kept = "W,W,rubbish"; Must(Keys.Of(Act.Forward) == Key.W && Keys.Of(Act.Noise) == Key.V, "a broken memory gives the first keys");
            Keys.Set(Act.Crouch, Key.C); Click(hud, KeyLine((Act)Keys.Count)); yield return Wait(.2f); Must(Keys.Of(Act.Crouch) == Key.LeftCtrl, "reset brings the first keys back");
            yield return Tap(board, Key.Escape); yield return Wait(.3f); Must(game.CurrentScreen == CampaignDirector.Screen.Settings, "Esc leads back to the settings");
            // English and back, on every page.
            Click(hud, Line(0)); yield return Wait(.6f); Must(Lang.English, "the language is switched in the settings"); English(hud, "settings"); Fits(hud, "settings in English"); Shoot(hud, "Title_12_settings_en");
            Click(hud, Line(1)); yield return Wait(.6f); English(hud, "controls"); Fits(hud, "controls in English"); Shoot(hud, "Title_13_controls_en"); game.ClosePanel(); yield return Wait(.3f); game.ClosePanel(); yield return Wait(.6f); English(hud, "title"); Shoot(hud, "Title_14_title_en");
            foreach (var t in hud.GetComponentsInChildren<Text>()) if (t.transform.IsChildOf(Root(hud))) Must(t.preferredWidth <= t.rectTransform.rect.width, $"\"{t.name}\" fits in English ({t.preferredWidth:F0} of {t.rectTransform.rect.width:F0})");
            game.OpenSettings(); yield return Wait(.3f); Click(hud, Line(0)); yield return Wait(.4f); Must(!Lang.English, "and back to Thai");
            // The screen: both ways through the frame rates and back, window and full screen (nothing is applied in the Editor).
            int rate = PlayerPrefs.GetInt("AH_Frames", 0), window = PlayerPrefs.GetInt("AH_Window", 0); PlayerPrefs.SetInt("AH_Frames", 0); PlayerPrefs.SetInt("AH_Window", 0);
            Click(hud, Line(2)); yield return Wait(.6f); Must(game.CurrentScreen == CampaignDirector.Screen.Display, "the screen has a page of its own"); Fits(hud, "display"); Shoot(hud, "Title_19_display");
            foreach (int want in new[] { 30, 60, 120, -1, 0 }) { Click(hud, DisplayLine(2)); yield return null; Must(PlayerPrefs.GetInt("AH_Frames", 0) == want, "frame rate " + want + " (" + ScreenSettings.FrameWords + ")"); }
            Click(hud, DisplayLine(0)); yield return Wait(.2f); Must(PlayerPrefs.GetInt("AH_Window", 0) == 1, "a window"); Click(hud, DisplayLine(1)); yield return Wait(.2f); game.SetLanguage(true); yield return Wait(.4f); English(hud, "display"); Fits(hud, "display in English"); Shoot(hud, "Title_20_display_en"); game.SetLanguage(false); yield return Wait(.3f);
            Click(hud, DisplayLine(0)); yield return Wait(.2f); PlayerPrefs.SetInt("AH_Frames", rate); PlayerPrefs.SetInt("AH_Window", window); Click(hud, DisplayLine(3)); yield return Wait(.4f); Must(game.CurrentScreen == CampaignDirector.Screen.Settings, "back leads to the settings");
            Click(hud, Line(11)); yield return Wait(.3f); Must(game.CurrentScreen == CampaignDirector.Screen.Title && title.MenuShown, "back leads to the title");
            // The same from the pause menu.
            game.SetScreen(CampaignDirector.Screen.Pause); yield return Wait(.6f); Must(sound.Music == "", "no music in the game"); Must(!title.IsOpen && Under(hud, new Vector2(300, 563)).name == "SETTINGS", "the pause menu has the settings"); Fits(hud, "pause"); Shoot(hud, "Title_4_pause");
            Click(hud, new Vector2(300, 563)); yield return Wait(.6f); Must(game.CurrentScreen == CampaignDirector.Screen.Settings && !title.IsOpen, "they open from there"); Must(sound.Music == "", "nor in the settings opened from it"); Shoot(hud, "Title_5_settings_in_game");
            game.ClosePanel(); yield return Wait(.3f); Must(game.CurrentScreen == CampaignDirector.Screen.Pause, "and lead back to it");
            game.Inventory.UnionWith(new[] { "phone", "office_key", "floor3_key" }); foreach (var d in game.documents) if (d != null) game.Collected.Add(d.id);
            foreach (var (screen, name) in new[] { (CampaignDirector.Screen.Inventory, "Title_6_inventory"), (CampaignDirector.Screen.Dead, "Title_7_caught"), (CampaignDirector.Screen.Credits, "Title_8_credits") }) { game.SetScreen(screen); yield return Wait(.6f); Fits(hud, name); Shoot(hud, name); }
            game.SetLanguage(true); foreach (var (screen, name) in new[] { (CampaignDirector.Screen.Pause, "Title_15_pause_en"), (CampaignDirector.Screen.Inventory, "Title_16_inventory_en"), (CampaignDirector.Screen.Dead, "Title_17_caught_en"), (CampaignDirector.Screen.Credits, "Title_18_credits_en") }) { game.SetScreen(screen); yield return Wait(.6f); English(hud, name); Fits(hud, name); Shoot(hud, name); }
            game.SetLanguage(false); foreach (CampaignStage s in Enum.GetValues(typeof(CampaignStage))) { typeof(CampaignDirector).GetProperty("Stage").SetValue(game, s); Note("      task " + s + ": " + game.Task); } typeof(CampaignDirector).GetProperty("Stage").SetValue(game, CampaignStage.FindPhone);
            game.Inventory.Clear(); game.Collected.Clear(); game.SetScreen(CampaignDirector.Screen.Game); yield return Wait(.3f); Shoot(hud, "Title_9_playing");
            foreach (var t in hud.GetComponentsInChildren<Text>()) Must(!t.enabled || t.name == "Key to use" || string.IsNullOrEmpty(t.text) || t.color.a == 0, "no words while playing (" + t.name + ")");
            game.SetScreen(CampaignDirector.Screen.Title); yield return Wait(.2f); Must(title.IsOpen && title.MenuShown, "and the title comes back"); yield return Wait(4.5f); Must(sound.Music == "music_title" && Object.FindObjectsByType<MusicVoice>().Length == 1, "with its music, and only that");
            foreach (var f in new[] { UiFonts.Plain, UiFonts.Heavy, UiFonts.Display, UiFonts.Device, UiFonts.DeviceHeavy }) Must(ThaiText.Measured(f), f.name + " has its mark placement");
            Note("TITLE PASS");
        }
        static Vector2 KeyLine(Act a) => new Vector2(300, 246 + 26 + (int)a * 57);
        static IEnumerator Tap(Keyboard board, Key key)
        {
            InputSystem.QueueStateEvent(board, new KeyboardState(key)); yield return null; yield return null; InputSystem.QueueStateEvent(board, new KeyboardState()); yield return null; yield return null; yield return null;
        }
        static void English(CampaignHUD hud, string where)
        {
            foreach (var t in hud.GetComponentsInChildren<Text>()) if (t.enabled && t.color.a > 0 && !(t.transform.parent != null && t.transform.parent.name == "LANGUAGE")) foreach (char c in t.text) if (c >= '\u0e00' && c <= '\u0e7f') Must(false, where + ": \"" + t.text + "\" is not in English");
            Note("ok    " + where + " is all in English");
        }
        static Vector2 Line(int i) => new Vector2(300, 262 + 26 + i * 60);
        static Vector2 DisplayLine(int i) => new Vector2(300, 262 + 28 + i * 64);
        static void Fits(CampaignHUD hud, string where)
        {
            var all = Root(hud, "Menu screen").GetComponentsInChildren<Text>(); Must(all.Length > 2, where + " has words"); var frame = (RectTransform)Root(hud, "Menu screen");
            foreach (var t in all) { var c = new Vector3[4]; t.rectTransform.GetWorldCorners(c); float left = frame.InverseTransformPoint(c[0]).x, top = -frame.InverseTransformPoint(c[1]).y; Must(left + t.preferredWidth <= 1880 && top + t.preferredHeight <= 1085, $"{where}: \"{t.name}\" stays on the screen"); }
        }
        static void Press(CampaignHUD hud, Vector2 at) { var o = Under(hud, at); ExecuteEvents.Execute(o, Pointer(hud, at), ExecuteEvents.pointerDownHandler); }
        static Transform Root(CampaignHUD hud, string screen) => hud.GetComponentInChildren<Canvas>().transform.Find("Reference frame/" + screen);
        static Transform Root(CampaignHUD hud) => hud.GetComponentInChildren<Canvas>().transform.Find("Reference frame/Title screen");
        static PointerEventData Pointer(CampaignHUD hud, Vector2 at) => new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = hud.GetComponentInChildren<Canvas>().transform.Find("Reference frame").TransformPoint(new Vector3(at.x - 960, 540 - at.y)) };
        static GameObject Under(CampaignHUD hud, Vector2 at) { var hits = new List<RaycastResult>(); hud.GetComponentInChildren<GraphicRaycaster>().Raycast(Pointer(hud, at), hits); return hits.Count > 0 ? hits[0].gameObject : hud.gameObject; }
        static void Hover(CampaignHUD hud, Vector2 at) => ExecuteEvents.Execute(Under(hud, at), Pointer(hud, at), ExecuteEvents.pointerEnterHandler);
        static void Click(CampaignHUD hud, Vector2 at) => ExecuteEvents.Execute(Under(hud, at), Pointer(hud, at), ExecuteEvents.pointerClickHandler);
        static IEnumerator Wait(float s) { float until = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < until) yield return null; }
        // An overlay canvas is seen by no camera: hang it in front of a plain one for one picture (as DocumentInspectCheck does).
        static void Shoot(CampaignHUD hud, string name)
        {
            var canvas = hud.GetComponentInChildren<Canvas>(); var scaler = canvas.GetComponent<CanvasScaler>(); var cam = new GameObject("Shot camera").AddComponent<Camera>(); cam.transform.position = new Vector3(0, -900, 0);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = .1f; cam.farClipPlane = 2; var rt = new RenderTexture(1920, 1080, 24); cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1; scaler.enabled = false; scaler.enabled = true; foreach (var text in canvas.GetComponentsInChildren<Text>()) text.SetAllDirty();
            Canvas.ForceUpdateCanvases(); cam.Render(); Save(rt, "Logs/" + name + ".png");
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; scaler.enabled = false; scaler.enabled = true; cam.targetTexture = null; Object.DestroyImmediate(cam.gameObject); rt.Release();
        }
    }
}
