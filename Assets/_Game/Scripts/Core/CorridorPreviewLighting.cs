using UnityEngine;
using UnityEngine.InputSystem;

namespace AfterHours
{
    // Only placed in the art preview scene.
    [RequireComponent(typeof(Camera))]
    public sealed class CorridorPreviewLighting : MonoBehaviour
    {
        public Light sun, arcade, middleLamp;
        public Light[] skyWindows;
        public float[] windowDayStrength;
        public float daySun;
        public Color dayAmbient, daySky;
        public Renderer middleTubes;
        public Material lit, unlit;
        public ReflectionProbe probe;
        public Cubemap dayProbe, nightProbe;
        bool night;

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
                SetNight(!night);
        }

        public void SetNight(bool enabledAtNight)
        {
            night = enabledAtNight;
            sun.intensity = night ? .105f : daySun;
            sun.color = night ? new Color(.60f,.71f,.95f) : Color.white;
            arcade.intensity = night ? .085f : .88f;
            RenderSettings.ambientLight = night ? new Color(.235f,.267f,.311f) : dayAmbient;
            GetComponent<Camera>().backgroundColor = night ? new Color(.095f,.125f,.17f) : daySky;
            for (int i=0; i<skyWindows.Length; i++)
                skyWindows[i].intensity=windowDayStrength[i]*(night ? .075f : 1f);
            middleLamp.enabled = !night;
            middleTubes.sharedMaterial = night ? unlit : lit;
            probe.customBakedTexture = night ? nightProbe : dayProbe;
        }
    }
}