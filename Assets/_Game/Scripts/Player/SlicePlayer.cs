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
        public Vector3 HideEntrance => returnPosition;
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
                if (blocked) { Noise = 0; Prompt = ""; return; }
            }
            else if (k.escapeKey.wasPressedThisFrame) { Paused = !Paused; Lock(!Paused); }
            if (SliceSession.Instance != null && SliceSession.Instance.Finished) { Lock(false); return; }
            Noise = 0;
            if (Paused) return;
            var delta = m.delta.ReadValue() * sensitivity;
            transform.Rotate(0, delta.x, 0); pitch = Mathf.Clamp(pitch - delta.y, -80, 80);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            if (k.fKey.wasPressedThisFrame) flashlight.enabled = !flashlight.enabled;
            if (Hidden)
            {
                Prompt = "E - Leave hiding place | Stay quiet";
                if (k.eKey.wasPressedThisFrame) LeaveHide();
                return;
            }
            bool crouched = k.leftCtrlKey.isPressed;
            float desiredHeight = crouched ? 1.05f : 1.8f;
            if (!crouched && controller.height < 1.8f)
            {
                foreach (var overlap in Physics.OverlapSphere(transform.position + Vector3.up * 1.55f, .27f, ~0, QueryTriggerInteraction.Ignore))
                    if (!overlap.transform.IsChildOf(transform)) { desiredHeight = 1.05f; break; }
            }
            controller.height = desiredHeight; controller.center = Vector3.up * desiredHeight * .5f;
            view.transform.localPosition = Vector3.up * (desiredHeight - .15f);
            Vector2 input = new Vector2((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0));
            input = Vector2.ClampMagnitude(input, 1);
            bool running = k.leftShiftKey.isPressed && !crouched;
            float speed = crouched ? 1.2f : running ? runSpeed : walkSpeed;
            if (controller.isGrounded && vertical < 0) vertical = -2;
            vertical += Physics.gravity.y * Time.deltaTime;
            Vector3 beforeMove=transform.position;
            controller.Move((transform.TransformDirection(new Vector3(input.x, 0, input.y)) * speed + Vector3.up * vertical) * Time.deltaTime);
            Vector3 traveled=transform.position-beforeMove;traveled.y=0;
            Noise = traveled.magnitude>.1f*Time.deltaTime ? input.magnitude * (crouched ? 0 : running ? 1 : .25f) : 0;
            Prompt = "";
            if (Physics.Raycast(view.transform.position, view.transform.forward, out var hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                var target = hit.collider.GetComponentInParent<SliceInteractable>();
                if (target != null && target.CanInteract(this))
                {
                    if (target is CampaignInteractable item && item.id == "office_key") CampaignDirector.Instance.DiscoverProfessorKey();
                    Prompt = target.Label;
                    if (k.eKey.wasPressedThisFrame) target.Use(this);
                }
            }
        }
        public void Hide(Vector3 point)
        {
            returnPosition = transform.position;
            if (SliceSession.Instance != null && SliceSession.Instance.ghost != null) SliceSession.Instance.ghost.ObserveHiding();
            controller.enabled = false; transform.position = point; Hidden = true;
            view.transform.localPosition = Vector3.up * .65f;
        }
        public void LeaveHide() { transform.position = returnPosition; Hidden = false; controller.enabled = true; }
        public void Teleport(Vector3 position, float yaw = 0)
        {
            controller.enabled = false; Hidden = false; Noise = 0; vertical = 0; pitch = 0;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            view.transform.localRotation = Quaternion.identity; controller.enabled = true;
        }
        // A scene takes the camera over: the body stands still and stops colliding until the next Teleport.
        public void BeginScripted() { controller.enabled = false; Hidden = false; Noise = 0; Prompt = ""; }
        void OnDisable() { Lock(false); }
    }
}
