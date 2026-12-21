using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AfterHours.Editor
{
    /// <summary>
    /// Fills Resources/HorrorAudioLibrary from Assets/_Game/Audio/Imported/sounds.csv.
    /// Each row names one downloaded or recorded file and where it came from:
    ///   file,cue,sourceUrl,author,license,checked
    /// A row is used in game only when the file exists, sourceUrl and license are filled in, "checked" is yes
    /// (you opened the source page and confirmed the license yourself) and the license allows commercial use.
    /// Several rows may share a cue: the game picks one at random each time it plays (footsteps, doors).
    /// </summary>
    public static class SoundFolderImporter
    {
        const string Folder = "Assets/_Game/Audio/Imported";
        const string Sheet = Folder + "/sounds.csv";
        const string LibraryPath = "Assets/_Game/Resources/HorrorAudioLibrary.asset";
        const string CreditsPath = "Assets/_Game/Documentation/AUDIO_CREDITS_IMPORTED.md";
        const string Header = "file,cue,sourceUrl,author,license,checked";

        // Cues the game plays. Anything starting with bed_ loops quietly; anything starting with distant_ plays now and then outside.
        public static readonly string[] KnownCues =
        {
            "night_ambience", "fan", "step", "stairs", "door", "door_open", "door_close", "door_locked", "knock", "chair", "chair_drag", "chair_crash", "door_pound", "pickup", "click",
            "milestone", "sting", "impact", "breath", "chase_tension", "ghost_heavy_breath", "ghost_patrol_breath", "ghost_run", "ghost_distant_step", "ghost_close_step",
            "ghost_spotted", "ghost_growl", "bone_crack", "body_fall", "phone_drop", "phone_buzz", "heartbeat", "car_arrive", "car_idle",
            "fan_creak", "fan_crash", "carton_fall", "bottle_fall", "bin_fall", "clock_fall", "door_slam", "knock_slow", "knock_once", "door_hammer", "glass_tap",
            "ui_move", "ui_press", "ui_back", "ui_toggle", "ui_slide", "ui_start", "lock_wheel", "key_press", "panel_start", "paper",
            "music_title", "music_ending"
        };

        [MenuItem("AFTER HOURS/Audio/Import Sounds From sounds.csv")]
        public static void ImportMenu() { Debug.Log(Import()); }

        /// <summary>Batch entry point: -executeMethod AfterHours.Editor.SoundFolderImporter.Batch</summary>
        public static void Batch() { File.WriteAllText("Logs/SoundImport.txt", Import()); }

        public static string Import()
        {
            var report = new StringBuilder();
            Directory.CreateDirectory(Folder);
            if (!File.Exists(Sheet))
            {
                File.WriteAllText(Sheet, Header + "\n", new UTF8Encoding(false));
                AssetDatabase.ImportAsset(Sheet);
                return "Created " + Sheet + ". Add one row per sound file, then run this again.";
            }
            var library = AssetDatabase.LoadAssetAtPath<HorrorAudioLibrary>(LibraryPath);
            if (library == null) return "Missing " + LibraryPath;

            var entries = new List<HorrorAudioLibrary.Entry>();
            var credits = new StringBuilder("# Imported audio credits\n\nGenerated from `" + Sheet + "` by AFTER HOURS/Audio/Import Sounds. Credit every CC-BY sound in the game's credits.\n\n| Cue | File | Author | License | Source |\n|---|---|---|---|---|\n");
            int used = 0, skipped = 0;
            foreach (var (row, line) in Rows())
            {
                string Get(int i) => i < row.Count ? row[i].Trim() : "";
                string file = Get(0), cue = Get(1), url = Get(2), author = Get(3), license = Get(4), check = Get(5).ToLowerInvariant();
                if (file.Length == 0 || cue.Length == 0) continue;
                string path = Folder + "/" + file;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                string problem = clip == null ? "file not found or not audio: " + path
                    : url.Length == 0 ? "no sourceUrl"
                    : license.Length == 0 ? "no license"
                    : !(check == "yes" || check == "y" || check == "true") ? "license not checked (set checked to yes after reading the source page)"
                    : NonCommercial(license) ? "license forbids commercial use: " + license
                    : null;
                if (!KnownCues.Contains(cue) && !cue.StartsWith("bed_") && !cue.StartsWith("distant_"))
                    report.AppendLine($"line {line}: note: cue '{cue}' is not one the game plays (see KnownCues, bed_*, distant_*)");
                if (clip != null) Configure(path, cue);
                entries.Add(new HorrorAudioLibrary.Entry { cue = cue, clip = clip, sourceUrl = url, author = author, license = license, licenseVerified = problem == null });
                if (problem == null) { used++; credits.AppendLine($"| {cue} | {file} | {author} | {license} | {url} |"); }
                else { skipped++; report.AppendLine($"line {line}: {file} ({cue}) NOT used: {problem}"); }
            }
            library.entries = entries.ToArray();
            EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
            File.WriteAllText(CreditsPath, credits.ToString(), new UTF8Encoding(false)); AssetDatabase.ImportAsset(CreditsPath);
            var covered = new HashSet<string>(entries.Where(e => e.licenseVerified).Select(e => e.cue));
            report.Insert(0, $"Sound import: {used} used, {skipped} skipped. Cues without a recording: {string.Join(", ", KnownCues.Where(c => !covered.Contains(c)))}\n");
            return report.ToString();
        }

        static bool NonCommercial(string license)
        {
            var l = license.ToUpperInvariant().Replace(" ", "").Replace("_", "-");
            return l.Contains("-NC") || l.Contains("NONCOMMERCIAL") || l.Contains("NON-COMMERCIAL") || l.Contains("PERSONALUSE");
        }

        // Loops and beds stream compressed; short 3D effects are mono and decompressed for instant, cheap playback.
        static void Configure(string path, string cue)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return;
            bool loop = cue.StartsWith("bed_") || cue.StartsWith("music_") || cue is "night_ambience" or "fan" or "chase_tension" or "car_idle" or "breath" or "ghost_heavy_breath" or "ghost_patrol_breath";
            bool spatial = !(cue.StartsWith("bed_") || cue.StartsWith("music_") || cue is "night_ambience" or "chase_tension" or "pickup" or "milestone" or "click" or "lock_wheel" or "key_press" or "panel_start" or "paper" || cue.StartsWith("ui_"));
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis; settings.quality = .7f;
            settings.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = spatial; importer.loadInBackground = loop;
            importer.SaveAndReimport();
        }

        static IEnumerable<(List<string> row, int line)> Rows()
        {
            var lines = File.ReadAllLines(Sheet, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                var text = lines[i].Trim();
                if (text.Length == 0 || text.StartsWith("#") || text.StartsWith("file,")) continue;
                yield return (Split(text), i + 1);
            }
        }

        static List<string> Split(string line)
        {
            var cells = new List<string>(); var cell = new StringBuilder(); bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"') { if (quoted && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; } else quoted = !quoted; }
                else if (c == ',' && !quoted) { cells.Add(cell.ToString()); cell.Clear(); }
                else cell.Append(c);
            }
            cells.Add(cell.ToString()); return cells;
        }
    }
}
