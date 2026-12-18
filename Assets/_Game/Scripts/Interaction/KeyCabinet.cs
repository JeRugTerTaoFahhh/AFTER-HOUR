using UnityEngine;
namespace AfterHours
{
    // The steel key box outside the Electrical Department office. A three-wheel combination lock keeps the spare
    // office key inside; the code is the number of the lab where the fire happened (the key log and the newspaper).
    public class KeyCabinet : MonoBehaviour
    {
        public Transform door;
        [Tooltip("Signed swing in degrees about the hinge; the builder picks the sign that opens outward.")] public float openAngle = 100;
        public string code = "417";
        public Collider doorCollider;
        public bool IsOpen { get; private set; }
        float t;
        Quaternion closed;
        void Awake() { if (door != null) closed = door.localRotation; }
        public void Open() { IsOpen = true; }
        public void SnapOpen() { IsOpen = true; t = 1; Apply(); }
        void Apply()
        {
            door.localRotation = closed * Quaternion.Euler(0, openAngle * Mathf.SmoothStep(0, 1, t), 0);
            // Once open the leaf is only scenery: the hooks behind it must be reachable.
            if (doorCollider != null) doorCollider.enabled = t < .5f;
        }
        void Update()
        {
            if (!IsOpen || t >= 1 || door == null) return;
            t = Mathf.Min(1, t + Time.deltaTime * 1.4f);
            Apply();
        }
    }
}
