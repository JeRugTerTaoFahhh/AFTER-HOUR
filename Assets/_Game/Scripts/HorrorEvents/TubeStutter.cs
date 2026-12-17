using UnityEngine;

namespace AfterHours
{
    // A worn-out fluorescent tube that never quite settles: long steady stretches, then a short uneven stutter
    // as the starter tries to re-strike. Intensity only, like NightLighting; FloorVisibility and story events own Light.enabled.
    // Reduced Flashing turns the stutter into a slow, shallow sag.
    public sealed class TubeStutter : MonoBehaviour
    {
        public Light source;
        public int seed;
        float baseline, next, burstEnd, burstLength, step;
        bool low;
        System.Random rng;

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Awake()
        {
            if (source == null) source = GetComponent<Light>();
            baseline = source != null ? source.intensity : 0;
            rng = new System.Random(seed);
            next = Time.time + Range(2, 9);
        }
        void OnDisable() { if (source != null) source.intensity = baseline; }
        void Update()
        {
            var game = CampaignDirector.Instance;
            if (source == null || !source.isActiveAndEnabled) return;
            if (game != null && (game.WorldFrozen || (game.horror != null && game.horror.IsEventRunning))) { source.intensity = baseline; return; }
            float now = Time.time;
            bool gentle = game != null && game.ReducedFlashing;
            if (now < next) { source.intensity = baseline; return; }
            if (burstEnd <= 0)
            {
                burstLength = gentle ? Range(1.5f, 3f) : Range(.25f, 1.1f); burstEnd = now + burstLength;
                // The ballast ticks as the tube tries to strike.
                if (!gentle && game != null && game.player != null && game.audioDirector != null && Vector3.Distance(game.player.transform.position, transform.position) < 12)
                    game.audioDirector.PlayAt("hum", transform.position, .05f, 10);
            }
            if (now >= burstEnd)
            {
                burstEnd = 0; low = false; source.intensity = baseline;
                next = now + Range(4, 16);
                return;
            }
            if (gentle) { float t = Mathf.Sin(Mathf.PI * Mathf.Clamp01(1 - (burstEnd - now) / burstLength)); source.intensity = baseline * Mathf.Lerp(1, .7f, Mathf.Clamp01(t)); return; }
            if (now >= step) { low = !low; step = now + (low ? Range(.03f, .12f) : Range(.04f, .2f)); }
            source.intensity = baseline * (low ? Range(.05f, .3f) : Range(.75f, 1f));
        }
    }
}
