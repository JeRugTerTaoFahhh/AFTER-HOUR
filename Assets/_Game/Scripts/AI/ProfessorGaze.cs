using UnityEngine;
namespace AfterHours
{
    // Scripted appearances only: the nearer he is, the more he lifts his bowed head and rises until his face is level with the
    // player's eyes. Without it a figure an arm's length away shows the player nothing but the top of his head.
    [DefaultExecutionOrder(-50)]
    public class ProfessorGaze : MonoBehaviour
    {
        const float Far=2.6f,Near=1.4f,FaceAboveHeadBone=.03f,MaxLift=.6f;
        public Transform eyes;   // what he stares into
        public bool pressed;     // up against a pane of glass: fully risen at any distance, or the pane would show only his hair
        Transform head,model;
        Vector3 face;            // the way the face points, in the head bone's own axes
        float lift;
        void Awake()
        {
            var animator=GetComponentInChildren<Animator>(true); if(animator==null) return; model=animator.transform;
            foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int i=System.Array.FindIndex(skin.bones,b=>b!=null&&b.name=="head"); if(i<0) continue;
                head=skin.bones[i]; face=skin.sharedMesh.bindposes[i].MultiplyVector(skin.transform.InverseTransformDirection(transform.forward)).normalized; break;
            }
        }
        void OnEnable() { if(head!=null) HandheldBeam.Figures.Add(head); }
        void OnDisable() { HandheldBeam.Figures.Remove(head); if(model!=null) model.localPosition-=Vector3.up*lift; lift=0; }
        void LateUpdate()
        {
            if(head==null||eyes==null) return;
            var away=eyes.position-transform.position; away.y=0;
            float near=pressed?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(Far,Near,away.magnitude));
            float wanted=Mathf.Clamp(eyes.position.y-FaceAboveHeadBone-(head.position.y-lift),0,MaxLift)*near;
            model.localPosition+=Vector3.up*(wanted-lift); lift=wanted;
            var turn=Quaternion.FromToRotation(head.rotation*face,(eyes.position-head.position-Vector3.up*FaceAboveHeadBone).normalized);
            head.rotation=Quaternion.Slerp(Quaternion.identity,turn,near)*head.rotation;
        }
    }
}
