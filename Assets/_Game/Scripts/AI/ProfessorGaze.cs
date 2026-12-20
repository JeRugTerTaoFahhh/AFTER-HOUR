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
        // With 'pressed': the middle of the pane. His face is held exactly behind it on the line from the player's eyes, 'behind' metres
        // beyond the glass, and his arms hang, or the claw he walks with would come through the door.
        public Vector3? pane;
        public float behind=.2f;
        public Vector3? hold;    // keep the head bone exactly here (the kill: whatever the clip does, never inside the player's eyes)
        public const float PaneHeight=1.595f;   // above the floor, as build_props.py makes the classroom doors
        Transform head,model; readonly Transform[] arms=new Transform[12]; Vector3 home; bool moved;
        Vector3 face;            // the way the face points, in the head bone's own axes
        float lift;
        public float twist;      // 0-1: turns only his head towards the eyes, however far round that is, while the body stays as it is
        void Awake()
        {
            var animator=GetComponentInChildren<Animator>(true); if(animator==null) return; model=animator.transform; home=model.localPosition;
            foreach(var t in model.GetComponentsInChildren<Transform>(true)) { int at=System.Array.IndexOf(Arm,t.name); if(at>=0) arms[at]=t; }
            foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int i=System.Array.FindIndex(skin.bones,b=>b!=null&&b.name=="head"); if(i<0) continue;
                head=skin.bones[i]; face=skin.sharedMesh.bindposes[i].MultiplyVector(skin.transform.InverseTransformDirection(transform.forward)).normalized; break;
            }
        }
        static readonly string[] Arm={"upperarm_l","lowerarm_l","hand_l","upperarm_r","lowerarm_r","hand_r","thigh_l","calf_l","foot_l","thigh_r","calf_r","foot_r"};
        void PutBack() { if(model!=null) model.localPosition=moved?home:model.localPosition-Vector3.up*lift; lift=0; moved=false; }
        void BehindPane()
        {
            // All these doors stand in corridor walls that run along X. The arms hang back into the room, and the legs a little: he leans, and they would come through.
            var through=pane.Value-eyes.position; float inward=Mathf.Sign(through.z);
            for(int i=0;i<12;i++) if(i%3!=2&&arms[i]!=null&&arms[i+1]!=null) arms[i].rotation=Quaternion.FromToRotation(arms[i+1].position-arms[i].position,new Vector3(0,-1,inward*(i<6?.75f:.35f)))*arms[i].rotation;
            var at=pane.Value+through*(behind/Mathf.Max(Mathf.Abs(through.z),through.magnitude*.4f))+Vector3.down*.05f; model.position+=at-head.position; moved=true; Stare();
        }
        void Stare()
        {
            head.rotation=Quaternion.FromToRotation(head.rotation*face,(eyes.position-head.position-Vector3.up*FaceAboveHeadBone).normalized)*head.rotation;
        }
        void OnEnable() { if(head!=null) HandheldBeam.Figures.Add(head); }
        void OnDisable() { HandheldBeam.Figures.Remove(head); PutBack(); }
        // Back to looking at nobody, at his own height.
        public void Forget() { eyes=null; pressed=false; pane=null; hold=null; behind=.2f; twist=0; PutBack(); }
        void LateUpdate()
        {
            if(head==null||eyes==null) return;
            if(pressed&&pane.HasValue) { BehindPane(); return; }
            if(hold.HasValue) { model.position+=hold.Value-head.position; moved=true; Stare(); return; }
            if(moved) PutBack();
            if(twist>0)
            {
                var ahead=head.rotation*face; ahead.y=0; var to=eyes.position-head.position; var flat=to; flat.y=0;
                head.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(ahead,flat,Vector3.up)*twist,Vector3.up)*head.rotation; return;
            }
            var away=eyes.position-transform.position; away.y=0;
            float near=pressed?1:Mathf.SmoothStep(0,1,Mathf.InverseLerp(Far,Near,away.magnitude));
            float wanted=Mathf.Clamp(eyes.position.y-FaceAboveHeadBone-(head.position.y-lift),0,MaxLift)*near;
            model.localPosition+=Vector3.up*(wanted-lift); lift=wanted;
            var turn=Quaternion.FromToRotation(head.rotation*face,(eyes.position-head.position-Vector3.up*FaceAboveHeadBone).normalized);
            head.rotation=Quaternion.Slerp(Quaternion.identity,turn,near)*head.rotation;
        }
    }
}
