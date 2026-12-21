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
        public enum Screen { Title, Game, Pause, Note, Phone, Inventory, Puzzle, Dead, Ending, Credits, Lock, Intro, Caught, Settings, Controls, Display }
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
        public float MasterVolume { get; private set; } = .7f;
        // Only for real faults (a save that cannot be written): the game itself tells nothing in words while it is played (the owner's wish).
        public string Warning { get; private set; }
        public string NoteTitle { get; private set; }
        public string NoteBody { get; private set; }
        public Texture2D NoteImage { get; private set; }
        public GameObject NoteModel { get; private set; }
        [Tooltip("Lock-screen wallpaper of the player's phone (Prints/Phone_Lock).")] public Texture2D phoneWallpaper;
        [Tooltip("The handset the player turns round while there is no signal.")] public GameObject phoneModel;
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
            LockFeedback = Lang.T("ประตูตู้ปิดแน่น ต้องตั้งเลขให้ถูกทั้งสามหลัก", "The door is shut tight. All three digits must be right.");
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
                LockFeedback = a == 4 && b == 1 && c == 7 ? Lang.T("417 เป็นรหัสเก่า มีคนเปลี่ยนมันไปแล้ว", "417 is the old code. Somebody has changed it.") : Lang.T("ลูกบิดติดสลัก เลขชุดนี้ไม่ถูก", "The knob catches on the latch. That is not the number."); UIChanged?.Invoke(); return false;
            }
            Collected.Add("keybox_open"); keyCabinet.Open(); audioDirector.PlayDoor(true, keyCabinet.transform.position);
            SetScreen(Screen.Game); SaveCheckpoint();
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
        float warningUntil;
        bool officePending, finalEncounter;
        float nextEncounterAttempt;
        public bool HelpMessageSent => Stage >= CampaignStage.Escape;
        CampaignRules.MessageGate MessageGate => CampaignRules.HelpMessageGate(Stage, NetworkOnline, ChaseSurvived, GhostActive);
        public string SendDisabledReason => CanSendHelp ? "" : MessageGate.ToString();   // for the checks and the F8 panel
        public bool CanSendHelp => MessageGate == CampaignRules.MessageGate.Ready;
        int lastInteriorFloor=2;
        CampaignInteractable[] interactables;
        string SavePath => Path.Combine(Application.persistentDataPath,"afterhours-checkpoint-v1.json");
        public bool HasCheckpoint => TryReadSave(out _);
        // What the page behind the Tab key says: what to do, never where or how (the owner's wish).
        public string Task => Stage switch
        {
            CampaignStage.FindPhone => Lang.T("หาโทรศัพท์", "Find the phone"),
            CampaignStage.Explore => Lang.T("หาทางออก", "Find a way out"),
            CampaignStage.ResearchNotice => Lang.T("หาทางติดต่อคนข้างนอก", "Find a way to reach someone outside"),
            CampaignStage.OfficeKey => Lang.T("หากุญแจห้องภาควิชา", "Find the key to the department office"),
            CampaignStage.Records => Lang.T("ค้นห้องภาควิชา", "Search the department office"),
            CampaignStage.SurviveOffice => Lang.T("หนีให้พ้นเขา", "Get away from him"),
            CampaignStage.FloorThree => Lang.T("ไปห้องเครือข่าย", "Get to the network room"),
            CampaignStage.Network => Lang.T("ซ่อมเครื่อง server", "Repair the server"),
            CampaignStage.SendHelp => ChaseSurvived ? Lang.T("ขอความช่วยเหลือ", "Call for help") : Lang.T("หนีให้พ้นเขา", "Get away from him"),
            _ => Lang.T("ออกไปจากตึกนี้", "Leave the building")
        };
        void Awake()
        {
            Instance = this;
            ReducedFlashing = PlayerPrefs.GetInt("AH_ReducedFlashing",1) != 0;
            MasterVolume = PlayerPrefs.GetFloat("AH_Volume",.7f);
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
            if (Time.unscaledTime > warningUntil && !string.IsNullOrEmpty(Warning)) { Warning = ""; UIChanged?.Invoke(); }
            if (GhostActive) huntedAt = Time.time; if (HeIsShown) shownAt = Time.time;
            if (CurrentScreen == Screen.Game && Stage == CampaignStage.SendHelp && NetworkOnline && !ChaseSurvived &&
                CurrentFloor == 3 && !GhostActive && Time.time >= nextEncounterAttempt)
            {
                // The server's only door leads west into the computer lab.
                if (player.transform.position.x < BuildingLayout.ServerWest - .35f ||
                    player.transform.position.z < BuildingLayout.CorridorNorth) StartFinalChase();
            }
            var k = Keyboard.current;
            if (k == null || Keys.Listening) return;
            if((CurrentScreen==Screen.Phone&&Keys.Pressed(Act.Phone))||(CurrentScreen==Screen.Inventory&&Keys.Pressed(Act.Tasks))) { ClosePanel();return; }
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (CurrentScreen == Screen.Game) { audioDirector.PlayUI("ui_press"); SetScreen(Screen.Pause); }
                else if (CurrentScreen != Screen.Title && CurrentScreen != Screen.Dead && !Cinematic && CurrentScreen != Screen.Credits) ClosePanel();
            }
            if (CurrentScreen == Screen.Game)
            {
                if (Keys.Pressed(Act.Phone) && HasItem("phone")) { audioDirector.PlayUI("key_press"); SetScreen(Screen.Phone); }
                else if (Keys.Pressed(Act.Tasks)) { audioDirector.PlayUI("ui_press"); SetScreen(Screen.Inventory); }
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
        public bool InSettings => CurrentScreen == Screen.Settings || CurrentScreen == Screen.Controls || CurrentScreen == Screen.Display;
        public void OpenControls() => SetScreen(Screen.Controls);
        public void OpenDisplay() => SetScreen(Screen.Display);
        public void SetLanguage(bool english) { Lang.English = english; UIChanged?.Invoke(); }
        public void OpenSettings() { if (!InSettings) SettingsFrom = CurrentScreen == Screen.Title ? Screen.Title : Screen.Pause; SetScreen(Screen.Settings); }
        public void ClosePanel()
        {
            bool fromNote = CurrentScreen == Screen.Note; audioDirector.PlayUI(fromNote && NoteIsPaper ? "paper" : CurrentScreen == Screen.Phone ? "key_press" : "ui_back");
            if (CurrentScreen == Screen.Controls || CurrentScreen == Screen.Display) { PlayerPrefs.Save(); SetScreen(Screen.Settings); return; }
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
            SetScreen(Screen.Game);
        }
        public void StartNew()
        {
            Stage = CampaignStage.FindPhone; CurrentFloor = 2; Inventory.Clear(); Collected.Clear(); Events.Clear(); NetworkOnline = ChaseSurvived = false; if (codes != null) codes.Roll(Collected);
            ghost.Dormant(); player.Teleport(initialSpawn.position,initialSpawn.eulerAngles.y); SetScreen(Screen.Game);
            SaveCheckpoint();
        }
        public void NewRun() { audioDirector.PlayAcross("ui_start"); startOnLoad = true; Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().path); }
        public void RestartCheckpoint() { audioDirector.PlayAcross("ui_press"); resumeOnLoad = true; Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().path); }
        public void ToTitle() { audioDirector.PlayAcross("ui_back"); resumeOnLoad = startOnLoad = false; Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().path); }
        public void Continue()
        {
            if (!TryReadSave(out var save)) { Warn(Lang.T("ไม่พบจุดบันทึกที่ใช้ได้ เริ่มเกมใหม่ได้เลย", "No checkpoint that can be used. Start a new game.")); SetScreen(Screen.Title); return; }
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
            SetScreen(Screen.Game); StageChanged?.Invoke(Stage);
        }
        bool TryReadSave(out CampaignSave save)
        {
            save = null;
            try { if (!File.Exists(SavePath) || new FileInfo(SavePath).Length > 65536) return false; save = JsonUtility.FromJson<CampaignSave>(File.ReadAllText(SavePath)); return CampaignRules.SaveValid(save); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return false; }
        }
        public static bool KeepSave;   // the checks that jump about in the story: the player's save is not theirs to write
        public void SaveCheckpoint()
        {
            if (KeepSave || GhostActive || Stage == CampaignStage.SurviveOffice || Stage == CampaignStage.Ending) return;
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
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Warn(Lang.T("บันทึกเกมไม่สำเร็จ แต่ยังเล่นต่อได้", "The game could not be saved. You can still play on.")); }
        }
        static string[] Copy(HashSet<string> set) { var a = new string[set.Count]; set.CopyTo(a); return a; }
        public bool HasItem(string id) { return Inventory.Contains(id); }
        void Advance(CampaignStage next)
        {
            if (next <= Stage) return; Stage = next; StageChanged?.Invoke(Stage); UIChanged?.Invoke();
        }
        public void Warn(string text,float seconds=5) { Warning = text; warningUntil=Time.unscaledTime+seconds; UIChanged?.Invoke(); }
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
            SaveCheckpoint(); return true;
        }
        public void ReadNote(string id,CampaignDocument doc)
        {
            if (doc == null) return; TakeUp(doc);
            Collected.Add(id); NoteTitle=doc.Title; NoteBody=codes != null ? codes.Fill(doc.id,doc.Body) : doc.Body; NoteImage=doc.image; NoteModel=doc.model; lastNote=id; SetScreen(Screen.Note);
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
            NoteTitle=document.Title;NoteBody=codes != null ? codes.Fill(document.id,document.Body) : document.Body;NoteImage=document.image;NoteModel=document.model;lastNote=null;SetScreen(Screen.Note);
        }
        public void ReadRecords(CampaignDocument doc)
        {
            if (!HasItem("office_key")) return; TakeUp(doc);
            NoteTitle=doc != null ? doc.Title : Lang.T("แฟ้มรายงานเหตุเพลิงไหม้", "The fire report");
            NoteBody=doc != null ? doc.Body : "";
            NoteImage=doc != null ? doc.image : null; NoteModel=doc != null ? doc.model : null; lastNote="records";
            if (Stage == CampaignStage.Records)
            {
                Collected.Add("records"); Inventory.Add("floor3_key"); Advance(CampaignStage.SurviveOffice); officePending=true;
                NoteBody += "\n\n" + Lang.T("มีกุญแจชั้น 3 หนีบไว้กับแฟ้ม", "The key to floor 3 is clipped to the file.");
            }
            SetScreen(Screen.Note);
        }
        IEnumerator OfficeEncounter()
        {
            yield return new WaitForSeconds(2);
            if (Stage != CampaignStage.SurviveOffice) yield break;
            Events.Add("H07");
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
            Events.Add("H10"); finalEncounter=true;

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
            if (finalEncounter) { finalEncounter=false; ChaseSurvived=true; }
            else if (Stage == CampaignStage.SurviveOffice) { Advance(CampaignStage.FloorThree); }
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
            if (Time.time < nextSpotted) return; nextSpotted = Time.time + 7; audioDirector.PlayScare("ghost_spotted", 1, false);
        }
        // A voice from under a desk: he knows which one, and he is coming.
        float nextHeard;
        public void OnHeard(Vector3 from)
        {
            if (Time.time < nextHeard) return; nextHeard = Time.time + 8; audioDirector.PlayAt("ghost_growl", from + Vector3.up * 1.6f, 1, 60);
        }
        public void Travel(int floor,Transform destination)
        {
            Debug.LogWarning("Travel markers are gone: use the staircase.", this);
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
            if (Stage < CampaignStage.Network) return;
            SetScreen(Screen.Puzzle);
            if (Events.Add("H09")) horror.Play("H09",player.transform.position);
        }
        public void NetworkRestored()
        {
            NetworkOnline=true; Advance(CampaignStage.SendHelp);
            audioDirector.PlayUI("milestone"); SaveCheckpoint(); UIChanged?.Invoke();
        }
        public void SendHelp()
        {
            if (!CanSendHelp) return;
            Advance(CampaignStage.Escape); SaveCheckpoint(); audioDirector.PlayUI("milestone"); UIChanged?.Invoke();
        }
        public void AttemptExit()
        {
            // Once the message is sent the door opens, wherever he is: a door that stays shut without a word looks broken.
            if (Stage != CampaignStage.Escape) { audioDirector.PlayLockedDoor(player.view.transform.position + player.view.transform.forward); return; }
            StartCoroutine(FalseEscape());
        }
        IEnumerator FalseEscape()
        {
            Advance(CampaignStage.Ending); SetScreen(Screen.Ending); ghost.Dormant();
            SetFade(1); yield return Scenes.Ending();
            Fade=1;
            yield return new WaitForSeconds(4); SetScreen(Screen.Credits);
        }
        public void SetReducedFlashing(bool reduced) { ReducedFlashing=reduced; PlayerPrefs.SetInt("AH_ReducedFlashing",reduced?1:0); }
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
            GUI.Box(new Rect(12,100,680,185), $"Quest {(int)Stage} / {Stage}\n{Task}\nGhost {ghost.State}   {ghost.Navigation}\nOffice {(Stage == CampaignStage.SurviveOffice ? (ghost.EnteredOffice ? "inspecting / leaving" : "approaching") : Events.Contains("H07") ? "finished" : "pending")}\nNetworkRestored {NetworkOnline}   ServerPuzzleCompleted {puzzle.Solved}   GhostEscapeCompleted {ChaseSurvived}\nHelpMessageSent {HelpMessageSent}   Button {hud.SendButtonState}\n{SendDisabledReason}");
        }
#endif
        void OnDestroy() { if (ghost != null) ghost.EncounterFinished -= OnEncounterFinished; if (Instance == this) Instance=null; Time.timeScale=1; AudioListener.pause=false; }
    }
}
