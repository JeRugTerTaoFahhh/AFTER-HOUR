using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AfterHours.Editor
{
    // The game as players get it: one scene, no development tools, packed, with its icon and licences, in Builds/AfterHours_<version>.
    // Raise Version for each release. Company is part of the path of the saves: never change it after the game is out.
    public static class ReleaseBuild
    {
        const string Company = "Chatchawal Labkim", Product = "AFTER HOURS", Version = "1.0.0";
        const string Scene = "Assets/_Game/Scenes/Campaign/AfterHours_FullGame.unity", Icon = "Assets/_Game/Art/UI/Icon.png";

        // Run with -quit after changing anything above.
        public static void Settings()
        {
            var import = (TextureImporter)AssetImporter.GetAtPath(Icon); if (import == null) throw new InvalidOperationException(Icon + " is missing: run Tools/MakeIcon.ps1.");
            if (import.mipmapEnabled || import.textureCompression != TextureImporterCompression.Uncompressed || import.textureType != TextureImporterType.Default)
            { import.textureType = TextureImporterType.Default; import.mipmapEnabled = false; import.npotScale = TextureImporterNPOTScale.None; import.textureCompression = TextureImporterCompression.Uncompressed; import.SaveAndReimport(); }
            PlayerSettings.companyName = Company; PlayerSettings.productName = Product; PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(Icon) }, IconKind.Any);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) }; AssetDatabase.SaveAssets();
        }

        [MenuItem("AFTER HOURS/Build Windows Release", false, 3)]
        public static void Menu()
        {
            string where = Build(); EditorUtility.DisplayDialog("Windows release", where != null ? "Build created: " + where : "Build failed. Read the Console.", "OK"); if (where != null) EditorUtility.RevealInFinder(where + "/AfterHours.exe");
        }
        // The same game with BuildCheck in it, to be run with -selfcheck: Tools/CheckBuild.ps1 does both.
        public static void CheckBatch()
        {
            Settings(); Directory.CreateDirectory("Builds/Check");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = Path.GetFullPath("Builds/Check/AfterHours.exe"), target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development | BuildOptions.CompressWithLz4 });
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
        public static void Batch() => EditorApplication.Exit(Build() != null ? 0 : 1);

        static string Build()
        {
            Settings(); string folder = Path.GetFullPath("Builds/AfterHours_" + Version); Directory.CreateDirectory(folder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = folder + "/AfterHours.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.CompressWithLz4HC });
            if (report.summary.result != BuildResult.Succeeded) return null;
            // Unity leaves what is only for finding crashes among the files of the game: it goes beside them.
            foreach (string extra in Directory.GetDirectories(folder)) if (extra.Contains("ButDontShipIt") || extra.Contains("DoNotShip")) { string to = folder + "_not_for_players"; Directory.CreateDirectory(to); to += "/" + Path.GetFileName(extra); if (Directory.Exists(to)) Directory.Delete(to, true); Directory.Move(extra, to); }
            string licences = folder + "/Licences"; Directory.CreateDirectory(licences);
            foreach (string f in new[] { "Assets/_Game/Resources/Fonts/FONT_CREDITS.txt", "Assets/_Game/Resources/Fonts/OFL_Sarabun.txt" }) File.Copy(f, licences + "/" + Path.GetFileName(f), true);
            Debug.Log("RELEASE BUILT " + folder); return folder;
        }
    }
}
