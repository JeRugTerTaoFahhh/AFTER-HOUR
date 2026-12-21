using System.IO;
using System.Linq;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterHours.Editor
{
    // Diagnostic: renders a few daylight views of one spot of the campaign scene and lists the renderers and colliders there.
    // Batch: -executeMethod AfterHours.Editor.SpotProbe.Batch -quit  → Logs/SpotProbe_*.png and Logs/SpotProbe.txt
    public static class SpotProbe
    {
        static readonly (string name, Vector3 at, Vector3 look)[] Views =
        {
            ("F2_newspaper_table", new Vector3(36.4f, 1.65f, 1.7f), new Vector3(1, -.45f, -.45f)),
            ("F2_newspaper", new Vector3(38.35f, 1.65f, 1.55f), new Vector3(0, -.95f, -1.05f)),
            ("F5_door_glass", new Vector3(ClassE, 1.65f, 2.3f) + F5, new Vector3(0, -.02f, 1)),
            ("F5_shadow", new Vector3(ClassE + .5f, 1.65f, 2.0f) + F5, new Vector3(-.2f, -.02f, 1)),
            ("F5_lone_chair", new Vector3(11f, 1.65f, 1.9f) + F5, new Vector3(-1, -.35f, -.3f)),
            ("F5_stair_guard", new Vector3(-36.2f, 1.65f, -17.6f) + F5, new Vector3(-.75f, -.45f, -1)),
            ("F5_stair_guard_below", new Vector3(-40.6f, 1.65f - 1.5f, -22.6f) + F5, new Vector3(.45f, .25f, 1)),
            ("F4_offering", new Vector3(-35.6f, 1.6f, -17.9f) + Vector3.up * BuildingLayout.Y(4), new Vector3(.85f, -1.35f, 1.15f)),
            ("F4_offering_close", new Vector3(-35.1f, .75f, -17.5f) + Vector3.up * BuildingLayout.Y(4), new Vector3(.45f, -.62f, .78f)),
            ("F2_lobby_dressing", new Vector3(-24.9f, 1.5f, -19.6f), new Vector3(-.45f, -.55f, -1)),
            ("F5_office_chairs", new Vector3(-4.2f, 1.6f, -20.4f) + F5, new Vector3(.45f, -.4f, -1)),
            ("F5_office_plant", new Vector3(-12.3f, 1.4f, -18f) + F5, new Vector3(-1, -.75f, 1)),
            ("F5_office_floor_edge", new Vector3(-12.6f, .5f, -17.4f) + F5, new Vector3(.3f, -.45f, 1)),
            ("F5_office_floor_edge_south", new Vector3(-9f, .6f, -29f) + F5, new Vector3(.3f, -.45f, -1)),
            ("F3_lab_floor_edge", new Vector3(-8f, .6f, 12f) + F3, new Vector3(.3f, -.45f, 1)),
            ("F3_lab_chairs", new Vector3(-5f, 1.6f, 5f) + F3, new Vector3(-.8f, -.35f, 1)),
            ("F4_landing", new Vector3(-36.1f, 1.65f, -18.9f) + Vector3.up * BuildingLayout.Y(4), new Vector3(.7f, -.45f, 1)),
            ("F3_stair_figure", new Vector3(-36.1f, 1.65f + 2.7f, -21.1f) + F3, new Vector3(0, -.12f, 1)),
        };
        static Vector3 F3 => Vector3.up * BuildingLayout.Y(3);
        static Vector3 F5 => Vector3.up * BuildingLayout.Y(5);
        static float ClassE => BuildingLayout.ClassroomDoor(-45 + 4 * BuildingLayout.ClassroomWidth);
        public static Vector3 Min = new Vector3(-33f, BuildingLayout.Y(2) - .2f, -18f), Max = new Vector3(-30f, BuildingLayout.Y(2) + 2f, -16f);

        public static void Batch()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity");
            var cam = new GameObject("Probe camera").AddComponent<Camera>();
            cam.fieldOfView = 70; cam.nearClipPlane = .03f;
            var sun = new GameObject("Probe light").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = .9f; sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(.6f, .6f, .62f);
            foreach (var v in Views)
            {
                cam.transform.SetPositionAndRotation(v.at, Quaternion.LookRotation(v.look));
                AfterHoursCorridorDiagnostics.Capture(cam, "Logs/SpotProbe_" + v.name + ".png");
            }
            var bounds = new Bounds(); bounds.SetMinMax(Min, Max);
            var sb = new StringBuilder();
            foreach (var r in Object.FindObjectsByType<Renderer>().Where(r => r.enabled && r.bounds.Intersects(bounds)).OrderBy(r => r.bounds.center.x))
                sb.AppendLine($"R {Path(r.transform)} | {r.bounds.min:F2} .. {r.bounds.max:F2}");
            foreach (var c in Object.FindObjectsByType<Collider>().Where(c => c.enabled && c.bounds.Intersects(bounds)).OrderBy(c => c.bounds.center.x))
                sb.AppendLine($"C {Path(c.transform)} | {c.bounds.min:F2} .. {c.bounds.max:F2}");
            // Wall calendars must have a wall at their back: one hung in an opening looks like it floats.
            foreach (var t in Object.FindObjectsByType<Transform>().Where(t => t.name == "Wall calendar").OrderBy(t => t.position.y).ThenBy(t => t.position.x))
            {
                int backed = new[] { new Vector3(-.12f, .18f), new Vector3(.12f, .18f), new Vector3(-.12f, -.18f), new Vector3(.12f, -.18f) }.Count(o =>
                    Physics.Raycast(t.position + t.right * o.x + t.up * o.y - t.forward * .25f, t.forward, .45f, ~0, QueryTriggerInteraction.Ignore));
                sb.AppendLine($"{(backed == 4 ? "ok" : "FLOATING")} calendar {t.position:F2} wall behind {backed}/4 corners");
                cam.transform.position = t.position - t.forward * 1.9f + t.right * .5f; cam.transform.LookAt(t.position);
                AfterHoursCorridorDiagnostics.Capture(cam, $"Logs/SpotProbe_Calendar_{t.position.y:F0}_{t.position.x:F0}_{t.position.z:F0}.png");
            }
            File.WriteAllText("Logs/SpotProbe.txt", sb.ToString());
        }
        // Batch: -executeMethod AfterHours.Editor.SpotProbe.Ending -quit → Logs/Ending_*.png, through the player's own camera at night:
        // the car at the gate, its lamps out, and the professor where he appears.
        public static void Ending() => Ending(false);
        public static void EndingDraft() => Ending(true);   // with FullGameBuilder.Courtyard built afresh, nothing saved: for trying things out
        static void Ending(bool draft)
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity");
            var game = Object.FindAnyObjectByType<CampaignDirector>(); if (draft) FullGameBuilder.RebuildCourtyard(game); var set = game.endingScenery; var cam = game.player.view;
            game.player.transform.SetPositionAndRotation(game.courtyardSpawn.position, game.courtyardSpawn.rotation); cam.transform.localRotation = Quaternion.identity;
            foreach (var r in cam.GetComponentsInChildren<Renderer>()) r.enabled = false;
            set.Begin(cam); set.Drive(.35f); AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_1_coming.png"); /* the first picture only loads the textures */ AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_1_coming.png");
            set.Drive(1); AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_2_waiting.png");
            game.player.transform.position += game.player.transform.forward * 8.6f;   // where the walk ends
            for (int i = 0; i < 2; i++) AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_2_where_he_stops.png");
            set.LampsOut(); AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_3_lamps_out.png");
            game.endingGhost.transform.position = game.player.transform.position + game.player.transform.forward * 4.6f; set.Lamps(true); game.endingGhost.transform.LookAt(game.player.transform.position); game.endingGhost.SetActive(true);
            for (int i = 0; i < 2; i++) AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_4_him.png");
            game.endingGhost.SetActive(false); game.player.flashlight.enabled = false; set.ShowMorning(cam); cam.fieldOfView = 50;
            cam.transform.SetPositionAndRotation(set.morning.position, set.morning.rotation); AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_5_morning.png"); AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_5_morning.png");
            cam.transform.position = set.morningEnd.position; AfterHoursCorridorDiagnostics.Capture(cam, "Logs/Ending_6_notice.png");
        }
        // Batch: -executeMethod AfterHours.Editor.SpotProbe.Props -quit → Logs/SpotProps_<name>.png, one daylight shot in front of the
        // first instance of each named prop (in the environment pass, so it can be checked before promotion).
        public static void Props()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity");
            var cam = new GameObject("Probe camera").AddComponent<Camera>();
            cam.fieldOfView = 60; cam.nearClipPlane = .03f;
            var sun = new GameObject("Probe light").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = .9f; sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(.6f, .6f, .62f);
            var all = Object.FindObjectsByType<Transform>();
            foreach (var (name, distance, height, lift) in new[] { ("Drinking water", 2.6f, 1.4f, .5f), ("Shrine shelf", 2.2f, -.4f, 0f), ("Plastic stool", 1.6f, 1f, .3f), ("Backpack", 1.2f, .5f, .2f), ("Mop bucket", 2f, .9f, .4f), ("Potted plant", 1.6f, .7f, .3f), ("Lobby bin", 1.4f, .8f, .3f), ("Office chair", 1.9f, .8f, .5f),
                         ("Plastic armchair", 2f, 1.1f, .4f), ("Fire alarm call point", 1.1f, .1f, 0f), ("Electrical panel", 1.8f, .1f, 0f), ("Old steel desk", 2.6f, 1.3f, .5f),
                         ("Storage rack", 2.8f, .5f, .9f), ("Rubbish bag", 1.6f, 1f, .3f), ("Wall clock", 1.4f, -.4f, 0f), ("Plastic chair", 2f, 1.1f, .4f),
                         ("Chair stack", 2.2f, .9f, .6f), ("Filing cabinet", 2.4f, .4f, .8f), ("Wet floor sign", 1.6f, .6f, .3f), ("Cleaner bottle", 1.1f, .7f, .1f), ("Low cabinet", 2.2f, .9f, .5f), ("Air conditioner", 2.2f, -.8f, 0f),
                         ("Bench / exit", 1.9f, 1.1f, .4f), ("Wall calendar", 1.6f, 0f, 0f), ("Key cabinet", .95f, .05f, 0f), ("Key cabinet open", .95f, .05f, 0f), ("Key sign-out sheet", .75f, .05f, 0f), ("Old newspaper", .8f, .75f, 0f), ("Open notebook", .75f, .6f, 0f),
                         ("Merit-making notice", .75f, .05f, 0f), ("UPS circuit chart", 1.1f, .05f, 0f), ("Open carton", 1.3f, .8f, .2f), ("Building Services memo", .75f, .05f, 0f), ("Research notice", .75f, .05f, 0f),
                         ("Lost property notice", .75f, .05f, 0f), ("Building directory", 1.2f, .05f, 0f), ("Missing student records", .7f, .55f, 0f), ("Network maintenance log", .7f, .55f, 0f),
                         ("Old leaflet / substitute", .7f, .6f, 0f), ("Old leaflet / dusk", .8f, .05f, 0f), ("Old leaflet / call at night", .7f, .6f, 0f) })
            {
                if (name == "Key cabinet open")
                {
                    var box = Object.FindAnyObjectByType<KeyCabinet>(); if (box == null) continue;
                    box.door.localRotation = Quaternion.Euler(0, box.openAngle, 0);
                    var shot = box.transform.position + box.transform.right * (box.openAngle > 0 ? .17f : -.17f);
                    cam.transform.position = shot - box.transform.forward * .95f + Vector3.up * .05f; cam.transform.LookAt(shot);
                    AfterHoursCorridorDiagnostics.Capture(cam, "Logs/SpotProps_Key_cabinet_open.png"); continue;
                }
                var t = all.Where(x => x.name == name).OrderBy(x => x.position.y).ThenBy(x => x.position.x).FirstOrDefault();
                if (t == null) { File.AppendAllText("Logs/SpotProbe.txt", "missing " + name + "\n"); continue; }
                var target = t.position + Vector3.up * lift;
                var front = -t.forward;
                // Prefer a view from the front; swing round until nothing (wall, shelf) sits between camera and prop.
                Vector3 best = target + front * distance + Vector3.up * height;
                foreach (float swing in new[] { 20f, -20f, 50f, -50f, 80f, -80f, 0f })
                {
                    var dir = Quaternion.Euler(0, swing, 0) * front;
                    var p = target + dir * distance + Vector3.up * height;
                    if (!Physics.Linecast(target + Vector3.up * .15f + dir * .45f, p)) { best = p; break; }
                }
                cam.transform.position = best;
                cam.transform.LookAt(target);
                AfterHoursCorridorDiagnostics.Capture(cam, "Logs/SpotProps_" + name.Replace(' ', '_').Replace("/", "") + ".png");
            }
        }        static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
    }
}
