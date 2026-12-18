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
            return nearest;
        }

        void LateUpdate()
        {
            if (view == null) return;
            float speed = body != null ? new Vector3(body.velocity.x, 0, body.velocity.z).magnitude : 0;
            phase += Time.deltaTime * (1.2f + speed * 1.6f);
            float sway = .35f + Mathf.Min(speed, 5) * .32f;
            var wobble = Quaternion.Euler(Mathf.Sin(phase * 2) * sway * .6f, Mathf.Sin(phase) * sway, 0);
            aim = Quaternion.Slerp(aim, Target(), 1 - Mathf.Exp(-follow * Time.deltaTime));
            transform.rotation = aim * wobble;
            if (!beam.enabled) return;
            float d = Nearest();
            float target = Mathf.Clamp(d * d / (fullDistance * fullDistance), minimumScale, 1);
            // Quick to dim (no flash when turning to a wall), a little slower to open up again.
            scale = Mathf.Lerp(scale, target, 1 - Mathf.Exp(-(target < scale ? 18 : 7) * Time.deltaTime));
            beam.intensity = baseIntensity * scale;
        }
    }
}
