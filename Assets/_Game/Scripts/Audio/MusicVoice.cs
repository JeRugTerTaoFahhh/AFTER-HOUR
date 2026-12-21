using UnityEngine;

namespace AfterHours
{
    // One piece of music. It outlives the scene it was started in, plays on while the world stands still, and always leaves by fading.
    public sealed class MusicVoice : MonoBehaviour
    {
        const float Level = .8f;
        public string Cue { get; private set; }
        public float Gain = 1;
        AudioSource source; float heard, rate; bool leaving;
        public bool Sounding => source != null && source.isPlaying;
        public static MusicVoice Begin(string cue, AudioClip clip, bool loop, float seconds, UnityEngine.Audio.AudioMixerGroup group)
        {
            var o = new GameObject("Music " + cue); DontDestroyOnLoad(o); var v = o.AddComponent<MusicVoice>(); v.Cue = cue; v.rate = 1 / Mathf.Max(.05f, seconds);
            var s = v.source = o.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; s.ignoreListenerPause = true; s.priority = 0; s.outputAudioMixerGroup = group; s.clip = clip; s.loop = loop; s.volume = 0; s.Play(); return v;
        }
        public void Leave(float seconds) { leaving = true; rate = 1 / Mathf.Max(.05f, seconds); }
        void Update()
        {
            // Loading a scene makes one very long frame; the fade must not jump over it.
            heard = Mathf.MoveTowards(heard, leaving ? 0 : 1, rate * Mathf.Min(Time.unscaledDeltaTime, .05f)); source.volume = Level * heard * heard * Gain;
            if (leaving && heard <= 0) Destroy(gameObject);
        }
    }
}
