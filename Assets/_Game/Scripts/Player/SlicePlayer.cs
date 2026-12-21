using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterHours
{
    [RequireComponent(typeof(CharacterController))]
    public class SlicePlayer : MonoBehaviour
    {
        public Camera view;
        public Light flashlight;
        public float walkSpeed = 2.5f, runSpeed = 4.5f, sensitivity = .1f;
        public bool Hidden { get; private set; }
        public float Noise { get; private set; }
        public bool Paused { get; private set; }
        CharacterController controller;
        float pitch, vertical;
        Vector3 returnPosition;
        public string Prompt { get; private set; }
        public int Used { get; private set; }   // how often the player has pressed the key that uses things: the HUD stops naming it
        // What the player would use now, and where on it the HUD puts its mark.
        public SliceInteractable Target { get; private set; }
        public Vector3 TargetPoint { get; private set; }
        public Vector3 HideEntrance => returnPosition;
        public SliceInteractable HidingIn { get; private set; }
        public float HiddenSince { get; private set; }
        public bool Crouched { get; private set; }
        // Metres per second over the floor, smoothed: where a hunter would expect the player to be in a moment.
        public Vector3 Velocity { get; private set; }
        public bool Lit => flashlight != null && flashlight.enabled && flashlight.intensity > .05f;
        public bool ControlsBlocked => Paused || (CampaignDirector.Instance != null && CampaignDirector.Instance.InputBlocked);
        void Awake() { controller = GetComponent<CharacterController>(); Lock(true); }
        void Lock(bool locked) { Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !locked; }
        void Update()
        {
            var k = Keyboard.current; var m = Mouse.current;
            if (k == null || m == null) return;
            if (CampaignDirector.Instance != null)
            {
                bool blocked = CampaignDirector.Instance.InputBlocked;
                Lock(!blocked || CampaignDirector.Instance.Cinematic);
                if (blocked) { Noise = 0; Prompt = ""; Target = null; return; }
            }
            else if (k.escapeKey.wasPressedThisFrame) { Paused = !Paused; Lock(!Paused); }
            if (SliceSession.Instance != null && SliceSession.Instance.Finished) { Lock(false); return; }
            Noise = 0; Target = null; if (Hidden) Velocity = Vector3.zero;
            if (Paused) return;
            var delta = m.delta.ReadValue() * sensitivity;
            transform.Rotate(0, delta.x, 0); pitch = Mathf.Clamp(pitch - delta.y, -80, 80);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (Keys.Pressed(Act.Torch)) { flashlight.enabled = !flashlight.enabled; if (CampaignDirector.Instance != null && CampaignDirector.Instance.audioDirector != null) CampaignDirector.Instance.audioDirector.PlayUI("key_press"); }
            if (Hidden)
            {
                Prompt = "E - Leave hiding place | Stay quiet";
                if (Keys.Pressed(Act.Interact)) LeaveHide();
                return;
            }
            bool crouched = Keys.Held(Act.Crouch); Crouched = crouched;
            float desiredHeight = crouched ? 1.05f : 1.8f;
            if (!crouched && controller.height < 1.8f)
            {
                foreach (var overlap in Physics.OverlapSphere(transform.position + Vector3.up * 1.55f, .27f, ~0, QueryTriggerInteraction.Ignore))
                    if (!overlap.transform.IsChildOf(transform)) { desiredHeight = 1.05f; break; }
            }
            controller.height = desiredHeight; controller.center = Vector3.up * desiredHeight * .5f;
            view.transform.localPosition = Vector3.up * (desiredHeight - .15f);
            Vector2 input = new Vector2((Keys.Held(Act.Right) ? 1 : 0) - (Keys.Held(Act.Left) ? 1 : 0), (Keys.Held(Act.Forward) ? 1 : 0) - (Keys.Held(Act.Back) ? 1 : 0));
            input = Vector2.ClampMagnitude(input, 1);
            bool running = Keys.Held(Act.Run) && !crouched;
            float speed = crouched ? 1.2f : running ? runSpeed : walkSpeed;
            if (controller.isGrounded && vertical < 0) vertical = -2;
            vertical += Physics.gravity.y * Time.deltaTime;
            Vector3 beforeMove=transform.position;
            controller.Move((transform.TransformDirection(new Vector3(input.x, 0, input.y)) * speed + Vector3.up * vertical) * Time.deltaTime);
            Vector3 traveled=transform.position-beforeMove;traveled.y=0; Velocity = Vector3.Lerp(Velocity, traveled / Mathf.Max(Time.deltaTime, 1e-4f), 1 - Mathf.Exp(-8 * Time.deltaTime));
            Noise = traveled.magnitude>.1f*Time.deltaTime ? input.magnitude * (crouched ? 0 : running ? 1 : .25f) : 0;
            Prompt = "";
            Target = Aim(out var mark); TargetPoint = mark;
            if (Target == null) return;
            if (Target is CampaignInteractable item && item.id == "office_key") CampaignDirector.Instance.DiscoverProfessorKey();
            Prompt = Target.Label;
            if (Keys.Pressed(Act.Interact)) { Used++; Target.Use(this); }
        }
        public const float Reach = 2.5f, SmallCone = 13, WideCone = 5;   // metres; degrees off the middle of the view
        static readonly Collider[] near = new Collider[256];
        // A sheet lying on a desk is a thin line seen from eye height, and the desk under it can be used too (to hide). So the thing the
        // player is after need not be hit dead on: small things within a few degrees of the middle win over the furniture they lie on.
        public SliceInteractable Aim(out Vector3 mark)
        {
            Vector3 eye = view.transform.position, ahead = view.transform.forward; mark = eye + ahead; SliceInteractable direct = null;
            if (Physics.Raycast(eye, ahead, out var hit, Reach, ~0, QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.GetComponentInParent<SliceInteractable>();
                if (t != null && t.CanInteract(this)) { if (t.Small) { mark = hit.collider.bounds.center; return t; } direct = t; mark = hit.point; }
            }
            SliceInteractable best = null; float least = float.MaxValue; int n = Physics.OverlapSphereNonAlloc(eye, Reach, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = near[i].GetComponentInParent<SliceInteractable>(); if (t == null || (!t.Small && direct != null) || !t.CanInteract(this)) continue;
                // The point of it nearest to the line of sight.
                var centre = near[i].bounds.center; float along = Mathf.Clamp(Vector3.Dot(centre - eye, ahead), .2f, Reach);
                var point = near[i] is MeshCollider m && !m.convex ? near[i].bounds.ClosestPoint(eye + ahead * along) : near[i].ClosestPoint(eye + ahead * along); if (Vector3.Distance(eye, point) > Reach) continue;
                float off = Vector3.Angle(ahead, point - eye); if (off > (t.Small ? SmallCone : WideCone)) continue;
                float score = off + (t.Small ? 0 : 20); if (score >= least) continue;
                if (!Clear(eye, point, t) && !Clear(eye, centre, t)) continue;
                best = t; least = score; mark = t.Small ? centre : point;
            }
            return best != null ? best : direct;
        }
        // Nothing solid between the eyes and that spot, save the thing itself and whatever it lies on.
        bool Clear(Vector3 eye, Vector3 point, SliceInteractable item)
        {
            if (!Physics.Linecast(eye, point, out var wall, ~0, QueryTriggerInteraction.Ignore)) return true;
            return wall.collider.GetComponentInParent<SliceInteractable>() == item || wall.transform.IsChildOf(transform) || (wall.point - point).magnitude < .05f;
        }
        public void Hide(Vector3 point, SliceInteractable place = null)
        {
            HidingIn = place; HiddenSince = Time.time;
            returnPosition = transform.position;
            if (SliceSession.Instance != null && SliceSession.Instance.ghost != null) SliceSession.Instance.ghost.ObserveHiding();
            controller.enabled = false; transform.position = point; Hidden = true;
            view.transform.localPosition = Vector3.up * .65f;
        }
        public void LeaveHide() { transform.position = returnPosition; Hidden = false; HidingIn = null; controller.enabled = true; }
        public void Teleport(Vector3 position, float yaw = 0)
        {
            controller.enabled = false; Hidden = false; HidingIn = null; Velocity = Vector3.zero; Noise = 0; vertical = 0; pitch = 0;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            view.transform.localRotation = Quaternion.identity; controller.enabled = true;
        }
        // A scene takes the camera over: the body stands still and stops colliding until the next Teleport.
        public void BeginScripted() { controller.enabled = false; Hidden = false; Noise = 0; Prompt = ""; Target = null; }
        void OnDisable() { Lock(false); }
    }
}
