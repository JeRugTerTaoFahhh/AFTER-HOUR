using System;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    // Listens to the player's own voice. Many machines have several microphones (headset, webcam, controller) and the first in the list is
    // often not the one the player speaks into, so every one of them is opened and the loudest counts. Nothing is recorded, kept or sent:
    // each ear only measures how loud the last few hundredths of a second were.
    public class SliceMicrophone : MonoBehaviour
    {
        // One microphone. Learns how noisy the room is by itself and goes on learning, so there is no calibration to get wrong.
        public sealed class Ear
        {
            public const float Quietest = .011f, OverRoom = 2.8f, Attack = .12f;   // RMS that always counts as silence; times the room noise; seconds
            public float Level { get; private set; }
            public float Room { get; private set; } = -1;
            public float Threshold => Mathf.Max(Quietest, Room * OverRoom);
            public float LoudFor { get; private set; }
            float heard;
            public void Feed(float[] samples, int count, float dt, float sensitivity)
            {
                float sum = 0, mean = 0; for (int i = 0; i < count; i++) mean += samples[i]; mean /= Mathf.Max(1, count);   // cheap microphones sit off zero
                for (int i = 0; i < count; i++) { float s = samples[i] - mean; sum += s * s; }
                float now = Mathf.Sqrt(sum / Mathf.Max(1, count)) * sensitivity; Level = now; heard += dt;
                if (Room < 0) Room = now;
                // Falls at once when it gets quieter; creeps up, so that a fan is learnt but a voice is not.
                else Room = now < Room ? Mathf.Lerp(Room, now, 1 - Mathf.Exp(-6 * dt)) : Mathf.Lerp(Room, Mathf.Min(now, .05f), 1 - Mathf.Exp(-(heard < 1 ? 2f : .06f) * dt));
                LoudFor = heard > .6f && now > Threshold ? LoudFor + dt : Mathf.Max(0, LoudFor - dt * 1.5f);
                LoudFor = Mathf.Min(LoudFor, .5f);
            }
            public bool Loud => LoudFor >= Attack;
            // 0 just over the threshold, 1 a shout.
            public float Strength => Loud ? Mathf.Clamp01((Level / Threshold - 1) / 6) : 0;
        }

        sealed class Device { public string name; public AudioClip clip; public int rate, last = -1; public readonly Ear ear = new Ear(); public float silent, started; public bool dead; }

        public float sensitivity = 1;
        public float Level { get; private set; }
        public float Threshold { get; private set; } = Ear.Quietest;
        public bool Loud { get; private set; }
        public float Strength { get; private set; }
        public bool Enabled => devices.Count > 0;
        public bool Wanted { get; private set; }
        public string DeviceName { get; private set; } = "";
        public string Status => Lang.T(state);
        static readonly (string, string) Off = ("ไมค์ปิดอยู่", "The microphone is off"); (string, string) state = Off;
        readonly List<Device> devices = new List<Device>();
        readonly float[] samples = new float[4096];
        float lookAgain, alternate; int plugged;

        void Start() { if (CampaignDirector.Instance != null && PlayerPrefs.GetInt("AH_Mic", 0) == 1 && !Application.isBatchMode) Listen(); }
        public void Toggle()
        {
            if (Wanted) { StopMic(); Wanted = false; state = Off; } else Listen();
            PlayerPrefs.SetInt("AH_Mic", Wanted ? 1 : 0);
        }
        void Listen()
        {
            Wanted = true; StopMic();
            plugged = Microphone.devices.Length; foreach (var name in Microphone.devices) if (devices.Count < 4) Open(name);
            lookAgain = Time.unscaledTime + 4;
            state = devices.Count > 0 ? ("กำลังฟังเสียงห้อง", "Listening to the room") : Microphone.devices.Length == 0 ? ("ไม่พบไมค์ในเครื่องนี้", "No microphone on this machine") : ("เปิดไมค์ไม่ได้ ตรวจสิทธิ์ไมโครโฟนใน Windows", "Cannot be opened. Check the microphone permission in Windows.");
        }
        void Open(string name)
        {
            Microphone.GetDeviceCaps(name, out int low, out int high);
            int rate = low == 0 && high == 0 ? 44100 : Mathf.Clamp(44100, low, high);   // both zero: any rate will do
            try
            {
                var clip = Microphone.Start(name, true, 1, rate);
                if (clip != null) devices.Add(new Device { name = name, clip = clip, rate = clip.frequency, started = Time.unscaledTime });
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is UnityException) { Debug.LogWarning("Microphone " + name + " could not be opened: " + e.Message, this); }
        }
        // The last twentieth of a second. The clip is a loop, so the piece may begin before its end and go on at its start.
        bool Read(Device d, out int count)
        {
            count = Mathf.Min(samples.Length, d.rate / 20); int at = Microphone.GetPosition(d.name), length = d.clip.samples;
            if (at < 0 || at == d.last || (d.last < 0 && at < count)) return false;
            d.last = at; int from = ((at - count) % length + length) % length;
            return d.clip.GetData(samples, from);   // GetData wraps round the end by itself
        }
        void Update()
        {
            float dt = Time.unscaledDeltaTime; Level = 0; Strength = 0; bool loud = false; Threshold = Ear.Quietest; Device best = null; bool alive = false;
            foreach (var d in devices)
            {
                if (Read(d, out int count))
                {
                    bool nothing = true; for (int i = 0; i < count && nothing; i += 7) nothing = samples[i] == 0;
                    d.silent = nothing ? d.silent + dt : 0; d.ear.Feed(samples, count, dt, sensitivity); d.started = Time.unscaledTime;
                }
                d.dead = d.silent > 2 || Time.unscaledTime - d.started > 3; if (d.dead) continue;
                alive = true; loud |= d.ear.Loud; Strength = Mathf.Max(Strength, d.ear.Strength);
                if (best == null || d.ear.Level / d.ear.Threshold > best.ear.Level / best.ear.Threshold) best = d;
            }
            if (best != null) { Level = best.ear.Level; Threshold = best.ear.Threshold; DeviceName = best.name; }
            if (Wanted)
            {
                if (devices.Count > 0) state = !alive ? ("ไมค์เปิดแล้วแต่ไม่มีเสียงเข้า ตรวจปุ่มปิดเสียงที่ไมค์", "On, but no sound comes in. Check its mute button.") : loud ? ("เขาได้ยินคุณ!", "He can hear you!") : ("ไมค์เปิดอยู่", "The microphone is on");
                // A headset plugged in or pulled out while playing.
                if (Time.unscaledTime > lookAgain) { lookAgain = Time.unscaledTime + 4; if (Microphone.devices.Length != plugged) Listen(); }
            }
            // One key makes a noise without a microphone.
            alternate = Keys.Held(Act.Noise) ? alternate + dt : 0;
            if (alternate > Ear.Attack) { loud = true; Strength = Mathf.Max(Strength, .5f); }
            Loud = loud;
        }
        void StopMic()
        {
            foreach (var d in devices) { Microphone.End(d.name); if (d.clip != null) Destroy(d.clip); }
            devices.Clear(); Level = Strength = 0; Loud = false;
        }
        void OnDisable() { StopMic(); }
    }
}
