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
            if(animator!=null&&animator.isActiveAndEnabled) animator.Play(0,0,Random.value);
        }
        void OnEnable(){ last=transform.position; }
        void Update()
        {
            if(animator==null) return;
            float measured=agent!=null&&agent.enabled&&agent.isOnNavMesh?agent.velocity.magnitude:(transform.position-last).magnitude/Mathf.Max(Time.deltaTime,1e-4f);
            last=transform.position;
            speed=Mathf.Lerp(speed,measured,1-Mathf.Exp(-Time.deltaTime*8));
            animator.SetFloat(Speed,speed);
            animator.speed=speed>.2f&&speed<3.2f?Mathf.Clamp(speed/WalkStride,.6f,1.6f):1;
        }
    }
}
