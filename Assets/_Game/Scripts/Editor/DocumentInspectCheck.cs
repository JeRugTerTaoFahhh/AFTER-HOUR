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
    // Plays the scene; looks at every readable paper and the key cabinet with the player's own eye ray (nothing may stand in the way);
    // photographs the lock and the server screens and checks that the pointer reaches their controls; then picks the newspaper up, turns it over, opens the description with the real E key and puts it back.
    // Batch (WITHOUT -quit): -executeMethod AfterHours.Editor.DocumentInspectCheck.Batch → Logs/Inspect_*.png, Logs/DocumentInspect.txt
    // Never starts a new game, so the player's checkpoint save is not touched.
    public static class DocumentInspectCheck
    {
        const string Flag = "AfterHours.DocumentInspect", Log = "Logs/DocumentInspect.txt";

        static readonly System.Collections.Generic.HashSet<string> Story = new System.Collections.Generic.HashSet<string> { "research_notice", "merit_flyer", "night_memo", "keybox_log", "newspaper_fire", "student_note", "records", "computer_log", "resistor_1", "resistor_2", "resistor_3", "belief_substitute", "belief_dusk", "belief_rollcall" };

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
            // The player's own language and keys are put back whatever happens.
            string own = Keys.Kept; bool english = Lang.English; Keys.Reset(); Lang.English = false; var run = Run();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); } catch (Exception e) { Note("STOP " + e.Message); break; }
                if (!more) break;
                yield return run.Current;
            }
            Keys.Kept = own; Lang.English = english; PlayerPrefs.Save(); EditorApplication.ExitPlaymode();
        }

        static IEnumerator Run()
        {
            var game = CampaignDirector.Instance; CampaignDirector.KeepSave = true; var hud = game.hud;
            yield return Frames(5);
            CampaignInteractable paper = null;
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>()) if (i.id == "newspaper_fire") paper = i;
            Must(paper != null && paper.document != null && paper.document.model != null, "newspaper has a document with a model");
            Must(InputSystem.settings != null, "input system present");
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keys = InputSystem.AddDevice<Keyboard>(); keys.MakeCurrent();
            game.SetScreen(CampaignDirector.Screen.Game);
            int lying = 0; foreach (var r in game.codes.resistors) if (r.gameObject.activeSelf) lying++;
            Must(lying == 3, "one resistor for each digit lies about (" + lying + ")");
            foreach (var r in game.codes.resistors) r.gameObject.SetActive(true);
            Physics.SyncTransforms();   // all six places must be within reach
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>())
                if (Story.Contains(i.id) || i.action == CampaignInteractable.Action.KeyBox || i.action == CampaignInteractable.Action.Terminal) Must(Reachable(i, out var how), "a standing player can press " + i.id + " / " + i.name + how);
            Ears();
            // The eye need not be dead on a sheet on a table: five degrees off it must still be the thing meant.
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>())
            {
                if (!i.Small || i.GetComponentInChildren<Collider>() == null || !i.CanInteract(game.player)) continue; int near = 0, looks = 0; string instead = ""; var centre = i.GetComponentInChildren<Collider>().bounds.center;
                for (int a = 0; a < 360; a += 30)
                {
                    var at = centre + Quaternion.Euler(0, a, 0) * Vector3.forward * 1.1f;
                    if (!Physics.Raycast(new Vector3(at.x, centre.y + .25f, at.z), Vector3.down, out var ground, 3, ~0, QueryTriggerInteraction.Ignore) || !UnityEngine.AI.NavMesh.SamplePosition(ground.point, out _, .25f, ~0) || Physics.CheckCapsule(ground.point + Vector3.up * .36f, ground.point + Vector3.up * 1.5f, .3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    game.player.Teleport(ground.point + Vector3.up * .05f); Physics.SyncTransforms(); var eye = game.player.view.transform; if (Physics.Linecast(eye.position, centre, out var wall, ~0, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<SliceInteractable>() != i && (wall.point - centre).magnitude > .05f) continue;
                    foreach (var off in new[] { new Vector2(5, 0), new Vector2(-5, 0), new Vector2(0, 5), new Vector2(0, -5) }) { looks++; eye.rotation = Quaternion.LookRotation(centre - eye.position) * Quaternion.Euler(off.x, off.y, 0); var got = game.player.Aim(out _); if (got == i) near++; else instead = (got != null ? got.name : "nothing") + " from " + eye.position.ToString("F2") + " to " + centre.ToString("F2"); }
                }
                if (looks > 0) Must(near >= looks * .7f, $"aiming 5 degrees beside {i.id} / {i.name} still finds it ({near} of {looks}) {instead}"); else Note("       nowhere to stand within 1.1 m of " + i.id + " / " + i.name);
            }
            // Posters and small notices hang in many places, some behind furniture: one of each kind within reach is enough.
            var papers = new System.Collections.Generic.Dictionary<string, (CampaignDocument document, int all, int within)>();
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>())
            {
                if (i.document == null || Story.Contains(i.id) || i.action != CampaignInteractable.Action.Note) continue;
                papers.TryGetValue(i.id, out var n); papers[i.id] = (i.document, n.all + 1, n.within + (Reachable(i, out _) ? 1 : 0));
            }
            Must(papers.Count == 5, papers.Count + " kinds of sheet can be looked at besides the story papers: " + string.Join(", ", papers.Keys));
            foreach (var p in papers) Must(p.Value.all == 1, p.Key + " can be looked at in one place only");
            foreach (var p in papers) Must(p.Value.within > 0, p.Key + ": " + p.Value.within + " of " + p.Value.all + " within reach");
            var shots = PuzzleShots(game, hud); while (shots.MoveNext()) yield return shots.Current;   // stepped here, so Guard sees its failures
            game.SetScreen(CampaignDirector.Screen.Game); yield return Frames(2);
            var named = KeyShots(game, hud, keys); while (named.MoveNext()) yield return named.Current;
            game.SetScreen(CampaignDirector.Screen.Game); yield return Frames(2);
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
            Keys.Set(Act.Interact, Key.G); yield return Press(keys, Key.E); Must(!hud.Describing, "with another key chosen, E does nothing"); yield return Press(keys, Key.G); Must(hud.Describing, "and the chosen key opens it"); yield return Press(keys, Key.G); Keys.Reset();
            yield return Press(keys, Key.Escape); yield return Frames(2);
            Must(game.CurrentScreen == CampaignDirector.Screen.Game && !hud.Inspector.IsOpen, "Esc puts the newspaper back");
            Must(game.Events.Contains("H13"), "the scare after putting it back still fires");
            game.OpenJournal(paper.document); yield return Frames(3);
            Must(hud.Inspector.IsOpen, "the journal opens the same view"); game.ClosePanel(); yield return Frames(2);
            // Everything readable is held up the same way; its description replaces it on the whole screen, in Thai and in English, and must fit there. OpenJournal never writes the player's save.
            var all = new System.Collections.Generic.List<CampaignDocument>(game.documents); foreach (var p in papers) if (!all.Contains(p.Value.document)) all.Add(p.Value.document);
            Must(all.Count == 15 + 5, all.Count + " things to hold");
            foreach (bool english in new[] { false, true }) foreach (var d in all)
            {
                Lang.English = english;
                Must(d.model != null, d.id + " has a model to hold"); game.Collected.Add(d.id); game.OpenJournal(d); yield return Frames(3);
                Must(hud.Inspector.IsOpen, d.id + " is held up in 3D"); hud.Inspector.Flip(); hud.Inspector.Turn(new Vector2(12, 6)); yield return Frames(2); hud.Inspector.ResetView();
                yield return Press(keys, Key.E); Must(hud.Describing, d.id + " opens its description with E"); yield return Wait(.3f); int shown = 0;
                foreach (var t in hud.GetComponentsInChildren<UnityEngine.UI.Text>())
                    if (t.name == "Description")
                    {
                        Must(t.preferredHeight <= t.rectTransform.rect.height && t.preferredWidth <= t.rectTransform.rect.width + 1, d.id + " description fits (" + t.preferredWidth.ToString("F0") + " x " + t.preferredHeight.ToString("F0") + ")"); shown++;
                        int latin = 0, thai = 0; foreach (char c in t.text + game.NoteTitle) if (c >= 'a' && c <= 'z') latin++; else if (c >= '\u0e00' && c <= '\u0e7f') thai++; Must((english ? thai == 0 && latin > 12 : latin < 12) && t.text.IndexOf('|') < 0 && t.text.IndexOf('<') < 0 && t.text.IndexOf('{') < 0, d.id + (english ? " is told in English" : " is written in Thai"));
                    }
                Must(shown == 1, d.id + " shows one description"); foreach (var r in hud.GetComponentsInChildren<UnityEngine.UI.RawImage>()) Must(r.name != "Held document", d.id + " is out of the way while its description is open");
                Shoot(hud, "Held_" + d.id + (english ? "_en" : "")); game.ClosePanel(); yield return Frames(2);
            }
            // The phone with a signal, before and after the message, in both languages.
            void Put(string property, object value) => typeof(CampaignDirector).GetProperty(property).SetValue(game, value); var stage = game.Stage;
            foreach (bool english in new[] { false, true })
            {
                Lang.English = english; Put("NetworkOnline", true); Put("ChaseSurvived", true); string tail = english ? "_en" : "";
                Put("Stage", CampaignStage.SendHelp); game.SetScreen(CampaignDirector.Screen.Phone); yield return Frames(3); Shoot(hud, "Phone_1_ask" + tail); if (english) Thailess(hud, "the phone"); game.ClosePanel(); yield return Frames(2);
                Put("Stage", CampaignStage.Escape); game.SetScreen(CampaignDirector.Screen.Phone); yield return Frames(3); Shoot(hud, "Phone_2_sent" + tail); if (english) Thailess(hud, "the phone's messages"); game.ClosePanel(); yield return Frames(2);
            }
            Put("NetworkOnline", false); Put("ChaseSurvived", false); Put("Stage", stage);
            // The office key was picked up above, so the cabinet stands open: the lock is shown by itself.
            typeof(CampaignDirector).GetProperty("LockFeedback").SetValue(game, ""); game.SetScreen(CampaignDirector.Screen.Lock); yield return Frames(3); Must(hud.Puzzles.IsOpen, "the lock is open in English"); Thailess(hud, "the lock"); Shoot(hud, "Puzzle_en_1_lock"); game.ClosePanel(); yield return Frames(2);
            var panel = game.puzzle; var was = panel.Snapshot(); bool solved = panel.Solved; panel.Restore(false); game.SetScreen(CampaignDirector.Screen.Puzzle); yield return Wait(.5f); Thailess(hud, "the panel"); Shoot(hud, "Puzzle_en_2_panel");
            panel.Restore(false, new RecoverySnapshot { breakers = RecoveryRules.Needed }); panel.Press(); yield return Frames(3); Thailess(hud, "the cabinet's question"); Shoot(hud, "Puzzle_en_3_code"); panel.Restore(true); yield return Frames(3); Thailess(hud, "the panel, solved"); Shoot(hud, "Puzzle_en_4_online"); panel.Restore(solved, was); game.ClosePanel(); Lang.English = false; yield return Frames(2);
            game.SetScreen(CampaignDirector.Screen.Phone); yield return Frames(3); Must(hud.Inspector.IsOpen, "the phone is held in 3D while there is no signal"); yield return Wait(.5f); Shoot(hud, "Held_phone");
            hud.Inspector.Flip(); yield return Wait(.8f); Shoot(hud, "Held_phone_back"); game.ClosePanel(); yield return Frames(2); Must(!hud.Inspector.IsOpen, "the phone goes away");
            Note("INSPECT PASS");
        }

        static void Thailess(CampaignHUD hud, string where)
        {
            foreach (var t in hud.GetComponentsInChildren<UnityEngine.UI.Text>()) if (t.enabled) foreach (char c in t.text) if (c >= '\u0e00' && c <= '\u0e7f') Must(false, where + ": \"" + t.text + "\" is not in English");
            Note("ok    " + where + " is all in English");
        }
        // The microphone's ear, fed with made-up sound: a quiet room, a fan and a distant hum are silence; talking and shouting are not.
        static void Ears()
        {
            float Say(float room, float voice, out float strength)
            {
                var ear = new SliceMicrophone.Ear(); var s = new float[2205]; var rng = new System.Random(7); float loud = 0; strength = 0;
                for (int f = 0; f < 60 * 6; f++)
                {
                    float t = f / 60f, level = t > 4 ? voice * (.6f + .4f * Mathf.Sin(t * 9)) : 0;
                    for (int i = 0; i < s.Length; i++) s[i] = .01f + (float)(rng.NextDouble() * 2 - 1) * room * 1.73f + Mathf.Sin(i * .027f) * level * 1.41f;
                    ear.Feed(s, s.Length, 1 / 60f, 1); if (ear.Loud) { loud += 1 / 60f; strength = Mathf.Max(strength, ear.Strength); }
                }
                return loud;
            }
            Must(Say(.0015f, 0, out _) == 0, "a quiet room is silence"); Must(Say(.012f, 0, out _) == 0, "a fan is learnt and is silence");
            float talk = Say(.0015f, .03f, out float soft), shout = Say(.0015f, .2f, out float hard), noisy = Say(.012f, .08f, out _);
            Must(talk > 1, $"talking is heard ({talk:F1} of 2 s)"); Must(shout > 1.5f && hard > soft, $"a shout is heard and is stronger ({hard:F2} against {soft:F2})"); Must(noisy > 1, $"talking over a fan is heard ({noisy:F1} of 2 s)");
        }

        // The same test SlicePlayer makes: 2.5 m from the eyes, triggers ignored, first collider hit must belong to the thing.
        static bool Reachable(CampaignInteractable item, out string how)
        {
            int good = 0, free = 0; float best = 99;
            foreach (var target in item.GetComponentsInChildren<Collider>())
                for (float d = .5f; d < 2.2f; d += .15f)
                    for (int a = 0; a < 360; a += 15)
                    {
                        var at = target.bounds.center + Quaternion.Euler(0, a, 0) * Vector3.forward * d;
                        if (!Physics.Raycast(new Vector3(at.x, target.bounds.center.y + .25f, at.z), Vector3.down, out var ground, 3, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (!UnityEngine.AI.NavMesh.SamplePosition(ground.point, out _, .25f, ~0)) continue;
                        if (Physics.CheckCapsule(ground.point + Vector3.up * .36f, ground.point + Vector3.up * 1.5f, .3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        free++; var eye = ground.point + Vector3.up * 1.65f;
                        if (!Physics.Raycast(eye, target.bounds.center - eye, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<CampaignInteractable>() != item) continue;
                        good++; best = Mathf.Min(best, d);
                    }
            how = $"  ({good} of {free} free spots, nearest {best:F2} m)"; return good >= 3;
        }

        // The one word left while playing: the key beside the ring for the first three things used, and once under a desk.
        static IEnumerator KeyShots(CampaignDirector game, CampaignHUD hud, Keyboard keys)
        {
            var mouse = Mouse.current == null ? InputSystem.AddDevice<Mouse>() : null;   // batch mode has none, and without one the player stands still
            var player = game.player; var tilt = typeof(SlicePlayer).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var label = System.Array.Find(hud.GetComponentsInChildren<UnityEngine.UI.Text>(true), t => t.name == "Key to use"); var canvas = (RectTransform)hud.GetComponentInChildren<Canvas>().transform; bool found = false;
            var ring = System.Array.Find(hud.GetComponentsInChildren<UnityEngine.UI.RawImage>(true), t => t.name == "Reach mark");
            Vector2 At(Component of = null) { var p = canvas.InverseTransformPoint((of != null ? of : label).transform.position); return new Vector2(p.x / canvas.rect.width, p.y / canvas.rect.height); }   // from the middle, in parts of the screen
            foreach (var i in Object.FindObjectsByType<CampaignInteractable>())
            {
                if (found) break; if (!i.Small || i.GetComponentInChildren<Collider>() == null || !i.CanInteract(player)) continue; var centre = i.GetComponentInChildren<Collider>().bounds.center;
                for (int a = 0; a < 360 && !found; a += 45)
                {
                    var at = centre + Quaternion.Euler(0, a, 0) * Vector3.forward * 1.1f; if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(at.x, centre.y - .8f, at.z), out var floor, .5f, ~0)) continue;
                    player.Teleport(floor.position + Vector3.up * .05f); var way = Quaternion.LookRotation(centre - player.view.transform.position).eulerAngles; player.Teleport(floor.position + Vector3.up * .05f, way.y); tilt.SetValue(player, Mathf.DeltaAngle(0, way.x)); yield return Frames(20); found = player.Target == i;
                }
            }
            Must(found, "something small is under the ring"); Must(label.enabled && label.text == "E" && label.color.a > .5f, "the key is named beside the ring"); var p1 = At(); Must(Mathf.Abs(p1.x) < .3f && Mathf.Abs(p1.y) < .3f, "and near the middle of the screen " + p1.ToString("F2")); var p0 = At(ring); Must(ring.enabled && Mathf.Abs(p0.x) < .3f && Mathf.Abs(p0.y) < .3f && p1.x > p0.x && p1.x - p0.x < .03f && Mathf.Abs(p1.y - p0.y) < .01f, "and the ring is on the thing, beside it " + p0.ToString("F2")); Shoot(hud, "Key_1_ring");
            Keys.Set(Act.Interact, Key.G); yield return Frames(2); Must(label.text == "G", "with another key chosen, that one is named"); Keys.Reset();
            for (int n = 0; n < 3; n++) { yield return Press(keys, Key.E); if (game.CurrentScreen != CampaignDirector.Screen.Game) game.SetScreen(CampaignDirector.Screen.Game); yield return Frames(20); }
            Must(!label.enabled, "after three things used it is gone");
            var desk = System.Array.Find(Object.FindObjectsByType<CampaignInteractable>(), i => i.action == CampaignInteractable.Action.Hide && i.hidePoint != null); desk.Use(player); yield return Frames(3); var p2 = At();
            Must(player.Hidden && label.enabled && label.text == "E" && Mathf.Abs(p2.x) < .1f && Mathf.Abs(p2.y) < .1f, "under a desk the key that leaves it is named " + p2.ToString("F2")); Shoot(hud, "Key_2_hidden");
            yield return Press(keys, Key.E); Must(!player.Hidden, "and it leaves the desk"); desk.Use(player); yield return Frames(3); Must(player.Hidden && !label.enabled, "it is named only once"); player.LeaveHide(); yield return Frames(2); if (mouse != null) InputSystem.RemoveDevice(mouse);
        }

        static IEnumerator PuzzleShots(CampaignDirector game, CampaignHUD hud)
        {
            game.OpenKeyLock(); yield return Frames(3); Must(hud.Puzzles.IsOpen, "the key cabinet opens the lock close-up");
            foreach (var b in hud.Puzzles.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (b.name.StartsWith("Wheel") || b.name.StartsWith("Turn")) Must(b.colors.highlightedColor.a == 0 && b.colors.pressedColor.a == 0, "nothing lights up under the pointer on " + b.name);
            Points(hud, new Vector2(513, 440), "Wheel 0 down"); Points(hud, new Vector2(513, 690), "Wheel 0 up"); Points(hud, new Vector2(1040, 690), "Wheel 2 up"); Points(hud, new Vector2(1405, 574), "Turn knob");
            hud.Puzzles.Turn(0, 1); hud.Puzzles.Turn(0, 1); hud.Puzzles.Turn(1, -1); yield return Wait(.07f); Shoot(hud, "Puzzle_1_turning");
            yield return Wait(.8f); Must(game.LockDigits[0] == 2 && game.LockDigits[1] == 9, "wheels turn both ways");
            hud.Puzzles.TurnKnob(); yield return Wait(.12f); Must(hud.Puzzles.KnobBusy, "the knob moves"); yield return Wait(.8f);
            Must(game.CurrentScreen == CampaignDirector.Screen.Lock && !game.KeyCabinetOpen, "a wrong code keeps the cabinet shut"); Shoot(hud, "Puzzle_2_wrong_code");
            game.ClosePanel(); yield return Frames(2); Must(!hud.Puzzles.IsOpen, "stepping back closes the lock");
            for (int i = 0; i < 3; i++) game.LockDigits[i] = 0;

            // Restore only redraws, and the breakers are set through it: none of this is written to the player's save.
            var puzzle = game.puzzle; var before = puzzle.Snapshot(); bool solved = puzzle.Solved;
            puzzle.Restore(false); game.SetScreen(CampaignDirector.Screen.Puzzle); yield return Wait(.8f);
            for (int i = 0; i < RecoveryRules.Count; i++) Points(hud, new Vector2(130 + i * 184.4f, 680), "Breaker " + i);
            Points(hud, new Vector2(1715, 670), "Start"); Must(puzzle.Load == RecoveryRules.Capacity, "the UPS starts out full"); Shoot(hud, "Puzzle_3_panel");
            puzzle.Restore(false, new RecoverySnapshot { breakers = 1 << 0 | 1 << 1 | 1 << 3 | 1 << 5 }); yield return Wait(.8f); Must(puzzle.RoomLit, "the room light can stay on until the last one"); Shoot(hud, "Puzzle_4_three_ready");
            puzzle.Restore(false, new RecoverySnapshot { breakers = 1 << 1 | 1 << 3 | 1 << 5 }); yield return Wait(.8f); Must(!puzzle.RoomLit, "its breaker puts the room light out"); Shoot(hud, "Puzzle_5_dark");
            puzzle.Restore(false, new RecoverySnapshot { breakers = RecoveryRules.Needed }); yield return Wait(.8f); Must(puzzle.Complete, "the four on the note are exactly enough"); Shoot(hud, "Puzzle_6_ready");
            // The cabinet's question. Typing here is what the buttons and the number keys do; a wrong code must not start anything.
            puzzle.Press(); yield return Frames(3); Must(puzzle.Asking && !puzzle.Booting, "with power on, the cabinet asks for its code");
            Points(hud, new Vector2(836, 201), "Key 1"); Points(hud, new Vector2(1040, 291), "Key 9"); Points(hud, new Vector2(938, 336), "Key 0");
            puzzle.Type(1); puzzle.Type(2); yield return Frames(3); Shoot(hud, "Puzzle_8_code"); puzzle.Type(game.codes.Pin == "123" ? 4 : 3); yield return Frames(3);
            Must(puzzle.Refused && !puzzle.Booting && puzzle.Typed == "", "a wrong code is refused"); Shoot(hud, "Puzzle_9_refused");
            for (int d = 0; d < 10; d++) { int longs = 0; for (int i = 0; i < 5; i++) if (MorseLamp.Long(d, i)) longs++; Must(longs == (d == 0 ? 5 : d <= 5 ? 5 - d : d - 5), "Morse " + d); }
            puzzle.Restore(true); yield return Frames(3); Shoot(hud, "Puzzle_7_online");
            puzzle.Restore(solved, before);
            // Only one set of breakers may start the network.
            int ways = 0; for (int b = 0; b < 1 << RecoveryRules.Count; b++) if (RecoveryRules.Complete(b)) ways++;
            Must(ways == 1, "one way to set the breakers (" + ways + ")");
        }
        // Asks the canvas what the mouse would hit at a spot of the 1920 x 1080 layout.
        static void Points(CampaignHUD hud, Vector2 at, string expected)
        {
            var frame = (RectTransform)hud.GetComponentInChildren<Canvas>().transform.Find("Reference frame"); var world = frame.TransformPoint(new Vector3(at.x - 960, 540 - at.y));
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            hud.GetComponentInChildren<UnityEngine.UI.GraphicRaycaster>().Raycast(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = world }, hits);
            Must(hits.Count > 0 && hits[0].gameObject.name == expected, "pointer at " + at + " reaches " + expected + (hits.Count > 0 ? " (got " + hits[0].gameObject.name + ")" : " (got nothing)"));
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        static IEnumerator Wait(float s) { float until = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < until) yield return null; }
        static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key)); yield return Frames(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState()); yield return Frames(2);
        }

        // The HUD is an overlay canvas, which no camera sees: hang it in front of a plain camera (no film grain or grading, which the
        // overlay never gets either) for one picture, and lay it out again at the picture's size so the letters are sharp.
        static void Shoot(CampaignHUD hud, string name)
        {
            var canvas = hud.GetComponentInChildren<Canvas>(); var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            var cam = new GameObject("Shot camera").AddComponent<Camera>(); cam.transform.position = new Vector3(0, -900, 0); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.02f, .02f, .025f); cam.nearClipPlane = .1f; cam.farClipPlane = 2;
            var rt = new RenderTexture(1920, 1080, 24);
            if (hud.Inspector != null && hud.Inspector.IsOpen) hud.Inspector.Eye.Render();
            cam.targetTexture = rt; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1;
            scaler.enabled = false; scaler.enabled = true; foreach (var text in canvas.GetComponentsInChildren<UnityEngine.UI.Text>()) text.SetAllDirty();
            Canvas.ForceUpdateCanvases(); cam.Render();
            RenderTexture.active = rt; var t = new Texture2D(1920, 1080, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); t.Apply();
            File.WriteAllBytes("Logs/" + name + ".png", t.EncodeToPNG());
            RenderTexture.active = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; scaler.enabled = false; scaler.enabled = true;
            cam.targetTexture = null; Object.DestroyImmediate(cam.gameObject); Object.DestroyImmediate(t); rt.Release();
        }
    }
}
