using UnityEngine;

namespace AfterHours
{
    public class SliceMicrophone : MonoBehaviour
    {
        public float sensitivity = 1, threshold = .025f, sustainedSeconds = .35f;
        public float Level { get; private set; }
        public bool Loud => loudTime >= sustainedSeconds;
        public bool Enabled => clip != null;
        public string Status { get; private set; } = "Mic off (M to enable). Hold V for alternate noise.";
        AudioClip clip;
        string device;
        readonly float[] samples = new float[256];
        float loudTime, calibrationEnd, floor, calibrationSum;
        int calibrationCount;
        float startDeadline;
        public void Toggle()
        {
            if (Enabled) { StopMic(); return; }
            if (Microphone.devices.Length == 0) { Status = "No microphone. Hold V for alternate noise."; return; }
            device = Microphone.devices[0];
            try { clip = Microphone.Start(device, true, 1, 16000); }
            catch (System.Exception e) when (e is System.ArgumentException || e is System.InvalidOperationException || e is UnityException) { Status="Microphone unavailable. Hold V for alternate noise."; clip=null; return; }
            if(clip==null) { Status="Microphone access denied. Hold V for alternate noise."; return; }
            startDeadline=Time.unscaledTime+5;
            calibrationEnd = Time.unscaledTime + 3; calibrationSum = 0; calibrationCount = 0; loudTime = 0;
            Status = "Calibrating for 3 seconds: stay quiet";
        }
        void Update()
        {
            Level = 0;
            if (clip != null)
            {
                int position = Microphone.GetPosition(device);
                if(position<=0 && Time.unscaledTime>startDeadline) { StopMic(); Status="Microphone did not start. Hold V for alternate noise."; return; }
                if (position >= samples.Length && clip.GetData(samples, position - samples.Length))
                {
                    float sum = 0; foreach (float s in samples) sum += s * s;
                    Level = Mathf.Sqrt(sum / samples.Length);
                    if (Time.unscaledTime < calibrationEnd) { calibrationSum += Level; calibrationCount++; floor = calibrationSum / calibrationCount; loudTime = 0; return; }
                    Status = "Mic active (M to disable)";
                }
            }
            bool alternate = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.vKey.isPressed;
            bool loud = alternate || (Enabled && Level * sensitivity > Mathf.Max(threshold, floor * 3));
            loudTime = loud ? loudTime + Time.deltaTime : Mathf.Max(0, loudTime - Time.deltaTime * 2);
        }
        void StopMic() { if (clip != null) { Microphone.End(device); Destroy(clip); } clip = null; Level = loudTime = 0; Status = "Mic off. Hold V for alternate noise."; }
        void OnDisable() { StopMic(); }
    }
}
