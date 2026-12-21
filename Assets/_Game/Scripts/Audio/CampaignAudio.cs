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
            // Recordings only (the owner's wish): a cue without one is silent, it is never synthesized.
            // Recordings of one particular thing; without them something like it still plays.
            foreach(var (cue,plain) in new[]{("chair_drag","chair"),("chair_crash","impact"),("door_pound","knock"),("knock_slow","knock"),("knock_once","knock"),("door_hammer","door_pound"),("door_slam","door_pound"),("fan_creak","chair"),("fan_crash","chair_crash"),("carton_fall","body_fall"),("bottle_fall","knock"),("bin_fall","chair_crash"),("clock_fall","phone_drop"),("ui_press","click"),("ui_back","click"),("ui_toggle","click"),("ui_start","click"),("lock_wheel","click"),("key_press","click"),("panel_start","click")}) if(!clips.ContainsKey(cue)&&clips.TryGetValue(plain,out var like)) clips[cue]=like;
            ambience=Source("Building ambience",false); ambience.clip=Cue("night_ambience","fan"); ambience.loop=true; ambience.volume=.12f; ambience.Play();
            breathing=Source("Professor breathing",true); breathing.clip=Cue("breath","ghost_patrol_breath"); breathing.loop=true; breathing.minDistance=1; breathing.maxDistance=16;
            ui=Source("UI",false); ui.ignoreListenerPause=true;
            scare=Source("Jumpscare",false); scare.ignoreListenerPause=true; scare.priority=0;
            scareHit=Source("Jumpscare impact",false); scareHit.ignoreListenerPause=true; scareHit.priority=0;
            tension=Source("Chase tension",false);tension.clip=Cue("chase_tension","sting");tension.loop=true;tension.volume=.12f;
            serverFan=Source("Server ventilation",true);serverFan.transform.position=new Vector3(10,4.8f,10); foreach(var item in FindObjectsByType<CampaignInteractable>()) { if(item.action!=CampaignInteractable.Action.Terminal)continue; serverFan.transform.position=item.transform.position; break; }serverFan.clip=Cue("fan","night_ambience");serverFan.loop=true;serverFan.volume=0;serverFan.Play();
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
            return clips.TryGetValue(preferred, out var clip) || clips.TryGetValue(fallback, out clip) ? clip : null;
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
        public void PlayUI(string name) { var clip=Pick(name); if(clip!=null) ui.PlayOneShot(clip,.55f*(mixerSfx?1:sfxVolume)); }
        // A button that loads the scene afresh: the sound of it is not cut off with the old scene.
        public void PlayAcross(string name)
        {
            var clip=Pick(name); if(clip==null) return; var s=Source("Across the load",false); s.transform.SetParent(null); DontDestroyOnLoad(s.gameObject);
            s.ignoreListenerPause=true; if(library!=null) s.outputAudioMixerGroup=library.sfx; s.PlayOneShot(clip,.55f*(mixerSfx?1:sfxVolume)); Destroy(s.gameObject,clip.length+.5f);
        }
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
            UpdateMusic(); bool duck=DuckAmbience||Time.unscaledTime<duckUntil;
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
                // A footfall for every step his legs take (0.58 m walking, 1.2 m running), none while he stands.
                var legs=ghost.GetComponent<UnityEngine.AI.NavMeshAgent>(); float pace=legs!=null&&legs.enabled?legs.velocity.magnitude:0; if(pace>.25f) ghostStep-=Time.deltaTime;
                if(ghostStep<=0&&ghost.State!=SliceGhost.Mode.Detection) { string cue = ghost.State == SliceGhost.Mode.Chase ? "ghost_run" : Vector3.Distance(player.transform.position,ghost.transform.position)>8 ? "ghost_distant_step" : "ghost_close_step"; PlayAt(clips.ContainsKey(cue) ? cue : "step",ghost.transform.position,.55f); ghostStep=Mathf.Clamp(Mathf.Lerp(.58f,1.2f,(pace-1.9f)/1.5f)/Mathf.Max(pace,.1f),.22f,.9f); }
            }
            else if(breathing.isPlaying) breathing.Stop();
        }
        // The owner's music plays in two places only: on the title (with the settings opened from it), and from the moment the ending has gone
        // black until the credits are left. In the building there is none. It follows the ambience slider.
        MusicVoice music;
        public string Music => music!=null?music.Cue:"";
        public bool MusicSounding => music!=null&&music.Sounding;
        void UpdateMusic()
        {
            var game=CampaignDirector.Instance; string want="";
            if(game!=null)
            {
                var screen=game.CurrentScreen;
                if(screen==CampaignDirector.Screen.Title||(screen==CampaignDirector.Screen.Settings&&game.SettingsFrom==CampaignDirector.Screen.Title)) want="music_title";
                else if(screen==CampaignDirector.Screen.Credits||(screen==CampaignDirector.Screen.Ending&&game.Scenes.Afterwards)) want="music_ending";
            }
            if(Music!=want)
            {
                if(music!=null) { music.Leave(3); music=null; }
                var clip=want.Length>0?Pick(want):null; if(clip!=null) music=MusicVoice.Begin(want,clip,want=="music_title",want=="music_title"?3:1.2f,library!=null?library.ambience:null);
            }
            if(music!=null) music.Gain=mixerAmbience?1:ambienceVolume;
        }
        void OnDestroy() { if(music!=null) music.Leave(1.5f); AudioListener.pause=false; }
    }
}
