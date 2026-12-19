using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    public class HorrorEventManager : MonoBehaviour
    {
        [System.Serializable] public class EventBinding { public string id; public Light[] lights; public GameObject shadow; public Transform movingObject; public Renderer screen;public Material screenOn,screenOff,screenFace; }
        public EventBinding[] bindings;
        readonly Dictionary<string,EventBinding> byId=new Dictionary<string,EventBinding>();
        readonly HashSet<string> running=new HashSet<string>();
        readonly HashSet<Light> permanentlyOff=new HashSet<Light>();
        public bool IsEventRunning => running.Count != 0;
        public bool IsPermanentlyOff(Light light) => permanentlyOff.Contains(light);
        void SwitchOff(Light light) { if(light!=null) { permanentlyOff.Add(light); light.enabled=false; } }
        float ambientCooldown=25;
        void Awake() { foreach(var b in bindings) { byId[b.id]=b; if(b.shadow!=null) b.shadow.SetActive(false); } }
        public void Restore(HashSet<string> completed)
        {
            if(completed.Contains("H01")&&byId.TryGetValue("H01",out var first)&&first.lights!=null) foreach(var light in first.lights)SwitchOff(light);
            if(completed.Contains("H02")&&byId.TryGetValue("H02",out var second)&&second.movingObject!=null)second.movingObject.position+=Vector3.right*.9f;
            if(byId.TryGetValue("H08",out var monitor)&&monitor.screen!=null)monitor.screen.sharedMaterial=monitor.screenOff;
        }
        public void Play(string id,Vector3 position)
        {
            if(running.Contains(id)) return;
            GetComponent<NightLighting>()?.YieldToStoryEvent();
            byId.TryGetValue(id,out var b); StartCoroutine(Sequence(id,position,b));
        }
        IEnumerator Sequence(string id,Vector3 position,EventBinding b)
        {
            running.Add(id); var game=CampaignDirector.Instance;
            // Notes and puzzle panels pause the world. Start the scare after the player closes them.
            while(game.WorldFrozen) yield return null;
            if(b?.shadow!=null) StareAt(b.shadow,game.player.view.transform);
            switch(id)
            {
                case "H01":
                    if(b!=null&&b.lights!=null) foreach(var l in b.lights) SwitchOff(l);
                    game.Caption("[The classroom lights click off.]"); game.audioDirector.PlayAt("click",position,.85f); break;
                case "H02":
                    game.audioDirector.PlayAt("chair",position,.95f); game.Caption("[A chair scrapes behind you.]");
                    yield return new WaitForSeconds(.7f);
                    if(b?.movingObject!=null) b.movingObject.position+=Vector3.right*.9f; break;
                case "H03": game.audioDirector.PlayAt("knock",position,.9f); game.Caption("[Knocking from the locked classroom.]"); break;
                case "H08":
                    if(b?.screen!=null) b.screen.sharedMaterial=b.screenOn;
                    yield return new WaitForSeconds(.8f);
                    if(b?.screen!=null) b.screen.sharedMaterial=b.screenOff;
                    yield return new WaitForSeconds(.35f);
                    yield return FaceInScreen(b); yield return TorchCut(.4f); break;
                case "H04":
                    // Corridor, floor 5: the torch blinks and he is standing a few steps ahead; then he is right there, and gone.
                    if(b?.shadow==null) break;
                    yield return TorchCut(.12f);
                    StandAhead(b.shadow.transform,2.3f); b.shadow.SetActive(true);
                    game.audioDirector.PlayScare("sting",1); game.Caption("[Someone is standing there.]");
                    yield return Hold(b.shadow.transform,1.3f,.5f);
                    yield return Lunge(b.shadow.transform,.95f,.16f);
                    yield return TorchCut(.45f);
                    b.shadow.SetActive(false); break;
                case "H06":
                    // Behind the glass of the classroom door, face to the pane.
                    if(b?.shadow!=null) { Face(b.shadow.transform,game.player.transform.position); b.shadow.SetActive(true); }
                    game.audioDirector.PlayScare("sting",1);
                    game.Caption("[Someone is standing behind the glass.]");
                    yield return new WaitForSeconds(1.2f);
                    if(b?.lights!=null) yield return Dim(b.lights,.6f);
                    if(b?.shadow!=null) b.shadow.SetActive(false); break;
                case "H05":
                    game.audioDirector.DuckAmbience=true; game.Caption("[The hum fades. Footsteps continue without a body.]");
                    for(int i=0;i<4;i++) { game.audioDirector.PlayAt("step",position+Vector3.right*(3+i),.8f); yield return new WaitForSeconds(.7f); }
                    if(b?.lights!=null) yield return Dim(b.lights,1);
                    game.audioDirector.DuckAmbience=false; break;
                case "H09":
                    game.Caption("[The lights fail. Breathing outside the server room.]"); game.audioDirector.PlayAt("breath",position+Vector3.back*4,1);
                    if(b?.lights!=null) yield return Dim(b.lights,2); break;
                case "H11":
                    // Stairwell, climbing from floor 3: the torch cuts out, and when it comes back he is two metres ahead on the top step.
                    yield return Apparition(b,"[Someone is standing at the top of the stairs.]",.7f);
                    break;
                case "H12":
                    // The key cabinet has just opened: something inside the dark office throws itself against the door.
                    yield return new WaitForSeconds(1.1f);
                    game.Caption("[Something slams against the office door from inside.]");
                    game.audioDirector.PlayScare("impact",.85f,false);
                    for(int i=0;i<3;i++) { game.audioDirector.PlayAt("knock",position,1,30); game.audioDirector.PlayAt("knock",position+Vector3.up*.4f,1,30); yield return new WaitForSeconds(i==0?.42f:.3f); }
                    game.audioDirector.PlayLockedDoor(position);
                    yield return new WaitForSeconds(1.4f);
                    game.audioDirector.PlayLockedDoor(position); break;
                case "H13": yield return BehindYou(b); break;
                case "H14": yield return LightsTowardYou(b); break;
            }
            running.Remove(id);
        }
        static void StareAt(GameObject who,Transform eyes)
        {
            var gaze=who.GetComponent<ProfessorGaze>(); if(gaze==null) gaze=who.AddComponent<ProfessorGaze>(); gaze.eyes=eyes;
        }
        // The dead monitor fills with his face, rushing up to the glass from the inside. A small camera films him in a dark place
        // far under the building and the picture is laid over the screen.
        IEnumerator FaceInScreen(EventBinding b)
        {
            if(b?.shadow==null||b.screen==null||b.screenFace==null) yield break;
            var game=CampaignDirector.Instance; var stage=new Vector3(0,-450,0); var bounds=b.screen.bounds;
            var picture=new RenderTexture(640,360,24); var eye=new GameObject("Monitor face camera").AddComponent<Camera>();
            eye.clearFlags=CameraClearFlags.SolidColor; eye.backgroundColor=Color.black; eye.fieldOfView=42; eye.nearClipPlane=.03f; eye.farClipPlane=4; eye.allowHDR=false; eye.targetTexture=picture; eye.aspect=16f/9;
            eye.transform.position=stage+Vector3.up*1.55f;
            var glow=new GameObject("Monitor glow").AddComponent<Light>(); glow.transform.SetParent(eye.transform,false); glow.transform.localPosition=new Vector3(-.22f,-.3f,.02f);
            glow.type=LightType.Point; glow.range=2.5f; glow.intensity=.3f; glow.color=new Color(.72f,.9f,1); glow.shadows=LightShadows.None;
            var pane=GameObject.CreatePrimitive(PrimitiveType.Quad); pane.name="Monitor face"; Destroy(pane.GetComponent<Collider>());
            pane.transform.position=new Vector3(bounds.center.x,bounds.center.y,bounds.min.z-.004f); pane.transform.localScale=new Vector3(bounds.size.x,bounds.size.y,1);
            var shown=pane.GetComponent<Renderer>(); shown.sharedMaterial=b.screenFace; shown.material.mainTexture=picture; shown.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var home=b.shadow.transform.position; StareAt(b.shadow,eye.transform); b.shadow.transform.SetPositionAndRotation(stage+Vector3.forward*1.2f,Quaternion.Euler(0,180,0)); b.shadow.SetActive(true);
            game.audioDirector.PlayScare("sting",1); game.Caption("[His face fills the screen.]");
            for(float t=0;t<.85f;t+=Time.deltaTime)
            {
                float rush=1-Mathf.Pow(1-Mathf.Clamp01(t/.22f),3), shake=t>.22f?.006f*Mathf.Sin(t*70):0;
                b.shadow.transform.position=stage+Vector3.forward*Mathf.Lerp(1.2f,.52f,rush)+Vector3.right*shake; yield return null;
            }
            b.shadow.SetActive(false); b.shadow.transform.position=home; StareAt(b.shadow,game.player.view.transform);
            var used=shown.material; eye.targetTexture=null; Destroy(eye.gameObject); Destroy(pane); Destroy(used); picture.Release(); Destroy(picture);
        }
        static void Face(Transform who,Vector3 target)
        {
            var d=target-who.position; d.y=0; if(d.sqrMagnitude>.01f) who.rotation=Quaternion.LookRotation(d);
        }
        // Puts him on the floor straight ahead of the player, never through a wall or a piece of furniture.
        static void StandAhead(Transform who,float distance)
        {
            var player=CampaignDirector.Instance.player; var ahead=player.view.transform.forward; ahead.y=0;
            if(ahead.sqrMagnitude<.01f) ahead=player.transform.forward; ahead.Normalize();
            if(Physics.SphereCast(player.transform.position+Vector3.up*1.2f,.22f,ahead,out var hit,distance+.4f,~0,QueryTriggerInteraction.Ignore)) distance=Mathf.Max(.9f,hit.distance-.2f);
            who.position=player.transform.position+ahead*distance; Face(who,player.transform.position);
        }
        // One rush straight at the player's face. Stops short so the camera never ends up inside him.
        static IEnumerator Lunge(Transform who,float stop,float seconds)
        {
            var from=who.position;
            for(float t=0;t<seconds;t+=Time.deltaTime) { who.position=Vector3.Lerp(from,InFrontOf(who,stop),t/seconds); yield return null; }
            who.position=InFrontOf(who,stop);
        }
        // He stands still, but a player who keeps running never passes through him: he is driven back, always at least this near.
        static IEnumerator Hold(Transform who,float nearest,float seconds)
        {
            for(float t=0;t<seconds;t+=Time.deltaTime)
            {
                yield return null;
                var gap=who.position-CampaignDirector.Instance.player.transform.position; gap.y=0;
                if(gap.magnitude<nearest||Vector3.Dot(gap,CampaignDirector.Instance.player.transform.forward)<0) who.position=InFrontOf(who,nearest);
            }
        }
        static Vector3 InFrontOf(Transform who,float distance)
        {
            var player=CampaignDirector.Instance.player.transform; var away=who.position-player.position; away.y=0;
            var ahead=player.forward; if(away.sqrMagnitude<.01f||Vector3.Dot(away,ahead)<0) away=ahead;
            var at=player.position+away.normalized*distance; at.y=who.position.y; return at;
        }
        // The phone torch dies for a moment (fewer, slower cuts with reduced flashing). Restores the player's own on/off state.
        IEnumerator TorchCut(float off)
        {
            var torch=CampaignDirector.Instance.player.flashlight; if(torch==null) yield break;
            bool was=torch.enabled; torch.enabled=false; yield return new WaitForSeconds(off); torch.enabled=was;
        }
        IEnumerator TorchStutter()
        {
            if(CampaignDirector.Instance.ReducedFlashing) { yield return TorchCut(.3f); yield break; }
            yield return TorchCut(.06f); yield return new WaitForSeconds(.08f); yield return TorchCut(.11f); yield return new WaitForSeconds(.05f); yield return TorchCut(.28f);
        }
        // Classic cut-and-reveal: torch stutters out, the figure is placed while it is dark, light returns on the sting.
        IEnumerator Apparition(EventBinding b,string caption,float hold)
        {
            var game=CampaignDirector.Instance; if(b?.shadow==null) yield break;
            var torch=game.player.flashlight; bool was=torch!=null&&torch.enabled;
            if(torch!=null) { yield return TorchCut(.06f); yield return new WaitForSeconds(.07f); torch.enabled=false; }
            yield return new WaitForSeconds(.35f);
            Face(b.shadow.transform,game.player.transform.position); b.shadow.SetActive(true);
            if(torch!=null) torch.enabled=true;
            game.audioDirector.PlayScare("sting",1); game.Caption(caption);
            yield return new WaitForSeconds(hold);
            yield return TorchStutter();
            b.shadow.SetActive(false);
            if(torch!=null) torch.enabled=was;
        }
        // After the newspaper: breathing right behind the player. If they turn round within five seconds he is there.
        IEnumerator BehindYou(EventBinding b)
        {
            var game=CampaignDirector.Instance; if(b?.shadow==null) yield break;
            yield return new WaitForSeconds(1.4f);
            var view=game.player.view.transform; var back=-view.forward; back.y=0; back.Normalize();
            var chest=game.player.transform.position+Vector3.up*1.2f; float gap=1.1f;
            if(Physics.Raycast(chest,back,out var hit,1.8f,~0,QueryTriggerInteraction.Ignore)) gap=Mathf.Max(.75f,hit.distance-.45f);
            var spot=game.player.transform.position+back*gap;
            b.shadow.transform.position=spot; Face(b.shadow.transform,game.player.transform.position); b.shadow.SetActive(true);
            game.audioDirector.PlayAt("breath",spot+Vector3.up*1.5f,1,8); game.Caption("[Breathing. Very close behind you.]");
            for(float t=0;t<5;t+=Time.deltaTime)
            {
                var to=spot+Vector3.up*1.4f-view.position;
                if(Vector3.Angle(view.forward,to)<38)
                {
                    game.audioDirector.PlayScare("sting",1);
                    yield return new WaitForSeconds(.6f); yield return TorchStutter(); break;
                }
                yield return null;
            }
            b.shadow.SetActive(false);
        }
        // Floor 3 corridor: he stands under a tube a few metres off, then the tubes die one by one towards the player. The last
        // one, overhead, takes the torch with it; when the torch comes back he is an arm's length away.
        IEnumerator LightsTowardYou(EventBinding b)
        {
            var game=CampaignDirector.Instance; if(b?.lights==null||b.lights.Length==0) yield break;
            var state=new bool[b.lights.Length]; for(int i=0;i<state.Length;i++) state[i]=b.lights[i]!=null&&b.lights[i].enabled;
            if(b.shadow!=null) { Face(b.shadow.transform,game.player.transform.position); b.shadow.SetActive(true); }
            game.Caption("[Someone is standing under the light.]");
            var far=b.lights[0];
            if(far!=null) for(int k=0;k<(game.ReducedFlashing?1:3);k++) { far.enabled=false; yield return new WaitForSeconds(.09f); far.enabled=state[0]; yield return new WaitForSeconds(.16f); }
            yield return new WaitForSeconds(.5f);
            for(int i=0;i<b.lights.Length;i++)
            {
                var l=b.lights[i]; if(l==null) continue;
                if(i==0&&b.shadow!=null) b.shadow.SetActive(false);
                l.enabled=false; game.audioDirector.PlayAt("click",l.transform.position,.9f,30);
                if(i<b.lights.Length-1) yield return new WaitForSeconds(.42f);
            }
            yield return TorchCut(.8f);
            if(b.shadow!=null)
            {
                StandAhead(b.shadow.transform,1.5f); b.shadow.SetActive(true);
                game.audioDirector.PlayScare("sting",1); game.Caption("[He is right in front of you.]");
                yield return Hold(b.shadow.transform,1.2f,.4f); yield return Lunge(b.shadow.transform,.9f,.14f);
                yield return TorchCut(.5f); b.shadow.SetActive(false);
            }
            game.Caption("[The lights flicker back on.]");
            yield return new WaitForSeconds(2.2f);
            for(int i=0;i<b.lights.Length;i++) if(b.lights[i]!=null&&!permanentlyOff.Contains(b.lights[i])) b.lights[i].enabled=state[i];
        }
        IEnumerator Dim(Light[] lights,float duration)
        {
            var initial=new float[lights.Length]; for(int i=0;i<lights.Length;i++) initial[i]=lights[i]!=null?lights[i].intensity:0;
            bool reduced=CampaignDirector.Instance.ReducedFlashing;
            // One slow dip, never a strobe. Reduced mode uses a shallower continuous fade.
            for(float t=0;t<duration;t+=Time.deltaTime)
            {
                float amount=Mathf.Sin(Mathf.PI*t/duration);
                for(int i=0;i<lights.Length;i++) if(lights[i]!=null) lights[i].intensity=initial[i]*Mathf.Lerp(1,reduced?.45f:0,amount);
                yield return null;
            }
            for(int i=0;i<lights.Length;i++) if(lights[i]!=null) lights[i].intensity=initial[i];
        }
        void Update()
        {
            var game=CampaignDirector.Instance;
            if(game==null||game.InputBlocked||game.GhostActive||game.Stage==CampaignStage.Ending) return;
            ambientCooldown-=Time.deltaTime;
            if(ambientCooldown<=0)
            {
                ambientCooldown=Random.Range(30,50);
                game.audioDirector.PlayAt("step",game.player.transform.position+game.player.transform.right*Random.Range(6,10),.12f);
            }
        }
    }
}
