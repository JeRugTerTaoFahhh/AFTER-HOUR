using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AfterHours
{
    public class SliceSession : MonoBehaviour
    {
        public static SliceSession Instance { get; private set; }
        public SlicePlayer player;
        public SliceGhost ghost;
        public SliceMicrophone microphone;
        public bool EncounterComplete;
        public bool Finished { get; private set; }
        bool started;
        string message = "Find the missing student records in the professor's office.";
        void Awake() { Instance = this; }
        public void BeginEncounter() { if (started) return; started = true; message = "Missing students: the witnesses never returned.\nFootsteps outside... hide under the desk!"; Invoke(nameof(ReleaseGhost), 4); }
        void ReleaseGhost() { if (!Finished) ghost.Begin(); }
        public void Catch() { Finished = true; message = "CAUGHT - Press R to retry"; }
        public void TryEscape() { if (EncounterComplete) { Finished = true; message = "PHASE 1 COMPLETE - You escaped the office. Press R to replay."; } else message = started ? "Wait for the professor to leave, then use this exit." : "Find the office records first."; }
        void Update()
        {
            if (CampaignDirector.Instance != null) return;
            var k = Keyboard.current; if (k == null) return;
            if (k.mKey.wasPressedThisFrame) microphone.Toggle();
            if (k.rKey.wasPressedThisFrame && Finished) SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        void OnGUI()
        {
            if (CampaignDirector.Instance != null) return;
            GUI.Box(new Rect(16, 16, 680, 85), "AFTER HOURS - Phase 1\n" + message + (EncounterComplete && !Finished ? "\nThe footsteps have faded. Leave via the corridor exit." : ""));
            GUI.Label(new Rect(16, Screen.height - 100, 900, 85), "WASD Move | Mouse Look | Shift Run | Ctrl Crouch | E Interact | F Flashlight | Esc Cursor\n" + microphone.Status + " | RMS " + microphone.Level.ToString("F3") + "\nMicrophone sensitivity");
            microphone.sensitivity = GUI.HorizontalSlider(new Rect(180, Screen.height - 45, 160, 20), microphone.sensitivity, .25f, 4);
            GUI.Label(new Rect(Screen.width / 2 - 210, Screen.height / 2 + 35, 600, 50), player.Prompt);
            GUI.Label(new Rect(Screen.width / 2, Screen.height / 2, 20, 20), "+");
            if (player.Paused) GUI.Box(new Rect(Screen.width / 2 - 140, 120, 280, 50), "Cursor released - Esc to resume");
        }
        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
