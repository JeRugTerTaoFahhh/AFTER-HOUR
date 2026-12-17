using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace AfterHours.Editor
{
    /// <summary>Opens every hinged door from both sides and checks the leaf swings away from whoever opened it.</summary>
    public static class DoorSwingCheck
    {
        public static void Batch()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity");
            var push = typeof(CampaignInteractable).GetMethod("PushFrom", BindingFlags.NonPublic | BindingFlags.Instance);
            var angle = typeof(CampaignInteractable).GetField("openAngle", BindingFlags.NonPublic | BindingFlags.Instance);
            var closedField = typeof(CampaignInteractable).GetField("closed", BindingFlags.NonPublic | BindingFlags.Instance);
            var report = new StringBuilder(); int pass = 0, fail = 0;
            foreach (var door in Object.FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include))
            {
                var hinge = door.hinge; if (hinge == null) continue;
                closedField?.SetValue(door, hinge.localRotation);
                var leaf = door.transform.position; var toLeaf = leaf - hinge.position; toLeaf.y = 0;
                var normal = Vector3.Cross(Vector3.up, toLeaf).normalized; // perpendicular to the closed leaf
                foreach (int side in new[] { 1, -1 })
                {
                    var opener = leaf + normal * side * 1.2f; opener.y = leaf.y;
                    push.Invoke(door, new object[] { opener });
                    float a = (float)angle.GetValue(door);
                    var parent = hinge.parent != null ? hinge.parent.rotation : Quaternion.identity;
                    var local = Quaternion.Inverse(hinge.rotation) * (leaf - hinge.position);
                    var swung = hinge.position + parent * hinge.localRotation * Quaternion.Euler(0, a, 0) * local;
                    // Pushed: the leaf ends up on the far side of the doorway from the opener.
                    bool ok = Vector3.Dot(swung - leaf, normal * side) < 0;
                    if (ok) pass++; else { fail++; report.AppendLine($"FAIL {Path(door.transform)} side {side} angle {a}"); }
                }
            }
            report.Insert(0, $"Door swing check: {pass} pass, {fail} fail\n");
            File.WriteAllText("Logs/DoorSwingCheck.txt", report.ToString());
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
