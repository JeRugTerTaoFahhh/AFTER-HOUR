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
        void Awake() { if (hinge != null) closed = hinge.localRotation; }
        // The builder assigns hinge after AddComponent, so cache the final rotation at Start.
        NavMeshLinkInstance officeThreshold;
        bool OfficeDoor => action == Action.Door && requiredKey == "office_key";
        void Start()
        {
            if (hinge == null) return;
            closed = hinge.localRotation;
            if (TryGetComponent(out BoxCollider leaf) && TryGetComponent(out NavMeshObstacle obstacle))
            {
                obstacle.center = leaf.center;
                obstacle.size = leaf.size;
            }
        }
        // A narrow opening can lose its last walkable voxel during baking.
        // Connect the two floor polygons only while the open doorway clears the agent capsule.
        float nextCheck;
        void UpdateOfficeThreshold(CampaignDirector game)
        {
            if (!IsOpen || Quaternion.Angle(closed, hinge.localRotation) < 88f)
            {
                if (NavMesh.IsLinkValid(officeThreshold)) NavMesh.RemoveLink(officeThreshold);
                return;
            }
            if (NavMesh.IsLinkValid(officeThreshold) || Time.time < nextCheck || game.ghost == null) return;
            nextCheck = Time.time + .75f;
            var frame = hinge.parent;
            var agent = game.ghost.GetComponent<NavMeshAgent>();
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            var offset = frame.forward * .85f;
            if (!NavMesh.SamplePosition(frame.position - offset, out var a, .55f, filter) ||
                !NavMesh.SamplePosition(frame.position + offset, out var b, .55f, filter) ||
                !NavMesh.Raycast(a.position, b.position, out _, filter)) return;
            var delta = b.position - a.position;
            var bottom = a.position + Vector3.up * (agent.radius + .08f);
            var top = a.position + Vector3.up * (agent.height - agent.radius);
            if (Physics.CapsuleCast(bottom, top, agent.radius, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore)) return;
            officeThreshold = NavMesh.AddLink(new NavMeshLinkData {
                startPosition = a.position, endPosition = b.position, bidirectional = true,
                agentTypeID = agent.agentTypeID, costModifier = -1
            });
        }
        void OnDisable() { if (NavMesh.IsLinkValid(officeThreshold)) NavMesh.RemoveLink(officeThreshold); }
        void Update()
        {
            if (hinge == null) return;
            var game = CampaignDirector.Instance;
            if (game != null && OfficeDoor && game.Stage == CampaignStage.SurviveOffice && MayOpen(game) && !IsOpen) { if (game.ghost != null) PushFrom(game.ghost.transform.position); IsOpen = true; }
            if (game != null && !game.InputBlocked && automaticForGhost && MayOpen(game) && game.GhostActive && Mathf.Abs(game.ghost.transform.position.y - transform.position.y) < 2 && Vector3.Distance(game.ghost.transform.position, transform.position) < 3 && !IsOpen) { PushFrom(game.ghost.transform.position); IsOpen = true; }
            hinge.localRotation = Quaternion.RotateTowards(hinge.localRotation, closed * Quaternion.Euler(0, IsOpen ? openAngle : 0, 0), 110 * Time.deltaTime);
            if (OfficeDoor && game != null) UpdateOfficeThreshold(game);
        }
        public override void Use(SlicePlayer player)
        {
            var game = CampaignDirector.Instance;
            if (game == null || game.InputBlocked || !CanInteract(player)) return;
            // Every locked door answers with the handle: lever down, latch knocking in the strike plate.
            if (permanentlyLocked) { game.Notify("Locked. This room is outside the accessible area."); game.audioDirector.PlayLockedDoor(transform.position); return; }
            if (!string.IsNullOrEmpty(requiredKey) && !game.HasItem(requiredKey)) { game.Notify("Locked. You need the " + requiredKey.Replace('_', ' ') + "."); game.audioDirector.PlayLockedDoor(transform.position); return; }
            if(landingFloor==3&&!CampaignRules.CanEnterFloor(3,game.Stage,game.HasItem("floor3_key"))){game.Notify("Survive the office encounter before unlocking floor 3.");game.audioDirector.PlayLockedDoor(transform.position);return;}
            switch (action)
            {
                case Action.Door:
                    if (IsOpen && Vector3.Distance(transform.position, player.transform.position) < .85f) { game.Notify("Step clear of the doorway before closing it."); return; }
                    if (!IsOpen) PushFrom(player.transform.position);
                    IsOpen = !IsOpen; game.audioDirector.PlayDoor(IsOpen, transform.position); break;
                case Action.Pickup: if (game.Pickup(id, displayName)) { gameObject.SetActive(false); if (document != null) game.OpenJournal(document); } break;  // and look at it
                case Action.Note: game.ReadNote(id, document); break;
                case Action.Phone: game.InspectPhone(); gameObject.SetActive(false); break;
                case Action.Records: game.ReadRecords(document); break;
                case Action.Hide: if (hidePoint != null) player.Hide(hidePoint.position); break;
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
