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
            ("Branch_S", new Vector3(-22.6f, 1.65f, -10f), new Vector3(0, -.05f, -1)),
            ("Branch_SW", new Vector3(-21f, 1.65f, -12f), new Vector3(-.35f, -.05f, -1)),
            ("Lobby_E", new Vector3(-28f, 1.65f, -18f), new Vector3(1, -.08f, -.1f)),
            ("Close_1", new Vector3(-22.6f, 1.2f, -16f), new Vector3(.3f, -.2f, -1)),
            ("Close_2", new Vector3(-22.6f, 1.2f, -16f), new Vector3(-.3f, -.2f, -1)),
            ("Lobby_N", new Vector3(-24f, 1.65f, -21f), new Vector3(.2f, -.05f, 1)),
        };
        public static Vector3 Min = new Vector3(-28f, -.2f, -23f), Max = new Vector3(-16f, 3.6f, -12f);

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
            File.WriteAllText("Logs/SpotProbe.txt", sb.ToString());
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
            foreach (var (name, distance, height, lift) in new[] { ("Drinking water", 2.6f, 1.4f, .5f), ("Shrine shelf", 2.2f, -.4f, 0f), ("Plastic stool", 1.6f, 1f, .3f),
                         ("Plastic armchair", 2f, 1.1f, .4f), ("Fire alarm call point", 1.1f, .1f, 0f), ("Electrical panel", 1.8f, .1f, 0f), ("Old steel desk", 2.6f, 1.3f, .5f),
                         ("Storage rack", 2.8f, .5f, .9f), ("Rubbish bag", 1.6f, 1f, .3f), ("Wall clock", 1.4f, -.4f, 0f), ("Plastic chair", 2f, 1.1f, .4f),
                         ("Chair stack", 2.2f, .9f, .6f), ("Filing cabinet", 2.4f, .4f, .8f), ("Wet floor sign", 1.6f, .6f, .3f), ("Cleaner bottle", 1.1f, .7f, .1f), ("Low cabinet", 2.2f, .9f, .5f), ("Air conditioner", 2.2f, -.8f, 0f),
                         ("Key cabinet", .95f, .05f, 0f), ("Key cabinet open", .95f, .05f, 0f), ("Key sign-out sheet", .75f, .05f, 0f), ("Old newspaper", .8f, .75f, 0f), ("Open notebook", .75f, .6f, 0f),
                         ("Merit-making notice", .75f, .05f, 0f), ("Building Services memo", .75f, .05f, 0f), ("Research notice", .75f, .05f, 0f),
                         ("Missing student records", .7f, .55f, 0f), ("Network maintenance log", .7f, .55f, 0f) })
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
                AfterHoursCorridorDiagnostics.Capture(cam, "Logs/SpotProps_" + name.Replace(' ', '_') + ".png");
            }
        }        static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
    }
}
