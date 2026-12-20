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
        [Tooltip("Pictures of light scattered round a lamp; they turn to the player as they walk.")] public Transform[] halos;
        [Tooltip("The corridor some days later, with a new notice on it.")] public GameObject morningSet;
        public Transform morning, morningEnd;
        [Tooltip("The glow of the town on everything the lamps miss.")] public Color ambient = new Color(.03f, .027f, .031f);
        float driving = -1; Camera eyes; Material[] lit;

        public void Begin(Camera view)
        {
            gameObject.SetActive(true); driving = -1; car.position = carFrom; eyes = view; if (lit != null) Lamps(true);
            RenderSettings.skybox = sky; RenderSettings.fogDensity = .009f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = ambient;
            foreach (var l in FindObjectsByType<Light>()) if (l.type == LightType.Directional) l.enabled = false;   // the moon is behind cloud here; only the lamps light him
            view.clearFlags = CameraClearFlags.Skybox; view.farClipPlane = 260;
        }
        public void Arrive() { driving = 0; }
        void LateUpdate() { if (eyes != null && halos != null) foreach (var h in halos) if (h != null) h.rotation = Quaternion.LookRotation(h.position - eyes.transform.position); }
        // Daylight, the corridor, a new sheet of paper. The road is put away: nothing of it can be seen from here.
        public void ShowMorning(Camera view)
        {
            gameObject.SetActive(false); morningSet.SetActive(true); RenderSettings.fogDensity = .002f; view.clearFlags = CameraClearFlags.SolidColor; view.backgroundColor = Color.black;
        }
        void Update()
        {
            if (driving < 0) return;
            driving += Time.deltaTime; Drive(driving / driveTime); if (driving >= driveTime) driving = -1;
        }
        // Slows down as it comes to the barrier.
        public void Drive(float t) { t = Mathf.Clamp01(t); car.position = Vector3.Lerp(carFrom, carTo, 1 - (1 - t) * (1 - t)); }
        public void LampsOut() => Lamps(false);
        public void Lamps(bool on)
        {
            if (lit == null) lit = System.Array.ConvertAll(lampFaces, r => r.sharedMaterial);
            foreach (var l in headlights) l.enabled = on;
            foreach (var g in glares) g.SetActive(on);
            for (int i = 0; i < lampFaces.Length; i++) lampFaces[i].sharedMaterial = on ? lit[i] : lampsOff;
        }
    }
}
