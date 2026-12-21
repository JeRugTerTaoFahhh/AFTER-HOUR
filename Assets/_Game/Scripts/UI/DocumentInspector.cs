using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterHours
{
    // Holds a prop up to the player's eyes: its own small camera, lights and copy of the model, far away from the building,
    // drawn into a texture the HUD shows over the dimmed game. Works while the game is paused (timeScale 0).
    public sealed class DocumentInspector : MonoBehaviour
    {
        // Anything a copy needs before it is shown (HiddenCodes paints the resistor's band).
        public static System.Action<GameObject> Dress;
        const float Near = .34f, FieldOfView = 30f, DegreesPerPixel = .32f;
        static readonly Vector3 Stage = new Vector3(0, -400, 0);
        // Things that lie on a desk have the top of the page at local -Z: this stands the page up facing the camera.
        // Things that hang on a wall (sheets, posters, the key, the phone) already face it.
        static readonly Quaternion Upright = Quaternion.LookRotation(Vector3.down, Vector3.back);
        // Held slightly off square, so it reads as an object and not as a picture.
        static readonly Quaternion Tilt = Quaternion.Euler(9, -9, 1.2f);
        Quaternion rest;

        GameObject rig, source, held;
        Camera eye;
        RenderTexture view;
        Quaternion target, shown;
        float distance, shownDistance, fit, near;

        public Texture View => view;
        public bool IsOpen => rig != null && rig.activeSelf;
        public Camera Eye => eye;

        public void Open(GameObject model)
        {
            if (IsOpen && source == model) return;
            if (rig == null) Build();
            if (held != null) Discard(held);
            source = model; rig.SetActive(true);
            held = new GameObject("Held"); held.transform.SetParent(rig.transform, false);
            var copy = Instantiate(model, held.transform, false);
            copy.transform.localPosition = Vector3.zero; Dress?.Invoke(copy);
            var renderers = copy.GetComponentsInChildren<Renderer>(true);
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) { bounds.Encapsulate(r.bounds); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            copy.transform.position -= bounds.center - held.transform.position;
            // Most of the view's height or width, whichever fills first; the key hints sit underneath.
            bool flat = bounds.size.y < bounds.size.z; rest = flat ? Tilt * Upright : Tilt; float tall = flat ? bounds.size.z : bounds.size.y;
            fit = Mathf.Max(tall, bounds.size.x / 1.6f) * .5f / .79f / Mathf.Tan(FieldOfView * .5f * Mathf.Deg2Rad); near = Mathf.Min(Near, fit * .5f);
            ResetView(); shown = target; shownDistance = distance; Apply();
        }

        public void Close()
        {
            if (rig == null) return;
            if (held != null) Discard(held);
            held = source = null; rig.SetActive(false);
        }

        public void ResetView() { target = rest; distance = fit; }
        // Dragging turns the paper the way the hand moves, whatever side is showing.
        public void Turn(Vector2 pixels) { target = Quaternion.Euler(pixels.y * DegreesPerPixel, -pixels.x * DegreesPerPixel, 0) * target; }
        public void Zoom(float steps) { distance = Mathf.Clamp(distance * Mathf.Pow(.88f, steps), near, fit * 1.35f); }
        public void Flip() { target = Quaternion.Euler(0, 180, 0) * target; }

        void Update()
        {
            if (!IsOpen) return;
            float dt = Time.unscaledDeltaTime;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.leftButton.isPressed && !mouse.leftButton.wasPressedThisFrame) Turn(mouse.delta.ReadValue() * (1080f / Mathf.Max(1, Screen.height)));
                float wheel = mouse.scroll.ReadValue().y;
                if (!Mathf.Approximately(wheel, 0)) Zoom(Mathf.Sign(wheel));
            }
            var k = Keyboard.current;
            if (k != null)
            {
                var keys = new Vector2((k.rightArrowKey.isPressed || Keys.Held(Act.Right) ? 1 : 0) - (k.leftArrowKey.isPressed || Keys.Held(Act.Left) ? 1 : 0),
                                       (k.upArrowKey.isPressed || Keys.Held(Act.Forward) ? 1 : 0) - (k.downArrowKey.isPressed || Keys.Held(Act.Back) ? 1 : 0));
                if (keys != Vector2.zero) Turn(keys * (300 * dt));
                if (Keys.Pressed(Act.Torch)) Flip();
                if (k.rKey.wasPressedThisFrame && !Keys.Taken(Key.R)) ResetView();   // unless the player gave R something else to do
            }
            float blend = 1 - Mathf.Exp(-14 * dt);
            shown = Quaternion.Slerp(shown, target, blend); shownDistance = Mathf.Lerp(shownDistance, distance, blend);
            Apply();
        }

        void Apply()
        {
            held.transform.localRotation = shown;
            eye.transform.localPosition = Vector3.back * shownDistance;
        }

        void Build()
        {
            rig = new GameObject("Document inspector"); rig.transform.SetParent(transform, false); rig.transform.SetPositionAndRotation(Stage, Quaternion.identity);
            view = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Document view", antiAliasing = 4 };
            eye = new GameObject("Eye").AddComponent<Camera>(); eye.transform.SetParent(rig.transform, false);
            eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = Color.clear; eye.fieldOfView = FieldOfView; eye.nearClipPlane = .02f; eye.farClipPlane = 6;
            eye.allowHDR = false; eye.targetTexture = view; eye.aspect = 16f / 9f;
            // A torch held beside the head, and a weak cool fill so the far side never goes black.
            Lamp("Torch", new Vector3(-.55f, .75f, -1.15f), 2.1f, new Color(1, .95f, .86f));
            Lamp("Fill", new Vector3(.9f, -.5f, -1.1f), .5f, new Color(.78f, .88f, 1));
        }

        void Lamp(string name, Vector3 position, float intensity, Color color)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(rig.transform, false); l.transform.localPosition = position;
            l.type = LightType.Point; l.range = 4; l.intensity = intensity; l.color = color; l.shadows = LightShadows.None;
        }

        static void Discard(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        void OnDestroy()
        {
            if (view == null) return;
            if (eye != null) eye.targetTexture = null;
            view.Release(); Discard(view);
        }
    }
}
