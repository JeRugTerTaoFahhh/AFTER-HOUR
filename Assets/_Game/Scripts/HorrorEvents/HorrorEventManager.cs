using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    public class HorrorEventManager : MonoBehaviour
    {
        [System.Serializable] public class EventBinding { public string id; public Light[] lights; public GameObject shadow; public Transform movingObject; public Renderer screen;public Material screenOn,screenOff; }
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
                    if(b?.shadow!=null) b.shadow.SetActive(true);
                    game.Caption("[The monitor goes dark. A figure in the glass.]");
                    yield return new WaitForSeconds(.55f);
                    if(b?.shadow!=null) b.shadow.SetActive(false);break;
                case "H04": case "H06":
                    if(b?.shadow!=null) b.shadow.SetActive(true);
                    game.Caption(id=="H08"?"[A monitor wakes. A figure reflected in the glass.]":"[Someone is standing there.]");
                    yield return new WaitForSeconds(id=="H06"?1.8f:.8f);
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
            }
            running.Remove(id);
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
