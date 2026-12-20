using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AfterHours.Editor
{
    // Plays the scenes of StoryScenes in the real game and photographs them with the HUD on top: waking up; being seen (the shriek, the
    // failing torch), hunted and killed; killed in a hiding place; the ending up to the credits.
    // Batch (WITHOUT -quit): -executeMethod AfterHours.Editor.StoryCheck.Batch → Logs/StoryCheck.txt, Logs/Story_*.png
    public static class StoryCheck
    {
        const string Flag = "AfterHours.StoryCheck", Part = "AfterHours.StoryPart", Log = "Logs/StoryCheck.txt", Backup = "Library/StoryCheckpoint.bak";
        static string Save => Path.Combine(Application.persistentDataPath, "afterhours-checkpoint-v1.json");
        static CampaignDirector game;

        public static void Batch()
        {
            if (File.Exists(Backup)) throw new Exception("Previous checkpoint backup present: " + Backup);
            foreach (var old in Directory.GetFiles("Logs", "Story_*.png")) File.Delete(old);
            File.WriteAllText(Log, ""); if (File.Exists(Save)) File.Copy(Save, Backup);
            SessionState.SetBool(Flag, true); SessionState.SetInt(Part, 1); Open();
        }
        static void Open() { EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity"); EditorApplication.EnterPlaymode(); }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (!SessionState.GetBool(Flag, false)) return;
                if (s == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += () => CampaignDirector.Instance.StartCoroutine(Guard());
                if (s != PlayModeStateChange.EnteredEditMode) return;
                if (SessionState.GetInt(Part, 1) == 1) { SessionState.SetInt(Part, 2); EditorApplication.delayCall += Open; return; }
                if (File.Exists(Backup)) { File.Copy(Backup, Save, true); File.Delete(Backup); } else if (File.Exists(Save)) File.Delete(Save);
                string log = File.ReadAllText(Log); bool pass = !log.Contains("FAIL") && !log.Contains("STOP") && log.Contains("credits"); File.AppendAllText(Log, pass ? "STORY PASS\n" : "STORY NOT PASSED\n");
                SessionState.EraseBool(Flag); if (Application.isBatchMode) EditorApplication.Exit(pass ? 0 : 1);
            };
        }

        static void Note(string s) => File.AppendAllText(Log, s + "\n");
        static void Must(bool ok, string what) { Note((ok ? "ok    " : "FAIL  ") + what); }
        static IEnumerator Guard()
        {
            for (int i = 0; i < 5; i++) yield return null;
            game = CampaignDirector.Instance; Time.captureDeltaTime = 1 / 30f;
            var run = SessionState.GetInt(Part, 1) == 1 ? First() : Second();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); } catch (Exception e) { Note("STOP " + e); break; }
                if (!more) break;
                yield return run.Current;
            }
            Time.captureDeltaTime = 0; EditorApplication.ExitPlaymode();
        }

        static void Set(string property, object value) => typeof(CampaignDirector).GetProperty(property).SetValue(game, value);
        static float length;
        // The player's camera films all the time, as in the real game: figures no camera sees are not animated in full. Pictures of a
        // scene are taken at the very end of LateUpdate, when his head has been turned.
        [DefaultExecutionOrder(20000)]
        sealed class Photographer : MonoBehaviour
        {
            public readonly System.Collections.Generic.Queue<string> due = new System.Collections.Generic.Queue<string>(); RenderTexture film;
            void LateUpdate()
            {
                var eyes = CampaignDirector.Instance.player.view; if (film == null) film = new RenderTexture(960, 540, 24); if (eyes.targetTexture == null) eyes.targetTexture = film;
                while (due.Count > 0) Shoot(due.Dequeue());
            }
        }
        static Photographer photographer;
        static void Filming() { if (photographer == null) photographer = new GameObject("Photographer") { hideFlags = HideFlags.DontSave }.AddComponent<Photographer>(); }
        // Photographs one scene at the given seconds until its screen closes.
        static IEnumerator Film(string name, CampaignDirector.Screen screen, float limit, float every, Action<float> each = null)
        {
            float next = 0; length = 0; Filming();
            while (game.CurrentScreen == screen && length < limit)
            {
                if (length >= next) { photographer.due.Enqueue($"Story_{name}_{length:00.0}".Replace('.', '_')); next += every; }
                each?.Invoke(length); yield return null; length += Time.deltaTime;
            }
        }
        static bool OnScreen(GameObject who)
        {
            var head = Array.Find(who.GetComponentsInChildren<Transform>(), x => x.name == "head"); var v = game.player.view.WorldToViewportPoint(head.position + Vector3.up * .08f);
            return v.z > 0 && v.x > .1f && v.x < .9f && v.y > .1f && v.y < .95f;
        }

        static IEnumerator First()
        {
            // Waking up.
            game.BeginNew(); Must(game.CurrentScreen == CampaignDirector.Screen.Intro && game.Fade >= 1, "a new game opens in the dark");
            yield return Film("intro", CampaignDirector.Screen.Intro, 60, 1.5f);
            Note($"      the intro lasts {length:F1} s");
            Must(game.CurrentScreen == CampaignDirector.Screen.Game && game.Fade <= 0 && game.Scenes.Lids <= 0 && !game.endingGhost.activeSelf, "then the player has control, eyes open, nobody at the door");
            yield return null; yield return null;
            Must(Vector3.Distance(game.player.transform.position, game.initialSpawn.position) < .3f && game.player.GetComponent<CharacterController>().enabled && Array.TrueForAll(game.horror.LightsOf("H01"), l => l.enabled), "stands by the desk, the room is lit");
            Shoot("Story_intro_end");
            // The phone lies in front of them.
            Must(Vector3.Angle(game.player.view.transform.forward, Phone() - game.player.view.transform.position) < 45, "facing the phone");

            // Seen, hunted, caught in the corridor of floor 3.
            game.Inventory.Add("phone"); float y = BuildingLayout.Y(3); var torch = game.player.flashlight; var beam = torch.GetComponent<HandheldBeam>();
            game.player.Teleport(new Vector3(0, y + .05f, 1.8f), 90); Set("Stage", CampaignStage.Network); for (int i = 0; i < 20; i++) yield return null;
            torch.enabled = true; Must(game.ghost.BeginEncounter(new Vector3(10.5f, y, 1.8f), game.chaseInspection, game.chaseDeparture, game.chasePatrol), "he is in the corridor");
            int outs = 0; bool dark = false, spotted = false, off = false; float lit = -1, black = -1, hunted = 0, darkest = 1, darkFor = 0, longest = 0;
            for (float t = 0; t < 25 && game.CurrentScreen == CampaignDirector.Screen.Game; t += Time.deltaTime)
            {
                yield return null; bool hunt = game.ghost.State == SliceGhost.Mode.Detection || game.ghost.State == SliceGhost.Mode.Chase; if (!hunt) continue;
                if (!spotted) { spotted = true; Must(Playing("Jumpscare"), "the shriek sounds the moment he sees the player"); }
                hunted += Time.deltaTime; darkest = Mathf.Min(darkest, beam.Power); off |= !torch.enabled; bool now = beam.Power < .5f;
                if (now && !dark) outs++;
                // Fully lit and fully out, looking the same way: the cut must show in the picture, not only in the number.
                if (lit < 0 && outs == 0 && beam.Power > .99f && torch.intensity > 0) lit = Shoot("Story_hunt_lit"); if (black < 0 && beam.Power < .01f) { Note($"      torch intensity {torch.intensity:F2} when out"); black = Shoot("Story_hunt_dark"); }
                darkFor = now ? darkFor + Time.deltaTime : 0; longest = Mathf.Max(longest, darkFor); dark = now;
            }
            Must(spotted && outs >= 1 && darkest < .1f && longest < .6f && !off, $"the torch fails {outs} times in {hunted:F1} s of the hunt, dark for {longest:F2} s at most, and its switch is left alone (reduced flashing {game.ReducedFlashing})");
            Must(lit > black * 1.25f && black >= 0, $"the middle of the picture: {lit:F1} with the torch, {black:F1} without");
            Must(game.CurrentScreen == CampaignDirector.Screen.Caught, "he catches the player and the kill begins");
            float seen = 0, nearest = 9, unseen = 0; var skin_ = game.ghost.GetComponentsInChildren<SkinnedMeshRenderer>(); var skull = Array.Find(game.ghost.GetComponentsInChildren<Transform>(), x => x.name == "head");
            yield return Film("kill", CampaignDirector.Screen.Caught, 30, .5f, t => { if (t > .5f && t < 3 && !Array.TrueForAll(skin_, s => s.isVisible)) unseen += Time.deltaTime; if (t > .4f && t < 3) nearest = Mathf.Min(nearest, Vector3.Distance(skull.position, game.player.view.transform.position)); if (t > .3f && t < 3.3f && OnScreen(game.ghost.gameObject)) seen += Time.deltaTime; });
            Note($"      the kill lasts {length:F1} s"); Must(seen > 2.5f, $"his face is in view for {seen:F1} s of it"); Must(nearest > .33f && nearest < .55f, $"face to face, not inside his head: {nearest:F2} m"); Must(unseen < .1f, $"every part of him is drawn while he holds the player (missing for {unseen:F1} s)");
            Must(game.CurrentScreen == CampaignDirector.Screen.Dead && torch.transform.parent == game.player.view.transform, "then the death screen; the phone is back in the hand"); yield return null; Shoot("Story_kill_end");

            // The torch without reduced flashing.
            game.SetFade(0); game.SetScreen(CampaignDirector.Screen.Game); game.player.Teleport(new Vector3(0, y + .05f, 1.8f), 90); bool captions = game.Subtitles, calm = game.ReducedFlashing; game.SetAccessibility(false, captions); outs = 0; dark = false;
            var mode = typeof(SliceGhost).GetProperty("State"); mode.SetValue(game.ghost, SliceGhost.Mode.Detection); game.ghost.enabled = false; game.ghost.transform.position = new Vector3(6, y, 1.8f); torch.enabled = true;
            for (float t = 0; t < 6; t += Time.deltaTime) { yield return null; bool now = beam.Power < .5f; if (now && !dark) outs++; dark = now; }
            Must(outs >= 5, $"with full flashing it stutters {outs} times in 6 s"); game.SetAccessibility(calm, captions);
        }

        static IEnumerator Second()
        {
            // Dragged out of a hiding place.
            game.StartNew(); game.Inventory.Add("phone"); for (int i = 0; i < 10; i++) yield return null;
            CampaignInteractable desk = null; foreach (var i in Object.FindObjectsByType<CampaignInteractable>()) if (i.action == CampaignInteractable.Action.Hide && i.hidePoint != null && Vector3.Distance(i.hidePoint.position, game.initialSpawn.position) < 3) desk = i;
            game.player.flashlight.enabled = false; game.player.Hide(desk.hidePoint.position); game.ghost.transform.position = game.initialSpawn.position + Vector3.forward * 1.2f; yield return null;
            game.OnCaught(); float seen = 0; yield return Film("dragged", CampaignDirector.Screen.Caught, 30, .7f, t => { if (t > .6f && t < 3.4f && OnScreen(game.ghost.gameObject)) seen += Time.deltaTime; });
            Must(game.CurrentScreen == CampaignDirector.Screen.Dead && !game.player.Hidden && seen > 2.2f, $"dragged out from under the desk: his face in view for {seen:F1} s");

            // The way out.
            game.SetFade(0); game.SetScreen(CampaignDirector.Screen.Game); game.player.Teleport(new Vector3(49.6f, .05f, 2.5f), 90); Set("Stage", CampaignStage.Escape); for (int i = 0; i < 5; i++) yield return null;
            game.AttemptExit(); Must(game.CurrentScreen == CampaignDirector.Screen.Ending, "the exit leads into the ending");
            yield return Film("ending", CampaignDirector.Screen.Ending, 120, 1);
            Note($"      the ending lasts {length:F1} s"); Must(game.CurrentScreen == CampaignDirector.Screen.Credits, "and on to the credits");
        }
        static Vector3 Phone() { foreach (var i in Object.FindObjectsByType<CampaignInteractable>()) if (i.action == CampaignInteractable.Action.Phone) return i.transform.position; return Vector3.zero; }
        static bool Playing(string source) { foreach (var s in Object.FindObjectsByType<AudioSource>()) if (s.name == source && s.isPlaying) return true; return false; }

        // The player's own view with the HUD laid over it. Returns how bright the middle of it is (0-255).
        static float Shoot(string name)
        {
            foreach (var skin in Object.FindObjectsByType<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var cam = game.player.view; var canvas = game.hud.GetComponentInChildren<Canvas>(); var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            var rt = new RenderTexture(960, 540, 24); var old = cam.targetTexture; cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = .045f; scaler.enabled = false; scaler.enabled = true; foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>()) text.SetAllDirty();
            Canvas.ForceUpdateCanvases(); cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(960, 540, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); t.Apply(); File.WriteAllBytes("Logs/" + name + ".png", t.EncodeToPNG());
            float sum = 0; var middle = t.GetPixels(320, 190, 320, 190); foreach (var c in middle) sum += c.grayscale; sum *= 255f / middle.Length;
            RenderTexture.active = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; scaler.enabled = false; scaler.enabled = true; cam.targetTexture = old; Object.DestroyImmediate(t); rt.Release(); return sum;
        }
    }
}
