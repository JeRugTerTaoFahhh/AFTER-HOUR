using UnityEngine;
using UnityEngine.AI;
namespace AfterHours
{
    // Drives the professor's Idle/Walk/Run blend from how fast he is actually moving (NavMeshAgent, or plain transform motion for
    // the scripted appearances), and keeps the stride in step with the ground speed.
    public class ProfessorMotion : MonoBehaviour
    {
        // The recorded walk and run (build_professor.py prints them as RECORDED): how far each clip carries him, and how long it lasts.
        const float WalkMetres=3.489f, WalkSeconds=86/30f, RunMetres=7.238f, RunSeconds=66/30f;
        // Blend tree: 0 stands, 1 walks, 2 runs. He walks up to a brisk walk and runs from 3.4 m/s; the rate keeps his feet on the floor
        // instead of sliding over it.
        public static (float blend,float rate) Gait(float speed)
        {
            if(speed<.12f) return (speed/.12f*.25f,1); if(speed<1.9f) return (Mathf.Lerp(.25f,1,(speed-.12f)/.35f),Mathf.Clamp(speed*WalkSeconds/WalkMetres,.45f,1.6f));
            float run=Mathf.Clamp01((speed-1.9f)/1.5f), natural=Mathf.Lerp(WalkMetres,RunMetres,run)/Mathf.Lerp(WalkSeconds,RunSeconds,run); return (1+run,Mathf.Clamp(speed/natural,.6f,1.5f));
        }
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
            var gait=Gait(speed); animator.SetFloat(Speed,gait.blend); animator.speed=gait.rate;
        }
    }
}
