using UnityEngine;
using UnityEngine.Audio;
namespace AfterHours
{
    [CreateAssetMenu(menuName="AFTER HOURS/Horror audio library")]
    public class HorrorAudioLibrary:ScriptableObject
    {
        [System.Serializable] public class Entry
        {
            public string cue;
            public AudioClip clip;
            public string sourceUrl,author,license;
            public bool licenseVerified;
        }
        public Entry[] entries=System.Array.Empty<Entry>();
        public AudioMixer mixer;
        public bool useExposedMixerParameters;
        public AudioMixerGroup sfx,ambience,ghost;
    }
}
