using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace AfterHours
{
    // Legacy UI text puts every Thai mark at its default place, so a tone mark lands on top of the vowel above the same letter
    // ("ที่", "นี้") and, in most fonts, marks hang beside their letter. The right places are in the font's own GPOS table, which Text
    // does not read: ArtSource/Fonts/font_marks.py reads them out of every font in Resources/Fonts into <font>_marks.txt (shifts in
    // em), and this class moves the marks by them. A new font needs that script run once. Break Thai lines by hand (\n): there are no
    // spaces for the wrapper to use. No rich text.
    public sealed class ThaiText : Text
    {
        const string Upper = "\u0e31\u0e34\u0e35\u0e36\u0e37\u0e47\u0e4d", Tone = "\u0e48\u0e49\u0e4a\u0e4b\u0e4c", Lower = "\u0e38\u0e39\u0e3a";
        const char SaraAm = '\u0e33';
        static readonly Dictionary<string, Dictionary<int, Vector2>> places = new Dictionary<string, Dictionary<int, Vector2>>();

        static int Pair(char on, char mark) => on << 16 | mark;
        static Dictionary<int, Vector2> Places(Font f)
        {
            if (places.TryGetValue(f.name, out var found)) return found;
            var read = places[f.name] = new Dictionary<int, Vector2>(); var file = Resources.Load<TextAsset>("Fonts/" + f.name + "_marks");
            if (file == null) { Debug.LogWarning("No mark placement for the font " + f.name + " (run ArtSource/Fonts/font_marks.py)"); return read; }
            foreach (var line in file.text.Split('\n'))
            {
                var parts = line.Trim().Split(' '); if (parts.Length < 2) continue; char on = (char)int.Parse(parts[0], NumberStyles.HexNumber);
                for (int i = 1; i < parts.Length; i++)
                {
                    var p = parts[i].Split(',');
                    read[Pair(on, (char)int.Parse(p[0], NumberStyles.HexNumber))] = new Vector2(float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
                }
            }
            return read;
        }
        public static bool Measured(Font f) => f != null && Places(f).Count > 0;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            base.OnPopulateMesh(vh);
            string s = text; int quads = vh.currentVertCount / 4;
            if (font == null || quads == 0 || string.IsNullOrEmpty(s)) return;
            int drawn = 0; foreach (char c in s) if (!char.IsWhiteSpace(c)) drawn++;
            bool every = quads >= s.Length;                 // older generators emit an empty quad for spaces and line ends
            if (!every && quads != drawn) return;
            var at = Places(font); if (at.Count == 0) return;
            Vector2 To(char on, char mark) => at.TryGetValue(Pair(on, mark), out var v) ? v : Vector2.zero;
            int quad = 0; char letter = '\0', vowel = '\0'; Vector2 raised = Vector2.zero;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; int q = every ? i : quad;
                if (!char.IsWhiteSpace(c)) quad++; else { letter = vowel = '\0'; continue; }
                Vector2 move = Vector2.zero;
                if (Upper.IndexOf(c) >= 0) { vowel = c; move = raised = To(letter, c); }
                else if (Tone.IndexOf(c) >= 0) move = vowel != '\0' ? raised + To(vowel, c) : i + 1 < s.Length && s[i + 1] == SaraAm ? To(SaraAm, c) : To(letter, c);
                else if (Lower.IndexOf(c) >= 0) move = To(letter, c);
                else { letter = c; vowel = '\0'; }
                if (move == Vector2.zero) continue;
                for (int v = q * 4; v < q * 4 + 4; v++)
                {
                    var vertex = new UIVertex(); vh.PopulateUIVertex(ref vertex, v);
                    vertex.position += (Vector3)(move * fontSize); vh.SetUIVertex(vertex, v);
                }
            }
        }
    }
}
