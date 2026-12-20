using UnityEngine;
using UnityEngine.AI;
namespace AfterHours
{
    // Drives the professor's Idle/Walk/Run blend from how fast he is actually moving (NavMeshAgent, or plain transform motion for
    // the scripted appearances), and keeps the stride in step with the ground speed.
    public class ProfessorMotion : MonoBehaviour
    {
        const float WalkStride=1.4f;  // metres per Walk cycle (1 s)
        static readonly int Speed=Animator.StringToHash("Speed");
        Animator animator;
        NavMeshAgent agent;
        Vector3 last;
        float speed;
        void Start()
        {
            animator=GetComponentInChildren<Animator>(); agent=GetComponent<NavMeshAgent>(); last=transform.position;
            // Shadows and reflections that stand still should not all breathe in sync.
            if(animator!=null&&animator.isActiveAndEnabled&&act==null) animator.Play(0,0,Random.value);
        }
        // Plays one action (Grab, which goes over into Strangle) instead of walking; null hands him back to his legs.
        string act;
        public float Rate=1;   // of the action being played; 0 holds him still in the middle of it
        public void Act(string clip)
        {
            if(animator==null) animator=GetComponentInChildren<Animator>(); if(animator==null) return;
            act=clip; Rate=1; animator.speed=1; animator.SetFloat(Speed,0); speed=0; animator.CrossFadeInFixedTime(clip??"Locomotion",clip!=null?.06f:.3f);
        }
        void OnEnable(){ last=transform.position; }
        void Update()
        {
            if(animator==null) return;
            float measured=agent!=null&&agent.enabled&&agent.isOnNavMesh?agent.velocity.magnitude:(transform.position-last).magnitude/Mathf.Max(Time.deltaTime,1e-4f);
            last=transform.position; if(act!=null) { animator.speed=Rate; return; }
            speed=Mathf.Lerp(speed,measured,1-Mathf.Exp(-Time.deltaTime*8));
            animator.SetFloat(Speed,speed);
            animator.speed=speed>.2f&&speed<3.2f?Mathf.Clamp(speed/WalkStride,.6f,1.6f):1;
        }
    }
}
