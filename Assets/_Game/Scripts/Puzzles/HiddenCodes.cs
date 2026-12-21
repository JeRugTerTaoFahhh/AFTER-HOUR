using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    // The two codes nobody writes down. They are drawn anew for every game and kept in the checkpoint's ledger as "codes_352_918_5".
    //   Key cabinet (floor 5): three demonstration resistors from the burnt lab, each with one colour band left. First, second and third
    //     band are the first, second and third digit. Each lies in one of two places, so nobody can walk straight to them twice.
    //   Server cabinet (floor 3): one digit a floor, blinked in Morse by the warning lamp at the end of the corridor: floors 2, 3, 5.
    // The colour chart hangs in a classroom on floor 2, the Morse chart in the computer lab.
    public sealed class HiddenCodes : MonoBehaviour
    {
        [Tooltip("Two places for the first band, two for the second, two for the third.")] public CampaignInteractable[] resistors;
        [Tooltip("Floors 2, 3 and 5.")] public MorseLamp[] lamps;
        public string Key { get; private set; } = "";
        public string Pin { get; private set; } = "";
        int places;

        // Black and brown cannot be told from soot, grey not from a dirty white: they are never drawn.
        static readonly int[] KeyDigits = { 2, 3, 4, 5, 6, 7, 9 };
        static readonly string[] Names = { "ดำ", "น้ำตาล", "แดง", "ส้ม", "เหลือง", "เขียว", "น้ำเงิน", "ม่วง", "เทา", "ขาว" }, English = { "black", "brown", "red", "orange", "yellow", "green", "blue", "violet", "grey", "white" };
        static readonly Color[] Bands = {
            new Color(.02f, .02f, .02f), new Color(.22f, .10f, .04f), new Color(.72f, .03f, .03f), new Color(.95f, .33f, .02f), new Color(.95f, .78f, .04f),
            new Color(.03f, .42f, .12f), new Color(.03f, .12f, .62f), new Color(.34f, .05f, .50f), new Color(.35f, .35f, .36f), new Color(.92f, .92f, .88f) };
        readonly Dictionary<int, Material> painted = new Dictionary<int, Material>();

        void Awake() { Roll(null); DocumentInspector.Dress = Paint; }
        void OnDestroy() { DocumentInspector.Dress = null; foreach (var m in painted.Values) Destroy(m); }

        public void Roll(HashSet<string> ledger)
        {
            var left = new List<int>(KeyDigits); Key = "";
            for (int i = 0; i < 3; i++) { int n = Random.Range(0, left.Count); Key += left[n]; left.RemoveAt(n); }
            do Pin = Random.Range(0, 1000).ToString("000"); while (Pin[0] == Pin[1] || Pin[1] == Pin[2] || Pin[0] == Pin[2]);
            places = Random.Range(0, 8); ledger?.Add("codes_" + Key + "_" + Pin + "_" + places); Apply();
        }
        // A save from before the codes gets new ones.
        public void Restore(HashSet<string> ledger)
        {
            foreach (var entry in ledger)
            {
                var p = entry.Split('_');
                if (p.Length != 4 || p[0] != "codes" || p[1].Length != 3 || p[2].Length != 3 || !int.TryParse(p[1], out _) || !int.TryParse(p[2], out _) || !int.TryParse(p[3], out int at)) continue;
                places = at & 7; Key = p[1]; Pin = p[2]; Apply(); return;
            }
            Roll(ledger);
        }
        void Apply()
        {
            foreach (var m in painted) m.Value.SetColor("_BaseColor", Band(m.Key));
            for (int i = 0; resistors != null && i < resistors.Length; i++)
                if (resistors[i] != null) { Paint(resistors[i].gameObject); resistors[i].gameObject.SetActive((places >> i / 2 & 1) == i % 2); }
            for (int i = 0; lamps != null && i < lamps.Length; i++) if (lamps[i] != null) lamps[i].Digit = Pin[i] - '0';
        }
        Color Band(int band) => Bands[Key[band] - '0'];
        // Gives the surviving band its colour, on the thing in the world as well as on the copy held up to the eyes.
        public void Paint(GameObject thing)
        {
            const string mark = "ResistorBand";
            foreach (var r in thing.GetComponentsInChildren<Renderer>(true))
            {
                var all = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < all.Length; i++)
                {
                    int at = all[i] == null ? -1 : all[i].name.IndexOf(mark); if (at < 0 || all[i].name.Length <= at + mark.Length) continue;
                    int band = all[i].name[at + mark.Length] - '1'; if (band < 0 || band > 2) continue;
                    if (!painted.TryGetValue(band, out var m)) { m = new Material(all[i]) { name = all[i].name }; m.SetColor("_BaseColor", Band(band)); painted[band] = m; }
                    if (all[i] != m) { all[i] = m; changed = true; }
                }
                if (changed) r.sharedMaterials = all;
            }
        }
        // The description names the colour too (not its place or number), for players who cannot tell some of them apart.
        public string Fill(string id, string body) => id != null && id.StartsWith("resistor_") ? body.Replace("{สี}", (Lang.English ? English : Names)[Key[id[9] - '1'] - '0']) : body;
        public static int Found(HashSet<string> collected) { int n = 0; for (int i = 1; i <= 3; i++) if (collected.Contains("resistor_" + i)) n++; return n; }
    }
}
