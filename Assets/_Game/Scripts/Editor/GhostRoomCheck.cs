using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AfterHours.Editor
{
    // Does the professor really walk into rooms? Plays (1) taking the floor 3 key and using it while he is still about, (2) the last chase
    // with the player hidden in the computer lab, (3) the same with the player run to a classroom, (4) a wandering patrol on every floor
    // with the player hidden in a room. Every room he physically stands in is logged.
    // Batch (WITHOUT -quit): -executeMethod AfterHours.Editor.GhostRoomCheck.Batch → Logs/GhostRooms.txt
    public static class GhostRoomCheck
    {
        const string Flag = "AfterHours.GhostRooms", Log = "Logs/GhostRooms.txt", Backup = "Library/GhostRoomsCheckpoint.bak";
        static string Save => Path.Combine(Application.persistentDataPath, "afterhours-checkpoint-v1.json");

        public static void Batch()
        {
            if (File.Exists(Backup)) throw new Exception("Previous checkpoint backup present: " + Backup);
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity");
            File.WriteAllText(Log, ""); if (File.Exists(Save)) File.Copy(Save, Backup);
            SessionState.SetBool(Flag, true); EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (!SessionState.GetBool(Flag, false)) return;
                if (s == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += () => CampaignDirector.Instance.StartCoroutine(Guard());
                if (s != PlayModeStateChange.EnteredEditMode) return;
                if (File.Exists(Backup)) { File.Copy(Backup, Save, true); File.Delete(Backup); } else if (File.Exists(Save)) File.Delete(Save);
                SessionState.EraseBool(Flag); if (Application.isBatchMode) EditorApplication.Exit(File.ReadAllText(Log).Contains("ROOMS PASS") ? 0 : 1);
            };
        }

        static void Note(string s) => File.AppendAllText(Log, s + "\n");
        static void Must(bool ok, string what) { Note((ok ? "ok    " : "FAIL  ") + what); if (!ok) bad = true; }
        static bool bad;
        static CampaignDirector game;

        static IEnumerator Guard()
        {
            bad = false; var run = Run();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); } catch (Exception e) { Note("STOP " + e); bad = true; break; }
                if (!more) break;
                yield return run.Current;
            }
            Time.captureDeltaTime = 0; Note(bad ? "ROOMS FAIL" : "ROOMS PASS"); EditorApplication.ExitPlaymode();
        }

        static void Set(string property, object value) => typeof(CampaignDirector).GetProperty(property).SetValue(game, value);
        static float Y(int floor) => BuildingLayout.Y(floor);
        static CampaignInteractable Desk(int floor, RoomPlacement room)
        {
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>())
                if (i.action == CampaignInteractable.Action.Hide && i.hidePoint != null && Mathf.Abs(i.hidePoint.position.y - Y(floor)) < 1 && RoomSweep.Contains(room, i.hidePoint.position)) return i;
            return null;
        }
        static RoomPlacement Room(int floor, string id) => RoomSweep.Near(floor, Vector3.zero, game).Find(r => r.id == id);
        static void HideIn(int floor, string id)
        {
            if (game.player.Hidden) game.player.LeaveHide();
            var room = Room(floor, id); var desk = Desk(floor, room); if (desk == null) throw new Exception("no desk to hide under in " + id);
            game.player.Teleport(desk.transform.position + desk.transform.forward * 1.1f, 0); Set("CurrentFloor", floor); desk.Use(game.player);
            if (!game.player.Hidden) throw new Exception("could not hide in " + id);
        }

        // Runs the game until he is gone (or the time is up) and returns the rooms he stood in, in order.
        static readonly List<string> visited = new List<string>(); static bool doubled;
        // Shouts for this long without a microphone: the component is off, so that it does not overwrite what is put in.
        static IEnumerator Shout(float seconds, float strength)
        {
            var ear = game.microphone; ear.enabled = false; void Put(bool loud) { typeof(SliceMicrophone).GetProperty("Loud").SetValue(ear, loud); typeof(SliceMicrophone).GetProperty("Strength").SetValue(ear, loud ? strength : 0); }
            Put(true); for (float t = 0; t < seconds; t += Time.deltaTime) yield return null; Put(false); ear.enabled = true;
        }
        static bool Caught => game.CurrentScreen == CampaignDirector.Screen.Caught || game.CurrentScreen == CampaignDirector.Screen.Dead;
        static IEnumerator Watch(int floor, float seconds, bool untilGone = true)
        {
            visited.Clear(); string last = ""; float next = 0; var seen = game.ghost.State;
            for (float t = 0; t < seconds && !(untilGone && t > 3 && !game.GhostActive); t += Time.deltaTime)
            {
                if (game.CurrentScreen == CampaignDirector.Screen.Dead || game.CurrentScreen == CampaignDirector.Screen.Caught) { Must(false, "caught at " + t.ToString("F0") + " s, ghost " + game.ghost.transform.position.ToString("F1")); yield break; }
                if (game.GhostActive && game.HeIsShown && !doubled) { doubled = true; Must(false, "two of him at once at " + t.ToString("F0") + " s"); }
                var p = game.ghost.transform.position; var inside = Mathf.Abs(p.y - Y(floor)) < 1 ? RoomSweep.At(floor, p, game) : null; string name = inside != null ? inside.id : "";
                if (name != last) { last = name; if (name != "" && game.GhostActive) { visited.Add(name); Note($"        {t:F0} s  in {name} at {p:F1}  ({game.ghost.State})"); } }
                if (game.ghost.State != seen) { seen = game.ghost.State; Note($"        {t:F0} s  {seen} at {p:F1}"); }
                if (t > next) { next = t + 20; Note($"        {t:F0} s  {game.ghost.State} {p:F1}  {game.ghost.Navigation.Replace('\n', ' ')}"); }
                yield return null;
            }
        }

        static IEnumerator Run()
        {
            for (int i = 0; i < 5; i++) yield return null;
            game = CampaignDirector.Instance; Time.captureDeltaTime = 1 / 30f; var wander = game.GetComponent<GhostEncounterDirector>(); wander.enabled = false; game.Sightings.enabled = false;
            foreach (var z in Object.FindObjectsByType<HorrorZone>()) z.enabled = false;
            foreach (var id in new[] { "phone", "office_key" }) game.Inventory.Add(id);
            game.SetScreen(CampaignDirector.Screen.Game); yield return new WaitForSeconds(2);

            // 1. The key opens floor 3 as soon as it is in the hand.
            Note("1. floor 3 key"); CampaignInteractable landing = null, records = null;
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>()) { if (i.landingFloor == 3) landing = i; if (i.action == CampaignInteractable.Action.Records) records = i; }
            Set("Stage", CampaignStage.Records); Set("CurrentFloor", 3); landing.Use(game.player); yield return null; Must(!landing.IsOpen, "without the key the floor 3 door stays shut");
            Set("CurrentFloor", 5); records.Use(game.player); Must(game.HasItem("floor3_key") && game.Stage == CampaignStage.SurviveOffice, "the records give the key"); game.ClosePanel();
            var away = landing.transform.position + Vector3.left * 1.4f; game.player.Teleport(new Vector3(away.x, Y(3) + .05f, away.z), 90); Set("CurrentFloor", 3); yield return new WaitForSeconds(4);
            Must(game.GhostActive, "he is in the office by now (" + game.ghost.State + ")");
            landing.Use(game.player); yield return new WaitForSeconds(1.5f); Must(landing.IsOpen, "the key opens the floor 3 door while he is still about");
            game.player.Teleport(new Vector3(-30, Y(3) + .05f, -18), 90); yield return new WaitForSeconds(.5f);
            Must(game.Stage == CampaignStage.Network && !game.GhostActive, "floor 3 reached: stage " + game.Stage + ", ghost " + game.ghost.State);

            // Every door he may open has its link.
            int doors = 0, linked = 0; foreach (var i in Object.FindObjectsByType<CampaignInteractable>()) if (i.action == CampaignInteractable.Action.Door && i.automaticForGhost && !i.permanentlyLocked) { doors++; if (i.HasThreshold) linked++; else Note("        no link: " + i.displayName + " " + i.transform.position.ToString("F1")); }
            Must(doors > 0 && linked == doors, linked + " of " + doors + " openable doors can be walked through");

            // No desk is a safe island: he can walk to where the player stood before hiding under it.
            int desks = 0, reached = 0; var way = new UnityEngine.AI.NavMeshPath();
            foreach (int floor in new[] { 2, 3, 5 })
                foreach (var room in RoomSweep.Near(floor, Vector3.zero, game))
                {
                    var inside = RoomSweep.Inside(room, floor); if (inside.Length == 0) { Must(false, "floor " + floor + " " + room.id + ": nowhere to walk"); continue; }
                    foreach (var i in Object.FindObjectsByType<CampaignInteractable>())
                    {
                        if (i.action != CampaignInteractable.Action.Hide || Mathf.Abs(i.transform.position.y - Y(floor)) > 1 || !RoomSweep.Contains(room, i.transform.position)) continue;
                        desks++; bool near = false;
                        foreach (var side in new[] { i.transform.forward, -i.transform.forward, i.transform.right, -i.transform.right })
                            near |= UnityEngine.AI.NavMesh.SamplePosition(i.transform.position + side * 1.1f, out var hit, .5f, UnityEngine.AI.NavMesh.AllAreas) && Mathf.Abs(hit.position.y - Y(floor)) < .3f && UnityEngine.AI.NavMesh.CalculatePath(inside[0], hit.position, UnityEngine.AI.NavMesh.AllAreas, way) && way.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                        if (near) reached++; else Note("        out of his reach: floor " + floor + " " + room.id + " " + i.transform.position.ToString("F1"));
                    }
                }
            Must(desks > 0 && reached == desks, reached + " of " + desks + " hiding desks are within his reach");

            // 2 and 3. The last chase.
            foreach (var hideout in new[] { "computer", "class_a" })
            {
                Note("chase, player hidden in " + hideout); Set("Stage", CampaignStage.SendHelp); Set("NetworkOnline", true); Set("ChaseSurvived", false);
                HideIn(3, hideout); yield return new WaitForSeconds(3.5f); if (!game.GhostActive) game.StartFinalChase(); Must(game.GhostActive, "the chase begins");
                var watch = Watch(3, 260); while (watch.MoveNext()) yield return watch.Current;
                Must(visited.Contains("computer"), "he walks into the lab"); Must(visited.Contains("server"), "he walks into the server room"); Must(visited.Contains(hideout), "he walks into the room the player hides in");
                Must(!game.GhostActive && game.ChaseSurvived, "he gives up and leaves");
            }

            // 4. Wandering.
            wander.enabled = true; wander.minimumQuiet = 1;
            foreach (var (floor, room) in new[] { (2, "class_b"), (3, "class_a"), (5, "class_e") })
            {
                Note("patrol, floor " + floor + ", player hidden in " + room); HideIn(floor, room); wander.ResetQuiet(true);
                float wait = 0; while (!game.GhostActive && wait < 90)   // the shoes at the desk (H18) may come first, and he waits 20 s after them
                    { wait += Time.deltaTime; yield return null; }
                Must(wander.SpawnedAt >= wander.nearestSpawnDistance && Mathf.Abs(game.ghost.transform.position.y - Y(floor)) < 1, $"he begins {wander.SpawnedAt:F0} m away, on the same floor");
                Must(game.GhostActive, "a patrol begins after " + wait.ToString("F0") + " s (" + wander.Status + ", " + wander.Refusal + ")");
                var watch = Watch(floor, 200); while (watch.MoveNext()) yield return watch.Current;
                Must(visited.Contains(room), "he walks into " + room); Must(!game.GhostActive, "he leaves again"); Note($"        nobody found for {game.ghost.Unnoticed:F0} of {game.ghost.dynamicDuration:F0} s"); game.ghost.Dormant();
            }

            // 5. He comes back by himself, from far away again.
            wander.minimumQuiet = 4; HideIn(5, "class_e"); wander.ResetQuiet(true); float away5 = 0; for (; away5 < 60 && !game.GhostActive; away5 += Time.deltaTime) yield return null;
            Must(game.GhostActive && wander.SpawnedAt >= wander.nearestSpawnDistance, $"he is back after {away5:F0} s, {wander.SpawnedAt:F0} m away"); game.ghost.Dormant();

            // 6. One of him: the last chase waits for a scare that is being played, and no scare begins while he hunts or just after.
            Set("CurrentFloor", 3); Set("Stage", CampaignStage.SendHelp); Set("NetworkOnline", true); Set("ChaseSurvived", false); wander.enabled = false; if (game.player.Hidden) game.player.LeaveHide();
            game.player.Teleport(new Vector3(HorrorEventManager.CrawlFrom, Y(3) + .05f, 5), 0); game.horror.Play("H16", game.player.transform.position); yield return null; game.StartFinalChase(); bool held = !game.GhostActive; float scare = 0; bool both = false;
            for (; scare < 30 && game.horror.IsEventRunning; scare += Time.deltaTime) { both |= game.GhostActive; yield return null; }
            Must(held && !both, $"the chase waits while he crawls across the lab ({scare:F1} s)"); Must(!game.ScareAllowed, "no scare while the chase is due");
            for (float t = 0; t < 8 && !game.GhostActive; t += Time.deltaTime) yield return null; Must(game.GhostActive, "then the chase begins"); game.ghost.Dormant(); Set("ChaseSurvived", true); yield return null; Must(!game.ScareAllowed, "no scare right after he has gone"); yield return new WaitForSeconds(16); Must(game.ScareAllowed, "a scare can come again 15 s later");

            // 7. Shouting under a desk: from the other end of the floor, and when he is not even there. Whispering is safe.
            Set("Stage", CampaignStage.Network); wander.enabled = true; wander.minimumQuiet = 1;
            foreach (bool about in new[] { true, false })
            {
                HideIn(3, "class_a"); game.ghost.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = true; yield return null;   // the kill takes his legs away; the game loads the scene afresh after it
                if (about)
                {
                    wander.ResetQuiet(true); for (float t = 0; t < 60 && !game.GhostActive; t += Time.deltaTime) yield return null; Must(game.GhostActive, $"he is on the floor, {wander.SpawnedAt:F0} m away");
                    yield return Shout(.5f, .1f); Must(!game.ghost.KnowsTheDesk, "a whisper from far away does not give the desk away");
                }
                else { wander.minimumQuiet = 500; wander.ResetQuiet(true); Must(!game.GhostActive, "he is not there"); }
                yield return Shout(1.2f, .9f); float took = 0; for (; took < 75 && !Caught; took += Time.deltaTime) yield return null;
                Must(Caught, $"a shout under the desk: he comes and pulls the player out after {took:F0} s" + (Caught ? "" : $" (ghost {game.ghost.State} at {game.ghost.transform.position:F1}, {wander.Status})"));
                for (float t = 0; t < 40 && game.CurrentScreen == CampaignDirector.Screen.Caught; t += Time.deltaTime) yield return null; game.SetFade(0); game.SetScreen(CampaignDirector.Screen.Game); game.ghost.Dormant(); yield return null;
            }
        }
    }
}
