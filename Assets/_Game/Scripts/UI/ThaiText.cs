using UnityEngine;
using UnityEngine.UI;

namespace AfterHours
{
    // Legacy UI text puts every Thai mark at its default height, so a tone mark lands on top of the vowel above the same letter
    // ("ที่", "นี้"). Real shaping lives in the font's GPOS table, which Text does not read; this raises and lowers the marks by
    // the distances measured from Sarabun itself. Break lines by hand (\n): Thai has no spaces for the wrapper to use. No rich text.
    public sealed class ThaiText : Text
    {
        const string Upper = "\u0e31\u0e34\u0e35\u0e36\u0e37\u0e47\u0e4d", Tone = "\u0e48\u0e49\u0e4a\u0e4b\u0e4c", Lower = "\u0e38\u0e39\u0e3a", Tall = "\u0e1b\u0e1d\u0e1f";
        const float OverVowel = .36f, OverSaraAm = .27f, OverTall = .216f;   // em

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            base.OnPopulateMesh(vh);
            string s = text; int quads = vh.currentVertCount / 4;
            if (font == null || quads == 0 || string.IsNullOrEmpty(s)) return;
            int drawn = 0; foreach (char c in s) if (!char.IsWhiteSpace(c)) drawn++;
            bool every = quads >= s.Length;                 // older generators emit an empty quad for spaces and line ends
            if (!every && quads != drawn) return;
            int quad = 0; char consonant = '\0'; bool vowelAbove = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; int q = every ? i : quad;
                if (!char.IsWhiteSpace(c)) quad++; else { consonant = '\0'; vowelAbove = false; continue; }
                float up = 0;
                if (Upper.IndexOf(c) >= 0) { vowelAbove = true; if (Tall.IndexOf(consonant) >= 0) up = OverTall; }
                else if (Tone.IndexOf(c) >= 0)
                {
                    if (Tall.IndexOf(consonant) >= 0) up = OverTall;
                    if (vowelAbove) up += OverVowel; else if (i + 1 < s.Length && s[i + 1] == '\u0e33') up += OverSaraAm;
                }
                else if (Lower.IndexOf(c) >= 0) up = consonant == '\u0e0d' ? -.26f : consonant == '\u0e10' || consonant == '\u0e0e' || consonant == '\u0e0f' ? -.32f : 0;
                else { consonant = c; vowelAbove = false; }
                if (up == 0) continue;
                for (int v = q * 4; v < q * 4 + 4; v++)
                {
                    var vertex = new UIVertex(); vh.PopulateUIVertex(ref vertex, v);
                    vertex.position += Vector3.up * (up * fontSize); vh.SetUIVertex(vertex, v);
                }
            }
        }
    }
}
