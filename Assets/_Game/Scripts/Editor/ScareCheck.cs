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
            foreach (var old in Directory.GetFiles("Logs", "Scare_*.png")) File.Delete(old);
            // id, nearest allowed distance to still count as "close" (m), player speed forwards while it plays. Most of them never touch the
            // player: H14 goes past in the dark, H16 crosses the aisle and H17 only turns his head, so their limit is how far off he is seen.
            foreach (var (id, near, speed) in new[] { ("H02", 2.4f, 0f), ("H03", 2.5f, 0f), ("H04", 2.4f, 0f), ("H04", 3f, 4.5f), ("H06", 1.6f, 0f), ("H08", 2.2f, 0f), ("H11", 2.7f, 0f), ("H13", 1.3f, 0f), ("H14", 9f, 0f), ("H14", 9f, 4.5f), ("H16", 8f, 0f), ("H17", 8f, 0f) })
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
                float best = 99, centred = 9, seen = 0, visible = 0; int frame = 0; string name = id + (speed > 0 ? "_running" : "");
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
                    seen += Time.deltaTime; if (id is "H03" or "H04" or "H06" or "H16" or "H17" && seen > frame * .9f && frame < 6) { frame++; Shoot(eye, "Scare_" + name + "_" + frame); }
                    float off = new Vector2(v.x - .5f, v.y - .5f).magnitude; bool better = off < centred - .03f; centred = Mathf.Min(centred, off);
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
            var sightings = Sightings(game); while (sightings.MoveNext()) yield return sightings.Current;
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

        // Seen without being hunted: shoes in front of the desk (H18), his back round a corner (H15), the far figure and the face behind the glass.
        static void Must(bool ok, string what) { failed |= !ok; Note((ok ? "ok    " : "FAIL  ") + what); }
        static IEnumerator Sightings(CampaignDirector game)
        {
            void Set(string p, object v) => typeof(CampaignDirector).GetProperty(p).SetValue(game, v);
            var zones = Object.FindObjectsByType<HorrorZone>(); foreach (var z in zones) z.enabled = false; var eye = game.player.view; var s = game.Sightings; var figure = game.sightingFigure;
            var ghosts = game.GetComponent<GhostEncounterDirector>(); ghosts.enabled = false;

            CampaignInteractable desk = null; foreach (var i in CampaignInteractable.HidingPlaces) if (desk == null && Mathf.Abs(i.transform.position.y - BuildingLayout.Y(3)) < 1.5f && i.name.Contains("desk", StringComparison.OrdinalIgnoreCase)) desk = i;
            Must(CampaignInteractable.HidingPlaces.Count >= 40, CampaignInteractable.HidingPlaces.Count + " places to hide under");
            if (desk == null) desk = CampaignInteractable.HidingPlaces[0];
            game.player.Teleport(desk.transform.position + desk.transform.forward * 1.1f, 0); Set("CurrentFloor", 3); desk.Use(game.player); yield return null; Must(game.player.Hidden, "hides under " + desk.name);
            var b = Array.Find(game.horror.bindings, x => x.id == "H18"); game.horror.Play("H18", game.player.HideEntrance); float seen = 0, best = 99; int frame = 0;
            for (float t = 0; t < 24 && (t < 1 || game.horror.IsEventRunning); t += Time.deltaTime)
            {
                yield return null; if (!b.shadow.activeInHierarchy) continue; var to = b.shadow.transform.position - game.player.transform.position; to.y = 0; best = Mathf.Min(best, to.magnitude);
                game.player.transform.rotation = Quaternion.RotateTowards(game.player.transform.rotation, Quaternion.LookRotation(to), 120 * Time.deltaTime); seen += Time.deltaTime; if (seen > frame * 1.5f && frame < 7) { frame++; Shoot(eye, "Scare_H18_" + frame); }
            }
            Must(seen > 4 && best > .8f && best < 1.8f, $"H18 stands {best:F2} m from the desk for {seen:F1} s"); Must(!b.shadow.activeInHierarchy, "H18 leaves"); game.player.LeaveHide();

            // The first time up the side corridor of floor 5 it must come by itself.
            game.Events.Remove("H15"); Set("CurrentFloor", 5); Set("Stage", CampaignStage.ResearchNotice); game.player.Teleport(new Vector3(-22.6f, BuildingLayout.Y(5) + .05f, -15.5f), 0); var mover = game.player.GetComponent<CharacterController>();
            float shown = 0, waited = 0; bool back = true, vanished = false; frame = 0; float nearest = 99;
            for (float t = 0; t < 40 && !(s.Seen > 0 && !s.Active); t += Time.deltaTime)
            {
                yield return null; if (!s.Active) waited += Time.deltaTime; if (shown > 0 && !figure.activeInHierarchy) vanished = true;
                // Follows him at walking speed, to the corner and no further.
                if (game.player.transform.position.z < -.6f && mover.enabled) mover.Move(Vector3.forward * 2.6f * Time.deltaTime);
                if (!figure.activeInHierarchy) continue; var to = figure.transform.position - game.player.transform.position; to.y = 0; nearest = Mathf.Min(nearest, to.magnitude);
                if (GhostEncounterDirector.HiddenFromPlayer(eye, figure.transform.position)) continue; shown += Time.deltaTime; if (shown < 2.5f) back &= Vector3.Dot(figure.transform.forward, to.normalized) > .1f; if (shown > frame * .8f && frame < 6) { frame++; Shoot(eye, "Scare_H15_" + frame); }
            }
            Must(s.Seen == 1 && game.Events.Contains("H15"), $"H15 comes by itself after {waited:F1} s in the corridor"); Must(shown > 1.2f, $"his back is seen for {shown:F1} s"); Must(back, "he walks away from the player"); Must(vanished && nearest > 2.2f, $"he is gone before anybody reaches him (nearest {nearest:F1} m)");

            Set("Stage", CampaignStage.Explore); Set("CurrentFloor", 3); game.player.Teleport(new Vector3(-30, BuildingLayout.Y(3) + .05f, 1.9f), 90); yield return Settle(); Must(s.Try(GhostSightings.Kind.FarFigure), "a figure can stand far down the corridor"); shown = 0; frame = 0;
            for (float t = 0; t < 16 && s.Active; t += Time.deltaTime) { yield return null; if (figure.activeInHierarchy) { shown += Time.deltaTime; if (shown > frame * 1.6f && frame < 3) { frame++; Shoot(eye, "Scare_Far_" + frame); } } }
            Must(shown > 1.5f && !figure.activeInHierarchy, $"the far figure is there for {shown:F1} s and gone");

            int tried = 0, worked = 0; foreach (var door in game.LockedClassrooms())
            {
                var at = door.transform.position; int floor = 2; foreach (int f in new[] { 2, 3, 5 }) if (Mathf.Abs(at.y - 1.095f - BuildingLayout.Y(f)) < .6f) floor = f;
                tried++; Set("CurrentFloor", floor); game.player.Teleport(new Vector3(at.x - 3, BuildingLayout.Y(floor) + .05f, 1.8f), 90); yield return Settle(); if (!s.Try(GhostSightings.Kind.Glass)) continue;
                worked++; var to = at - game.player.transform.position; to.y = 0; frame = 0; for (float t = 0; t < 14 && s.Active; t += Time.deltaTime) { if (t > .6f) game.player.transform.rotation = Quaternion.RotateTowards(game.player.transform.rotation, Quaternion.LookRotation(to), 150 * Time.deltaTime); yield return null; if (worked <= 2 && t > .5f + frame * .45f && frame < 4) { frame++; Shoot(eye, "Scare_Glass" + worked + "_" + frame); } }
                Must(!figure.activeInHierarchy, $"he draws back from the glass at {at:F1}");
            }
            Must(worked > 0, $"a face behind the glass at {worked} of {tried} locked classrooms");
            Set("Stage", CampaignStage.FindPhone); foreach (var z in zones) z.enabled = true; ghosts.enabled = true;
        }
        static IEnumerator Settle() { for (int i = 0; i < 12; i++) yield return null; }

        // Pictures are taken at the very end of LateUpdate, when his head and arms have been turned, as the player's camera sees him.
        [DefaultExecutionOrder(20000)]
        sealed class Photographer : MonoBehaviour
        {
            public readonly System.Collections.Generic.Queue<(Camera, string)> due = new System.Collections.Generic.Queue<(Camera, string)>();
            public Camera eyes; RenderTexture film;
            void LateUpdate()
            {
                // The player's camera must really be filming: figures no camera sees are not animated in full.
                if (film == null) { film = new RenderTexture(1280, 720, 24); eyes = CampaignDirector.Instance.player.view; eyes.targetTexture = film; }
                while (due.Count > 0) { var (cam, name) = due.Dequeue(); Take(cam, name); }
            }
        }
        static Photographer photographer;
        static void Shoot(Camera cam, string name)
        {
            if (photographer == null) photographer = new GameObject("Photographer") { hideFlags = HideFlags.DontSave }.AddComponent<Photographer>();
            photographer.due.Enqueue((cam, name));
        }
        static void Take(Camera cam, string name)
        {
            // A camera told to render between frames reuses the skinning of before LateUpdate: ask for what the player's camera would see.
            foreach (var skin in Object.FindObjectsByType<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            // A face behind glass: where it really is, against the pane it should fill.
            foreach (var g in Object.FindObjectsByType<ProfessorGaze>()) if (g.pane.HasValue)
            {
                var head = Array.Find(g.GetComponentsInChildren<Transform>(), x => x.name == "head"); var hand = Array.Find(g.GetComponentsInChildren<Transform>(), x => x.name == "hand_l");
                foreach (var skin in g.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var m = new Mesh(); skin.BakeMesh(m, true); var w = skin.sharedMesh.boneWeights; var out_ = new System.Collections.Generic.Dictionary<string, int>(); var v = m.vertices;
                    for (int i = 0; i < v.Length; i++) if (skin.transform.TransformPoint(v[i]).z < g.pane.Value.z - .02f) { var bone = skin.bones[w[i].boneIndex0]; string k = bone.name + bone.position.ToString("F2"); out_.TryGetValue(k, out int n); out_[k] = n + 1; }
                    if (out_.Count > 0) failed = true; if (out_.Count > 0) Note("FAIL " + "          " + skin.name + " through the door: " + string.Join(", ", out_)); Object.DestroyImmediate(m);
                }
                Note($"        {name}: pane {g.pane.Value:F2}, head {head.position:F2}, left hand {hand.position:F2}, eye {cam.transform.position:F2}, behind {g.behind:F2}");
            }
            var rt = new RenderTexture(1280, 720, 24); var old = cam.targetTexture; cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
            File.WriteAllBytes("Logs/" + name + ".png", t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = old; Object.DestroyImmediate(t); rt.Release();
        }
    }
}
