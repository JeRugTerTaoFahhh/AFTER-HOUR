using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AfterHours.Editor
{
    // In-place repair only. Never calls the campaign builder, replaces rooms, or changes story doors.
    public static class CampaignLevelRepair
    {
        const string Docs = "Assets/_Game/Documentation/";
        static bool busy;
        [Serializable] public class Result
        {
            public string scene, timeUtc, phase, backup;
            public bool sceneSaved, navMeshRebuilt, playModeTested;
            public int repairedSteps, missingColliders, duplicatePanels, enabledLights, totalLights, supportSamples, headroomSamples;
            public List<string> changes = new List<string>(), errors = new List<string>(), review = new List<string>();
        }
        static Result current;
        static T[] InScene<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        static Transform Named(Scene scene, string name) => InScene<Transform>(scene).FirstOrDefault(t => t.name == name);
        static void Write(string phase)
        {
            current.phase = phase; current.timeUtc = DateTime.UtcNow.ToString("o");
            Directory.CreateDirectory(Docs);
            File.WriteAllText(Docs + "LevelRepairResults.json", JsonUtility.ToJson(current, true));
        }
        static CampaignDirector OpenCampaign()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before repairing or baking.");
            var scene = SceneManager.GetActiveScene();
            var game = InScene<CampaignDirector>(scene).SingleOrDefault();
            if (game == null || string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Open the existing saved campaign scene first.");
            if (Named(scene, "Physical Stairwell") == null) throw new InvalidOperationException("Physical Stairwell is missing; this repair does not rebuild the campaign.");
            return game;
        }
        [MenuItem("AFTER HOURS/Level Repair/1 Repair Open Campaign (no rebuild)")]
        public static void RepairOpenCampaign()
        {
            if (busy) return;
            var game = OpenCampaign(); var scene = game.gameObject.scene;
            current = new Result { scene = scene.path };
            busy = true; Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("AFTER HOURS technical level repair");
            try
            {
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save scene before backup.");
                Directory.CreateDirectory("Backups");
                current.backup = "Backups/BeforeTechnicalRepair_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmssfff", CultureInfo.InvariantCulture) + ".unity";
                File.Copy(scene.path, current.backup, false);
                string notePath = "Assets/_Game/ScriptableObjects/research_notice.asset";
                if (File.Exists(notePath)) File.Copy(notePath, current.backup + ".research_notice.asset", false);
                Write("Repairing stair colliders"); RepairStairs(game);
                Write("Concealing office key"); RepairKey(game);
                Write("Repairing structural seams"); RepairStructure(scene);
                Write("Configuring night lighting"); ConfigureLighting(game);
                Physics.SyncTransforms();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(scene);
                current.sceneSaved = EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
                if (!current.sceneSaved) throw new IOException("Scene save failed.");
                Inspect(game, false);
                current.review.Add("Geometry changed: run step 2 to rebuild navigation, then step 3 to validate it. WASD/Shift, AI, saves, visuals and performance still require Play Mode.");
                Write("Scene repaired and saved; navigation rebuild and Play Mode pending");
            }
            catch (Exception e) { if (!current.sceneSaved) Undo.RevertAllDownToGroup(group); current.errors.Add(e.ToString()); Write("Failed; inspect results and backup before retrying"); throw; }
            finally { busy = false; }
        }
        static void RepairStairs(CampaignDirector game)
        {
            var scene = game.gameObject.scene; var root = Named(scene, "Physical Stairwell");
            var steps = root.GetComponentsInChildren<BoxCollider>(true).Where(c => c.name == "Step up A" || c.name == "Step up B").ToArray();
            if (steps.Length < 60) throw new InvalidOperationException("Unexpected stair geometry; no guess was applied.");
            int count = steps.Length / 6;
            if (steps.Length % 6 != 0 || count < 10 || count > 12) throw new InvalidOperationException("Unrecognized stair riser count; inspect existing collider geometry.");
            float riser = 1.8f / count;
            foreach (var step in steps)
            {
                var t = step.transform;
                if (Quaternion.Angle(t.rotation, Quaternion.identity) > .01f || t.parent != root || root.lossyScale != Vector3.one || step.center != Vector3.zero || step.size != Vector3.one)
                    throw new InvalidOperationException("Custom stair collider requires review: " + PathOf(t));
                float top = step.bounds.max.y;
                if (Mathf.Abs(t.localScale.y - riser) < .001f) continue;
                Undo.RecordObject(t, "Preserve tread top and remove solid underside");
                var scale = t.localScale; scale.y = riser; t.localScale = scale;
                var position = t.position; position.y = top - riser * .5f; t.position = position;
                current.repairedSteps++;
            }
            Physics.SyncTransforms();
            var cc = game.player.GetComponent<CharacterController>(); Undo.RecordObject(cc, "Stair controller settings");
            cc.height = 1.8f; cc.center = Vector3.up * .9f; cc.stepOffset = .25f; cc.slopeLimit = 45; cc.minMoveDistance = 0;
            cc.skinWidth = Mathf.Max(.03f, cc.radius * .1f);
            var grey = Material("Repair_Grey", new Color(.38f, .39f, .38f));
            float minZ = steps.Min(c => c.bounds.min.z);
            EnsureBox(root, "Repair / stairwell bottom slab", new Vector3(-37.25f, -.1f, (minZ - 1.6f - 19.5f) * .5f), new Vector3(6.5f, .2f, -19.5f - (minZ - 1.6f)), grey);
            EnsureBox(root, "Repair / stairwell roof", new Vector3(-37.25f, 13.6f, (minZ - 1.6f - 16.3f) * .5f), new Vector3(6.66f, .2f, -16.3f - (minZ - 1.6f)), grey);
            EnsureBox(root, "Repair / stairwell east return", new Vector3(-34, 6, (minZ - 1.6f - 22) * .5f), new Vector3(.16f, 15, -22 - (minZ - 1.6f)), grey);
            // Guard the exposed inner edges, leaving both flight entries and all landing doors open.
            for (int floor = 2; floor <= 4; floor++)
            {
                float y = BuildingLayout.Y(floor);
                foreach (string flight in new[] { "Step up A", "Step up B" })
                {
                    float baseY = y + (flight.EndsWith("B", StringComparison.Ordinal) ? 1.8f : 0);
                    var run = steps.Where(c => c.name == flight && c.bounds.max.y > baseY + .01f && c.bounds.max.y <= baseY + 1.801f).OrderBy(c => c.bounds.max.y).ToArray();
                    if (run.Length != count) throw new InvalidOperationException("Unexpected riser count at F" + floor + flight);
                    float innerX = flight.EndsWith("A", StringComparison.Ordinal) ? run[0].bounds.max.x : run[0].bounds.min.x;
                    bool existingRail = root.GetComponentsInChildren<Transform>().Any(t => t.name == "Metal handrail" && Mathf.Abs(t.position.x - innerX) < .08f && Mathf.Abs(t.position.y - (baseY + 1.8f)) < .2f);
                    if (!existingRail) Rail(root, "Repair / F" + floor + flight, new Vector3(innerX, run[0].bounds.max.y + .95f, run[0].bounds.center.z), new Vector3(innerX, run[run.Length - 1].bounds.max.y + .95f, run[run.Length - 1].bounds.center.z), grey);
                }
                EnsureBox(root, "Repair / F" + floor + " wall band", new Vector3(-34, y + 3.35f, (minZ - 1.6f - 16.3f) * .5f), new Vector3(.16f, .5f, -16.3f - (minZ - 1.6f)), grey);
                Rail(root, "Repair / half landing F" + floor, new Vector3(-38.82f, y + 2.75f, minZ), new Vector3(-36.88f, y + 2.75f, minZ), grey);
                Rail(root, "Repair / half landing east F" + floor, new Vector3(-35.15f, y + 2.75f, minZ - 1.5f), new Vector3(-35.15f, y + 2.75f, minZ), grey);
            }
            foreach (var half in root.GetComponentsInChildren<BoxCollider>().Where(c => c.name == "Half landing"))
            {
                // Keep the flight-facing edge fixed; bridge the 2cm seam at the south wall.
                if (Mathf.Abs(half.transform.localScale.z - 1.5f) < .001f)
                {
                    Undo.RecordObject(half.transform, "Close half-landing wall seam");
                    var size = half.transform.localScale; size.z += .025f; half.transform.localScale = size;
                    half.transform.position += Vector3.back * .0125f;
                }
            }
            for (int floor = 2; floor <= 5; floor++)
            {
                float h = BuildingLayout.Y(floor) + .95f;
                // Nothing climbs on from the top floor: there the guard also closes the side where the next flight would start.
                Guard(root, "Repair / landing gap F" + floor, new Vector3(floor == 5 ? -40.38f : -38.82f, h, -19.5f), new Vector3(-36.88f, h, -19.5f), grey);
                Guard(root, "Repair / landing east edge F" + floor, new Vector3(-35.32f, h, -19.5f), new Vector3(-34.1f, h, -19.5f), grey);
            }
            // Upright bars under every flight's handrail, one per tread, as the landings have.
            foreach (var rail in root.GetComponentsInChildren<Transform>().Where(t => t.name == "Metal handrail").ToArray())
            {
                Vector3 half = rail.forward * (rail.localScale.z * .5f), from = rail.position - half, to = rail.position + half;
                int bars = Mathf.RoundToInt(Mathf.Abs(to.z - from.z) / .145f);
                for (int i = 1; i < bars; i++) Bar(root, Vector3.Lerp(from, to, i / (float)bars), .86f, rail.GetComponent<Renderer>().sharedMaterial);
            }
            current.changes.Add("Stair treads keep their original top elevations; underside thickness is one riser. Added bottom/roof closure, inner rails and landing edge guards. No floor/ceiling collision disabled; no teleport added.");
        }
        static Material Material(string name, Color color)
        {
            string path = "Assets/_Game/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")); material.color = color;
            material.SetFloat("_Smoothness", .12f); AssetDatabase.CreateAsset(material, path); return material;
        }
        static GameObject EnsureBox(Transform root, string name, Vector3 p, Vector3 size, Material material)
        {
            var existing = root.Find(name.Replace('/', '_'));
            var box = existing != null ? existing.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (existing == null) Undo.RegisterCreatedObjectUndo(box, "Structural repair"); else Undo.RecordObject(box.transform, "Structural repair");
            box.name = name.Replace('/', '_'); box.transform.SetParent(root, true);
            box.transform.SetPositionAndRotation(p, Quaternion.identity); box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material; return box;
        }
        static void Rail(Transform root, string name, Vector3 a, Vector3 b, Material material)
        {
            var beam = EnsureBox(root, name, (a + b) * .5f, new Vector3(.06f, .08f, (b - a).magnitude), material);
            beam.transform.rotation = Quaternion.LookRotation(b - a);
            foreach (var end in new[] { a, b }) EnsureBox(root, name + (end == a ? " post A" : " post B"), end - Vector3.up * .45f, new Vector3(.06f, .9f, .06f), material);
        }
        // A level guard rail that cannot be walked or looked through as an opening: top rail, bottom rail, bars 12 cm apart, one solid collider.
        static void Guard(Transform root, string name, Vector3 a, Vector3 b, Material material)
        {
            Rail(root, name, a, b, material);
            float width = b.x - a.x; var middle = (a + b) * .5f;
            NoCollider(EnsureBox(root, name + " bottom rail", middle + Vector3.down * .85f, new Vector3(width, .04f, .04f), material));
            for (float x = a.x + .5f * (width % .12f + .12f); x < b.x - .03f; x += .12f) Bar(root, new Vector3(x, a.y, a.z), .86f, material);
            var stop = new GameObject(name.Replace('/', '_') + " stop"); Undo.RegisterCreatedObjectUndo(stop, "Guard"); stop.transform.SetParent(root, false); stop.transform.position = middle + Vector3.down * .42f;
            stop.AddComponent<BoxCollider>().size = new Vector3(width, 1.06f, .06f);
        }
        static void Bar(Transform root, Vector3 top, float height, Material material)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Undo.RegisterCreatedObjectUndo(bar, "Rail bar"); NoCollider(bar);
            bar.name = "Rail bar"; bar.transform.SetParent(root, true); bar.transform.position = top + Vector3.down * (height * .5f); bar.transform.localScale = new Vector3(.018f, height, .018f);
            bar.GetComponent<Renderer>().sharedMaterial = material;
        }
        static void NoCollider(GameObject o) { var c = o.GetComponent<Collider>(); if (c != null) Undo.DestroyObjectImmediate(c); }
        static void RepairKey(CampaignDirector game)
        {
            var scene = game.gameObject.scene;
            // The key hangs inside the combination-locked key cabinet beside the office door (FullGameBuilder.KeyCabinet).
            var key = InScene<CampaignInteractable>(scene).Single(i => i.id == "office_key");
            var cabinet = InScene<KeyCabinet>(scene).SingleOrDefault();
            if (cabinet == null || !key.transform.IsChildOf(cabinet.transform)) throw new InvalidOperationException("Office key must hang inside the key cabinet.");
            if (game.keyCabinet != cabinet) throw new InvalidOperationException("Campaign is not bound to the key cabinet.");
            var note = InScene<CampaignInteractable>(scene).First(i => i.id == "research_notice").document;
            if (note == null || !note.body.Contains(KeyClue)) throw new InvalidOperationException("Research notice does not point to the key cabinet.");
            current.changes.Add("Office key hangs in the wall key cabinet outside the F5 office, behind a 3-digit lock (code from three resistors, HiddenCodes); pickup needs the cabinet open and the research notice read.");
        }
        public const string KeyClue = "กุญแจสำรองของห้องภาควิชาฯ อยู่ในตู้กุญแจสีเทาข้างประตูห้อง งานอาคารสถานที่เปลี่ยนรหัสตู้แล้ว ให้ดูรายละเอียดที่ทะเบียนยืมคืนกุญแจ|ซึ่งแขวนไว้ข้างตู้";
        static bool Structural(Transform t)
        {
            string n = t.name.ToLowerInvariant();
            if (t.GetComponent<TextMesh>() != null || n.StartsWith("sign", StringComparison.Ordinal)) return false;
            if (n == "repair _ west lobby envelope seam") return true;
            return t.GetComponentInParent<CampaignInteractable>() == null &&
                (n.Contains("wall") || n.Contains("ceiling") || n.Contains("floor") || n.Contains("platform") || n.Contains("lintel") || n.Contains("landing") || n.StartsWith("step up", StringComparison.Ordinal) || n.Contains("courtyard boundary") || n == "courtyard end" || n == "building facade" || n == "west end" || n == "east end" || n == "branch west" || n == "branch east" || n == "lobby south" || n.StartsWith("lobby north", StringComparison.Ordinal) || n == "lobby east return");
        }
        static void RepairStructure(Scene scene)
        {
            var seen = new Dictionary<string, MeshRenderer>();
            foreach (var renderer in InScene<MeshRenderer>(scene))
            {
                var t = renderer.transform;
                if (!Structural(t) || t.GetComponent<MeshFilter>()?.sharedMesh == null) continue;
                // Only generated unit cubes are safe to repair automatically. Custom meshes are reported.
                if (t.GetComponent<MeshFilter>().sharedMesh.name != "Cube") continue;
                if (t.GetComponent<Collider>() == null) { Undo.AddComponent<BoxCollider>(t.gameObject); current.missingColliders++; }
                if (Quaternion.Angle(t.rotation, Quaternion.identity) > .01f) continue;
                string signature = renderer.bounds.center.ToString("F4") + renderer.bounds.size.ToString("F4") + AssetDatabase.GetAssetPath(renderer.sharedMaterial);
                if (seen.TryGetValue(signature, out var first) && first.sharedMaterial == renderer.sharedMaterial && first.gameObject.layer == t.gameObject.layer && first.GetComponent<Collider>().enabled == t.GetComponent<Collider>().enabled && t.childCount == 0 && t.GetComponents<Component>().Length == 4)
                { current.changes.Add("Removed exact duplicate static panel: " + PathOf(t)); Undo.DestroyObjectImmediate(t.gameObject); current.duplicatePanels++; }
                else seen[signature] = renderer;
            }
            var grey = Material("Repair_Grey", new Color(.38f, .39f, .38f));
            foreach (int floor in new[] { 2, 3, 5 })
            {
                var root = Named(scene, "Floor_" + floor); if (root == null) { current.errors.Add("Missing floor " + floor); continue; }
                // The original small-office north wall stops ~0.76m short of the lobby's west boundary.
                // This closure is on that solid wall line, away from its east-facing door.
                float right = BuildingLayout.X(283), z = BuildingLayout.Z(622);
                EnsureBox(root, "Repair / west lobby envelope seam", new Vector3((-34 + right) * .5f, BuildingLayout.Y(floor) + 1.55f, z), new Vector3(right + 34, 3.1f, .16f), grey);
                TrimLobbySlab(root, "Stair lobby floor", "Office platform");
                TrimLobbySlab(root, "Stair lobby ceiling", "Office ceiling");
            }
            current.changes.Add("Closed the solid west lobby/small-office envelope seam on F2/F3/F5. Split overlapping lobby floor/ceiling around the existing small-office slabs, preserving support and original object references. Exact duplicate structural cubes and missing cube colliders repaired where found.");
        }
        static void TrimLobbySlab(Transform floor, string slabName, string officeSlabName)
        {
            var office = floor.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.StartsWith("small_office /", StringComparison.Ordinal));
            var slab = floor.GetComponentsInChildren<BoxCollider>().FirstOrDefault(c => c.name == slabName);
            var other = office != null ? office.GetComponentsInChildren<BoxCollider>().FirstOrDefault(c => c.name == officeSlabName) : null;
            if (slab == null || other == null) { current.review.Add("Cannot inspect lobby/office slab overlap: " + floor.name + " " + slabName); return; }
            Physics.SyncTransforms(); var a = slab.bounds; var b = other.bounds;
            float left = Mathf.Max(a.min.x, b.min.x), right = Mathf.Min(a.max.x, b.max.x), north = Mathf.Min(a.max.z, b.max.z);
            if (right - left < .001f || north - a.min.z < .001f || a.min.y > b.max.y || b.min.y > a.max.y) return;
            if (Quaternion.Angle(slab.transform.rotation, Quaternion.identity) > .01f || slab.size != Vector3.one || b.min.z > a.min.z || north >= a.max.z)
            { current.review.Add("Custom overlapping slab requires manual review: " + PathOf(slab.transform)); return; }
            var material = slab.GetComponent<Renderer>().sharedMaterial;
            Undo.RecordObject(slab.transform, "Remove coplanar slab overlap");
            var size = slab.transform.localScale; size.z = a.max.z - north; slab.transform.localScale = size;
            slab.transform.position = new Vector3(a.center.x, a.center.y, (north + a.max.z) * .5f);
            if (left > a.min.x + .001f) EnsureBox(floor, "Repair / " + slabName + " west remainder", new Vector3((a.min.x + left) * .5f, a.center.y, (a.min.z + north) * .5f), new Vector3(left - a.min.x, a.size.y, north - a.min.z), material);
            if (right < a.max.x - .001f) EnsureBox(floor, "Repair / " + slabName + " east remainder", new Vector3((right + a.max.x) * .5f, a.center.y, (a.min.z + north) * .5f), new Vector3(a.max.x - right, a.size.y, north - a.min.z), material);
            current.changes.Add("Removed lobby/office coplanar overlap: " + floor.name + " " + slabName);
        }
        static void ConfigureLighting(CampaignDirector game)
        {
            var scene = game.gameObject.scene;
            var all = InScene<Light>(scene);
            var fixtures = all.Where(l => l != game.player.flashlight && l.type == LightType.Point && l.name == "Fluorescent light").ToArray();
            var mandatory = new HashSet<Light>();
            if (game.horror != null && game.horror.bindings != null)
                foreach (var b in game.horror.bindings)
                    if (b.lights != null) foreach (var l in b.lights) if (l != null) mandatory.Add(l);
            var chosen = new HashSet<Light>();
            foreach (var group in fixtures.GroupBy(l => l.GetComponentInParent<FloorVisibility>()?.floor ?? 0))
            {
                var lights = group.OrderBy(l => l.transform.position.z).ThenBy(l => l.transform.position.x).ToArray();
                foreach (var light in lights) if (mandatory.Contains(light) || light.transform.parent.name.StartsWith("large_office", StringComparison.Ordinal) || (light.transform.position.z < -17 && light.transform.position.x < -27)) chosen.Add(light);
                // Whoever switched off last did it unevenly: a seeded random pick leaves lit clusters and long dark gaps,
                // instead of evenly spaced pools that read as computer-placed.
                int count = Mathf.CeilToInt(lights.Length * .28f);
                var pick = new System.Random(4127 + group.Key * 31);
                foreach (var candidate in lights.OrderBy(_ => pick.Next()))
                {
                    if (chosen.Count(l => lights.Contains(l)) >= count) break;
                    chosen.Add(candidate);
                }
            }
            // Existing stair lights have their own names; keep alternate landings lit.
            foreach (var light in all.Where(l => l.transform.IsChildOf(Named(scene, "Physical Stairwell"))))
                if (Mathf.RoundToInt((light.transform.position.y - 2.5f) / 3.6f) % 2 == 0) chosen.Add(light);
            // Once the environment pass turns the tubes into downward spots, each shadow costs one atlas tile, not six:
            // ten lets the lit office, stairs and a few corridor tubes all throw real furniture shadows.
            int shadowBudget = 10;
            foreach (var light in all)
            {
                if (light == game.player.flashlight) continue;
                Undo.RecordObject(light, "Night lighting");
                if (light.type == LightType.Directional) { light.enabled = false; continue; }
                bool fixture = fixtures.Contains(light) || light.transform.IsChildOf(Named(scene, "Physical Stairwell"));
                if (!fixture) continue;
                light.enabled = chosen.Contains(light); light.intensity = .62f; light.range = 7;
                bool server = light.transform.parent.name.StartsWith("server", StringComparison.Ordinal);
                bool office = light.transform.parent.name.StartsWith("large_office", StringComparison.Ordinal);
                if (server) { light.intensity = .85f; light.range = 7.5f; }
                if (office) { light.intensity = .65f; light.range = 8; }
                // Tubes of different ages: slightly different brightness and colour (cold new, green-grey old, the odd warm replacement).
                if (light.enabled && !mandatory.Contains(light))
                {
                    var tone = new System.Random(light.transform.position.GetHashCode());
                    light.intensity *= .72f + (float)tone.NextDouble() * .42f;
                    double hue = tone.NextDouble();
                    light.color = hue < .5 ? new Color(.80f, .90f, .87f) : hue < .85 ? new Color(.74f, .88f, .72f) : new Color(.96f, .86f, .68f);
                }
                light.shadows = light.enabled && (server || office || light.transform.IsChildOf(Named(scene, "Physical Stairwell"))) && shadowBudget-- > 0 ? LightShadows.Soft : LightShadows.None;
                if (light.enabled) current.enabledLights++; current.totalLights++;
            }
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.013f, .017f, .024f);
            RenderSettings.ambientIntensity = .35f; RenderSettings.skybox = null; RenderSettings.sun = null; RenderSettings.reflectionIntensity = .05f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.008f, .012f, .018f); RenderSettings.fogDensity = .012f;
            Undo.RecordObject(game.player.view, "Night camera background");
            game.player.view.clearFlags = CameraClearFlags.SolidColor;
            game.player.view.backgroundColor = RenderSettings.fogColor;
            var night = game.GetComponent<NightLighting>() ?? Undo.AddComponent<NightLighting>(game.gameObject);
            Undo.RecordObject(night, "Local electrical failures");
            // Distribute faults across floors; room/puzzle lights and stairs remain stable outside story events.
            night.faultyLights = fixtures.Where(l => l.enabled && l.transform.parent.name.StartsWith("Floor_", StringComparison.Ordinal) && l.transform.position.z > 0)
                .GroupBy(l => l.GetComponentInParent<FloorVisibility>().floor)
                .Select(g => g.OrderBy(l => mandatory.Contains(l)).ThenBy(l => l.transform.position.x).First()).ToArray();
            // One or two tubes per floor that never settle (TubeStutter), away from story-bound, faulty, office and server lights.
            foreach (var old in InScene<TubeStutter>(scene)) Undo.DestroyObjectImmediate(old);
            foreach (var group in fixtures.Where(l => l.enabled && !mandatory.Contains(l) && !night.faultyLights.Contains(l) && l.transform.parent.name.StartsWith("Floor_", StringComparison.Ordinal))
                         .GroupBy(l => l.GetComponentInParent<FloorVisibility>().floor))
            {
                var pick = new System.Random(911 + group.Key);
                foreach (var light in group.OrderBy(_ => pick.Next()).Take(group.Key == 4 ? 0 : 2))
                {
                    var stutter = Undo.AddComponent<TubeStutter>(light.gameObject); stutter.source = light; stutter.seed = pick.Next();
                }
            }
            current.changes.Add("Night: " + current.enabledLights + "/" + current.totalLights + " ceiling fixtures enabled; no directional daylight, low flat ambient/reflections. Story-bound lamps and office/server anchors retained. At most four selected shadow lights; one local failure at a time with Reduced Flashing support.");
            if (LightmapSettings.lightmaps.Length > 0) current.review.Add("Existing baked lightmaps detected: rebake for night before judging brightness.");
        }
        [MenuItem("AFTER HOURS/Level Repair/2 Rebuild Continuous Navigation")]
        public static void RebuildNavigation()
        {
            var game = OpenCampaign(); var scene = game.gameObject.scene;
            current = Load(scene); Write("Baking navigation (can exceed IPC timeout; do not repeat while busy)");
            var surfaces = InScene<NavMeshSurface>(scene);
            if (surfaces.Length != 1) throw new InvalidOperationException("Expected one continuous surface; review existing navigation rather than replacing it.");
            var nav = surfaces[0]; var old = nav.navMeshData;
            try
            {
                Undo.RecordObject(nav, "Rebake repaired stairs");
                nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders; nav.overrideVoxelSize = true; nav.voxelSize = .05f;
                Physics.SyncTransforms(); nav.BuildNavMesh();
                if (nav.navMeshData == null || nav.navMeshData == old) throw new InvalidOperationException("Navigation bake did not produce new data.");
                int before = current.errors.Count; CheckNavigation(scene);
                if (current.errors.Count > before) throw new InvalidOperationException("New navigation has an incomplete stair route; previous navigation will be restored.");
                Directory.CreateDirectory("Assets/_Game/Scenes/Navigation");
                AssetDatabase.CreateAsset(nav.navMeshData, AssetDatabase.GenerateUniqueAssetPath("Assets/_Game/Scenes/Navigation/LevelRepair.asset"));
                EditorSceneManager.MarkSceneDirty(scene); current.sceneSaved = EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
                if (!current.sceneSaved) throw new IOException("Cannot save repaired navigation scene.");
                current.navMeshRebuilt = true; Inspect(game, true); Write("Navigation saved; inspect errors/review; Play Mode pending");
            }
            catch (Exception e)
            {
                nav.RemoveData(); nav.navMeshData = old; nav.AddData();
                current.errors.Add(e.ToString()); Write("Navigation failed; previous navigation restored in Editor"); throw;
            }
        }
        static Result Load(Scene scene)
        {
            var result = File.Exists(Docs + "LevelRepairResults.json") ? JsonUtility.FromJson<Result>(File.ReadAllText(Docs + "LevelRepairResults.json")) : null;
            return result != null && result.scene == scene.path ? result : new Result { scene = scene.path };
        }
        [MenuItem("AFTER HOURS/Level Repair/3 Validate Geometry And Gates")]
        public static void ValidateOpenCampaign()
        {
            var game = OpenCampaign(); current = Load(game.gameObject.scene);
            Inspect(game, true); Write("Validation complete; results are geometry/navigation checks, not Play Mode acceptance");
        }
        static void Inspect(CampaignDirector game, bool navigation)
        {
            current.errors.Clear(); current.supportSamples = 0; current.headroomSamples = 0;
            current.review = current.review.Where(v => !v.StartsWith("Preferred ", StringComparison.Ordinal) && !v.StartsWith("Review required:", StringComparison.Ordinal)).ToList();
            var scene = game.gameObject.scene; Physics.SyncTransforms();
            var cc = game.player.GetComponent<CharacterController>();
            if (game.player.transform.lossyScale != Vector3.one) current.errors.Add("Player scale is not one; review effective world-space capsule dimensions.");
            if (Mathf.Abs(cc.height - 1.8f) > .01f || cc.stepOffset < .18f || cc.stepOffset > .3f || cc.slopeLimit < 35) current.errors.Add("Unexpected CharacterController dimensions/step settings.");
            foreach (var c in InScene<BoxCollider>(scene).Where(c => c.name == "Step up A" || c.name == "Step up B" || c.name.StartsWith("Landing F", StringComparison.Ordinal) || c.name == "Half landing"))
            {
                var b = c.bounds;
                foreach (float x in new[] { -.3f, 0, .3f })
                    foreach (float z in new[] { -.08f, .08f }) CheckHeadroom(new Vector3(b.center.x + x, b.max.y, b.center.z + z), cc);
            }
            foreach (int f in new[] { 2, 3, 5 })
            {
                float y = BuildingLayout.Y(f);
                CheckRectangle(new Rect(-50.7f, .3f, 101.4f, 12.4f), y, "gallery F" + f);
                CheckRectangle(new Rect(-27.3f, -16.1f, 9.4f, 16.1f), y, "branch F" + f);
                CheckEnvelope(y, f);
                foreach (var room in BuildingLayout.DefaultFloors().First(v => v.floor == f).rooms)
                {
                    if (!room.accessible) continue;
                    float left = BuildingLayout.X(room.leftPixel), right = BuildingLayout.X(room.rightPixel), south = BuildingLayout.Z(room.bottomPixel), north = BuildingLayout.Z(room.topPixel);
                    CheckRectangle(new Rect(left + .3f, south + .3f, right - left - .6f, north - south - .6f), y, room.id + " F" + f);
                    CheckRoomWalls(room, y, f);
                }
                float officeWest = BuildingLayout.OfficeWest(f);
                CheckRectangle(new Rect(-33.8f, -21.8f, officeWest + 33.6f, 5.2f), y, "lobby F" + f);
            }
            CheckRectangle(new Rect(-9.5f, -57.5f, 19, 21), -3.6f, "ending courtyard", false);
            foreach (var i in InScene<CampaignInteractable>(scene))
            {
                if (i.action == CampaignInteractable.Action.Travel) current.errors.Add("Legacy teleport stair marker: " + PathOf(i.transform));
                if (i.landingFloor == 3 && (i.permanentlyLocked || i.requiredKey != "floor3_key")) current.errors.Add("F3 story door gate changed.");
                if (i.landingFloor == 4 && !i.permanentlyLocked) current.errors.Add("F4 door must remain locked.");
                if (i.action == CampaignInteractable.Action.Door && !i.permanentlyLocked) CheckDoor(i);
            }
            if (game.ghost == null || game.microphone == null || game.horror == null || game.puzzle == null || game.audioDirector == null) current.errors.Add("Missing gameplay dependency.");
            CheckKey(scene);
            foreach (var t in InScene<Transform>(scene)) if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) current.errors.Add("Missing script: " + PathOf(t));
            foreach (var renderer in InScene<MeshRenderer>(scene).Where(r => Structural(r.transform)))
                if (renderer.GetComponent<Collider>() == null) current.errors.Add("Structural mesh without collider: " + PathOf(renderer.transform));
            foreach (var mesh in InScene<MeshCollider>(scene))
            {
                if (mesh.enabled && mesh.sharedMesh == null) current.errors.Add("Enabled MeshCollider without mesh: " + PathOf(mesh.transform));
                if (mesh.enabled && !mesh.convex && mesh.attachedRigidbody != null && !mesh.attachedRigidbody.isKinematic) current.errors.Add("Concave MeshCollider on dynamic body: " + PathOf(mesh.transform));
            }
            if (game.GetComponent<NightLighting>() == null) current.errors.Add("Night lighting profile has not been applied to this scene.");
            if (navigation) CheckNavigation(scene);
            current.review.Add("Review required: narrow junction by closed small-office east door and lobby south wall; do not blanket-fill that doorway. Geometry probes do not prove all visual seams or runtime movement.");
        }
        static void CheckKey(Scene scene)
        {
            var key = InScene<CampaignInteractable>(scene).FirstOrDefault(i => i.id == "office_key");
            var cabinet = InScene<KeyCabinet>(scene).FirstOrDefault();
            var lockUse = InScene<CampaignInteractable>(scene).FirstOrDefault(i => i.action == CampaignInteractable.Action.KeyBox);
            if (key == null || cabinet == null || lockUse == null || cabinet.door == null) { current.errors.Add("Office key, key cabinet or its lock missing."); return; }
            var codes = InScene<HiddenCodes>(scene).FirstOrDefault();
            if (codes == null || codes.resistors == null || codes.resistors.Length != 6 || codes.resistors.Any(r => r == null) || codes.lamps == null || codes.lamps.Length != 3 || codes.lamps.Any(l => l == null || l.lens == null)) current.errors.Add("The hidden codes have no resistors or lamps to be read from.");
            // A standing player in front of the cabinet must hit the closed lock first, and (door open) the key itself.
            Vector3 eye = cabinet.transform.position - cabinet.transform.forward * .75f + Vector3.up * .2f;
            Collider First(Vector3 target) { var d = target - eye; return Physics.Raycast(eye, d.normalized, out var hit, d.magnitude + .05f, ~0, QueryTriggerInteraction.Ignore) ? hit.collider : null; }
            if (First(key.GetComponent<Collider>().bounds.center)?.GetComponentInParent<CampaignInteractable>() != lockUse) current.errors.Add("Closed key cabinet does not cover the key.");
            var door = cabinet.doorCollider; door.enabled = false;
            if (First(key.GetComponent<Collider>().bounds.center)?.GetComponentInParent<CampaignInteractable>() != key) current.errors.Add("Open key cabinet: no clear interaction ray to the key.");
            door.enabled = true;
            foreach (var r in key.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) if (m != null && m.IsKeywordEnabled("_EMISSION")) current.errors.Add("Office key must not glow.");
        }
        static void CheckEnvelope(float y, int floor)
        {
            float officeWest = BuildingLayout.OfficeWest(floor);
            CheckWallLine(new Vector2(-51, 0), new Vector2(-27.7f, 0), y, "south gallery west F" + floor);
            CheckWallLine(new Vector2(-17.5f, 0), new Vector2(51, 0), y, "south gallery east F" + floor);
            CheckWallLine(new Vector2(-51, 13), new Vector2(51, 13), y, "north gallery F" + floor);
            foreach (float x in new[] { -51f, 51f }) CheckWallLine(new Vector2(x, 0), new Vector2(x, 13), y, "gallery end F" + floor);
            foreach (float x in new[] { -27.7f, -17.5f }) CheckWallLine(new Vector2(x, -16.4f), new Vector2(x, 0), y, "branch wall F" + floor);
            CheckWallLine(new Vector2(-34, -16.4f), new Vector2(-27.7f, -16.4f), y, "lobby north west F" + floor);
            if (officeWest > -17.5f) CheckWallLine(new Vector2(-17.5f, -16.4f), new Vector2(officeWest, -16.4f), y, "lobby north east F" + floor);
            CheckWallLine(new Vector2(officeWest, BuildingLayout.Z(594)), new Vector2(officeWest, -16.4f), y, "lobby return F" + floor);
            CheckWallLine(new Vector2(-27, -22), new Vector2(officeWest, -22), y, "lobby south F" + floor);
            CheckWallLine(new Vector2(-34, BuildingLayout.Z(622)), new Vector2(BuildingLayout.X(283), BuildingLayout.Z(622)), y, "repaired lobby seam F" + floor);
        }
        static void CheckWallLine(Vector2 a, Vector2 b, float y, string label)
        {
            float length = Vector2.Distance(a, b);
            foreach (float height in new[] { .4f, 1.5f, 2.85f }) for (float distance = .05f; distance < length; distance += .15f)
            {
                var point = Vector2.Lerp(a, b, distance / length);
                var p = new Vector3(point.x, y + height, point.y);
                if (!Physics.OverlapSphere(p, .03f, ~0, QueryTriggerInteraction.Ignore).Any(c => Structural(c.transform)))
                    current.errors.Add("Envelope gap " + label + " " + p.ToString("F2"));
            }
        }
        static void CheckHeadroom(Vector3 foot, CharacterController cc)
        {
            current.headroomSamples++;
            // Actual capsule volume above the tread, including width; ignore only colliders below its feet.
            float radius = cc.radius; Vector3 low = foot + Vector3.up * (radius + .035f), high = foot + Vector3.up * (2.1f - radius);
            foreach (var hit in Physics.OverlapCapsule(low, high, radius - .01f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(cc.transform) || hit.bounds.max.y <= foot.y + .045f) continue;
                // The next riser may overlap the toe capsule; it is climbable, not head obstruction.
                if (hit.bounds.max.y <= foot.y + cc.stepOffset && hit.name.StartsWith("Step up", StringComparison.Ordinal)) continue;
                current.errors.Add("Headroom <2.1m at " + foot.ToString("F3") + ": " + PathOf(hit.transform));
            }
            if (Physics.Raycast(foot + Vector3.up * .04f, Vector3.up, out var ceiling, 2.16f, ~0, QueryTriggerInteraction.Ignore))
                current.review.Add("Preferred 2.2m headroom interrupted at " + foot.ToString("F3") + " by " + PathOf(ceiling.transform));
        }
        static void CheckRectangle(Rect area, float y, string label, bool ceiling = true)
        {
            for (float x = area.xMin; x <= area.xMax; x += .7f) for (float z = area.yMin; z <= area.yMax; z += .7f)
            {
                current.supportSamples++; var p = new Vector3(x, y + .15f, z);
                if (!Physics.Raycast(p, Vector3.down, .35f, ~0, QueryTriggerInteraction.Ignore)) current.errors.Add("Missing floor support " + label + " " + p.ToString("F2"));
                if (ceiling && !Physics.Raycast(p + Vector3.up * 2.8f, Vector3.up, .6f, ~0, QueryTriggerInteraction.Ignore)) current.errors.Add("Missing ceiling " + label + " " + p.ToString("F2"));
            }
        }
        static void CheckRoomWalls(RoomPlacement room, float y, int floor)
        {
            float left = BuildingLayout.X(room.leftPixel), right = BuildingLayout.X(room.rightPixel), south = BuildingLayout.Z(room.bottomPixel), north = BuildingLayout.Z(room.topPixel);
            foreach (var side in new[] { DoorPlacement.Side.South, DoorPlacement.Side.West, DoorPlacement.Side.East })
            {
                float from = side == DoorPlacement.Side.South ? left : south, to = side == DoorPlacement.Side.South ? right : north;
                foreach (float height in new[] { .4f, 1.5f, 2.8f }) for (float t = from + .15f; t < to; t += .25f)
                {
                    if (height < 2.2f && room.doors.Any(d => d.side == side && Mathf.Abs(t - (side == DoorPlacement.Side.South ? BuildingLayout.X(d.pixel) : BuildingLayout.Z(d.pixel))) < .67f)) continue;
                    var p = side == DoorPlacement.Side.South ? new Vector3(t, y + height, south) : new Vector3(side == DoorPlacement.Side.West ? left : right, y + height, t);
                    if (Physics.OverlapSphere(p, .035f, ~0, QueryTriggerInteraction.Ignore).Length == 0) current.errors.Add("Wall gap F" + floor + " " + room.id + " " + side + " " + p.ToString("F2"));
                }
            }
            for (float t = left + .1f; t < right; t += .25f)
                if (!room.doors.Any(d => d.side == DoorPlacement.Side.North && Mathf.Abs(t - BuildingLayout.X(d.pixel)) < .67f) && Physics.OverlapSphere(new Vector3(t, y + 1.5f, north), .035f, ~0, QueryTriggerInteraction.Ignore).Length == 0) current.errors.Add("North wall gap F" + floor + " " + room.id);
        }
        static void CheckDoor(CampaignInteractable door)
        {
            var collider = door.GetComponent<BoxCollider>(); if (collider == null) return;
            var b = collider.bounds; var size = b.size; size.y = 1.7f;
            if (size.x < size.z) { size.x = .4f; size.z = Mathf.Max(.2f, size.z - .25f); } else { size.z = .4f; size.x = Mathf.Max(.2f, size.x - .25f); }
            var center = b.center; center.y = b.min.y + .95f;
            foreach (var hit in Physics.OverlapBox(center, size * .5f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(door.hinge != null ? door.hinge : door.transform) && hit.GetComponentInParent<SlicePlayer>() == null && Structural(hit.transform)) current.errors.Add("Structural collider blocks door " + PathOf(door.transform) + ": " + PathOf(hit.transform));
        }
        static void CheckNavigation(Scene scene)
        {
            var surfaces = InScene<NavMeshSurface>(scene);
            if (surfaces.Length != 1 || surfaces[0].navMeshData == null) { current.errors.Add("Continuous navigation data missing."); return; }
            // Verify routes inside each unlocked patrol floor separately from the landing-to-landing test.
            foreach (int patrolFloor in new[] { 2, 3, 5 })
            {
                float y = BuildingLayout.Y(patrolFloor);
                Vector3 lobby = new Vector3(-30, y, -18);
                foreach (float x in new[] { -43f, -8f, 40f })
                {
                    var corridor = new Vector3(x, y, 2.5f);
                    var route = new NavMeshPath();
                    if (!NavMesh.SamplePosition(lobby, out var source, .6f, NavMesh.AllAreas) ||
                        !NavMesh.SamplePosition(corridor, out var target, .6f, NavMesh.AllAreas) ||
                        !NavMesh.CalculatePath(source.position, target.position, NavMesh.AllAreas, route) ||
                        route.status != NavMeshPathStatus.PathComplete)
                        current.errors.Add("Ghost patrol path incomplete F" + patrolFloor + " lobby to " + corridor);
                }
            }
            for (int floor = 2; floor < 5; floor++)
            {
                var from = new Vector3(-37.3f, BuildingLayout.Y(floor), -18);
                var to = new Vector3(-37.3f, BuildingLayout.Y(floor + 1), -18);
                foreach (bool reverse in new[] { false, true })
                {
                    var a = reverse ? to : from; var b = reverse ? from : to;
                    var path = new NavMeshPath();
                    if (!NavMesh.SamplePosition(a, out var start, .6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var end, .6f, NavMesh.AllAreas) || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                        current.errors.Add("Stair navigation incomplete: F" + floor + (reverse ? " down" : " up"));
                }
            }
        }
    }
}
