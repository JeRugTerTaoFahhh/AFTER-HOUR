using System.Collections;
using UnityEngine;

namespace AfterHours
{
    // Something that comes down by itself while the player is looking: a ceiling fan, boxes off a locker, a bottle down the stairs. A real
    // body with real weight, so it never falls the same way twice. It waits until it is in view, near enough to frighten and too far to
    // hit anybody; first a sound draws the eye to it. Nobody is there: these are the frights without him.
    [RequireComponent(typeof(Rigidbody))]
    public class FallingThing : MonoBehaviour
    {
        public string eventId;
        [Tooltip("The storey it belongs to; below 0: the stairwell.")] public int floor = -1;
        public CampaignStage minimumStage;
        [Tooltip("Metres from the player, and degrees off the middle of the view, at which it goes.")] public float near = 1.7f, far = 4.6f, cone = 30;
        [Tooltip("The player must have been here first (the desk with the resistor).")] public Transform after;
        [Tooltip("Never by itself: HorrorEventManager or another thing starts it.")] public bool onCue;
        public float warning = .5f, wobble = 1.3f;
        [Tooltip("Heard behind the player: after the first sound it waits up to this long for them to turn round.")] public float patience;
        public string creak = "chair", hit = "body_fall", caption;
        public float loud = .7f;   // of the crash that goes through the player; 0 for the small things
        public Vector3 push, spin;
        [Tooltip("Stands on the ground and is tipped over its edge by 'spin', instead of thrown.")] public bool topple;
        [Tooltip("Seconds for which 'push' goes on, to slide it off what it lies on.")] public float shove;
        [Tooltip("0 for a dead fall; more for something light that jumps down the stairs.")] public float bounce;
        public FallingThing next; public float nextAfter = .35f;
        public bool Fallen { get; private set; }
        public bool Falling { get; private set; }
        public Vector3 Centre => shapes.Length > 0 ? shapes[0].bounds.center : transform.position;
        const float Quiet = 18;   // seconds between two of them
        static float last = -99;
        Rigidbody body; Collider[] shapes; bool been, silent; float struck = -1;

        void Awake() { body = GetComponent<Rigidbody>(); body.isKinematic = true; shapes = GetComponentsInChildren<Collider>(); if (bounce > 0) foreach (var shape in shapes) shape.material = new PhysicsMaterial { bounciness = bounce, bounceCombine = PhysicsMaterialCombine.Maximum, dynamicFriction = .3f, staticFriction = .3f }; }
        void Start() { if (floor < 0) Pass(); }   // on the stairs it must not be in the way even while it waits
        void Pass() { var game = CampaignDirector.Instance; if (game != null) foreach (var mine in shapes) foreach (var theirs in game.player.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(mine, theirs); }
        public static void Reset() { last = -99; }
        // Seen from where the player stands, with nothing in between.
        public bool InView(float within)
        {
            var eye = CampaignDirector.Instance.player.view.transform; var to = Centre - eye.position;
            if (Vector3.Angle(eye.forward, to) > within) return false;
            return InTheOpen(eye.position, out _);
        }
        // Looking down at something near their feet, the line leaves through the player's own body: that hides nothing.
        public bool InTheOpen(Vector3 from, out RaycastHit wall)
        {
            var me = CampaignDirector.Instance.player.transform;
            for (int i = 0; i < 3 && Physics.Linecast(from, Centre, out wall, ~0, QueryTriggerInteraction.Ignore); i++)
            {
                if (wall.transform.IsChildOf(transform)) return true;
                if (!wall.transform.IsChildOf(me)) return false;
                from = wall.point + (Centre - from).normalized * .01f;
            }
            wall = default; return true;
        }
        void Update()
        {
            var game = CampaignDirector.Instance;
            if (onCue || Fallen || game == null || game.InputBlocked || game.Stage < minimumStage || game.Stage >= CampaignStage.Ending || (floor >= 0 && game.CurrentFloor != floor) || game.Events.Contains(eventId)) return;
            var me = game.player.transform.position;
            if (after != null && !been) { var to = after.position - me; been = Mathf.Abs(to.y) < 1.5f && new Vector2(to.x, to.z).magnitude < 2.3f; return; }
            var gap = Centre - me; if (Mathf.Abs(gap.y) > 4) return; gap.y = 0; if (gap.magnitude < near || gap.magnitude > far) return;
            if (Time.time < last) last = -99;
            if (Time.time - last < Quiet || game.player.Hidden || game.horror.IsEventRunning || !game.ScareAllowed || !InView(cone)) return;
            game.Events.Add(eventId); game.horror.Play(eventId, transform.position);
        }
        public IEnumerator Fall()
        {
            if (Fallen) yield break; Fallen = Falling = true; last = Time.time; var audio = CampaignDirector.Instance.audioDirector;
            var at = transform.position; var still = transform.rotation;
            if (warning > 0)
            {
                // It stirs first, a little more with every swing.
                audio.PlayAt(creak, Centre, .8f, 26);
                for (float t = 0; t < warning; t += Time.deltaTime) { transform.rotation = still * Quaternion.Euler(wobble * t / warning * Mathf.Sin(t * 27), 0, wobble * t / warning * Mathf.Sin(t * 21 + 1)); yield return null; }
                transform.SetPositionAndRotation(at, still);
            }
            for (float t = 0; t < patience && !InView(40); t += Time.deltaTime) yield return null;
            yield return Drop();
        }
        IEnumerator Drop()
        {
            // It may land at the player's feet, but it never blocks their way.
            Pass(); var size = shapes[0].bounds.extents; body.isKinematic = false; body.maxAngularVelocity = 20; body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; body.linearVelocity = push; body.angularVelocity = spin;
            if (topple)
            {
                // Turning about the edge it stands on, the middle has to move with it, or the ground takes the whole swing out of it.
                var way = Vector3.Cross(spin, Vector3.up).normalized; var edge = Vector3.up * size.y - way * (Mathf.Abs(way.x) * size.x + Mathf.Abs(way.z) * size.z); body.linearVelocity = Vector3.Cross(spin, edge);
            }
            if (next != null && !silent) StartCoroutine(Chain());
            for (float t = 0; t < shove; t += Time.deltaTime) { body.linearVelocity = new Vector3(push.x, body.linearVelocity.y, push.z); yield return null; }
            float rest = 0; for (float t = 0; t < 6 && rest < .4f; t += Time.deltaTime) { yield return null; rest = t > .5f && body.linearVelocity.magnitude < .08f && body.angularVelocity.magnitude < .3f ? rest + Time.deltaTime : 0; }
            body.isKinematic = true; foreach (var mine in shapes) mine.isTrigger = true; Falling = false;
        }
        IEnumerator Chain() { yield return new WaitForSeconds(nextAfter); next.warning = 0; yield return next.Fall(); }
        // Loaded from a checkpoint after it fell: it is on the floor, without a sound.
        public void Settle() { if (Fallen) return; Fallen = silent = true; StartCoroutine(Drop()); if (next != null) next.Settle(); }
        void OnCollisionEnter(Collision c)
        {
            float speed = c.relativeVelocity.magnitude; if (silent || !Falling || speed < .7f || Time.time - struck < .07f) return;
            var audio = CampaignDirector.Instance.audioDirector;
            if (struck < 0 && loud > 0) audio.PlayScare("impact", loud, false);
            if (struck < 0 && !string.IsNullOrEmpty(caption)) CampaignDirector.Instance.Caption(caption);
            struck = Time.time; audio.PlayAt(hit, c.GetContact(0).point, Mathf.Clamp01(.25f + speed / 5), 32);
        }
    }
}
