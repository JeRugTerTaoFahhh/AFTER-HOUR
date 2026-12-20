using UnityEngine;

namespace AfterHours
{
    public class SliceInteractable : MonoBehaviour
    {
        public enum Kind { Door, Document, Hide, Exit }
        public Kind kind;
        public Transform hinge, hidePoint;
        public virtual bool CanInteract(SlicePlayer player) => true;
        // Papers, keys, locks: easy to miss with the eye, so aiming near them is enough (SlicePlayer.Aim).
        public virtual bool Small => kind == Kind.Document;
        public virtual string Label => kind == Kind.Door ? "E - Open / close door" : kind == Kind.Document ? "E - Read missing student records" : kind == Kind.Hide ? "E - Hide under desk" : "E - Leave the area";
        bool open;
        Quaternion initial;
        void Start() { if (hinge != null) initial = hinge.localRotation; }
        void Update() { if (hinge != null) hinge.localRotation = Quaternion.RotateTowards(hinge.localRotation, initial * Quaternion.Euler(0, open ? -100 : 0, 0), 100 * Time.deltaTime); }
        public virtual void Use(SlicePlayer player)
        {
            switch (kind)
            {
                case Kind.Door: open = !open; break;
                case Kind.Document: SliceSession.Instance.BeginEncounter(); break;
                case Kind.Hide: player.Hide(hidePoint.position, this); break;
                case Kind.Exit: SliceSession.Instance.TryEscape(); break;
            }
        }
    }
}
