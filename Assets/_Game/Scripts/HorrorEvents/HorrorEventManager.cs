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
        // A scare with his figure in it is being played, whether he can be seen at this moment or not.
        public bool ShowsHim { get { foreach(var id in running) if(byId.TryGetValue(id,out var b)&&b.shadow!=null) return true; return false; } }
        public Light[] LightsOf(string id) { foreach(var b in bindings) if(b.id==id) return b.lights; return null; }
        public bool IsPermanentlyOff(Light light) => permanentlyOff.Contains(light);
        void SwitchOff(Light light) { if(light!=null) { permanentlyOff.Add(light); light.enabled=false; } }
        float ambientCooldown=25,doorCooldown=70;
        public bool restlessDoors=true;   // the automatic walk through the game switches them off
        void Awake() { foreach(var b in bindings) { byId[b.id]=b; if(b.shadow!=null) b.shadow.SetActive(false); } }
        public void Restore(HashSet<string> completed)
        {
            if(completed.Contains("H01")&&byId.TryGetValue("H01",out var first)&&first.lights!=null) foreach(var light in first.lights)SwitchOff(light);
            if(completed.Contains("H02")&&byId.TryGetValue("H02",out var second)&&second.movingObject!=null)LieDown(second.movingObject,ChairRestX,BuildingLayout.Y(ChairFloor));
            foreach(var b in bindings) if(b.movingObject!=null&&completed.Contains(b.id)&&b.movingObject.TryGetComponent(out FallingThing fallen)) fallen.Settle();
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
                case "H02": yield return ThrownChair(b); break;
                case "H03": yield return BehindTheDoor(b,position+Vector3.up*1.2f); break;
                case "H03K": game.audioDirector.PlayAt("knock_slow",position+Vector3.up*1.2f,.85f,28); game.Caption("[Slow knocking from a locked classroom.]"); break;
                case "H19": yield return KnockBeside(b,position+Vector3.up*1.2f); break;
                case "H08":
                    if(b?.screen!=null) b.screen.sharedMaterial=b.screenOn;
                    yield return new WaitForSeconds(.8f);
                    if(b?.screen!=null) b.screen.sharedMaterial=b.screenOff;
                    yield return new WaitForSeconds(.35f);
                    yield return FaceInScreen(b); break;
                case "H06":
                    // Behind the glass of the classroom door, face to the pane.
                    if(b?.shadow!=null) { Face(b.shadow.transform,game.player.transform.position); AtGlass(b.shadow,new Vector3(b.shadow.transform.position.x,b.shadow.transform.position.y+ProfessorGaze.PaneHeight,BuildingLayout.CorridorNorth),.2f); b.shadow.SetActive(true); }
                    game.audioDirector.PlayScare("sting",1);
                    game.Caption("[Someone is standing behind the glass.]");
                    yield return new WaitForSeconds(1.2f);
                    if(b?.shadow!=null) { yield return GhostSightings.SlipAway(b.shadow.GetComponent<ProfessorGaze>()); b.shadow.SetActive(false); b.shadow.GetComponent<ProfessorGaze>().Forget(); } break;
                case "H05":
                    game.audioDirector.DuckAmbience=true; game.Caption("[The hum fades. Footsteps continue without a body.]");
                    for(int i=0;i<4;i++) { game.audioDirector.PlayAt("step",position+Vector3.right*(3+i),.8f); yield return new WaitForSeconds(.7f); }
                    if(b?.lights!=null) yield return Dim(b.lights,1);
                    game.audioDirector.DuckAmbience=false; break;
                case "H09":
                    game.Caption("[The lights fail. Breathing outside the server room.]"); game.audioDirector.PlayAt("breath",position+Vector3.back*4,1);
                    if(b?.lights!=null) yield return Dim(b.lights,2); break;
                case "H12":
                    // The key cabinet has just opened: something inside the dark office throws itself against the door.
                    yield return new WaitForSeconds(1.1f);
                    game.Caption("[Something slams against the office door from inside.]");
                    game.audioDirector.PlayScare("impact",.85f,false);
                    for(int i=0;i<3;i++) { game.audioDirector.PlayAt("door_hammer",position,1,30); game.audioDirector.PlayAt("door_pound",position+Vector3.up*.4f,1,30); yield return new WaitForSeconds(i==0?.42f:.3f); }
                    game.audioDirector.PlayLockedDoor(position);
                    yield return new WaitForSeconds(1.4f);
                    game.audioDirector.PlayLockedDoor(position); break;
                case "H13":
                    // The newspaper is folded away. Behind their back a chair goes over, and there is nobody there.
                    yield return new WaitForSeconds(1.3f); game.audioDirector.DuckAmbience=true; yield return Thing(b); yield return new WaitForSeconds(1); game.audioDirector.DuckAmbience=false; break;
                case "H14": yield return LightsTowardYou(b); break;
                case "H16": yield return AcrossTheAisle(b); break;
                case "H18": yield return FeetAtTheDesk(b,position); break;
                default: yield return Thing(b); break;   // whatever falls by itself: H04, H11, H17 and the small ones
            }
            running.Remove(id);
        }
        static IEnumerator Thing(EventBinding b)
        {
            if(b!=null&&b.movingObject!=null&&b.movingObject.TryGetComponent(out FallingThing thing)) yield return thing.Fall();
        }
        // H16. On all fours across the middle aisle of the computer lab, from bench to bench, faster than anything that shape should move.
        public const float CrawlFrom=-7.2f, CrawlTo=-1.4f, CrawlZ=10.75f;
        IEnumerator AcrossTheAisle(EventBinding b)
        {
            if(b?.shadow==null) yield break; var game=CampaignDirector.Instance; var audio=game.audioDirector; var who=b.shadow.transform; float y=who.position.y;
            audio.DuckAmbience=true; audio.PlayAt("chair_drag",new Vector3(CrawlFrom,y+.3f,CrawlZ),.8f,20); yield return new WaitForSeconds(.55f);
            who.SetPositionAndRotation(new Vector3(CrawlFrom,y,CrawlZ),Quaternion.Euler(0,90,0)); who.GetComponent<ProfessorGaze>()?.Forget(); b.shadow.SetActive(true); var motion=b.shadow.GetComponent<ProfessorMotion>(); if(motion!=null) motion.Act("Crawl");
            game.Caption("[Something runs across the aisle on its hands.]"); float slap=0, pause=0; bool stopped=false;
            while(who.position.x<CrawlTo)
            {
                yield return null; if(game.WorldFrozen) continue;
                // Halfway over it stops for a blink, as if it had noticed the light.
                if(!stopped&&who.position.x>(CrawlFrom+CrawlTo)*.5f) { pause+=Time.deltaTime; if(motion!=null) motion.Rate=0; if(pause>.55f) { stopped=true; if(motion!=null) motion.Rate=1; audio.PlayScare("impact",.6f,false); } continue; }
                who.position+=Vector3.right*(3.3f*Time.deltaTime); slap+=Time.deltaTime; if(slap>.13f) { slap=0; audio.PlayAt("step",who.position,.8f,18); }
            }
            if(motion!=null) motion.Act(null); b.shadow.SetActive(false); audio.PlayAt("chair_crash",new Vector3(CrawlTo+1,y+.4f,CrawlZ),.5f,22); yield return new WaitForSeconds(1); audio.DuckAmbience=false;
        }
        // H18. The patrol has gone by and it is quiet. Then a pair of shoes stops in front of the desk, and he bends down.
        IEnumerator FeetAtTheDesk(EventBinding b,Vector3 entrance)
        {
            var game=CampaignDirector.Instance; if(b?.shadow==null) yield break; for(float t=0;t<9&&game.player.Hidden&&!game.GhostActive;t+=Time.deltaTime) yield return null;
            if(!game.player.Hidden||game.GhostActive) { game.Events.Remove("H18"); yield break; }
            var audio=game.audioDirector; var who=b.shadow.transform; var under=game.player.transform.position; var out_=entrance-under; out_.y=0; if(out_.sqrMagnitude<.1f) out_=Vector3.forward; out_.Normalize();
            float y=BuildingLayout.Y(game.CurrentFloor); Vector3 stand=new Vector3(under.x,y,under.z)+out_*1.25f, from=stand+Vector3.Cross(Vector3.up,out_)*2.4f; var gaze=who.GetComponent<ProfessorGaze>(); gaze.Forget();
            audio.DuckAmbience=true; game.Caption("[Shoes. Right outside.]"); who.position=from; b.shadow.SetActive(true);
            for(float t=0, foot=0;t<3.2f;t+=Time.deltaTime) { var last=who.position; who.position=Vector3.Lerp(from,stand,t/3.2f); Face(who,who.position+(stand-from)); foot+=(who.position-last).magnitude; if(foot>.6f) { foot=0; audio.PlayAt("step",who.position,.9f,12); } yield return null; }
            for(float t=0;t<.7f;t+=Time.deltaTime) { who.rotation=Quaternion.RotateTowards(who.rotation,Quaternion.LookRotation(-out_),180*Time.deltaTime); yield return null; }
            Face(who,under); float seen=0; for(float t=0;t<7&&seen<.9f&&game.player.Hidden;t+=Time.deltaTime) { if(Looking(stand+Vector3.up*.5f,40)) seen+=Time.deltaTime; yield return null; }
            var motion=b.shadow.GetComponent<ProfessorMotion>();
            if(game.player.Hidden&&seen>0)
            {
                if(motion!=null) motion.Act("Peer"); audio.PlayAt("breath",stand+Vector3.up*.8f,1,8); yield return new WaitForSeconds(1.05f); audio.PlayScare("sting",.9f); game.Caption("[He looks under the desk.]"); yield return new WaitForSeconds(.9f);
            }
            // Up again, and away along the furniture until he is out of sight: only shoes, and then not even those.
            if(motion!=null) motion.Act(null); yield return new WaitForSeconds(.7f); var off=(stand-from).normalized; float step=0;
            for(float t=0;t<7;t+=Time.deltaTime)
            {
                who.rotation=Quaternion.Slerp(who.rotation,Quaternion.LookRotation(off),1-Mathf.Exp(-5*Time.deltaTime)); who.position+=off*(1.3f*Time.deltaTime); step+=1.3f*Time.deltaTime; if(step>.65f) { step=0; audio.PlayAt("step",who.position,.8f,14); }
                if(t>1.2f&&((who.position-stand).magnitude>5||GhostEncounterDirector.HiddenFromPlayer(game.player.view,who.position))) break; yield return null;
            }
            b.shadow.SetActive(false); audio.DuckAmbience=false;
        }
        static void StareAt(GameObject who,Transform eyes)
        {
            var gaze=who.GetComponent<ProfessorGaze>(); if(gaze==null) gaze=who.AddComponent<ProfessorGaze>(); gaze.eyes=eyes;
        }
        // His face right behind a pane of glass.
        static ProfessorGaze AtGlass(GameObject who,Vector3 pane,float behind)
        {
            var gaze=who.GetComponent<ProfessorGaze>(); gaze.eyes=CampaignDirector.Instance.player.view.transform; gaze.pressed=true; gaze.pane=pane; gaze.behind=behind; return gaze;
        }
        static bool Looking(Vector3 at,float within)
        {
            var view=CampaignDirector.Instance.player.view.transform; return Vector3.Angle(view.forward,at-view.position)<within;
        }
        // Floor 5, on the way back from the research notice: the player walks west, so the chair comes after them towards -X.
        public const int ChairFloor=5;
        public const float ChairStartX=8f, ChairStartZ=.95f, ChairRestX=5.1f, ChairRestZ=.78f;
        static readonly float ChairWay=Mathf.Sign(ChairRestX-ChairStartX);
        // The chair on its back against the window side, clear of the walking line. The lowest point of the model ends on the floor.
        static void LieDown(Transform chair,float x,float ground)
        {
            chair.SetPositionAndRotation(new Vector3(x,ground,ChairRestZ),Quaternion.Euler(0,68,0)*Quaternion.Euler(90,0,0));
            float low=float.MaxValue; foreach(var r in chair.GetComponentsInChildren<Renderer>()) low=Mathf.Min(low,r.bounds.min.y);
            chair.position+=Vector3.up*(ground+.004f-low);
        }
        // H02. The player has walked past an empty chair. Three pulls, each longer than the last, bring it after them across the floor.
        // Then nothing. When they look round, or lose their nerve and do not, it is hurled at their back and the tube above goes out.
        // Whoever turns round now finds the corridor empty.
        IEnumerator ThrownChair(EventBinding b)
        {
            var game=CampaignDirector.Instance; var chair=b?.movingObject; if(chair==null) yield break;
            var audio=game.audioDirector; var hit=chair.GetComponent<Collider>(); float ground=chair.position.y, yaw=chair.eulerAngles.y;
            audio.DuckAmbience=true; game.Caption("[A chair drags across the floor behind you.]");
            float[] pulls={.25f,.4f,.6f}, rests={.55f,.3f,0};
            for(int i=0;i<pulls.Length;i++)
            {
                var from=chair.position; audio.PlayAt("chair_drag",from+Vector3.up*.3f,1,30);
                for(float t=0;t<.5f;t+=Time.deltaTime)
                {
                    // Steel feet on terrazzo catch and let go: it judders forwards instead of gliding.
                    float p=Mathf.Clamp01(t/.46f), step=p+.035f*Mathf.Sin(p*44)*(1-p);
                    chair.SetPositionAndRotation(from+Vector3.right*(ChairWay*pulls[i]*step),Quaternion.Euler(0,yaw+(i%2==0?9:-9)*Mathf.Sin(p*Mathf.PI)+Mathf.Sin(t*75)*1.6f,0)); yield return null;
                }
                chair.SetPositionAndRotation(from+Vector3.right*(ChairWay*pulls[i]),Quaternion.Euler(0,yaw,0));
                if(rests[i]>0) yield return new WaitForSeconds(rests[i]);
            }
            for(float t=0;t<1.7f;t+=Time.deltaTime) { if(Looking(chair.position+Vector3.up*.5f,38)) { yield return new WaitForSeconds(.28f); break; } yield return null; }
            // The throw.
            if(hit!=null) hit.enabled=false;
            var player=game.player.transform; float x=ChairRestX; if(Mathf.Abs(player.position.x-x)<1&&player.position.z<1.7f) x-=1.1f*ChairWay;
            var start=chair.position; var turned=chair.rotation; LieDown(chair,x,ground); var end=chair.position; var lying=chair.rotation;
            for(float t=0;t<.34f;t+=Time.deltaTime)
            {
                float p=t/.34f; chair.SetPositionAndRotation(Vector3.Lerp(start,end,p)+Vector3.up*(Mathf.Sin(p*Mathf.PI)*.95f),Quaternion.Euler(0,0,-380*ChairWay*(1-p))*Quaternion.Slerp(turned,lying,p)); yield return null;
            }
            chair.SetPositionAndRotation(end,lying); if(hit!=null) hit.enabled=true;
            audio.PlayAt("chair_crash",end,1,40); audio.PlayScare("impact",1,false); game.Caption("[The chair is thrown at you.]");
            var lamps=b.lights; var lit=Switch(lamps,null); yield return new WaitForSeconds(1.1f);
            audio.PlayAt("breath",new Vector3(ChairStartX,ground+1.5f,ChairStartZ+.8f),.8f,14); game.Caption("[There is nobody there.]");
            yield return new WaitForSeconds(2.4f); Switch(lamps,lit); audio.DuckAmbience=false;
        }
        // Turns the lamps off and returns what they were; give that back to restore them (never one the story has killed).
        bool[] Switch(Light[] lamps,bool[] back)
        {
            if(lamps==null) return null; var state=new bool[lamps.Length];
            for(int i=0;i<lamps.Length;i++) if(lamps[i]!=null) { state[i]=lamps[i].enabled; lamps[i].enabled=back!=null&&back[i]&&!permanentlyOff.Contains(lamps[i]); }
            return state;
        }
        // H03. Four blows on the locked door, the handle thrashing. Silence. When the player looks at the glass it is hit again, harder than
        // any door should stand, and then it is quiet for good. What is in there is never seen.
        IEnumerator BehindTheDoor(EventBinding b,Vector3 door)
        {
            var game=CampaignDirector.Instance; var leaf=b?.movingObject; if(leaf==null) yield break;
            var audio=game.audioDirector; var home=leaf.localPosition; var still=leaf.localRotation; var glass=door+Vector3.up*.35f;
            audio.DuckAmbience=true; audio.PlayScare("impact",.8f,false); game.Caption("[Something throws itself against the door.]");
            float[] gaps={.42f,.3f,.26f,.5f};
            for(int i=0;i<gaps.Length;i++)
            {
                audio.PlayAt("door_pound",door,1,40); if(i%2==1) audio.PlayLockedDoor(door);
                yield return Shake(leaf,home,still,gaps[i],.022f);
            }
            bool seen=false; float stare=0;
            for(float t=0;t<4.5f&&!seen;t+=Time.deltaTime)
            {
                var gap=door-game.player.transform.position; gap.y=0;
                stare=gap.magnitude<3.4f&&Looking(glass,30)?stare+Time.deltaTime:0; seen=stare>.4f; yield return null;
            }
            if(seen)
            {
                var lit=Switch(b.lights,null); audio.PlayScare("sting",.85f); game.Caption("[It wants to get out.]");
                foreach(float gap in new[]{.2f,.17f,.15f,.2f,.5f}) { audio.PlayAt("door_pound",door,1,40); yield return Shake(leaf,home,still,gap,.034f); }
                audio.PlayLockedDoor(door); yield return new WaitForSeconds(2.2f); audio.PlayAt("knock_once",door,.5f,20); game.Caption("[One soft knock.]");
                yield return new WaitForSeconds(1.2f); Switch(b.lights,lit);
            }
            else game.Events.Remove("H03");   // they ran past without looking: it can happen again next time
            audio.DuckAmbience=false;
        }
        // H19. Floor 2, at the very start: slow knocks from inside the classroom next door. Nothing more until the player is beside the door,
        // and then a fist hammers on it at their shoulder. The door is not locked: whoever opens it finds an empty room.
        public const float Beside=2.1f;
        IEnumerator KnockBeside(EventBinding b,Vector3 door)
        {
            var game=CampaignDirector.Instance; var leaf=b?.movingObject; if(leaf==null) yield break; var way=leaf.GetComponent<CampaignInteractable>(); if(way!=null&&way.IsOpen) yield break;
            var audio=game.audioDirector; var home=leaf.localPosition; var still=leaf.localRotation; audio.PlayAt("knock_slow",door,.9f,26); game.Caption("[Three slow knocks from inside a classroom.]");
            bool near=false; for(float t=0;t<12&&!(near&&t>2.6f);t+=Time.deltaTime)
            {
                yield return null; if(way!=null&&way.IsOpen) yield break; var gap=door-game.player.transform.position; gap.y=0; near|=gap.magnitude<Beside; if(gap.magnitude>9) break;
            }
            if(!near) { game.Events.Remove("H19"); yield break; }   // they went the other way: it knocks again when they come back
            audio.DuckAmbience=true; audio.PlayScare("impact",.9f,false); game.Caption("[Someone hammers on the door beside you.]");
            foreach(float gap in new[]{.21f,.2f,.24f,.5f,.17f,.16f,.18f,.16f,.5f}) { if(way!=null&&way.IsOpen) break; audio.PlayAt("door_hammer",door,1,40); yield return Shake(leaf,home,still,gap,.026f); }
            yield return new WaitForSeconds(2.4f); if(way==null||!way.IsOpen) { audio.PlayAt("knock_once",door,.55f,18); game.Caption("[One soft knock.]"); yield return new WaitForSeconds(1); }
            audio.DuckAmbience=false;
        }
        // The leaf jumps in its frame and settles.
        static IEnumerator Shake(Transform leaf,Vector3 home,Quaternion still,float seconds,float size)
        {
            for(float t=0;t<seconds;t+=Time.deltaTime)
            {
                float amount=size*Mathf.Exp(-t*13), swing=Mathf.Sin(t*95);
                leaf.localPosition=home+new Vector3(0,0,amount*swing); leaf.localRotation=still*Quaternion.Euler(0,amount*swing*38,0);
                yield return null;
            }
            leaf.localPosition=home; leaf.localRotation=still;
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
        // Floor 3 corridor: the tubes die one by one towards the player. Then somebody walks up to them, past them and on, and the torch shows
        // an empty corridor all the while.
        IEnumerator LightsTowardYou(EventBinding b)
        {
            var game=CampaignDirector.Instance; if(b?.lights==null||b.lights.Length==0) yield break; var audio=game.audioDirector; audio.DuckAmbience=true;
            var state=new bool[b.lights.Length]; for(int i=0;i<state.Length;i++) state[i]=b.lights[i]!=null&&b.lights[i].enabled;
            game.Caption("[The lights go out, one after another, towards you.]"); Vector3 from=default; bool any=false;
            foreach(var l in b.lights) if(l!=null) { if(!any) { from=l.transform.position; any=true; } l.enabled=false; audio.PlayAt("click",l.transform.position,.9f,30); yield return new WaitForSeconds(.42f); }
            yield return new WaitForSeconds(.9f); game.Caption("[Footsteps. They are coming towards you.]");
            var way=from-game.player.transform.position; way.y=0; way.Normalize(); var side=Vector3.Cross(Vector3.up,way)*.55f;
            for(float at=5.2f;at>-3.4f;at-=.85f)
            {
                var foot=game.player.transform.position+way*at+side; audio.PlayAt("step",foot,Mathf.Lerp(1,.45f,Mathf.Abs(at)/5.2f),16);
                if(Mathf.Abs(at)<.5f) { game.Caption("[Nobody. A breath beside your ear.]"); audio.PlayAt("breath",foot+Vector3.up*1.55f,1,6); yield return new WaitForSeconds(1.15f); }
                yield return new WaitForSeconds(Mathf.Abs(at)<2?.6f:.47f);
            }
            audio.DuckAmbience=false; yield return new WaitForSeconds(1.6f); game.Caption("[The lights come back on.]");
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
            // A door they have left open falls shut somewhere near. Never one they are standing at.
            if(restlessDoors&&game.Stage>=CampaignStage.ResearchNotice&&!IsEventRunning&&!game.HeIsShown&&!game.player.Hidden&&(doorCooldown-=Time.deltaTime)<=0)
            {
                doorCooldown=8; foreach(var door in game.OpenDoors())
                {
                    var gap=door.transform.position-game.player.transform.position-Vector3.up; if(Mathf.Abs(gap.y)>1||gap.magnitude<3.5f||gap.magnitude>12) continue;
                    door.Slam(); doorCooldown=Random.Range(90f,170f); break;
                }
            }
            ambientCooldown-=Time.deltaTime;
            if(ambientCooldown<=0)
            {
                ambientCooldown=Random.Range(30,50);
                game.audioDirector.PlayAt("step",game.player.transform.position+game.player.transform.right*Random.Range(6,10),.12f);
            }
        }
    }
}
