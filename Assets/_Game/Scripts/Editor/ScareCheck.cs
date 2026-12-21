using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AfterHours.Editor
{
    // Plays every scare in the real scene from where its trigger stands: how near it comes, whether the player actually sees it, and that
    // the torch never goes out (the owner's wish). Photographs it with the game's own camera and torch.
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
            var game = CampaignDirector.Instance; CampaignDirector.KeepSave = true; Time.captureDeltaTime = 1 / 60f; game.Inventory.Add("phone"); game.SetScreen(CampaignDirector.Screen.Game);   // no phone, no torch
            foreach (var old in Directory.GetFiles("Logs", "Scare_*.png")) File.Delete(old);
            game.horror.restlessDoors = false; foreach (var thing in Object.FindObjectsByType<FallingThing>()) thing.enabled = false; Shoot(game.player.view, "Scare_start"); yield return null;
            // id, nearest allowed distance to still count as "close" (m), player speed forwards while it plays. He is in H06, H08 and H16 only;
            // the chair (H02), the door (H03) and the lights (H14) have nobody in them.
            foreach (var (id, near, speed) in new[] { ("H02", 3.5f, 0f), ("H03", 2.5f, 0f), ("H06", 1.6f, 0f), ("H08", 2.2f, 0f), ("H14", 0f, 0f), ("H14", 0f, 4.5f), ("H16", 8f, 0f) })
            {
                var binding = Array.Find(game.horror.bindings, b => b.id == id); var who = binding.shadow; Vector3 at, look; int floor;
                {
                    HorrorZone zone = null; foreach (var z in Object.FindObjectsByType<HorrorZone>()) if (z.eventId == id) zone = z;
                    at = zone.transform.position; look = zone.lookTarget != null ? zone.lookTarget.position : at + Vector3.right; floor = zone.floor < 0 ? 3 : zone.floor;
                    // The knocking door: the player stands in the corridor a step short of it.
                    if (id == "H03") { look = at; at += new Vector3(-.7f, 0, -1.8f); }
                }
                typeof(CampaignDirector).GetProperty("CurrentFloor").SetValue(game, floor);
                var flat = look - at; flat.y = 0; float yaw = Quaternion.LookRotation(flat).eulerAngles.y; game.player.Teleport(at, yaw); game.player.flashlight.enabled = true;
                for (int i = 0; i < 20; i++) yield return null;
                var home = who != null ? who.transform.position : Vector3.zero; photographer.dark = 0; photographer.watching = true; bool allOut = false; game.horror.Play(id, id == "H03" ? look : at); var eye = game.player.view; var mover = game.player.GetComponent<CharacterController>();
                var moved = binding.movingObject; var before = moved != null ? moved.position : Vector3.zero; bool dragged = false, flying = false; float shake = 0;
                float best = 99, centred = 9, seen = 0, visible = 0; int frame = 0; string name = id + (speed > 0 ? "_running" : "");
                for (float t = 0; t < 18 && (t < .3f || game.horror.IsEventRunning); t += Time.deltaTime)
                {
                    if (id == "H02")
                    {
                        // Looks back only after the chair has come to rest behind them.
                        if (Mathf.Abs(moved.position.x - before.x) > 1.2f && moved.up.y > .9f) dragged = true; if (dragged && moved.position.y > before.y + .5f) flying = true;
                        if (flying && moved.up.y < .2f) game.player.transform.rotation = Quaternion.RotateTowards(game.player.transform.rotation, Quaternion.Euler(0, yaw + 180, 0), 400 * Time.deltaTime);
                    }
                    if (id == "H03") shake = Mathf.Max(shake, Vector3.Distance(moved.position, before));
                    if (speed > 0 && mover.enabled) mover.Move(game.player.transform.forward * speed * Time.deltaTime);
                    yield return null;
                    if (id == "H14") { bool any = false; foreach (var l in binding.lights) any |= l != null && l.enabled; allOut |= !any; if (t > frame * 2.2f && frame < 6) { frame++; Shoot(eye, "Scare_" + name + "_" + frame); } continue; }
                    if (who != null && !who.activeInHierarchy) continue;
                    var face = who == null ? moved.position + Vector3.up * .3f : id == "H08" ? binding.screen.bounds.center : Array.Find(who.GetComponentsInChildren<Transform>(), x => x.name == "head").position + Vector3.up * .1f;   // the face itself must be in view
                    var head = face; var gap = (id == "H08" || who == null ? face : who.transform.position) - game.player.transform.position; gap.y = 0; visible += Time.deltaTime;
                    var v = eye.WorldToViewportPoint(head); bool onScreen = v.z > 0 && v.x > .05f && v.x < .95f && v.y > .05f && v.y < .95f;
                    if (onScreen && Physics.Linecast(eye.transform.position, head, out var hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(who != null ? who.transform : moved) && !hit.transform.IsChildOf(game.player.transform) && id != "H08" && id != "H06" && id != "H03") onScreen = false;
                    if (!onScreen) continue;
                    seen += Time.deltaTime; if (id is "H02" or "H03" or "H06" or "H16" && seen > frame * .9f && frame < 6) { frame++; Shoot(eye, "Scare_" + name + "_" + frame); }
                    float off = new Vector2(v.x - .5f, v.y - .5f).magnitude; bool better = off < centred - .03f; centred = Mathf.Min(centred, off);
                    if (gap.magnitude < best - .02f || better || (id == "H08" && seen < .5f)) { best = Mathf.Min(best, gap.magnitude); Shoot(eye, "Scare_" + name); }
                }
                photographer.watching = false; Must(photographer.dark <= 0, $"{name}: the torch stays on (out for {photographer.dark:F2} s)");
                if (id == "H14") { Must(allOut && !game.horror.IsEventRunning, name + ": every tube goes out, and it ends"); continue; }
                bool ok = best <= near && best >= .6f && seen >= .25f; failed |= !ok;
                Note($"{(ok ? "ok   " : "FAIL ")} {name}: nearest {best:F2} m (limit {near:F1}), seen for {seen:F2} s of {visible:F2} s lit");
                if (who != null) who.transform.position = home; while (game.horror.IsEventRunning) yield return null;
                if (id == "H02")
                {
                    bool still = dragged && flying && moved.up.y < .1f && moved.GetComponentInChildren<Collider>().bounds.max.z < 1.5f; foreach (var r in moved.GetComponentsInChildren<MeshRenderer>()) still &= !r.isPartOfStaticBatch;
                    failed |= !still; Note((still ? "ok   " : "FAIL ") + $" H02 chair: dragged {dragged}, thrown {flying}, lies at {moved.position:F2}, reaches z {moved.GetComponentInChildren<Collider>().bounds.max.z:F2} (walking line starts at 1.5)");
                    game.player.Teleport(new Vector3(moved.position.x + 2, before.y, 1.8f), Quaternion.LookRotation(moved.position - new Vector3(moved.position.x + 2, 0, 1.8f)).eulerAngles.y); eye.transform.localRotation = Quaternion.Euler(22, 0, 0); for (int i = 0; i < 30; i++) yield return null; Shoot(eye, "Scare_H02_chair");
                }
                if (id == "H03") { bool ok3 = shake > .01f && Vector3.Distance(moved.position, before) < .001f; failed |= !ok3; Note((ok3 ? "ok   " : "FAIL ") + $" H03 door: shook {shake * 100:F1} cm and settled back in its frame"); }
            }
            var things = Things(game); while (things.MoveNext()) yield return things.Current;
            var sightings = Sightings(game); while (sightings.MoveNext()) yield return sightings.Current;
            // When, not how: what has moved to the middle of the game must stay quiet at the start, and come once it is due.
            void Set(string p, object v) => typeof(CampaignDirector).GetProperty(p).SetValue(game, v);
            // H19: walking east from the start room. It knocks, waits until the player is beside the door, hammers, and the leaf stands still again.
            var nextZone = Array.Find(Object.FindObjectsByType<HorrorZone>(), z => z.eventId == "H19"); var leaf19 = Array.Find(game.horror.bindings, b => b.id == "H19").movingObject; var rest19 = leaf19.position; float shook = 0, beside = 99, began = -1; int shot = 0;
            game.Events.Remove("H19"); Set("CurrentFloor", 2); game.player.Teleport(new Vector3(nextZone.transform.position.x - 8.5f, .05f, 1.8f), 90); Set("Stage", CampaignStage.Explore); yield return Settle(); Must(!game.Events.Contains("H19"), "H19 waits until somebody comes along the corridor");
            for (float t = 0; t < 22 && !(t > 5 && !game.horror.IsEventRunning); t += Time.deltaTime)
            {
                game.player.GetComponent<CharacterController>().Move(Vector3.right * (t < 4.6f ? 1.9f : 0) * Time.deltaTime); yield return null; float jump = Vector3.Distance(leaf19.position, rest19);
                if (jump > .004f && began < 0) { began = t; var gap = rest19 - game.player.transform.position; gap.y = 0; beside = gap.magnitude; } shook = Mathf.Max(shook, jump); if (began > 0 && shot < 3 && t > began + shot * .3f) { shot++; Shoot(game.player.view, "Scare_H19_" + shot); }
            }
            Must(game.Events.Contains("H19") && shook > .01f && beside < 2.6f && Vector3.Distance(leaf19.position, rest19) < .001f, $"H19: the door is hammered {began:F1} s in, {beside:F1} m away, shook {shook * 100:F1} cm and stands still again");
            Set("Stage", CampaignStage.FindPhone); while (game.horror.IsEventRunning) yield return null; nextZone.enabled = false;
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

        // Whatever falls by itself: the player stands where somebody walking by could stand, looks that way, and it must come down by itself, in
        // view, with the torch on, and then lie still without blocking anybody.
        static IEnumerator Things(CampaignDirector game)
        {
            void Set(string p, object v) => typeof(CampaignDirector).GetProperty(p).SetValue(game, v);
            var zones = Object.FindObjectsByType<HorrorZone>(); foreach (var z in zones) z.enabled = false; var eye = game.player.view; game.Sightings.enabled = false; var ghosts = game.GetComponent<GhostEncounterDirector>(); ghosts.enabled = false; game.player.flashlight.enabled = true;
            var all = Object.FindObjectsByType<FallingThing>(); Array.Sort(all, (a, b) => string.CompareOrdinal(a.eventId, b.eventId)); int done = 0;
            foreach (var thing in all)
            {
                if (string.IsNullOrEmpty(thing.eventId)) continue; string id = thing.eventId; bool reader = id == "H13"; int floor = thing.floor < 0 ? 3 : thing.floor;
                game.Events.Remove(id); Set("CurrentFloor", floor); Set("Stage", thing.minimumStage); FallingThing.Reset(); float room = 0; Vector3 spot = default; bool found = false; float yaw = 0;
                foreach (var part in thing.GetComponentsInChildren<MeshRenderer>()) if (part.isPartOfStaticBatch) Must(false, id + " is static and would not be seen to move");
                if (reader) { spot = new Vector3(38.35f, BuildingLayout.Y(2), 1.6f); yaw = 180; found = true; }
                else if (thing.floor < 0) { spot = new Vector3(-36.1f, BuildingLayout.Y(3) + 2.75f, -21.1f); yaw = 0; found = true; }
                else for (float d = (thing.near + thing.far) * .5f; d < thing.far && !found; d += .4f) for (int a = 0; a < 360; a += 15)
                {
                    var p = thing.Centre + Quaternion.Euler(0, a, 0) * Vector3.forward * d; p.y = BuildingLayout.Y(floor);
                    if (!UnityEngine.AI.NavMesh.SamplePosition(p, out var ground, .3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    var from = ground.position + Vector3.up * 1.6f; if (Physics.Linecast(from, thing.Centre, out var wall, ~0, QueryTriggerInteraction.Ignore) && !wall.transform.IsChildOf(thing.transform)) continue;
                    // Out in the open rather than flat against the same wall.
                    float open_ = UnityEngine.AI.NavMesh.FindClosestEdge(ground.position, out var side, UnityEngine.AI.NavMesh.AllAreas) ? side.distance : 0; if (!found || open_ > room) { room = open_; spot = ground.position; } found = true;
                }
                if (!found) { Must(false, id + " cannot be seen from anywhere"); continue; }
                if (thing.after != null) { game.player.Teleport(thing.after.position + Vector3.back * 1.3f, 0); thing.enabled = true; yield return Settle(); Must(!thing.Fallen, id + " waits until they turn to it"); }
                if (!reader) { var flat = thing.Centre - spot; flat.y = 0; yaw = Quaternion.LookRotation(flat).eulerAngles.y; }
                game.player.Teleport(spot + Vector3.up * .05f, yaw); var start = thing.Centre; var gap = start - spot; gap.y = 0; photographer.dark = 0; photographer.watching = true;
                if (reader) { game.Events.Add(id); game.horror.Play(id, spot); } else thing.enabled = true;
                float seen = 0, moved = 0, top = 0, waited = 0, fell = 0; int frame = 0; string blocked = ""; FallingThing with = thing.next;
                for (float t = 0; t < 14 && (t < 1.5f || game.horror.IsEventRunning); t += Time.deltaTime)
                {
                    yield return null; if (reader && t > 1.9f) { var behind = thing.Centre - spot; behind.y = 0; game.player.transform.rotation = Quaternion.RotateTowards(game.player.transform.rotation, Quaternion.LookRotation(behind), 300 * Time.deltaTime); }
                    if (!reader || t > 1.9f) { var up = thing.Centre - eye.transform.position; var want = Quaternion.Euler(-Mathf.Asin(up.normalized.y) * Mathf.Rad2Deg, 0, 0); eye.transform.localRotation = Quaternion.RotateTowards(eye.transform.localRotation, want, 90 * Time.deltaTime); }
                    if (!thing.Fallen) { waited += Time.deltaTime; continue; } moved = Vector3.Distance(thing.Centre, start); if (moved > .05f) fell += Time.deltaTime; top = Mathf.Max(top, moved);
                    var v = eye.WorldToViewportPoint(thing.Centre); bool clear = thing.InTheOpen(eye.transform.position, out var hit);
                    if (thing.Falling && seen <= 0) blocked = $" (last at {v:F2}, behind {(clear ? "nothing" : hit.transform.name + " " + hit.point.ToString("F2"))}, eye {eye.transform.position:F2}, it {thing.Centre:F2})";
                    if (v.z > 0 && v.x > .03f && v.x < .97f && v.y > .03f && v.y < .97f && clear && thing.Falling) { seen += Time.deltaTime; if (seen > .1f + frame * .28f && frame < 6) { frame++; Shoot(eye, "Scare_" + id + "_" + frame); } }
                }
                photographer.watching = false; Shoot(eye, "Scare_" + id + "_end"); yield return null; done++;
                bool free = true; foreach (var c in thing.GetComponentsInChildren<Collider>()) free &= c.isTrigger;
                Must(thing.Fallen && !thing.Falling && moved > (thing.topple ? .18f : .5f) && (!thing.topple || Vector3.Angle(thing.transform.up, Vector3.up) > 45) && free, $"{id} {thing.name}: fell after {waited:F1} s, {gap.magnitude:F1} m from the player, moved {moved:F2} m in {fell:F1} s, lies at {thing.transform.position:F2} and blocks nobody");
                Must(seen > .4f, $"{id} is seen falling for {seen:F1} s{(seen > .4f ? "" : blocked)}"); Must(photographer.dark <= 0, $"{id}: the torch stays on (out for {photographer.dark:F2} s)"); if (with != null) Must(with.Fallen && !with.Falling, id + ": the second one follows");
                thing.enabled = false; eye.transform.localRotation = Quaternion.identity; while (game.horror.IsEventRunning) yield return null;
            }
            Must(done >= 9, done + " things fall by themselves");
            // A door they left open is thrown shut.
            CampaignInteractable open = null; foreach (var d in Object.FindObjectsByType<CampaignInteractable>()) if (d.action == CampaignInteractable.Action.Door && !d.permanentlyLocked && d.landingFloor == 0 && string.IsNullOrEmpty(d.requiredKey)) { open = d; break; }
            var shut = open.hinge.localRotation; open.Swing(true, open.transform.position + open.transform.forward); for (int i = 0; i < 90; i++) yield return null; float wide = Quaternion.Angle(shut, open.hinge.localRotation); open.Slam(); for (int i = 0; i < 40; i++) yield return null;
            Must(wide > 60 && Quaternion.Angle(shut, open.hinge.localRotation) < 1, $"a door left open ({wide:F0} degrees) slams shut");
            Set("Stage", CampaignStage.FindPhone); foreach (var z in zones) z.enabled = true; game.Sightings.enabled = true; ghosts.enabled = true;
        }

        // Seen without being hunted: shoes in front of the desk (H18), him walking past the far end of the side corridor of floor 5 (H15) and the face behind the glass.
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
            for (float t = 0; t < 34 && (t < 1 || game.horror.IsEventRunning); t += Time.deltaTime)
            {
                yield return null; if (!b.shadow.activeInHierarchy) continue; var to = b.shadow.transform.position - game.player.transform.position; to.y = 0; best = Mathf.Min(best, to.magnitude);
                game.player.transform.rotation = Quaternion.RotateTowards(game.player.transform.rotation, Quaternion.LookRotation(to), 120 * Time.deltaTime); seen += Time.deltaTime; if (seen > frame * 1.5f && frame < 7) { frame++; Shoot(eye, "Scare_H18_" + frame); }
            }
            Must(seen > 4 && best > .8f && best < 1.8f, $"H18 stands {best:F2} m from the desk for {seen:F1} s"); Must(!b.shadow.activeInHierarchy, "H18 leaves"); game.player.LeaveHide();

            // Nothing may stand in his way, or he would walk through it.
            var way = GhostSightings.Way; string hits = ""; for (int i = 1; i < way.Length; i++) for (float p = 0; p <= 1; p += .04f)
                foreach (var c in Physics.OverlapCapsule(Vector3.Lerp(way[i - 1], way[i], p) + Vector3.up * .4f, Vector3.Lerp(way[i - 1], way[i], p) + Vector3.up * 1.6f, .24f, ~0, QueryTriggerInteraction.Ignore))
                    if (!c.transform.IsChildOf(game.player.transform) && !(c.TryGetComponent(out CampaignInteractable d) && d == s.Door) && !hits.Contains(c.name)) hits += $" {c.name} {c.transform.position:F1}";
            Must(hits == "", "H15: his way along the corridor is clear" + hits);
            // From the stair door of floor 5 to the corner: he must pass the far end from left to right, and be gone.
            game.Events.Remove("H15"); Set("CurrentFloor", 5); Set("Stage", CampaignStage.ResearchNotice); game.player.flashlight.enabled = true; float y5 = BuildingLayout.Y(5); game.player.Teleport(new Vector3(-33f, y5 + .05f, -18), 62); yield return Settle(); Must(!s.Active, "nothing at the stair door yet");
            var mover = game.player.GetComponent<CharacterController>(); string others = ""; float shown = 0, waited = 0, first = -1, last = -1, begun = 99; frame = 0; float nearest = 99; photographer.dark = 0; photographer.watching = true;
            for (float t = 0; t < 40 && !(s.Seen > 0 && !s.Active); t += Time.deltaTime)
            {
                yield return null; if (!s.Active && s.Seen == 0) waited += Time.deltaTime; if (game.player.transform.position.x < -28f && mover.enabled) mover.Move(Vector3.right * 1.6f * Time.deltaTime); if (game.player.transform.position.x > -30) game.player.transform.rotation = Quaternion.RotateTowards(game.player.transform.rotation, Quaternion.Euler(0, 24, 0), 60 * Time.deltaTime);
                if (s.Active && begun > 90) begun = t; if (s.Active && t > begun + 1.6f + frame * .6f && frame < 14) { frame++; Shoot(eye, "Scare_H15_" + (char)('a' + frame)); }
                foreach (var skin in Object.FindObjectsByType<SkinnedMeshRenderer>()) if (skin.enabled && skin.isVisible && !skin.transform.IsChildOf(figure.transform) && skin.transform.position.z < 4 && Mathf.Abs(skin.transform.position.y - y5) < 2) others = skin.transform.root.name + "/" + skin.name;
                if (!figure.activeInHierarchy) continue; var to = figure.transform.position - game.player.transform.position; to.y = 0; nearest = Mathf.Min(nearest, to.magnitude);
                if (GhostEncounterDirector.HiddenFromPlayer(eye, figure.transform.position)) continue; var v = eye.WorldToViewportPoint(figure.transform.position + Vector3.up * 1.3f); if (v.z < 0 || v.x < 0 || v.x > 1) continue; shown += Time.deltaTime; if (first < 0) first = v.x; last = v.x;
            }
            photographer.watching = false; Must(s.Seen == 1 && game.Events.Contains("H15"), $"H15 begins at the corner, {waited:F1} s from the stair door"); Must(others == "", "H15: nobody else stands there " + others); Must(shown > 4, $"he is seen crossing for {shown:F1} s"); Must(last > first + .07f, $"he goes to the right (from {first:F2} to {last:F2} of the view)");
            Must(!figure.activeInHierarchy && nearest > 10, $"he is far off, and gone before anybody reaches him (nearest {nearest:F1} m)"); Must(photographer.dark <= 0, "H15: the torch stays on"); Shoot(eye, "Scare_H15_end"); yield return null;

            // Floor 2 at the start: nobody hunts, however long it takes and however loud it gets.
            Set("Stage", CampaignStage.Explore); Set("CurrentFloor", 2); game.player.Teleport(new Vector3(-22.6f, .05f, 1.8f), 90); ghosts.enabled = true; float quiet = ghosts.minimumQuiet; ghosts.minimumQuiet = 1; ghosts.ResetQuiet(true); bool hunted = false;
            for (float t = 0; t < 30; t += Time.deltaTime) { yield return null; hunted |= game.GhostActive || figure.activeInHierarchy; } Must(!hunted, "nobody hunts on floor 2 before floor 5");
            Set("Stage", CampaignStage.ResearchNotice); for (float t = 0; t < 40 && !game.GhostActive; t += Time.deltaTime) yield return null; Must(game.GhostActive, "after floor 5 he does (" + ghosts.Status + ")"); game.ghost.Dormant(); ghosts.enabled = false; ghosts.minimumQuiet = quiet;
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
            public Camera eyes; RenderTexture film; public bool watching; public float dark;
            void LateUpdate()
            {
                var torch = CampaignDirector.Instance.player.flashlight; if (watching && (!torch.enabled || torch.intensity < .05f)) dark += Time.deltaTime;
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
