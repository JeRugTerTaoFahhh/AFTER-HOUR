using UnityEngine;

namespace AfterHours
{
    // The red warning lamp at the dead end of a corridor. It looks broken; it is counting. One digit in Morse, over and over:
    // five signs, short for a dot and long for a dash, then a long dark gap. Never faster than about one and a half flashes a second.
    public sealed class MorseLamp : MonoBehaviour
    {
        public Renderer lens; public Light glow;
        public const float Dot = .34f, Dash = 1.05f, Between = .36f, Rest = 3.2f;
        int digit = -1; float clock; Material glass; Color shine;
        public bool Lit { get; private set; }
        public int Digit { get => digit; set { digit = Mathf.Clamp(value, 0, 9); clock = 0; } }

        // Sign i of a digit: 1 is .---- up to 5 ....., 6 is -.... up to 0 -----
        public static bool Long(int digit, int sign) => digit == 0 || (digit <= 5 ? sign >= digit : sign < digit - 5);
        public static bool At(int digit, float time)
        {
            float length = Rest; for (int i = 0; i < 5; i++) length += (Long(digit, i) ? Dash : Dot) + Between;
            float t = Mathf.Repeat(time, length);
            for (int i = 0; i < 5; i++) { float on = Long(digit, i) ? Dash : Dot; if (t < on) return true; t -= on; if (t < Between) return false; t -= Between; }
            return false;
        }
        void Start() { if (lens == null) return; glass = lens.material; glass.EnableKeyword("_EMISSION"); shine = glass.GetColor("_EmissionColor"); Show(false); }
        void OnDestroy() { if (glass != null) Destroy(glass); }
        void Update()
        {
            if (digit < 0 || glass == null) return;
            clock += Time.deltaTime; bool on = At(digit, clock); if (on != Lit) Show(on);
        }
        void Show(bool on) { Lit = on; glass.SetColor("_EmissionColor", on ? shine : shine * .015f); if (glow != null) glow.enabled = on; }
    }
}
