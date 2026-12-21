using UnityEngine;

namespace AfterHours
{
    // The faces of the game's screens: Plain (descriptions, prompts) and Heavy (menus, titles, keys) are iannnnn-OWL, Display (the big
    // words: paused, caught) is iannnnn-BAT. Device is Sarabun, for screens inside the game that are real machines: the phone's messages
    // and the network cabinet. Credits: Resources/Fonts/FONT_CREDITS.txt.
    public static class UiFonts
    {
        public static Font Plain => Get(ref plain, "iannnnn-OWL-Regular");
        public static Font Heavy => Get(ref heavy, "iannnnn-OWL-Bold");
        public static Font Display => Get(ref display, "iannnnn-BAT-Regular");
        public static Font Device => Get(ref device, "Sarabun-Regular");
        public static Font DeviceHeavy => Get(ref deviceHeavy, "Sarabun-Bold");
        static Font plain, heavy, display, device, deviceHeavy;
        static Font Get(ref Font kept, string file)
        {
            if (kept != null) return kept; kept = Resources.Load<Font>("Fonts/" + file);
            if (kept == null) { Debug.LogError("Font missing: Resources/Fonts/" + file); kept = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            return kept;
        }
    }
}
