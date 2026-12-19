using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace AfterHours.Editor
{
    // Plays the scene, picks the newspaper up, turns it over, opens the description with the real E key and puts it back.
    // Batch (WITHOUT -quit): -executeMethod AfterHours.Editor.DocumentInspectCheck.Batch → Logs/Inspect_*.png, Logs/DocumentInspect.txt
    // Never starts a new game, so the player's checkpoint save is not touched.
    public static class DocumentInspectCheck
    {
        const string Flag = "AfterHours.DocumentInspect", Log = "Logs/DocumentInspect.txt";

        public static void Batch()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity");
            File.WriteAllText(Log, ""); SessionState.SetBool(Flag, true); EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (!SessionState.GetBool(Flag, false)) return;
                if (s == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += () => CampaignDirector.Instance.StartCoroutine(Guard());
                if (s == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseBool(Flag);
                    if (Application.isBatchMode) EditorApplication.Exit(File.ReadAllText(Log).Contains("INSPECT PASS") ? 0 : 1);
                }
            };
        }

        static void Note(string s) => File.AppendAllText(Log, s + "\n");
        static void Must(bool ok, string what) { Note((ok ? "ok    " : "FAIL  ") + what); if (!ok) throw new Exception(what); }

        static IEnumerator Guard()
        {
            var run = Run();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); } catch (Exception e) { Note("STOP " + e.Message); break; }
                if (!more) break;
                yield return run.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        static IEnumerator Run()
        {
            var game = CampaignDirector.Instance; var hud = game.hud;
            yield return Frames(5);
            CampaignInteractable paper = null;
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>()) if (i.id == "newspaper_fire") paper = i;
            Must(paper != null && paper.document != null && paper.document.model != null, "newspaper has a document with a model");
            Must(InputSystem.settings != null, "input system present");
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keys = InputSystem.AddDevice<Keyboard>(); keys.MakeCurrent();
            game.SetScreen(CampaignDirector.Screen.Game);
            paper.Use(game.player);
            yield return Frames(3);
            Must(game.CurrentScreen == CampaignDirector.Screen.Note && hud.Inspector != null && hud.Inspector.IsOpen, "using the newspaper opens the 3D view");
            Must(!hud.Describing, "description starts closed");
            yield return Wait(.6f); Shoot(hud, "Inspect_1_front");
            hud.Inspector.Turn(new Vector2(150, 90)); yield return Wait(.6f); Shoot(hud, "Inspect_2_turned");
            hud.Inspector.ResetView(); hud.Inspector.Zoom(6); yield return Wait(.6f); Shoot(hud, "Inspect_3_close");
            hud.Inspector.ResetView(); hud.Inspector.Flip(); yield return Wait(.8f); Shoot(hud, "Inspect_4_back");
            hud.Inspector.ResetView(); yield return Press(keys, Key.E);
            Must(hud.Describing, "E opens the description"); yield return Wait(.6f); Shoot(hud, "Inspect_5_description");
            yield return Press(keys, Key.E); Must(!hud.Describing, "E closes the description");
            yield return Press(keys, Key.Escape); yield return Frames(2);
            Must(game.CurrentScreen == CampaignDirector.Screen.Game && !hud.Inspector.IsOpen, "Esc puts the newspaper back");
            Must(game.Events.Contains("H13"), "the scare after putting it back still fires");
            game.OpenJournal(paper.document); yield return Frames(3);
            Must(hud.Inspector.IsOpen, "the journal opens the same view"); game.ClosePanel(); yield return Frames(2);
            foreach (var d in game.documents)
                if (d.id == "keybox_log") { game.ReadNote(d.id, d); yield return Frames(3); Must(!hud.Inspector.IsOpen, "flat documents keep the sheet view"); Shoot(hud, "Inspect_6_flat_sheet"); game.ClosePanel(); }
            Note("INSPECT PASS");
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        static IEnumerator Wait(float s) { float until = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < until) yield return null; }
        static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)); yield return Frames(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return Frames(2);
        }

        // The HUD is an overlay canvas, which no camera sees: hang it in front of the game camera for one picture.
        static void Shoot(CampaignHUD hud, string name)
        {
            var canvas = hud.GetComponentInChildren<Canvas>(); var cam = CampaignDirector.Instance.player.view;
            var rt = new RenderTexture(1920, 1080, 24); var old = cam.targetTexture;
            hud.Inspector.Eye?.Render();
            cam.targetTexture = rt; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = cam.nearClipPlane + .01f;
            Canvas.ForceUpdateCanvases(); cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply();
            File.WriteAllBytes("Logs/" + name + ".png", t.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = old; canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null;
            Object.DestroyImmediate(t); rt.Release();
        }
    }
}
