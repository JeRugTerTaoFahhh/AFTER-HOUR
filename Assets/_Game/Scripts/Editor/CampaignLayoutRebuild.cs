using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterHours.Editor
{
    // Layout v2 regeneration. Run each stage in its own batch-mode Editor process:
    //   1 Campaign  - rebuild the campaign scene from BuildingLayout, add stairs, repair, bake and validate.
    //   2 Environment - rebuild the University environment pass from the regenerated campaign.
    //   (walk)      - UniversityWalkCheck.Batch drives the full route in Play Mode.
    //   3 Promote   - copy the verified environment pass over the campaign scene.
    // The caller archives the previous scene and generated meshes before stage 1.
    public static class CampaignLayoutRebuild
    {
        const string Campaign = "Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity";
        const string Pass = "Assets/_Game/Scenes/Environment/AfterHours_FullGame_EnvironmentPass.unity";
        const string Log = "ArtSource/UniversityPass/LayoutV2.txt";
        static void Note(string line) { Directory.CreateDirectory(Path.GetDirectoryName(Log)); File.AppendAllText(Log, DateTime.Now.ToString("HH:mm:ss ") + line + "\n"); Debug.Log("[LayoutV2] " + line); }

        public static void Stage1Campaign()
        {
            File.WriteAllText(Log, "");
            Note("Building campaign scene from layout v2");
            string path = FullGameBuilder.BuildInto(Path.GetDirectoryName(Campaign).Replace('\\', '/'), true);
            if (path != Campaign) throw new InvalidOperationException("Unexpected scene path " + path);
            Note("Physical stairs and audio");
            CampaignOverhaul.ApplyAutomated();
            Note("Level repair");
            CampaignLevelRepair.RepairOpenCampaign();
            Note("Continuous navigation");
            CampaignLevelRepair.RebuildNavigation();
            CampaignLevelRepair.ValidateOpenCampaign();
            var result = JsonUtility.FromJson<CampaignLevelRepair.Result>(File.ReadAllText("Assets/_Game/Documentation/LevelRepairResults.json"));
            Note("Validation errors: " + result.errors.Count);
            foreach (var e in result.errors) Note("  " + e);
        }

        public static void Stage2Environment()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Note("Environment pass");
            UniversityEnvironmentPass.Rebuild();
            Note("Static surfaces");
            UniversityStaticSurfaces.Build();
            Note("Lighting and survey pictures");
            UniversityEnvironmentPass.FinishLighting();
            UniversitySceneAudit.Run();
            Note("Environment regression: " + string.Join(" | ", File.ReadAllLines("ArtSource/UniversityPass/Regression.txt")));
        }

        public static void Stage3Promote()
        {
            if (!File.ReadAllText("ArtSource/UniversityPass/PlayWalk.txt").Contains("CREDITS PASS")) throw new InvalidOperationException("Play Mode walk has not passed.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            File.Copy(Pass, Campaign, true);
            AssetDatabase.ImportAsset(Campaign, ImportAssetOptions.ForceSynchronousImport);
            var scene = EditorSceneManager.OpenScene(Campaign);
            if (UnityEngine.Object.FindAnyObjectByType<CampaignDirector>() == null) throw new InvalidOperationException("Promoted scene has no campaign.");
            Note("Promoted environment pass to " + Campaign + " (" + scene.rootCount + " roots)");
        }
    }
}
