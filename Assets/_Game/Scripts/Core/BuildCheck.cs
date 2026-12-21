#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace AfterHours
{
    // Only in the check build (Tools/CheckBuild.ps1), started with -selfcheck <folder>: goes through what the built game does otherwise than
    // the Editor: the order things load in, what was stripped, real key presses, real pictures. Writes BuildCheck.txt and pictures there.
    public sealed class BuildCheck : MonoBehaviour
    {
        static string folder; static bool failed; readonly List<string> errors = new List<string>(); CampaignDirector game;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-selfcheck"); if (at < 0 || at + 1 >= args.Length) return;
            folder = args[at + 1]; Directory.CreateDirectory(folder); File.WriteAllText(folder + "/BuildCheck.txt", ""); Application.runInBackground = true;
            var o = new GameObject("Build check"); DontDestroyOnLoad(o); o.AddComponent<BuildCheck>();
        }
        static void Note(string s) => File.AppendAllText(folder + "/BuildCheck.txt", s + "\n");
        static void Must(bool ok, string what) { failed |= !ok; Note((ok ? "ok    " : "FAIL  ") + what); }
        void Set(string property, object value) => typeof(CampaignDirector).GetProperty(property).SetValue(game, value);
        static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
        static IEnumerator Shoot(string name) { ScreenCapture.CaptureScreenshot(folder + "/" + name + ".png"); yield return Wait(.4f); }

        void Start()
        {
            Application.logMessageReceived += (text, stack, type) => { if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) errors.Add(text + " | " + stack.Split('\n')[0]); };
            StartCoroutine(Guard());
        }
        IEnumerator Guard()
        {
            var run = new Stack<IEnumerator>(); run.Push(Run()); float end = Time.realtimeSinceStartup + 240;
            while (run.Count > 0)
            {
                if (Time.realtimeSinceStartup > end) { Must(false, "took too long"); break; }
                object now; try { if (!run.Peek().MoveNext()) { run.Pop(); continue; } now = run.Peek().Current; } catch (Exception e) { Must(false, "stopped: " + e); break; }
                if (now is IEnumerator inner && !(now is CustomYieldInstruction)) { run.Push(inner); continue; }
                yield return now;
            }
            foreach (var e in errors) Must(false, "error: " + e); Note(failed ? "BUILD CHECK FAILED" : "BUILD CHECK PASS"); Application.Quit();
        }

        IEnumerator Run()
        {
            yield return Wait(2); game = CampaignDirector.Instance; var agent = game.ghost.GetComponent<NavMeshAgent>(); Must(agent.isOnNavMesh, "he has legs after loading");
            // Nothing pink, nothing missing.
            int bad = 0; foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include)) foreach (var m in r.sharedMaterials) if (m == null || m.shader == null || !m.shader.isSupported || m.shader.name.Contains("InternalError")) { if (bad++ < 5) Note("      " + r.name + ": " + (m == null ? "no material" : m.shader.name)); }
            Must(bad == 0, bad + " surfaces without a working material");

            // A new game with the Enter key: the same press must not skip waking up; the next one does.
            var board = InputSystem.AddDevice<Keyboard>(); board.MakeCurrent(); EventSystem.current.SetSelectedGameObject(GameObject.Find("NEW GAME")); yield return null;
            InputSystem.QueueStateEvent(board, new KeyboardState(Key.Enter)); yield return Wait(.2f); InputSystem.QueueStateEvent(board, new KeyboardState()); yield return Wait(2.5f);
            Must(game.CurrentScreen == CampaignDirector.Screen.Intro, "Enter starts a new game and the waking up plays (" + game.CurrentScreen + ")"); yield return Shoot("1_intro");
            InputSystem.QueueStateEvent(board, new KeyboardState(Key.Space)); yield return Wait(.2f); InputSystem.QueueStateEvent(board, new KeyboardState()); yield return Wait(1);
            Must(game.CurrentScreen == CampaignDirector.Screen.Game, "Space skips it"); var saved = new FileInfo(Path.Combine(Application.persistentDataPath, "afterhours-checkpoint-v1.json")); Must(saved.Exists && (DateTime.UtcNow - saved.LastWriteTimeUtc).TotalSeconds < 30, "the new game is saved"); yield return Shoot("2_start"); InputSystem.RemoveDevice(board);

            // Every paper, every screen.
            foreach (var d in game.documents) { game.Collected.Add(d.id); game.OpenJournal(d); yield return Wait(.15f); Must(game.CurrentScreen == CampaignDirector.Screen.Note && game.hud.Inspector != null && game.hud.Inspector.IsOpen && game.NoteBody.Length > 0, "paper " + d.id); if (d.id == "newspaper_fire") { yield return Wait(.6f); yield return Shoot("3_paper"); } game.ClosePanel(); yield return null; }
            foreach (CampaignDirector.Screen s in new[] { CampaignDirector.Screen.Phone, CampaignDirector.Screen.Lock, CampaignDirector.Screen.Puzzle, CampaignDirector.Screen.Inventory, CampaignDirector.Screen.Pause, CampaignDirector.Screen.Settings, CampaignDirector.Screen.Controls, CampaignDirector.Screen.Display })
            { game.SetScreen(s); yield return Wait(.4f); Must(game.CurrentScreen == s, "screen " + s); yield return Shoot("4_" + s); }
            game.SetScreen(CampaignDirector.Screen.Game);

            // Every scare by itself: no error, and it ends.
            var hunts = game.GetComponent<GhostEncounterDirector>(); hunts.enabled = false; game.Sightings.enabled = false; Set("Stage", CampaignStage.FindPhone); Time.timeScale = 4;
            foreach (var b in game.horror.bindings)
            {
                HorrorZone zone = null; foreach (var z in FindObjectsByType<HorrorZone>()) if (z.eventId == b.id) zone = z; if (zone == null || b.id == "H18") continue;
                game.player.Teleport(zone.transform.position, 0); Set("CurrentFloor", Mathf.Max(2, zone.floor)); game.Events.Add(b.id); game.horror.Play(b.id, zone.transform.position); float end = Time.realtimeSinceStartup + 12;
                while (game.horror.IsEventRunning && Time.realtimeSinceStartup < end) yield return null; Must(!game.horror.IsEventRunning, "scare " + b.id + " plays and ends");
            }
            Time.timeScale = 1;

            // The hunt on floor 5: he comes, and he walks.
            game.Inventory.Add("phone"); float y = BuildingLayout.Y(5); game.player.Teleport(new Vector3(0, y + .05f, 1.8f), 90); Set("CurrentFloor", 5); Set("Stage", CampaignStage.OfficeKey); hunts.enabled = true; hunts.minimumQuiet = 1; hunts.ResetQuiet(true); Time.timeScale = 4;
            for (float t = 0; t < 45 && !game.GhostActive; t += Time.unscaledDeltaTime) yield return null; Time.timeScale = 1; Must(game.GhostActive, "he comes (" + hunts.Status + ")");
            float walked = 0; var last = game.ghost.transform.position; for (float t = 0; t < 8; t += Time.deltaTime) { yield return null; walked += Vector3.Distance(last, game.ghost.transform.position); last = game.ghost.transform.position; }
            Must(walked > 4 && agent.isOnNavMesh, $"and walks ({walked:F1} m in 8 s, {game.ghost.State})");

            // Killed, and the ending up to the credits.
            hunts.enabled = false; if (game.CurrentScreen == CampaignDirector.Screen.Game) game.OnCaught(); yield return Wait(4); yield return Shoot("5_caught"); for (float t = 0; t < 25 && game.CurrentScreen != CampaignDirector.Screen.Dead; t += Time.unscaledDeltaTime) yield return null; Must(game.CurrentScreen == CampaignDirector.Screen.Dead, "killed (" + game.CurrentScreen + ")");

            // The message is sent on floor 3, he kills the player, the player goes on from the checkpoint and leaves while he is about again.
            game.ghost.Dormant(); game.SetFade(0); foreach (var id in new[] { "phone", "office_key", "floor3_key" }) game.Inventory.Add(id); game.player.Teleport(new Vector3(0, BuildingLayout.Y(3) + .05f, 1.8f), 90); Set("CurrentFloor", 3); Set("NetworkOnline", true); Set("ChaseSurvived", true); Set("Stage", CampaignStage.SendHelp);
            game.SetScreen(CampaignDirector.Screen.Game); yield return Wait(.5f); game.SendHelp(); Must(game.Stage == CampaignStage.Escape, "the message is sent"); yield return Wait(.5f); game.OnCaught();
            for (float t = 0; t < 25 && game.CurrentScreen != CampaignDirector.Screen.Dead; t += Time.unscaledDeltaTime) yield return null; game.RestartCheckpoint(); yield return Wait(4); game = CampaignDirector.Instance;
            Must(game.CurrentScreen == CampaignDirector.Screen.Game && game.Stage == CampaignStage.Escape && game.CurrentFloor == 3, $"killed after that, the checkpoint still knows it ({game.Stage}, floor {game.CurrentFloor})");
            game.player.Teleport(new Vector3(47.8f, .05f, 2.5f), 90); hunts = game.GetComponent<GhostEncounterDirector>(); hunts.minimumQuiet = 1; hunts.ResetQuiet(true); Time.timeScale = 3; for (float t = 0; t < 25 && !game.GhostActive; t += Time.unscaledDeltaTime) yield return null; Time.timeScale = 1; Must(game.GhostActive && game.CurrentFloor == 2, "he is about on floor 2 (" + hunts.Status + ")");
            CampaignInteractable door = null; foreach (var i in FindObjectsByType<CampaignInteractable>()) if (i.action == CampaignInteractable.Action.Exit && !i.permanentlyLocked) door = i; bool reach = door.CanInteract(game.player); door.Use(game.player); Must(reach && game.CurrentScreen == CampaignDirector.Screen.Ending, "the exit door opens all the same (" + game.CurrentScreen + ")"); yield return Wait(9); yield return Shoot("6_ending"); Time.timeScale = 3;
            for (float t = 0; t < 40 && game.CurrentScreen != CampaignDirector.Screen.Credits; t += Time.unscaledDeltaTime) yield return null; Time.timeScale = 1; Must(game.CurrentScreen == CampaignDirector.Screen.Credits, "the ending leads to the credits (" + game.CurrentScreen + ")"); yield return Shoot("7_credits");
        }
    }
}
#endif
