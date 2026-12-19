using UnityEngine;

namespace AfterHours
{
    // The campus road outside the exit: built by FullGameBuilder.Courtyard, switched off until the ending so that its lamps and
    // lit windows never show through the building's own windows. A car waits beyond the gate, then its lamps die.
    public sealed class EndingScenery : MonoBehaviour
    {
        public Transform car;
        public Vector3 carFrom, carTo;
        public float driveTime = 5;
        public Light[] headlights;
        public Renderer[] lampFaces;
        public GameObject[] glares;
        public Material lampsOff, sky;
        float driving = -1;

        public void Begin(Camera view)
        {
            gameObject.SetActive(true); driving = 0; car.position = carFrom;
            RenderSettings.skybox = sky; RenderSettings.fogDensity = .006f;
            foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) l.enabled = false;   // the moon is behind cloud here; only the lamps light him
            view.clearFlags = CameraClearFlags.Skybox; view.farClipPlane = 260;
        }
        void Update()
        {
            if (driving < 0) return;
            driving += Time.deltaTime; Drive(driving / driveTime); if (driving >= driveTime) driving = -1;
        }
        // Slows down as it comes to the barrier.
        public void Drive(float t) { t = Mathf.Clamp01(t); car.position = Vector3.Lerp(carFrom, carTo, 1 - (1 - t) * (1 - t)); }
        public void LampsOut()
        {
            foreach (var l in headlights) l.enabled = false;
            foreach (var g in glares) g.SetActive(false);
            foreach (var r in lampFaces) r.sharedMaterial = lampsOff;
        }
    }
}
