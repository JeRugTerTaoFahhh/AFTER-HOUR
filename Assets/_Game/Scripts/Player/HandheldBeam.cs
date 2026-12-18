using UnityEngine;
namespace AfterHours
{
    // The phone torch is held in the hand, not glued to the eyes: it trails the view a little when the player turns,
    // and breathes with the walk. Being off the eye line also lets the player see the shadows it throws.
    public class HandheldBeam : MonoBehaviour
    {
        public Transform view;
        public CharacterController body;
        [Tooltip("Degrees per second the beam catches up with the view.")] public float follow = 9;
        [Tooltip("Metres ahead where the beam crosses the centre of the view.")] public float converge = 6;
        Quaternion aim;
        float phase;

        void OnEnable() { aim = Target(); }

        Quaternion Target()
        {
            var to = view.position + view.forward * converge - transform.position;
            return Quaternion.LookRotation(to, view.up);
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
        }
    }
}
