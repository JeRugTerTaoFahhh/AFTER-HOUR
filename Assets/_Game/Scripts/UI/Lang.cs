using UnityEngine;

namespace AfterHours
{
    // The language of the screens, Thai or English, chosen in the settings. Every line is written in both where it is used:
    // Lang.T("ตั้งค่า", "Settings"). Things in the world (papers, signs, the panel) stay Thai; what they say is told in the chosen language.
    public static class Lang
    {
        const string Pref = "AH_Language";
        static int chosen = -1;
        public static bool English
        {
            get { if (chosen < 0) chosen = PlayerPrefs.GetInt(Pref, 0); return chosen == 1; }
            set { chosen = value ? 1 : 0; PlayerPrefs.SetInt(Pref, chosen); }
        }
        public static string T(string thai, string english) => English ? english : thai;
        public static string T((string thai, string english) line) => English ? line.english : line.thai;
    }
}
