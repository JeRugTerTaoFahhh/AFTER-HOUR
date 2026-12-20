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
        float ambientCooldown=25;
        void Awake() { foreach(var b in bindings) { byId[b.id]=b; if(b.shadow!=null) b.shadow.SetActive(false); } }
        public void Restore(HashSet<string> completed)
        {
            if(completed.Contains("H01")&&byId.TryGetValue("H01",out var first)&&first.lights!=null) foreach(var light in first.lights)SwitchOff(light);
            if(completed.Contains("H02")&&byId.TryGetValue("H02",out var second)&&second.movingObject!=null)LieDown(second.movingObject,ChairRestX,BuildingLayout.Y(ChairFloor));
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
                case "H03K": game.audioDirector.PlayAt("knock",position+Vector3.up*1.2f,.85f,28); game.Caption("[Slow knocking from a locked classroom.]"); break;
                case "H08":
                    if(b?.screen!=null) b.screen.sharedMaterial=b.screenOn;
                    yield return new WaitForSeconds(.8f);
                    if(b?.screen!=null) b.screen.sharedMaterial=b.screenOff;
                    yield return new WaitForSeconds(.35f);
                    yield return FaceInScreen(b); yield return TorchCut(.4f); break;
                case "H04":
                    yield return NearerEveryTime(b); break;
                case "H06":
                    // Behind the glass of the classroom door, face to the pane.
                    if(b?.shadow!=null) { Face(b.shadow.transform,game.player.transform.position); AtGlass(b.shadow,new Vector3(b.shadow.transform.position.x,b.shadow.transform.position.y+ProfessorGaze.PaneHeight,BuildingLayout.CorridorNorth),.2f); b.shadow.SetActive(true); }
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
                case "H16": yield return AcrossTheAisle(b); break;
                case "H17": yield return AtTheBoard(b); break;
                case "H18": yield return FeetAtTheDesk(b,position); break;
            }
            running.Remove(id);
        }
        // Everything that lights the corridor goes out at once: the tubes near the player and the torch. The green exit boxes stay.
        IEnumerator AllDark(float seconds,System.Action meanwhile)
        {
            var player=CampaignDirector.Instance.player; var torch=player.flashlight; var off=new List<Light>();
            foreach(var l in FindObjectsByType<Light>()) if(l.enabled&&l.type!=LightType.Directional&&!l.name.StartsWith("Practical")&&Vector3.Distance(l.transform.position,player.transform.position)<24) { off.Add(l); l.enabled=false; }
            CampaignDirector.Instance.audioDirector.PlayAt("click",player.transform.position+Vector3.up*2.8f,.9f,30);
            yield return new WaitForSeconds(seconds*.5f); meanwhile?.Invoke(); if(torch!=null&&off.Contains(torch)) torch.enabled=false; yield return new WaitForSeconds(seconds*.5f);
            foreach(var l in off) if(l!=null&&!permanentlyOff.Contains(l)) l.enabled=true;
        }
        // H04. Far down the corridor somebody stands with his head bowed. The light fails, and he is nearer. It fails again. He is never seen to move.
        IEnumerator NearerEveryTime(EventBinding b)
        {
            if(b?.shadow==null) yield break; var game=CampaignDirector.Instance; var audio=game.audioDirector; var who=b.shadow.transform; audio.DuckAmbience=true;
            float[] gaps={10.5f,5.6f,2.1f};
            for(int i=0;i<gaps.Length;i++)
            {
                if(Room(gaps[i])<1.7f) break;   // run into a wall: no room for him in front of them
                int n=i; yield return AllDark(i==0?.3f:.42f,()=>{ StandAhead(who,gaps[n]); b.shadow.SetActive(true); });
                if(i==0) { audio.PlayAt("breath",who.position+Vector3.up*1.5f,.8f,30); game.Caption("[Someone is standing there.]"); }
                else if(i==1) { audio.PlayScare("impact",.5f,false); game.Caption("[He is nearer.]"); }
                else audio.PlayScare("sting",1);
                yield return Hold(who,i==2?1.6f:2.6f,i==2?.8f:1.5f);
            }
            yield return AllDark(1.1f,()=>b.shadow.SetActive(false)); audio.DuckAmbience=false;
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
        // H17. He writes on the board. The light finds him, the chalk stops, and then only his head turns round.
        IEnumerator AtTheBoard(EventBinding b)
        {
            if(b?.shadow==null) yield break; var game=CampaignDirector.Instance; var audio=game.audioDirector; var who=b.shadow.transform; var gaze=who.GetComponent<ProfessorGaze>(); gaze.Forget(); b.shadow.SetActive(true);
            var motion=b.shadow.GetComponent<ProfessorMotion>(); if(motion!=null) motion.Act("Write"); var hand=who.position+Vector3.up*1.6f; game.Caption("[Chalk on a blackboard.]"); float tap=0, lit=0, waited=0;
            while(lit<1.1f&&waited<14)
            {
                yield return null; if(game.WorldFrozen) continue; waited+=Time.deltaTime; tap-=Time.deltaTime; if(tap<=0) { tap=Random.Range(.09f,.34f); audio.PlayAt("click",hand,Random.Range(.35f,.7f),14); }
                var gap=who.position-game.player.transform.position; gap.y=0; if(gap.magnitude>12) { if(motion!=null) motion.Act(null); b.shadow.SetActive(false); game.Events.Remove("H17"); yield break; }   // they never went in: another time
                if(Looking(hand,gap.magnitude<3?60:24)&&!Physics.Linecast(game.player.view.transform.position,hand,~0,QueryTriggerInteraction.Ignore)) lit+=Time.deltaTime;
            }
            audio.DuckAmbience=true; if(motion!=null) motion.Rate=0; yield return new WaitForSeconds(1.2f);
            gaze.eyes=game.player.view.transform; audio.PlayAt("breath",hand,1,16); game.Caption("[Only his head turns round.]");
            for(float t=0;t<1.9f;t+=Time.deltaTime) { float p=t/1.9f; gaze.twist=Mathf.Clamp01(Mathf.SmoothStep(0,1,p)+.02f*Mathf.Sin(p*60)*(1-p)); yield return null; }
            gaze.twist=1; audio.PlayScare("sting",.8f); yield return new WaitForSeconds(.9f);
            yield return AllDark(.9f,()=>{ gaze.Forget(); if(motion!=null) { motion.Rate=1; motion.Act(null); } b.shadow.SetActive(false); }); audio.DuckAmbience=false;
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
            yield return AllDark(1,()=>{ if(motion!=null) motion.Act(null); b.shadow.SetActive(false); }); audio.DuckAmbience=false;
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
        // Whoever turns round now finds him standing there.
        IEnumerator ThrownChair(EventBinding b)
        {
            var game=CampaignDirector.Instance; var chair=b?.movingObject; if(chair==null||b.shadow==null) yield break;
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
            audio.PlayAt("chair_crash",end,1,40); audio.PlayScare("impact",.75f,false); game.Caption("[The chair is thrown at you.]");
            var lamps=b.lights; var lit=Switch(lamps,null); var torch=game.player.flashlight; bool was=torch!=null&&torch.enabled;
            if(torch!=null) torch.enabled=false; yield return new WaitForSeconds(.3f);
            var who=b.shadow.transform; Behind(who,chair.position,2.1f); b.shadow.SetActive(true); if(torch!=null) torch.enabled=was;
            audio.PlayAt("breath",who.position+Vector3.up*1.5f,1,9);
            bool seen=false; float glimpse=0;
            for(float t=0;t<6&&!seen;t+=Time.deltaTime)
            {
                // The scream waits until he is really in front of their eyes, not at the edge of the torch beam.
                var gap=who.position-player.position; gap.y=0; var face=who.position+Vector3.up*1.4f;
                if(Looking(face,42)) glimpse+=Time.deltaTime;
                if(glimpse>.6f||Looking(face,16)) seen=true;
                else if(gap.magnitude>3.2f&&glimpse<=0) Behind(who,who.position,2.1f);   // they walk on without looking: he keeps the same distance
                yield return null;
            }
            if(seen)
            {
                audio.PlayScare("sting",1); game.Caption("[He is standing right behind you.]");
                // He does not move. That he is there is enough; the next moment he is not.
                yield return Hold(who,1.6f,1.1f);
                yield return TorchCut(.45f);
            }
            b.shadow.SetActive(false); yield return new WaitForSeconds(1.2f); Switch(lamps,lit); audio.DuckAmbience=false;
        }
        // Turns the lamps off and returns what they were; give that back to restore them (never one the story has killed).
        bool[] Switch(Light[] lamps,bool[] back)
        {
            if(lamps==null) return null; var state=new bool[lamps.Length];
            for(int i=0;i<lamps.Length;i++) if(lamps[i]!=null) { state[i]=lamps[i].enabled; lamps[i].enabled=back!=null&&back[i]&&!permanentlyOff.Contains(lamps[i]); }
            return state;
        }
        // Stands him out of the player's sight in the direction of 'towards', or straight behind their back when that is in view.
        static void Behind(Transform who,Vector3 towards,float distance)
        {
            var player=CampaignDirector.Instance.player; var look=player.view.transform.forward; look.y=0; var away=towards-player.transform.position; away.y=0;
            if(away.sqrMagnitude<.04f||away.magnitude>6) away=-look;
            away.Normalize();
            if(Physics.SphereCast(player.transform.position+Vector3.up*1.2f,.22f,away,out var wall,distance+.4f,~0,QueryTriggerInteraction.Ignore)) distance=Mathf.Max(1.2f,wall.distance-.2f);
            var at=player.transform.position+away*distance; who.position=at; Face(who,player.transform.position);
        }
        // H03. Four blows on the locked door, the handle thrashing. Silence. When the player looks at the glass his face hits it.
        IEnumerator BehindTheDoor(EventBinding b,Vector3 door)
        {
            var game=CampaignDirector.Instance; var leaf=b?.movingObject; if(leaf==null||b.shadow==null) yield break;
            var audio=game.audioDirector; var home=leaf.localPosition; var still=leaf.localRotation; var who=b.shadow.transform; var stand=who.position; var glass=door+Vector3.up*.35f;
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
                var lit=Switch(b.lights,null); var inside=stand+Vector3.forward*.9f; who.position=inside; Face(who,game.player.transform.position); var gaze=AtGlass(b.shadow,new Vector3(door.x,leaf.position.y+.5f,leaf.position.z),1); b.shadow.SetActive(true);
                for(float t=0;t<.1f;t+=Time.deltaTime) { gaze.behind=Mathf.Lerp(1,.15f,t/.1f); who.position=Vector3.Lerp(inside,stand,t/.1f); yield return null; }
                who.position=stand; audio.PlayScare("sting",1); game.Caption("[His face hits the glass.]");
                for(int i=0;i<5;i++) { audio.PlayAt("door_pound",door,1,40); yield return Shake(leaf,home,still,.24f,.028f,who,stand); }
                yield return TorchCut(.45f); b.shadow.SetActive(false); audio.PlayLockedDoor(door);
                yield return new WaitForSeconds(1.4f); Switch(b.lights,lit);
            }
            else game.Events.Remove("H03");   // they ran past without looking: it can happen again next time
            who.position=stand; audio.DuckAmbience=false;
        }
        // The leaf jumps in its frame and settles; the man behind it is thrown forward with every blow.
        static IEnumerator Shake(Transform leaf,Vector3 home,Quaternion still,float seconds,float size,Transform who=null,Vector3 stand=default)
        {
            for(float t=0;t<seconds;t+=Time.deltaTime)
            {
                float amount=size*Mathf.Exp(-t*13), swing=Mathf.Sin(t*95);
                leaf.localPosition=home+new Vector3(0,0,amount*swing); leaf.localRotation=still*Quaternion.Euler(0,amount*swing*38,0);
                if(who!=null) { who.position=stand+new Vector3(amount*.8f*Mathf.Sin(t*61),0,Mathf.Lerp(0,.12f,Mathf.Clamp01(t/seconds))); who.GetComponent<ProfessorGaze>().behind=Mathf.Lerp(.15f,.3f,Mathf.Clamp01(t/seconds)); }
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
        // Puts him on the floor straight ahead of the player, never through a wall or a piece of furniture.
        static float Room(float distance)
        {
            var player=CampaignDirector.Instance.player; var ahead=player.view.transform.forward; ahead.y=0; if(ahead.sqrMagnitude<.01f) ahead=player.transform.forward;
            return Physics.SphereCast(player.transform.position+Vector3.up*1.2f,.22f,ahead.normalized,out var hit,distance+.4f,~0,QueryTriggerInteraction.Ignore)?hit.distance-.2f:distance;
        }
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
        // For GhostSightings: the torch out for a moment, and a tube failing over somebody who is gone when it comes back.
        public IEnumerator Blackout(float seconds) { yield return TorchCut(seconds); }
        public IEnumerator TubeOut(Vector3 at,float seconds,System.Action unseen)
        {
            Light tube=null; float best=6; foreach(var l in FindObjectsByType<Light>()) if(l.enabled&&l.type!=LightType.Directional&&!l.name.StartsWith("Practical")&&l.transform.position.y>at.y+2&&l.transform.position.y<at.y+3.4f) { var d=l.transform.position-at; d.y=0; if(d.magnitude<best) { best=d.magnitude; tube=l; } }
            var torch=CampaignDirector.Instance.player.flashlight; bool was=torch!=null&&torch.enabled; if(tube!=null) tube.enabled=false; if(torch!=null) torch.enabled=false;
            CampaignDirector.Instance.audioDirector.PlayAt("click",at+Vector3.up*2.8f,.8f,30); yield return new WaitForSeconds(.12f); unseen(); yield return new WaitForSeconds(seconds);
            if(torch!=null) torch.enabled=was; if(tube!=null&&!permanentlyOff.Contains(tube)) tube.enabled=true;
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
        // one, overhead, takes the torch with it, and in the dark he walks past.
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
            // In the dark he walks up to them, past them, and on. Nothing is seen; the steps and the breath go by at arm's length.
            var torch=game.player.flashlight; bool was=torch!=null&&torch.enabled; if(torch!=null) torch.enabled=false; if(b.shadow!=null) b.shadow.SetActive(false);
            var audio=game.audioDirector; audio.DuckAmbience=true; game.Caption("[Footsteps. He is coming down the corridor in the dark.]");
            var way=b.shadow!=null?b.shadow.transform.position-game.player.transform.position:Vector3.right; way.y=0; way.Normalize(); var side=Vector3.Cross(Vector3.up,way)*.55f;
            for(float at=5.2f;at>-3.4f;at-=.85f)
            {
                if(torch!=null) torch.enabled=false; var foot=game.player.transform.position+way*at+side; audio.PlayAt("step",foot,Mathf.Lerp(1,.45f,Mathf.Abs(at)/5.2f),16);
                if(Mathf.Abs(at)<.5f) { game.Caption("[A breath beside your ear.]"); audio.PlayAt("breath",foot+Vector3.up*1.55f,1,6); yield return new WaitForSeconds(1.15f); }
                yield return new WaitForSeconds(Mathf.Abs(at)<2?.6f:.47f);
            }
            if(torch!=null) torch.enabled=was; audio.DuckAmbience=false;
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
