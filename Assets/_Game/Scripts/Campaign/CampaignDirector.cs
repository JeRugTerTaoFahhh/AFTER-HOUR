using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AfterHours
{
    [DefaultExecutionOrder(-100)]
    public class CampaignDirector : MonoBehaviour
    {
        public enum Screen { Title, Game, Pause, Note, Phone, Inventory, Puzzle, Dead, Ending, Credits, Lock, Intro, Caught, Settings }
        public static CampaignDirector Instance { get; private set; }
        public SlicePlayer player;
        public SliceGhost ghost;
        public SliceMicrophone microphone;
        public CampaignAudio audioDirector;
        public HorrorEventManager horror;
        public ServerPuzzle puzzle;
        public HiddenCodes codes;
        public EndingScenery endingScenery;
        public CampaignHUD hud;
        public CampaignDocument[] documents;
        public Transform initialSpawn, officeGhostSpawn, officeInspection, officeDeparture;
        public Transform chaseSpawn, chaseInspection, chaseDeparture, courtyardSpawn;
        public Transform[] officePatrol, chasePatrol;
        public GameObject endingGhost;
        [Tooltip("The figure GhostSightings shows: his back round a corner, far down a corridor, behind glass.")] public GameObject sightingFigure;
        public GhostSightings Sightings { get; private set; }
        public System.Collections.Generic.IEnumerable<CampaignInteractable> LockedClassrooms() { foreach (var i in interactables) if (i != null && i.action == CampaignInteractable.Action.Door && i.permanentlyLocked && i.displayName == "CLASSROOM") yield return i; }
        public System.Collections.Generic.IEnumerable<CampaignInteractable> OpenDoors() { foreach (var i in interactables) if (i != null && i.action == CampaignInteractable.Action.Door && i.IsOpen && !i.permanentlyLocked && i.landingFloor == 0 && string.IsNullOrEmpty(i.requiredKey)) yield return i; }
        public CampaignStage Stage { get; private set; }
        public Screen CurrentScreen { get; private set; } = Screen.Title;
        public int CurrentFloor { get; private set; } = 2;
        public bool NetworkOnline { get; private set; }
        public bool ChaseSurvived { get; private set; }
        public bool InputBlocked => CurrentScreen != Screen.Game;
        // The scenes watched through the player's eyes (StoryScenes): nothing can be pressed, but the world goes on.
        public bool Cinematic => CurrentScreen == Screen.Ending || CurrentScreen == Screen.Intro || CurrentScreen == Screen.Caught;
        public bool WorldFrozen => CurrentScreen != Screen.Game && !Cinematic;
        public StoryScenes Scenes { get; private set; }
        [Tooltip("Where the head lies on the writing board of the lecture chair when the game begins.")] public Transform introHead;
        [Tooltip("The phone's lock screen with the last message (Prints/Phone_Message).")] public Texture2D phoneMessage;
        public void SetFade(float value) => Fade = value;
        public bool GhostActive => ghost != null && ghost.State != SliceGhost.Mode.Dormant;
        // There is only one of him. The hunter (SliceGhost), the figure of a scare and the figure of a sighting never share a moment, and
        // some time has to pass before he can be somewhere else.
        public bool HeIsShown => horror.ShowsHim || (Sightings != null && Sightings.Active);
        bool ChasePending => Stage == CampaignStage.SurviveOffice || (Stage == CampaignStage.SendHelp && NetworkOnline && !ChaseSurvived);
        float huntedAt = -99, shownAt = -99;
        public float SinceShown => Time.time - shownAt;
        public bool ScareAllowed => !GhostActive && !HeIsShown && !ChasePending && Time.time - huntedAt > 15;
        public bool ReducedFlashing { get; private set; }
        public bool Subtitles { get; private set; } = true;
        public float MasterVolume { get; private set; } = .7f;
        public string Notice { get; private set; }
        public string NoteTitle { get; private set; }
        public string NoteBody { get; private set; }
        public Texture2D NoteImage { get; private set; }
        public GameObject NoteModel { get; private set; }
        [Tooltip("Lock-screen wallpaper of the player's phone (Prints/Phone_Lock).")] public Texture2D phoneWallpaper;
        [Tooltip("The handset the player turns round while there is no signal.")] public GameObject phoneModel;
        public string Subtitle { get; private set; }
        public float Fade { get; private set; }
        public readonly HashSet<string> Inventory = new HashSet<string>();
        public readonly HashSet<string> Collected = new HashSet<string>();
        public readonly HashSet<string> Events = new HashSet<string>();
        // Existing checkpoint ledger persists these flags without changing the save format.
        public bool ResearchNoteRead => Collected.Contains("research_notice");
        public bool ProfessorKeyDiscovered => Collected.Contains("professor_key_discovered") || ProfessorKeyCollected;
        public bool ProfessorKeyCollected => Collected.Contains("office_key") || Inventory.Contains("office_key");
        // Key cabinet outside the office: a three-wheel combination lock (the code is a story clue, never shown in the HUD).
        public KeyCabinet keyCabinet;
        public bool KeyCabinetOpen => Collected.Contains("keybox_open") || ProfessorKeyCollected;  // older saves hold the key without the flag
        public readonly int[] LockDigits = new int[3];
        public string LockFeedback { get; private set; } = "";
        public void OpenKeyLock()
        {
            if (KeyCabinetOpen) return;
            LockFeedback = "ประตูตู้ปิดแน่น ต้องตั้งเลขให้ถูกทั้งสามหลัก";
            audioDirector.PlayUI("lock_wheel"); SetScreen(Screen.Lock);
        }
        public void CycleLockDigit(int wheel, int step) { LockDigits[wheel] = (LockDigits[wheel] + step + 10) % 10; UIChanged?.Invoke(); }
        public bool KeyCodeFits(int a, int b, int c) => codes != null && $"{a}{b}{c}" == codes.Key;
        public bool TryKeyCode(int a, int b, int c)
        {
            if (KeyCabinetOpen || keyCabinet == null) return KeyCabinetOpen;
            LockDigits[0] = a; LockDigits[1] = b; LockDigits[2] = c;
            if (!KeyCodeFits(a, b, c))
            {
                LockFeedback = a == 4 && b == 1 && c == 7 ? "417 เป็นรหัสเก่า มีคนเปลี่ยนมันไปแล้ว" : "ลูกบิดติดสลัก เลขชุดนี้ไม่ถูก"; UIChanged?.Invoke(); return false;
            }
            Collected.Add("keybox_open"); keyCabinet.Open(); audioDirector.PlayDoor(true, keyCabinet.transform.position);
            SetScreen(Screen.Game); Notify("The lock clicks. The cabinet swings open."); SaveCheckpoint();
            if (Events.Add("H12")) horror.Play("H12", OfficeDoorPosition);
            return true;
        }
        public void DiscoverProfessorKey()
        {
            if (CampaignRules.CanFindProfessorKey(ResearchNoteRead, ProfessorKeyCollected) && Collected.Add("professor_key_discovered")) SaveCheckpoint();
        }
        public event Action<CampaignStage> StageChanged;
        public event Action UIChanged;
        static bool resumeOnLoad, startOnLoad;
        float noticeUntil, subtitleUntil;
        bool officePending, finalEncounter;
        float nextEncounterAttempt;
        public bool HelpMessageSent => Stage >= CampaignStage.Escape;
        CampaignRules.MessageGate MessageGate => CampaignRules.HelpMessageGate(Stage, NetworkOnline, ChaseSurvived, GhostActive);
        public string SendDisabledReason => MessageGate switch {
            CampaignRules.MessageGate.Offline => "Restore the server network first.",
            CampaignRules.MessageGate.EscapePending => Objective,
            CampaignRules.MessageGate.GhostNearby => "Wait until the professor has gone.",
            CampaignRules.MessageGate.Sent => "Message already sent.",
            CampaignRules.MessageGate.WrongStage => "Help message is not available at this stage.",
            _ => ""
        };
        public bool CanSendHelp => MessageGate == CampaignRules.MessageGate.Ready;
        int lastInteriorFloor=2;
        CampaignInteractable[] interactables;
        string SavePath => Path.Combine(Application.persistentDataPath,"afterhours-checkpoint-v1.json");
        public bool HasCheckpoint => TryReadSave(out _);
        public string Objective
        {
            get
            {
                switch(Stage)
                {
                    case CampaignStage.FindPhone: return "Pick up your phone on the classroom desk.";
                    case CampaignStage.Explore: return "No signal. Explore the building; check the stairs at the end of the side corridor.";
                    case CampaignStage.ResearchNotice: return "Search the east end of floor 5 for a research notice.";
                    case CampaignStage.OfficeKey: return KeyCabinetOpen ? "Take the office key from the key cabinet." : Collected.Contains("keybox_log") ? $"The cabinet's code: find the professor's three resistors and read their colour bands ({HiddenCodes.Found(Collected)}/3)." : "Open the key cabinet outside the Electrical Department office. Find its code.";
                    case CampaignStage.Records: return "Unlock the large Electrical Department office and inspect the records.";
                    case CampaignStage.SurviveOffice: return "He is coming. Hide under a desk, or slip past him and take the key to floor 3.";
                    case CampaignStage.FloorThree: return "Use the floor 3 key at the stairs. Find the computer department.";
                    case CampaignStage.Network: return Collected.Contains("pin_asked") ? "The network cabinet wants a 3-digit code. The maintenance log in the lab knows where it is." : "Enter the server room and get the network running on the backup power.";
                    case CampaignStage.SendHelp: return ChaseSurvived ? "Open your phone (Q) and send a help message." : finalEncounter ? "Break line of sight. Stay quiet until the professor finishes searching and leaves." : CurrentFloor != 3 ? "Return to the computer department on floor 3." : "Leave the server room and put the phone away.";
                    case CampaignStage.Escape: return "Help is coming. Return to floor 2 and leave through the east exit.";
                    default: return "Reach the outside.";
                }
            }
        }
        void Awake()
        {
            Instance = this;
            ReducedFlashing = PlayerPrefs.GetInt("AH_ReducedFlashing",1) != 0;
            MasterVolume = PlayerPrefs.GetFloat("AH_Volume",.7f);
            Subtitles = PlayerPrefs.GetInt("AH_Subtitles",1) != 0;
            Time.timeScale = 0;
            if(GetComponent<FloorRegistry>()==null)gameObject.AddComponent<FloorRegistry>();
            Scenes = GetComponent<StoryScenes>(); if (Scenes == null) Scenes = gameObject.AddComponent<StoryScenes>();
            if(GetComponent<GhostEncounterDirector>()==null)gameObject.AddComponent<GhostEncounterDirector>();
            Sightings=GetComponent<GhostSightings>(); if(Sightings==null) Sightings=gameObject.AddComponent<GhostSightings>();
        }
        void Start()
        {
            interactables = FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include);
            audioDirector.SetVolume(MasterVolume);
            player.sensitivity=PlayerPrefs.GetFloat("AH_MouseSensitivity",.1f);
            microphone.sensitivity=PlayerPrefs.GetFloat("AH_MicSensitivity",1);
            ghost.EncounterFinished += OnEncounterFinished;
            if (resumeOnLoad) { resumeOnLoad = false; Continue(); }
            else if (startOnLoad) { startOnLoad = false; BeginNew(); }
            else SetScreen(Screen.Title);
        }
        void Update()
        {
            if (Time.unscaledTime > noticeUntil && !string.IsNullOrEmpty(Notice)) { Notice = ""; UIChanged?.Invoke(); }
            if (Time.unscaledTime > subtitleUntil && !string.IsNullOrEmpty(Subtitle)) { Subtitle = ""; UIChanged?.Invoke(); }
            if (GhostActive) huntedAt = Time.time; if (HeIsShown) shownAt = Time.time;
            if (CurrentScreen == Screen.Game && Stage == CampaignStage.SendHelp && NetworkOnline && !ChaseSurvived &&
                CurrentFloor == 3 && !GhostActive && Time.time >= nextEncounterAttempt)
            {
                // The server's only door leads west into the computer lab.
                if (player.transform.position.x < BuildingLayout.ServerWest - .35f ||
                    player.transform.position.z < BuildingLayout.CorridorNorth) StartFinalChase();
            }
            var k = Keyboard.current;
            if (k == null) return;
            if((CurrentScreen==Screen.Phone&&k.qKey.wasPressedThisFrame)||(CurrentScreen==Screen.Inventory&&k.tabKey.wasPressedThisFrame)) { ClosePanel();return; }
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (CurrentScreen == Screen.Game) { audioDirector.PlayUI("ui_press"); SetScreen(Screen.Pause); }
                else if (CurrentScreen != Screen.Title && CurrentScreen != Screen.Dead && !Cinematic && CurrentScreen != Screen.Credits) ClosePanel();
            }
            if (CurrentScreen == Screen.Game)
            {
                if (k.qKey.wasPressedThisFrame && HasItem("phone")) { audioDirector.PlayUI("key_press"); SetScreen(Screen.Phone); }
                if (k.tabKey.wasPressedThisFrame) { audioDirector.PlayUI("ui_press"); SetScreen(Screen.Inventory); }
                if (player.transform.position.y < -8) { ghost.Dormant(); audioDirector.PlayScare(); SetScreen(Screen.Dead); }
            }
            if (k.rKey.wasPressedThisFrame && CurrentScreen == Screen.Dead) RestartCheckpoint();
        }
        public void SetScreen(Screen screen)
        {
            CurrentScreen = screen; Time.timeScale = WorldFrozen ? 0 : 1;
            bool pointer = InputBlocked && !Cinematic; Cursor.lockState = pointer ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = pointer;
            if (audioDirector != null) audioDirector.SetPaused(WorldFrozen&&screen!=Screen.Puzzle);
            UIChanged?.Invoke();
        }
        // Sheets rustle when they are taken up, turned and put back; the key and the resistors do not.
        public bool NoteIsPaper { get; private set; }
        void TakeUp(CampaignDocument d) { NoteIsPaper = d == null || (d.id != "office_key" && !d.id.StartsWith("resistor_")); if (NoteIsPaper) audioDirector.PlayUI("paper"); }
        // The settings open from the title and from the pause menu, and go back to where they were opened.
        public Screen SettingsFrom { get; private set; } = Screen.Title;
        public void OpenSettings() { if (CurrentScreen != Screen.Settings) SettingsFrom = CurrentScreen == Screen.Title ? Screen.Title : Screen.Pause; SetScreen(Screen.Settings); }
        public void ClosePanel()
        {
            bool fromNote = CurrentScreen == Screen.Note; audioDirector.PlayUI(fromNote && NoteIsPaper ? "paper" : CurrentScreen == Screen.Phone ? "key_press" : "ui_back");
            if (CurrentScreen == Screen.Settings) { PlayerPrefs.Save(); SetScreen(SettingsFrom); return; }
            SetScreen(Screen.Game);
            if (officePending) { officePending = false; StartCoroutine(OfficeEncounter()); }
            // Folding the newspaper away is when he is standing right behind you.
            if (fromNote && lastNote == "newspaper_fire" && ScareAllowed && Events.Add("H13")) horror.Play("H13", player.transform.position);
            lastNote = null;
        }
        string lastNote;
        Vector3 OfficeDoorPosition
        {
            get
            {
                foreach (var i in interactables) if (i != null && i.action == CampaignInteractable.Action.Door && i.requiredKey == "office_key") return i.transform.position;
                return keyCabinet.transform.position + Vector3.back * 2.3f;
            }
        }
        // A new game from the menu: the player wakes up first. StartNew alone starts in the classroom at once (the automatic checks use it).
        public void BeginNew() { StartNew(); if (introHead != null) StartCoroutine(WakeUp()); }
        IEnumerator WakeUp()
        {
            SetFade(1); SetScreen(Screen.Intro); yield return Scenes.Intro(introHead, initialSpawn);
            SetScreen(Screen.Game); Caption("", .01f); Notify("It's after midnight. Everyone is gone.");
        }
        public void StartNew()
        {
            Stage = CampaignStage.FindPhone; CurrentFloor = 2; Inventory.Clear(); Collected.Clear(); Events.Clear(); NetworkOnline = ChaseSurvived = false; if (codes != null) codes.Roll(Collected);
            ghost.Dormant(); player.Teleport(initialSpawn.position,initialSpawn.eulerAngles.y); SetScreen(Screen.Game);
            Notify("It's after midnight. Everyone is gone."); SaveCheckpoint();
        }
        public void NewRun() { audioDirector.PlayAcross("ui_start"); startOnLoad = true; Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().path); }
        public void RestartCheckpoint() { audioDirector.PlayAcross("ui_press"); resumeOnLoad = true; Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().path); }
        public void ToTitle() { audioDirector.PlayAcross("ui_back"); resumeOnLoad = startOnLoad = false; Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().path); }
        public void Continue()
        {
            if (!TryReadSave(out var save)) { Notify("No compatible checkpoint found. Start a new game."); SetScreen(Screen.Title); return; }
            Stage = (CampaignStage)save.stage; CurrentFloor = save.floor; NetworkOnline = save.network; ChaseSurvived = save.chaseSurvived;
            lastInteriorFloor=save.floor;
            Inventory.UnionWith(save.items); Collected.UnionWith(save.collected); Events.UnionWith(save.events); if (codes != null) codes.Restore(Collected);
            if (Stage == CampaignStage.SendHelp && !ChaseSurvived) Events.Remove("H10");
            horror.Restore(Events);
            foreach(var item in interactables) item.RestoreCollected(Collected);
            if (keyCabinet != null && KeyCabinetOpen) keyCabinet.SnapOpen();
            if (!NetworkOnline && RecoveryRules.Valid(save.recovery) && save.recovery.stage == 3)
            {
                // The solved configuration is verifiable evidence of completion in an older save.
                if (Stage == CampaignStage.Network)
                {
                    Debug.LogWarning("Restoring completed server configuration and its missing network milestone.", this);
                    NetworkOnline = true;
                    Advance(CampaignStage.SendHelp);
                }
                else save.recovery = null;
            }
            puzzle.Restore(NetworkOnline,save.recovery); ghost.Dormant(); player.Teleport(new Vector3(save.x,save.y,save.z),save.yaw);
            SetScreen(Screen.Game); Notify("Checkpoint restored."); StageChanged?.Invoke(Stage);
        }
        bool TryReadSave(out CampaignSave save)
        {
            save = null;
            try { if (!File.Exists(SavePath) || new FileInfo(SavePath).Length > 65536) return false; save = JsonUtility.FromJson<CampaignSave>(File.ReadAllText(SavePath)); return CampaignRules.SaveValid(save); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return false; }
        }
        public void SaveCheckpoint()
        {
            if (GhostActive || Stage == CampaignStage.SurviveOffice || Stage == CampaignStage.Ending) return;
            Vector3 pos = player.Hidden ? player.HideEntrance : player.transform.position;
            var save = new CampaignSave { stage=(int)Stage, floor=CurrentFloor,x=pos.x,y=pos.y,z=pos.z,yaw=player.transform.eulerAngles.y, items=Copy(Inventory),collected=Copy(Collected),events=Copy(Events),network=NetworkOnline,chaseSurvived=ChaseSurvived };
            if (!CampaignRules.SaveValid(save))
            {
                // Stairs have intermediate heights that cannot be used as safe spawn points.
                // Keep the last safe position while persisting the current story milestone.
                if (Stage < CampaignStage.SendHelp || !TryReadSave(out var previous)) return;
                save.floor = previous.floor;
                save.x = previous.x; save.y = previous.y; save.z = previous.z; save.yaw = previous.yaw;
                if (!CampaignRules.SaveValid(save)) return;
            }
            save.recovery=puzzle.Snapshot();
            try
            {
                string temp = SavePath + ".tmp"; File.WriteAllText(temp,JsonUtility.ToJson(save,true));
                if (File.Exists(SavePath)) File.Replace(temp,SavePath,null); else File.Move(temp,SavePath);
                Notify("Checkpoint saved.",2);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Notify("Checkpoint could not be written. This run can still continue."); }
        }
        static string[] Copy(HashSet<string> set) { var a = new string[set.Count]; set.CopyTo(a); return a; }
        public bool HasItem(string id) { return Inventory.Contains(id); }
        void Advance(CampaignStage next)
        {
            if (next <= Stage) return; Stage = next; StageChanged?.Invoke(Stage); UIChanged?.Invoke();
        }
        public void Notify(string text,float seconds=5) { Notice = text; noticeUntil=Time.unscaledTime+seconds; UIChanged?.Invoke(); }
        public void Caption(string text,float seconds=4) { Subtitle = text; subtitleUntil=Time.unscaledTime+seconds; UIChanged?.Invoke(); }
        public void InspectPhone()
        {
            Inventory.Add("phone"); Collected.Add("phone"); Advance(CampaignStage.Explore);
            // Picking the phone up opens it straight onto its lock screen.
            SetScreen(Screen.Phone); SaveCheckpoint(); audioDirector.PlayUI("key_press");
        }
        public bool Pickup(string id,string name)
        {
            if (id == "office_key" && (!KeyCabinetOpen || !CampaignRules.CanFindProfessorKey(ResearchNoteRead, ProfessorKeyCollected))) return false;
            if (!Inventory.Add(id)) return false; Collected.Add(id); audioDirector.PlayUI("pickup");
            if (id == "office_key") Advance(CampaignStage.Records);
            Notify("Picked up: " + name); SaveCheckpoint(); return true;
        }
        public void ReadNote(string id,CampaignDocument doc)
        {
            if (doc == null) return; TakeUp(doc);
            Collected.Add(id); NoteTitle=doc.title; NoteBody=codes != null ? codes.Fill(doc.id,doc.body) : doc.body; NoteImage=doc.image; NoteModel=doc.model; lastNote=id; SetScreen(Screen.Note);
            if (id == "research_notice")
            {
                Advance(CampaignStage.OfficeKey);
                if(Events.Add("H05")) horror.Play("H05",player.transform.position);
                SaveCheckpoint();
            }
            UIChanged?.Invoke();
        }
        public void OpenJournal(CampaignDocument document)
        {
            if(document==null||!Collected.Contains(document.id)) return; TakeUp(document);
            NoteTitle=document.title;NoteBody=codes != null ? codes.Fill(document.id,document.body) : document.body;NoteImage=document.image;NoteModel=document.model;lastNote=null;SetScreen(Screen.Note);
        }
        public void ReadRecords(CampaignDocument doc)
        {
            if (!HasItem("office_key")) return; TakeUp(doc);
            NoteTitle=doc != null ? doc.title : "แฟ้มรายงานเหตุเพลิงไหม้";
            NoteBody=doc != null ? doc.body : "พยานไม่เคยกลับมาอีกเลย";
            NoteImage=doc != null ? doc.image : null; NoteModel=doc != null ? doc.model : null; lastNote="records";
            if (Stage == CampaignStage.Records)
            {
                Collected.Add("records"); Inventory.Add("floor3_key"); Advance(CampaignStage.SurviveOffice); officePending=true;
                NoteBody += "\n\nมีกุญแจชั้น 3 หนีบไว้กับแฟ้ม";
            }
            SetScreen(Screen.Note);
        }
        IEnumerator OfficeEncounter()
        {
            yield return new WaitForSeconds(2);
            if (Stage != CampaignStage.SurviveOffice) yield break;
            Events.Add("H07"); Caption("[A key turns outside. Heavy footsteps approach.]");
            finalEncounter=false; while (HeIsShown) yield return null;
            if (Stage != CampaignStage.SurviveOffice) yield break;
            while (!ghost.BeginEncounter(officeGhostSpawn.position,officeInspection,officeDeparture,officePatrol))
            {
                Debug.LogWarning("H07 could not bind the ghost to the office approach. Retrying.", this);
                yield return new WaitForSeconds(3);
                if (Stage != CampaignStage.SurviveOffice) yield break;
            }
            audioDirector.PlayAt("door",officeGhostSpawn.position,.95f);
        }
        public void StartFinalChase()
        {
            if (Stage != CampaignStage.SendHelp || !NetworkOnline || ChaseSurvived || GhostActive || HeIsShown || CurrentFloor != 3 || Time.time < nextEncounterAttempt) return;
            nextEncounterAttempt = Time.time + 3; nextSpotted = Time.time + 3;
            if (!ghost.BeginEncounter(chaseSpawn.position,chaseInspection,chaseDeparture,chasePatrol)) return;
            Events.Add("H10"); finalEncounter=true; Caption("[The professor is in the corridor. Run.]");

            // He goes where the player was, then through the lab and the server room, and last into whatever room the player has run to.
            var rooms = RoomSweep.Near(3, player.transform.position, this); var stops = new List<Vector3>();
            foreach (var r in rooms) if (r.id == "computer" || r.id == "server") stops.AddRange(RoomSweep.Inside(r, 3));
            ghost.RouteOnce(stops, () => {
                var r = CurrentFloor == 3 ? RoomSweep.At(3, player.Hidden ? player.HideEntrance : player.transform.position, this) : null;
                return r == null || r.id == "computer" || r.id == "server" ? Array.Empty<Vector3>() : RoomSweep.Inside(r, 3);
            });
            ghost.Investigate(player.transform.position);
            audioDirector.PlayScare("sting",.85f);
        }
        void OnEncounterFinished()
        {
            if(ghost.DynamicPatrol)
            {
                SaveCheckpoint();
                if(player.Hidden && Stage >= CampaignStage.OfficeKey && Mathf.Abs(ghost.transform.position.y-player.HideEntrance.y)<2 && Events.Add("H18")) horror.Play("H18",player.HideEntrance);
                return;
            }
            GetComponent<GhostEncounterDirector>()?.ResetQuiet(Stage == CampaignStage.SurviveOffice);
            if (finalEncounter) { finalEncounter=false; ChaseSurvived=true; Notify("The footsteps have faded. Find a safe place and send the message."); }
            else if (Stage == CampaignStage.SurviveOffice) { Advance(CampaignStage.FloorThree); Notify("The professor has left. Use the floor 3 key at the stairs."); }
            SaveCheckpoint();
        }
        public void OnCaught()
        {
            if (CurrentScreen == Screen.Dead || Cinematic || Stage == CampaignStage.Ending) return;
            ghost.Dormant(); StartCoroutine(Killed());
        }
        IEnumerator Killed() { SetScreen(Screen.Caught); yield return Scenes.Caught(ghost.transform); SetScreen(Screen.Dead); }
        // The moment his eyes find the player: a shriek of its own, so that it is never mistaken for an ordinary scare.
        float nextSpotted;
        public void OnSpotted()
        {
            Caption("[The footsteps stop. He has seen you.]");
            if (Time.time < nextSpotted) return; nextSpotted = Time.time + 7; audioDirector.PlayScare("ghost_spotted", 1, false);
        }
        // A voice from under a desk: he knows which one, and he is coming.
        float nextHeard;
        public void OnHeard(Vector3 from)
        {
            if (Time.time < nextHeard) return; nextHeard = Time.time + 8; Caption("[He heard you. Get out of there.]"); audioDirector.PlayAt("ghost_growl", from + Vector3.up * 1.6f, 1, 60);
        }
        public void Travel(int floor,Transform destination)
        {
            Notify("Use the physical staircase. Apply the campaign overhaul to remove legacy travel markers.");
        }
        public void RegisterFloor(int floor,bool enteredInterior)
        {
            CurrentFloor=floor;
            if(!enteredInterior)return;
            if (floor == 5 && Stage>=CampaignStage.Explore && Stage < CampaignStage.ResearchNotice) Advance(CampaignStage.ResearchNotice);
            if (floor == 3 && Stage == CampaignStage.SurviveOffice)
            {
                // The player ran for it with the key. Unless he is right behind them, the office encounter ends here.
                officePending = false; Events.Add("H07"); Advance(CampaignStage.FloorThree);
                if (ghost.State != SliceGhost.Mode.Chase && ghost.State != SliceGhost.Mode.Detection) { ghost.Dormant(); GetComponent<GhostEncounterDirector>()?.ResetQuiet(true); }
            }
            if (floor == 3 && Stage == CampaignStage.FloorThree) Advance(CampaignStage.Network);
            if(lastInteriorFloor!=floor){lastInteriorFloor=floor;SaveCheckpoint();}
        }
        public void OpenTerminal()
        {
            if (Stage < CampaignStage.Network) { Notify("You need access to the computer department first."); return; }
            SetScreen(Screen.Puzzle);
            if (Events.Add("H09")) horror.Play("H09",player.transform.position);
        }
        public void NetworkRestored()
        {
            NetworkOnline=true; Advance(CampaignStage.SendHelp); Caption("[The network is back. Something moves outside the door.]");
            audioDirector.PlayUI("milestone"); SaveCheckpoint(); UIChanged?.Invoke();
        }
        public void SendHelp()
        {
            if (!CanSendHelp) { Notify(SendDisabledReason); return; }
            Advance(CampaignStage.Escape); SaveCheckpoint(); Notify("Message sent. Reply: We're coming. Meet us outside the east exit.",8); audioDirector.PlayUI("milestone"); UIChanged?.Invoke();
        }
        public void AttemptExit()
        {
            if (Stage != CampaignStage.Escape || GhostActive) { Notify("The exit is secured. You need to contact someone first."); return; }
            StartCoroutine(FalseEscape());
        }
        IEnumerator FalseEscape()
        {
            Advance(CampaignStage.Ending); SetScreen(Screen.Ending); ghost.Dormant();
            SetFade(1); yield return Scenes.Ending();
            Fade=1; Caption("You were never safe.",6);
            yield return new WaitForSeconds(4); SetScreen(Screen.Credits);
        }
        public void SetAccessibility(bool reduced,bool captions) { ReducedFlashing=reduced; Subtitles=captions; PlayerPrefs.SetInt("AH_ReducedFlashing",reduced?1:0); PlayerPrefs.SetInt("AH_Subtitles",captions?1:0); }
        public void SetVolume(float value) { MasterVolume=Mathf.Clamp01(value); PlayerPrefs.SetFloat("AH_Volume",MasterVolume); audioDirector.SetVolume(MasterVolume); }
        public void SetMouseSensitivity(float value) { player.sensitivity=Mathf.Clamp(value,.03f,.3f);PlayerPrefs.SetFloat("AH_MouseSensitivity",player.sensitivity); }
        public void SetMicSensitivity(float value) { microphone.sensitivity=Mathf.Clamp(value,.25f,4);PlayerPrefs.SetFloat("AH_MicSensitivity",microphone.sensitivity); }
        public void Quit() { Application.Quit(); }
        #if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool showQuestDebug;
        void LateUpdate() { if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) showQuestDebug = !showQuestDebug; }
        void OnGUI()
        {
            if (!showQuestDebug || ghost == null || puzzle == null) return;
            GUI.Box(new Rect(12,100,680,185), $"Quest {(int)Stage} / {Stage}\n{Objective}\nGhost {ghost.State}   {ghost.Navigation}\nOffice {(Stage == CampaignStage.SurviveOffice ? (ghost.EnteredOffice ? "inspecting / leaving" : "approaching") : Events.Contains("H07") ? "finished" : "pending")}\nNetworkRestored {NetworkOnline}   ServerPuzzleCompleted {puzzle.Solved}   GhostEscapeCompleted {ChaseSurvived}\nHelpMessageSent {HelpMessageSent}   Button {hud.SendButtonState}\n{SendDisabledReason}");
        }
#endif
        void OnDestroy() { if (ghost != null) ghost.EncounterFinished -= OnEncounterFinished; if (Instance == this) Instance=null; Time.timeScale=1; AudioListener.pause=false; }
    }
}
