using System.Collections.Generic;
using UnityEngine;
namespace AfterHours
{
    // The phone torch is held in the hand, not glued to the eyes: it trails the view a little when the player turns,
    // and breathes with the walk. Being off the eye line also lets the player see the shadows it throws.
    // Light falls off with the square of distance, so a torch bright enough for the far end of a corridor burns a
    // whiteboard at arm's length to pure white. Like the eye (and a phone camera) adapting, the beam is scaled down
    // while whatever it points at is close, so near surfaces stay readable.
    [RequireComponent(typeof(Light))]
    public class HandheldBeam : MonoBehaviour
    {
        public Transform view;
        public CharacterController body;
        [Tooltip("Degrees per second the beam catches up with the view.")] public float follow = 9;
        [Tooltip("Metres ahead where the beam crosses the centre of the view.")] public float converge = 6;
        [Tooltip("Closer than this, the beam dims so the lit patch stays as bright as it is at this distance.")] public float fullDistance = 2.4f;
        [Tooltip("Lowest fraction of the full intensity (pressed against a wall).")] public float minimumScale = .06f;
        Quaternion aim;
        float phase, baseIntensity, scale = 1;
        Light beam;
        bool dark = true;
        // Figures without a collider that the beam must also adapt to (the scripted apparitions); a pale face at arm's length
        // would otherwise burn out to a white blank.
        public static readonly List<Transform> Figures = new List<Transform>();
        const float FigureBrightness = 1.35f;   // >1: he still stands out brighter than a wall at the same distance
        // While he hunts, the torch fails: it goes out, catches, goes out again, more often the nearer he is. It is never dark for long,
        // and the player's own switch (Light.enabled) is left alone. Reduced flashing: single slower cuts, well under three a second.
        public float Power { get; private set; } = 1;
        float wanted = 1, nextFlip; int cuts;
        void Hunted()
        {
            var game = CampaignDirector.Instance; bool calm = game == null || game.ReducedFlashing;
            bool hunt = game != null && game.ghost != null && !game.InputBlocked && (game.ghost.State == SliceGhost.Mode.Chase || game.ghost.State == SliceGhost.Mode.Detection);
            if (!hunt) { wanted = 1; nextFlip = 0; cuts = 0; }
            else if (Time.time >= nextFlip)
            {
                float near = 1 - Mathf.Clamp01(Vector3.Distance(game.ghost.transform.position, transform.position) / 12);
                if (wanted > .5f)
                {
                    if (cuts <= 0) cuts = calm ? 1 : Random.Range(1, 5);
                    wanted = !calm && Random.value < .3f ? .22f : 0; nextFlip = Time.time + (calm ? Random.Range(.25f, .42f) : cuts > 1 ? Random.Range(.04f, .11f) : Random.Range(.12f, .34f));
                }
                else { wanted = 1; cuts--; nextFlip = Time.time + (cuts > 0 ? Random.Range(.05f, .15f) : Mathf.Lerp(calm ? 1.3f : 1.7f, calm ? .6f : .45f, near) * Random.Range(.7f, 1.3f)); }
            }
            Power = Mathf.MoveTowards(Power, wanted, Time.deltaTime * (calm ? 10 : 30));
        }
        static readonly Vector2[] Probes = { Vector2.zero, new Vector2(14, 0), new Vector2(-14, 0), new Vector2(0, 14), new Vector2(0, -14) };

        void Awake() { beam = GetComponent<Light>(); baseIntensity = beam.intensity; }
        void OnEnable() { if (view != null) aim = Target(); }

        Quaternion Target()
        {
            var to = view.position + view.forward * converge - transform.position;
            return Quaternion.LookRotation(to, view.up);
        }

        // Nearest surface across the hot part of the cone (centre plus four rays 14 degrees out).
        float Nearest()
        {
            float range = beam.range, nearest = range;
            foreach (var p in Probes)
            {
                var dir = transform.rotation * Quaternion.Euler(p.x, p.y, 0) * Vector3.forward;
                if (Physics.Raycast(transform.position, dir, out var hit, range, ~0, QueryTriggerInteraction.Ignore) && hit.distance < nearest) nearest = hit.distance;
            }
            foreach (var f in Figures)
            {
                var to = f.position - transform.position;
                if (Vector3.Angle(transform.forward, to) < beam.spotAngle * .5f) nearest = Mathf.Min(nearest, to.magnitude * FigureBrightness);
            }
            return nearest;
        }

        void LateUpdate()
        {
            if (view == null) return;
            Hunted();
            float speed = body != null ? new Vector3(body.velocity.x, 0, body.velocity.z).magnitude : 0;
            phase += Time.deltaTime * (1.2f + speed * 1.6f);
            float sway = .35f + Mathf.Min(speed, 5) * .32f;
            var wobble = Quaternion.Euler(Mathf.Sin(phase * 2) * sway * .6f, Mathf.Sin(phase) * sway, 0);
            aim = Quaternion.Slerp(aim, Target(), 1 - Mathf.Exp(-follow * Time.deltaTime));
            transform.rotation = aim * wobble;
            if (!beam.enabled) { dark = true; return; }
            float d = Nearest();
            float target = Mathf.Clamp(d * d / (fullDistance * fullDistance), minimumScale, 1);
            // Quick to dim (no flash when turning to a wall), a little slower to open up again.
            // Coming back on after a cut it is right at once: the first lit frame of a scare must already show his face.
            scale = dark ? target : Mathf.Lerp(scale, target, 1 - Mathf.Exp(-(target < scale ? 18 : 7) * Time.deltaTime)); dark = false;
            beam.intensity = baseIntensity * scale * Power;
        }
    }
}
