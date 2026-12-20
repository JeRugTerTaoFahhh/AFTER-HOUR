using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AfterHours.Editor
{
    // Plays every apparition in the real scene from where its trigger stands, measures how near he comes and whether the player
    // actually sees him, and photographs the nearest moment with the game's own camera and torch.
    // Batch (WITHOUT -quit): -executeMethod AfterHours.Editor.ScareCheck.Batch → Logs/Scare_*.png, Logs/ScareCheck.txt
    // Never starts a new game, so the player's checkpoint save is not touched.
    public static class ScareCheck
    {
        const string Flag = "AfterHours.ScareCheck", Log = "Logs/ScareCheck.txt";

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
                    if (Application.isBatchMode) EditorApplication.Exit(File.ReadAllText(Log).Contains("SCARE PASS") ? 0 : 1);
                }
            };
        }

        static void Note(string s) => File.AppendAllText(Log, s + "\n");
        static bool failed;

        static IEnumerator Guard()
        {
            var run = Run(); failed = false;
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); } catch (Exception e) { Note("STOP " + e); failed = true; break; }
                if (!more) break;
                yield return run.Current;
            }
            Time.captureDeltaTime = 0; Note(failed ? "SCARE FAIL" : "SCARE PASS"); EditorApplication.ExitPlaymode();
        }

        static IEnumerator Run()
        {
            for (int i = 0; i < 5; i++) yield return null;
            var game = CampaignDirector.Instance; Time.captureDeltaTime = 1 / 60f; game.Inventory.Add("phone"); game.SetScreen(CampaignDirector.Screen.Game);   // no phone, no torch
            // id, nearest allowed distance to still count as "close" (m), player speed forwards while it plays
            foreach (var (id, near, speed) in new[] { ("H02", 1.1f, 0f), ("H03", 2.5f, 0f), ("H04", 1.1f, 0f), ("H04", 1.1f, 4.5f), ("H06", 1.6f, 0f), ("H08", 2.2f, 0f), ("H11", 2.7f, 0f), ("H13", 1.3f, 0f), ("H14", 1.1f, 0f), ("H14", 1.1f, 4.5f) })
            {
                var binding = Array.Find(game.horror.bindings, b => b.id == id); var who = binding.shadow; Vector3 at, look; int floor;
                if (id == "H13") { at = new Vector3(38.35f, BuildingLayout.Y(2), 1.6f); look = at + Vector3.back; floor = 2; }
                else
                {
                    HorrorZone zone = null; foreach (var z in Object.FindObjectsByType<HorrorZone>()) if (z.eventId == id) zone = z;
                    at = zone.transform.position; look = zone.lookTarget != null ? zone.lookTarget.position : at + Vector3.right; floor = zone.floor < 0 ? 3 : zone.floor;
                    // The knocking door: the player stands in the corridor a step short of it.
                    if (id == "H03") { look = at; at += new Vector3(-.7f, 0, -1.8f); }
                }
                typeof(CampaignDirector).GetProperty("CurrentFloor").SetValue(game, floor);
                var flat = look - at; flat.y = 0; float yaw = Quaternion.LookRotation(flat).eulerAngles.y; game.player.Teleport(at, yaw); game.player.flashlight.enabled = true;
                for (int i = 0; i < 20; i++) yield return null;
                var home = who.transform.position; game.horror.Play(id, id == "H03" ? look : at); var eye = game.player.view; var mover = game.player.GetComponent<CharacterController>();
                var moved = binding.movingObject; var before = moved != null ? moved.position : Vector3.zero; bool dragged = false, flying = false; float shake = 0;
                float best = 99, centred = 9, seen = 0, visible = 0; string name = id + (speed > 0 ? "_running" : "");
                for (float t = 0; t < 14 && (t < .3f || game.horror.IsEventRunning); t += Time.deltaTime)
                {
                    if (id == "H13" && t > 2.2f && t < 2.6f) game.player.transform.rotation = Quaternion.Euler(0, yaw + 180 * Mathf.InverseLerp(2.2f, 2.55f, t), 0);   // the player turns round
                    if (id == "H02")
                    {
                        // Looks back only after the chair has come to rest behind them.
                        if (Mathf.Abs(moved.position.x - before.x) > 1.2f && moved.up.y > .9f) dragged = true; if (dragged && moved.position.y > before.y + .5f) flying = true;
                        if (flying && moved.up.y < .2f) game.player.transform.rotation = Quaternion.RotateTowards(game.player.transform.rotation, Quaternion.Euler(0, yaw + 180, 0), 400 * Time.deltaTime);
                    }
                    if (id == "H03") shake = Mathf.Max(shake, Vector3.Distance(moved.position, before));
                    if (speed > 0 && mover.enabled) mover.Move(game.player.transform.forward * speed * Time.deltaTime);
                    yield return null;
                    if (!who.activeInHierarchy || !game.player.flashlight.enabled) continue;
                    var face = id == "H08" ? binding.screen.bounds.center : Array.Find(who.GetComponentsInChildren<Transform>(), x => x.name == "head").position + Vector3.up * .1f;   // the face itself must be in view
                    var head = face; var gap = (id == "H08" ? face : who.transform.position) - game.player.transform.position; gap.y = 0; visible += Time.deltaTime;
                    var v = eye.WorldToViewportPoint(head); bool onScreen = v.z > 0 && v.x > .05f && v.x < .95f && v.y > .05f && v.y < .95f;
                    if (onScreen && Physics.Linecast(eye.transform.position, head, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(who.transform) && !hit.transform.IsChildOf(game.player.transform) && id != "H08" && id != "H06" && id != "H03") onScreen = false;
                    if (!onScreen) continue;
                    seen += Time.deltaTime; float off = new Vector2(v.x - .5f, v.y - .5f).magnitude; bool better = off < centred - .03f; centred = Mathf.Min(centred, off);
                    if (gap.magnitude < best - .02f || better || ((id == "H08" || id == "H13") && seen < .5f)) { best = Mathf.Min(best, gap.magnitude); Shoot(eye, "Scare_" + name); }
                }
                bool ok = best <= near && best >= .6f && seen >= .25f; failed |= !ok;
                Note($"{(ok ? "ok   " : "FAIL ")} {name}: nearest {best:F2} m (limit {near:F1}), seen for {seen:F2} s of {visible:F2} s lit");
                who.transform.position = home; while (game.horror.IsEventRunning) yield return null;
                if (id == "H02")
                {
                    bool still = dragged && flying && moved.up.y < .1f && moved.GetComponentInChildren<Collider>().bounds.max.z < 1.5f; foreach (var r in moved.GetComponentsInChildren<MeshRenderer>()) still &= !r.isPartOfStaticBatch;
                    failed |= !still; Note((still ? "ok   " : "FAIL ") + $" H02 chair: dragged {dragged}, thrown {flying}, lies at {moved.position:F2}, reaches z {moved.GetComponentInChildren<Collider>().bounds.max.z:F2} (walking line starts at 1.5)");
                    game.player.Teleport(new Vector3(moved.position.x + 2, before.y, 1.8f), Quaternion.LookRotation(moved.position - new Vector3(moved.position.x + 2, 0, 1.8f)).eulerAngles.y); eye.transform.localRotation = Quaternion.Euler(22, 0, 0); for (int i = 0; i < 30; i++) yield return null; Shoot(eye, "Scare_H02_chair");
                }
                if (id == "H03") { bool ok3 = shake > .01f && Vector3.Distance(moved.position, before) < .001f; failed |= !ok3; Note((ok3 ? "ok   " : "FAIL ") + $" H03 door: shook {shake * 100:F1} cm and settled back in its frame"); }
            }
            // When, not how: what has moved to the middle of the game must stay quiet at the start, and come once it is due.
            void Set(string p, object v) => typeof(CampaignDirector).GetProperty(p).SetValue(game, v);
            var chairZone = Array.Find(Object.FindObjectsByType<HorrorZone>(), z => z.eventId == "H02").transform.position; var knockZone = Array.Find(Object.FindObjectsByType<HorrorZone>(), z => z.eventId == "H03").transform.position;
            foreach (var (id, stage, spot, yaw, floor, due) in new[] {
                ("H03", CampaignStage.Explore, knockZone + new Vector3(-.7f, 0, -1.8f), 20f, 2, false), ("H03", CampaignStage.OfficeKey, knockZone + new Vector3(-.7f, 0, -1.8f), 20f, 2, true),
                ("H02", CampaignStage.ResearchNotice, chairZone, 90f, 5, false), ("H02", CampaignStage.OfficeKey, chairZone, 90f, 5, false), ("H02", CampaignStage.OfficeKey, chairZone, 270f, 5, true) })
            {
                game.Events.Remove(id); Set("CurrentFloor", floor); game.player.Teleport(spot, yaw); Set("Stage", stage);
                for (int i = 0; i < 60; i++) yield return null;
                bool came = game.Events.Contains(id); failed |= came != due; Note($"{(came == due ? "ok   " : "FAIL ")} {id} at {stage}, facing {yaw:F0}: {(came ? "comes" : "stays quiet")}");
                Set("Stage", CampaignStage.FindPhone); while (game.horror.IsEventRunning) yield return null;
            }
        }

        static void Shoot(Camera cam, string name)
        {
            var rt = new RenderTexture(1280, 720, 24); var old = cam.targetTexture; cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
            File.WriteAllBytes("Logs/" + name + ".png", t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = old; Object.DestroyImmediate(t); rt.Release();
        }
    }
}
