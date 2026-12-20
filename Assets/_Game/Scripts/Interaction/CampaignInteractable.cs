using UnityEngine;
using UnityEngine.AI;

namespace AfterHours
{
    public class CampaignInteractable : SliceInteractable
    {
        public enum Action { Door, Pickup, Note, Phone, Records, Hide, Travel, Terminal, Exit, KeyBox }
        public Action action;
        public string id, displayName, requiredKey;
        public CampaignDocument document;
        public bool permanentlyLocked, automaticForGhost;
        public int destinationFloor;
        public Transform destination;
        public int landingFloor;
        bool MayOpen(CampaignDirector g)=>!permanentlyLocked&&(string.IsNullOrEmpty(requiredKey)||g.HasItem(requiredKey))&&(landingFloor!=3||CampaignRules.CanEnterFloor(3,g.Stage,g.HasItem("floor3_key")));
        public bool IsOpen { get; private set; }
        public override string Label => "E  " + displayName + (permanentlyLocked ? " [LOCKED]" : "");
        public override bool Small => action == Action.Pickup || action == Action.Note || action == Action.Phone || action == Action.Records || action == Action.KeyBox || action == Action.Terminal;
        public override bool CanInteract(SlicePlayer player)
        {
            var game = CampaignDirector.Instance;
            if (action == Action.KeyBox) return game != null && !game.KeyCabinetOpen;
            return id != "office_key" || (game != null && game.KeyCabinetOpen && CampaignRules.CanFindProfessorKey(game.ResearchNoteRead, game.ProfessorKeyCollected));
        }
        Quaternion closed;
        // Doors are always pushed: the leaf swings away from whoever opens it, so it never swings into the opener's face.
        float openAngle = -105;
        void PushFrom(Vector3 opener)
        {
            if (hinge == null || Quaternion.Angle(closed, hinge.localRotation) > 3f) return;
            // Pick the swing that carries the leaf's centre farther from the opener.
            var leaf = Quaternion.Inverse(hinge.rotation) * (transform.position - hinge.position);
            var parent = hinge.parent != null ? hinge.parent.rotation : Quaternion.identity;
            Vector3 Swung(float angle) { var p = hinge.position + parent * closed * Quaternion.Euler(0, angle, 0) * leaf - opener; p.y = 0; return p; }
            openAngle = Swung(105).sqrMagnitude > Swung(-105).sqrMagnitude ? 105 : -105;
        }
        // Opened by somebody who needs no key (the figure in the floor 5 lobby), and thrown shut by nobody at all.
        public void Swing(bool open, Vector3 from) { if (open) PushFrom(from); IsOpen = open; slamming = false; }
        public void Slam() { IsOpen = false; slamming = true; }
        bool slamming;
        void Awake() { if (hinge != null) closed = hinge.localRotation; }
        // The builder assigns hinge after AddComponent, so cache the final rotation at Start.
        NavMeshLinkInstance threshold;
        bool OfficeDoor => action == Action.Door && requiredKey == "office_key";
        // Every desk and table somebody can crawl under; the professor knows them too.
        public static readonly System.Collections.Generic.List<CampaignInteractable> HidingPlaces = new System.Collections.Generic.List<CampaignInteractable>();
        void OnEnable() { if (action == Action.Hide && !HidingPlaces.Contains(this)) HidingPlaces.Add(this); }
        void Start()
        {
            if (action == Action.Hide && !HidingPlaces.Contains(this)) HidingPlaces.Add(this);   // the builder sets the action after AddComponent
            if (hinge == null) return;
            closed = hinge.localRotation; 
            var shape = GetComponent<BoxCollider>(); centre = new Vector3(transform.position.x, hinge.position.y, transform.position.z);
            normal = shape != null && shape.size.x < shape.size.z ? transform.right : transform.forward;
            if (GhostDoor) ghostDoors.Add(this);
            if (TryGetComponent(out BoxCollider leaf) && TryGetComponent(out NavMeshObstacle obstacle))
            {
                obstacle.center = leaf.center;
                obstacle.size = leaf.size; carve = obstacle;
            }
        }
        // A closed door carves the floor under it, and a narrow opening can lose its last walkable voxel even when the door is open.
        // So every door the professor may open carries a link across its threshold: his path leads through it, and the door opens as he comes.
        float nextCheck;
        void UpdateThreshold(CampaignDirector game)
        {
            if (Time.time < nextCheck || game.ghost == null) return;
            nextCheck = Time.time + .75f;
            if (!MayOpen(game)) { if (NavMesh.IsLinkValid(threshold)) NavMesh.RemoveLink(threshold); return; }
            if (NavMesh.IsLinkValid(threshold)) return;
            var agent = game.ghost.GetComponent<NavMeshAgent>();
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            var offset = normal * 1.25f;   // past the edge of the leaf once it has swung open
            if (!NavMesh.SamplePosition(centre - offset, out var a, .55f, filter) || !NavMesh.SamplePosition(centre + offset, out var b, .55f, filter)) return;
            if (Mathf.Abs(a.position.y - b.position.y) > .2f || Vector3.Dot(a.position - centre, normal) * Vector3.Dot(b.position - centre, normal) >= 0) return;
            threshold = NavMesh.AddLink(new NavMeshLinkData {
                startPosition = a.position, endPosition = b.position, bidirectional = true,
                agentTypeID = agent.agentTypeID, costModifier = -1
            });
        }
        public bool HasThreshold => NavMesh.IsLinkValid(threshold);
        bool GhostDoor => action == Action.Door && automaticForGhost && !permanentlyLocked;
        NavMeshObstacle carve;
        Vector3 centre, normal;   // of the doorway, on the floor
        // Open far enough for him to walk through.
        public bool PassageClear => IsOpen && Quaternion.Angle(closed, hinge.localRotation) > 72f;
        static readonly System.Collections.Generic.List<CampaignInteractable> ghostDoors = new System.Collections.Generic.List<CampaignInteractable>();
        public static CampaignInteractable DoorAt(Vector3 threshold)
        {
            foreach (var d in ghostDoors) { var gap = d.centre - threshold; if (Mathf.Abs(gap.y) < 1.5f && new Vector2(gap.x, gap.z).sqrMagnitude < 1) return d; }
            return null;
        }
        void OnDisable() { if (NavMesh.IsLinkValid(threshold)) NavMesh.RemoveLink(threshold); ghostDoors.Remove(this); HidingPlaces.Remove(this); }
        void Update()
        {
            if (hinge == null) return;
            var game = CampaignDirector.Instance;
            if (game != null && OfficeDoor && game.Stage == CampaignStage.SurviveOffice && MayOpen(game) && !IsOpen) { if (game.ghost != null) PushFrom(game.ghost.transform.position); IsOpen = true; }
            if (game != null && !game.InputBlocked && automaticForGhost && MayOpen(game) && game.GhostActive && Mathf.Abs(game.ghost.transform.position.y - transform.position.y) < 2 && !IsOpen && game.ghost.HeadsThrough(centre))
            { PushFrom(game.ghost.transform.position); IsOpen = true; game.audioDirector.PlayDoor(true, transform.position); }
            hinge.localRotation = Quaternion.RotateTowards(hinge.localRotation, closed * Quaternion.Euler(0, IsOpen ? openAngle : 0, 0), (slamming ? 560 : 110) * Time.deltaTime);
            if (slamming && (IsOpen || Quaternion.Angle(hinge.localRotation, closed) < 1))
            {
                slamming = false; if (!IsOpen && game != null) { game.audioDirector.PlayAt("door_slam", transform.position, 1, 34); game.audioDirector.PlayScare("impact", .4f, false); game.Caption("[A door slams.]"); }
            }
            // Standing open against the front aisle, a carving leaf would cut a classroom in two and he could never reach its far side.
            if (carve != null && carve.enabled == PassageClear) carve.enabled = !PassageClear;
            if (GhostDoor && game != null) UpdateThreshold(game);
        }
        public override void Use(SlicePlayer player)
        {
            var game = CampaignDirector.Instance;
            if (game == null || game.InputBlocked || !CanInteract(player)) return;
            // Every locked door answers with the handle: lever down, latch knocking in the strike plate.
            if (permanentlyLocked) { game.Notify("Locked. This room is outside the accessible area."); game.audioDirector.PlayLockedDoor(transform.position); return; }
            if (!string.IsNullOrEmpty(requiredKey) && !game.HasItem(requiredKey)) { game.Notify("Locked. You need the " + requiredKey.Replace('_', ' ') + "."); game.audioDirector.PlayLockedDoor(transform.position); return; }
            if(landingFloor==3&&!CampaignRules.CanEnterFloor(3,game.Stage,game.HasItem("floor3_key"))){game.Notify("Locked. The key is with the records on floor 5.");game.audioDirector.PlayLockedDoor(transform.position);return;}
            switch (action)
            {
                case Action.Door:
                    if (IsOpen && Vector3.Distance(transform.position, player.transform.position) < .85f) { game.Notify("Step clear of the doorway before closing it."); return; }
                    if (!IsOpen) PushFrom(player.transform.position);
                    IsOpen = !IsOpen; game.audioDirector.PlayDoor(IsOpen, transform.position); if (game.ghost != null) game.ghost.Hear(transform.position, 11); break;
                case Action.Pickup: if (game.Pickup(id, displayName)) { gameObject.SetActive(false); if (document != null) game.OpenJournal(document); } break;  // and look at it
                case Action.Note: game.ReadNote(id, document); break;
                case Action.Phone: game.InspectPhone(); gameObject.SetActive(false); break;
                case Action.Records: game.ReadRecords(document); break;
                case Action.Hide: if (hidePoint != null) player.Hide(hidePoint.position, this); break;
                case Action.Travel: game.Travel(destinationFloor,destination); break;
                case Action.Terminal: game.OpenTerminal(); break;
                case Action.Exit: game.AttemptExit(); break;
                case Action.KeyBox: game.OpenKeyLock(); break;
            }
        }
        public void RestoreCollected(System.Collections.Generic.HashSet<string> collected)
        {
            if ((action == Action.Pickup || action == Action.Phone) && collected.Contains(id)) gameObject.SetActive(false);
        }
    }
}
