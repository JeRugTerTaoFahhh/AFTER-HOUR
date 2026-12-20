using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    public class CampaignAudio : MonoBehaviour
    {
        public bool DuckAmbience;
        public SlicePlayer player;
        public SliceGhost ghost;
        public HorrorAudioLibrary library;
        [Range(0,1)] public float sfxVolume=.8f,ambienceVolume=.8f,ghostVolume=.8f;
        readonly HashSet<AudioClip> generated=new HashSet<AudioClip>();
        bool mixerSfx,mixerAmbience,mixerGhost;
        readonly Dictionary<string,AudioClip> clips = new Dictionary<string,AudioClip>();
        // Several verified recordings may share a cue; each play picks one so repeated sounds (steps, doors) never sound identical.
        readonly Dictionary<string,List<AudioClip>> variants = new Dictionary<string,List<AudioClip>>();
        // Optional real-world layers: "bed_*" cues loop quietly (crickets, ceiling fans, rain), "distant_*" cues play now and then
        // from somewhere outside the building (tokay gecko, dogs, motorbikes, a guard's whistle).
        readonly List<AudioSource> beds = new List<AudioSource>();
        readonly List<string> distant = new List<string>();
        // A campus at 1 a.m. is mostly insects: a dog barks somewhere far off only once in a while.
        float distantTimer = 45;
        readonly List<AudioSource> voices = new List<AudioSource>();
        AudioSource ambience, breathing, ui, tension, serverFan, scare, scareHit;
        float duckUntil=-1;
        float gain=.7f, stepTimer, ghostStep;
        bool paused;
        public void SetVolume(float value) { gain=value; AudioListener.volume=gain; }
        public void SetPaused(bool value) { paused=value; AudioListener.pause=value; }
        void Awake()
        {
            if(library==null)library=Resources.Load<HorrorAudioLibrary>("HorrorAudioLibrary");
            if(library!=null)foreach(var entry in library.entries)if(entry.clip!=null&&entry.licenseVerified&&!string.IsNullOrWhiteSpace(entry.license)&&!string.IsNullOrWhiteSpace(entry.sourceUrl))
            {
                if(!variants.TryGetValue(entry.cue,out var list))variants[entry.cue]=list=new List<AudioClip>();
                list.Add(entry.clip); clips[entry.cue]=list[0];
            }
            foreach(string name in new[]{"hum","breath","step","knock","chair","door","pickup","milestone","sting","click","stairs","fan","door_locked","impact"})if(!clips.ContainsKey(name)){var clip=Synthesize(name);clips[name]=clip;generated.Add(clip);}
            // Heavier recordings for the two furniture scares; without them the plain cue still plays.
            foreach(var (cue,plain) in new[]{("chair_drag","chair"),("chair_crash","impact"),("door_pound","knock")}) if(!clips.ContainsKey(cue)) clips[cue]=clips[plain];
            ambience=Source("Building ambience",false); ambience.clip=Cue("night_ambience","hum"); ambience.loop=true; ambience.volume=.12f; ambience.Play();
            breathing=Source("Professor breathing",true); breathing.clip=clips["breath"]; breathing.loop=true; breathing.minDistance=1; breathing.maxDistance=16;
            ui=Source("UI",false); ui.ignoreListenerPause=true;
            scare=Source("Jumpscare",false); scare.ignoreListenerPause=true; scare.priority=0;
            scareHit=Source("Jumpscare impact",false); scareHit.ignoreListenerPause=true; scareHit.priority=0;
            tension=Source("Chase tension",false);tension.clip=Cue("chase_tension","sting");tension.loop=true;tension.volume=.12f;
            serverFan=Source("Server ventilation",true);serverFan.transform.position=new Vector3(10,4.8f,10); foreach(var item in FindObjectsByType<CampaignInteractable>()) { if(item.action!=CampaignInteractable.Action.Terminal)continue; serverFan.transform.position=item.transform.position; break; }serverFan.clip=clips["fan"];serverFan.loop=true;serverFan.volume=0;serverFan.Play();
            for(int i=0;i<12;i++) voices.Add(Source("World voice "+i,true));
            foreach(var cue in variants.Keys)
            {
                if(cue.StartsWith("bed_")) { var bed=Source("Ambience bed "+cue.Substring(4),false); bed.clip=clips[cue]; bed.loop=true; bed.volume=0; bed.time=Random.Range(0,bed.clip.length*.9f); bed.Play(); beds.Add(bed); if(library!=null)bed.outputAudioMixerGroup=library.ambience; }
                else if(cue.StartsWith("distant_")) distant.Add(cue);
            }
            if(library!=null){ambience.outputAudioMixerGroup=library.ambience;serverFan.outputAudioMixerGroup=library.ambience;breathing.outputAudioMixerGroup=library.ghost;tension.outputAudioMixerGroup=library.ghost;ui.outputAudioMixerGroup=library.sfx;scare.outputAudioMixerGroup=library.sfx;scareHit.outputAudioMixerGroup=library.sfx;}
            SetBusVolumes(PlayerPrefs.GetFloat("AH_SFX",.8f),PlayerPrefs.GetFloat("AH_Ambience",.8f),PlayerPrefs.GetFloat("AH_Ghost",.8f));
        }
        AudioClip Cue(string preferred, string fallback)
        {
            return clips.TryGetValue(preferred, out var clip) ? clip : clips[fallback];
        }
        public void PlayDoor(bool opening, Vector3 position)
        {
            string cue = opening ? "door_open" : "door_close";
            PlayAt(clips.ContainsKey(cue) ? cue : "door", position, .45f);
        }
        AudioSource Source(string name,bool spatial)
        {
            var o=new GameObject(name); o.transform.SetParent(transform,false);
            var s=o.AddComponent<AudioSource>(); s.playOnAwake=false; s.spatialBlend=spatial?1:0; s.rolloffMode=AudioRolloffMode.Linear; s.minDistance=1; s.maxDistance=22; return s;
        }
        public void SetBusVolumes(float sfx,float ambient,float ghostGain)
        {
            sfxVolume=Mathf.Clamp01(sfx);ambienceVolume=Mathf.Clamp01(ambient);ghostVolume=Mathf.Clamp01(ghostGain);
            PlayerPrefs.SetFloat("AH_SFX",sfxVolume);PlayerPrefs.SetFloat("AH_Ambience",ambienceVolume);PlayerPrefs.SetFloat("AH_Ghost",ghostVolume);
            if(library?.mixer!=null&&library.useExposedMixerParameters){mixerSfx=library.sfx!=null&&library.mixer.SetFloat("SFXVol",Db(sfxVolume));mixerAmbience=library.ambience!=null&&library.mixer.SetFloat("AmbienceVol",Db(ambienceVolume));mixerGhost=library.ghost!=null&&library.mixer.SetFloat("GhostVol",Db(ghostVolume));}
        }
        static float Db(float value)=>value<=.0001f?-80:20*Mathf.Log10(value);
        public void PlayUI(string name) { if(clips.TryGetValue(name,out var clip)) ui.PlayOneShot(clip,.55f*(mixerSfx?1:sfxVolume)); }
        public float SfxGain => mixerSfx?1:sfxVolume;
        // A loop belonging to a scene (an engine, a heartbeat). The scene changes and destroys it; at=null plays it in the player's own ears.
        public AudioSource StartLoop(string cue,float volume,Transform at=null,float reach=60)
        {
            var clip=Pick(cue); if(clip==null) return null;
            var s=Source("Scene loop "+cue,at!=null); if(at!=null) s.transform.SetParent(at,false);
            if(library!=null) s.outputAudioMixerGroup=library.sfx; s.clip=clip; s.loop=true; s.minDistance=2; s.maxDistance=reach; s.volume=Mathf.Clamp01(volume)*SfxGain; s.Play(); return s;
        }
        AudioClip Pick(string name)
        {
            if(!clips.TryGetValue(name,out var clip)) return null;
            if(variants.TryGetValue(name,out var options)&&options.Count>1) clip=options[Random.Range(0,options.Count)];
            return clip;
        }
        // Jumpscares cut through everything: full volume on their own 2D voices, with ambience, beds and chase music dropped
        // to near silence for a few seconds so the hit lands in a hole. The recorded sting is stacked on a body-felt impact
        // (sub drop, crack, string screech); heavy=false plays the sting alone.
        public void PlayScare(string name="sting",float volume=1,bool heavy=true)
        {
            float gain=Mathf.Clamp01(volume)*(mixerSfx?1:Mathf.Max(.6f,sfxVolume));
            var clip=Pick(name); if(clip!=null) scare.PlayOneShot(clip,gain);
            if(heavy&&name!="impact") { var hit=Pick("impact"); if(hit!=null) scareHit.PlayOneShot(hit,gain*.85f); }
            duckUntil=Time.unscaledTime+3.5f;
        }
        // Someone tries a locked door: the lever goes down, the latch bolt knocks in the strike plate a few times.
        public void PlayLockedDoor(Vector3 position) => PlayAt("door_locked",position,.75f,18);
        public void PlayAt(string name,Vector3 position,float volume=.5f,float reach=22)
        {
            var clip=Pick(name); if(clip==null) return;
            AudioSource voice=null; foreach(var v in voices) if(!v.isPlaying) { voice=v; break; }
            if(voice==null) return;
            bool isGhost=name.StartsWith("ghost_")||name=="breath"||name=="sting"||(name=="step"&&ghost!=null&&Vector3.Distance(position,ghost.transform.position)<1);
            if(library!=null)voice.outputAudioMixerGroup=isGhost?library.ghost:library.sfx;
            voice.transform.position=position; voice.maxDistance=reach; voice.volume=Mathf.Clamp01(volume)*(isGhost?(mixerGhost?1:ghostVolume):(mixerSfx?1:sfxVolume)); voice.pitch=Random.Range(.94f,1.06f); voice.clip=clip; voice.Play();
        }
        void Update()
        {
            bool duck=DuckAmbience||Time.unscaledTime<duckUntil;
            ambience.volume=(duck?.015f:.12f)*(mixerAmbience?1:ambienceVolume);
            foreach(var bed in beds) bed.volume=(duck?.01f:.07f)*(mixerAmbience?1:ambienceVolume);
            tension.volume=(Time.unscaledTime<duckUntil?.03f:.12f)*(mixerGhost?1:ghostVolume);
            serverFan.volume=CampaignDirector.Instance!=null&&CampaignDirector.Instance.CurrentFloor==3?.08f*(mixerAmbience?1:ambienceVolume):0;
            if(CampaignDirector.Instance!=null&&CampaignDirector.Instance.Cinematic) { breathing.Stop(); tension.Stop(); return; }
            if(paused||CampaignDirector.Instance==null||CampaignDirector.Instance.InputBlocked) return;
            if(distant.Count>0&&player!=null&&(distantTimer-=Time.deltaTime)<=0)
            {
                // Somewhere beyond the windows: 18-35 m away on a random bearing, so it pans and fades like a real outdoor sound.
                float bearing=Random.value*Mathf.PI*2, range=Random.Range(18f,35f);
                var at=player.transform.position+new Vector3(Mathf.Cos(bearing)*range,Random.Range(-2f,3f),Mathf.Sin(bearing)*range);
                PlayAt(distant[Random.Range(0,distant.Count)],at,.32f,40); distantTimer=Random.Range(75f,170f);
            }
            if(player!=null&&player.Noise>.1f)
            {
                stepTimer-=Time.deltaTime;
                if(stepTimer<=0) { PlayAt(GetComponent<FloorRegistry>()?.OnStairs==true?"stairs":"step",player.transform.position,.15f); stepTimer=player.Noise>.8f?.32f:.55f; }
            }
            bool active=ghost!=null&&ghost.State!=SliceGhost.Mode.Dormant;
            if(active&&ghost.State==SliceGhost.Mode.Chase) { if(!tension.isPlaying)tension.Play(); } else if(tension.isPlaying)tension.Stop();
            if(active)
            {
                var breathClip = Cue(ghost.State == SliceGhost.Mode.Chase || ghost.State == SliceGhost.Mode.Detection ? "ghost_heavy_breath" : "ghost_patrol_breath", "breath");
                if (breathing.clip != breathClip) { breathing.Stop(); breathing.clip = breathClip; }
                breathing.transform.position=ghost.transform.position+Vector3.up*1.4f;
                breathing.volume=(ghost.State==SliceGhost.Mode.Chase?.5f:ghost.State==SliceGhost.Mode.Detection?.4f:ghost.State==SliceGhost.Mode.Search?.2f:.25f)*(mixerGhost?1:ghostVolume);
                breathing.pitch=ghost.State==SliceGhost.Mode.Chase?1.2f:ghost.State==SliceGhost.Mode.Search?.8f:1;
                if(!breathing.isPlaying) breathing.Play();
                ghostStep-=Time.deltaTime;
                if(ghostStep<=0&&ghost.State!=SliceGhost.Mode.Detection) { string cue = ghost.State == SliceGhost.Mode.Chase ? "ghost_run" : Vector3.Distance(player.transform.position,ghost.transform.position)>8 ? "ghost_distant_step" : "ghost_close_step"; PlayAt(clips.ContainsKey(cue) ? cue : "step",ghost.transform.position,.55f); ghostStep=ghost.State==SliceGhost.Mode.Chase?.28f:.75f; }
            }
            else if(breathing.isPlaying) breathing.Stop();
        }
        static AudioClip Synthesize(string kind)
        {
            if(kind=="door_locked") return LockedHandle();
            if(kind=="impact") return Impact();
            const int rate=22050;
            float duration=kind=="fan"?4:kind=="hum"?4:kind=="breath"?2.5f:kind=="chair"?1.2f:kind=="door"?.9f:kind=="sting"?1.1f:kind=="milestone"?.6f:kind=="pickup"?.12f:kind=="click"?.04f:.35f;
            var data=new float[Mathf.CeilToInt(duration*rate)]; var random=new System.Random(79+kind.Length); float filtered=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate, p=t/duration, n=(float)random.NextDouble()*2-1;
                filtered=Mathf.Lerp(filtered,n,kind=="hum"?.015f:.15f);
                float s;
                switch(kind)
                {
                    case "hum": s=.14f*Mathf.Sin(2*Mathf.PI*50*t)+filtered*.7f; break;
                    case "breath": s=filtered*Mathf.Pow(Mathf.Sin(Mathf.PI*p),2)*.9f+.05f*Mathf.Sin(t*2*Mathf.PI*63); break;
                    case "fan": s=.08f*Mathf.Sin(2*Mathf.PI*72*t)+.035f*Mathf.Sin(2*Mathf.PI*144*t)+filtered*.16f; break;
                    case "stairs": float echo=Mathf.Max(0,t-.07f); s=filtered*Mathf.Exp(-t*28)+.25f*Mathf.Sin(t*2*Mathf.PI*96)*Mathf.Exp(-t*17)+(t>.07f?.09f*Mathf.Sin(echo*2*Mathf.PI*96)*Mathf.Exp(-echo*19):0); break;
                    case "step": s=(filtered*.65f+Mathf.Sin(t*2*Mathf.PI*85)*.3f)*Mathf.Exp(-t*20); break;
                    case "knock": s=(n*.1f+Mathf.Sin(t*2*Mathf.PI*130)*.6f)*Mathf.Exp(-t*25); break;
                    case "chair": s=(filtered*.6f+Mathf.Sin(t*2*Mathf.PI*(320+50*Mathf.Sin(t*18)))*.2f)*Mathf.Sin(Mathf.PI*p); break;
                    case "door": s=(filtered*.3f+Mathf.Sin(t*2*Mathf.PI*(140+t*100))*.2f)*Mathf.Sin(Mathf.PI*p); break;
                    case "pickup": s=Mathf.Sin(t*2*Mathf.PI*(880+440*p))*.3f*(1-p); break;
                    case "milestone": float frequency=p<.33f?523:p<.66f?659:784; s=Mathf.Sin(t*2*Mathf.PI*frequency)*.25f*(1-p); break;
                    case "sting": s=(Mathf.Sin(t*2*Mathf.PI*57)+Mathf.Sin(t*2*Mathf.PI*61)+Mathf.Sin(t*2*Mathf.PI*466)+Mathf.Sin(t*2*Mathf.PI*494)+n*1.5f)*.3f*Mathf.Pow(1-p,2); break;
                    default: s=filtered*.3f*(1-p); break;
                }
                float edge=Mathf.Min(1,t/.005f)*Mathf.Min(1,(duration-t)/.005f);
                data[i]=Mathf.Clamp(s*edge,-.9f,.9f);
            }
            var clip=AudioClip.Create("AH_generated_"+kind,data.Length,1,rate,false); clip.SetData(data,0); return clip;
        }
        // Lever handle on a locked classroom door: a spring-loaded lever pressed down (dull click), then the latch bolt
        // knocking against the strike plate as the door is pulled, twice hard and once half-hearted. Metal partials ring
        // briefly over a wooden door thump.
        static AudioClip LockedHandle()
        {
            const int rate=44100; float duration=1.05f;
            var data=new float[Mathf.CeilToInt(duration*rate)]; var random=new System.Random(417);
            var hits=new[]{(0f,.35f,true),(.2f,1f,false),(.38f,.9f,false),(.6f,.55f,false),(.86f,.4f,true)};
            float lp=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate, n=(float)random.NextDouble()*2-1, s=0;
                lp+=(n-lp)*.08f;
                foreach(var (at,amp,lever) in hits)
                {
                    float u=t-at; if(u<0) continue;
                    // Lever: short bright tick. Bolt: metal ring plus the door leaf thumping in its frame.
                    float metal=lever
                        ? (Mathf.Sin(2*Mathf.PI*3150*u)*.5f+Mathf.Sin(2*Mathf.PI*5230*u)*.3f)*Mathf.Exp(-u*140)
                        : (Mathf.Sin(2*Mathf.PI*1870*u)*.45f+Mathf.Sin(2*Mathf.PI*2710*u)*.35f+Mathf.Sin(2*Mathf.PI*4090*u)*.2f+Mathf.Sin(2*Mathf.PI*6020*u)*.12f)*Mathf.Exp(-u*55);
                    float thump=lever?0:(Mathf.Sin(2*Mathf.PI*(118+40*Mathf.Exp(-u*30))*u)*.8f+lp*1.6f)*Mathf.Exp(-u*32);
                    float click=n*Mathf.Exp(-u*900)*.6f;
                    s+=amp*(metal+thump+click);
                }
                float edge=Mathf.Min(1,(duration-t)/.02f);
                data[i]=Mathf.Clamp(s*.55f*edge,-.95f,.95f);
            }
            var clip=AudioClip.Create("AH_generated_door_locked",data.Length,1,rate,false); clip.SetData(data,0); return clip;
        }
        // The body of a jumpscare: a sub-bass drop you feel, a hard broadband crack, and a dissonant string screech
        // (six detuned saw voices around 1.2-1.7 kHz with fast vibrato) that rings out over two seconds.
        static AudioClip Impact()
        {
            const int rate=44100; float duration=2.4f;
            var data=new float[Mathf.CeilToInt(duration*rate)]; var random=new System.Random(1102);
            float[] voices={1180,1245,1312,1390,1530,1661}; var phase=new float[voices.Length]; float boomPhase=0, lp=0, hp=0, prev=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/rate, n=(float)random.NextDouble()*2-1;
                float f=32+58*Mathf.Exp(-t*3.2f); boomPhase+=2*Mathf.PI*f/rate;
                float boom=Mathf.Sin(boomPhase)*Mathf.Min(1,t/.004f)*Mathf.Exp(-t*1.6f)*1.1f;
                lp+=(n-lp)*.35f; hp=lp-prev; prev=lp;
                float crack=(lp*.8f+hp*1.4f)*Mathf.Exp(-t*11);
                float screech=0;
                for(int v=0;v<voices.Length;v++)
                {
                    float fv=voices[v]*(1+.012f*Mathf.Sin(2*Mathf.PI*(6.3f+v*.7f)*t+v));
                    phase[v]+=fv/rate; phase[v]-=Mathf.Floor(phase[v]);
                    screech+=(phase[v]*2-1)/voices.Length;
                }
                screech*=Mathf.Min(1,t/.015f)*Mathf.Exp(-t*1.25f)*.9f;
                float edge=Mathf.Min(1,(duration-t)/.05f);
                data[i]=(float)System.Math.Tanh((boom+crack+screech)*1.4f)*.92f*edge;
            }
            var clip=AudioClip.Create("AH_generated_impact",data.Length,1,rate,false); clip.SetData(data,0); return clip;
        }
        void OnDestroy() { foreach(var clip in generated) if(clip!=null) Destroy(clip); AudioListener.pause=false; }
    }
}
