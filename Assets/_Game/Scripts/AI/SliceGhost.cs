using System;
using UnityEngine;
using UnityEngine.AI;
namespace AfterHours
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class SliceGhost : MonoBehaviour
    {
        public enum Mode { Dormant, Patrol, Detection, Chase, Search, Depart }
        public Mode State { get; private set; }
        public Transform[] patrolPoints;
        public Transform officePoint, departurePoint;
        public float visionRange=12, fieldOfView=90, detectionDelay=1.5f, searchDuration=8, patrolSpeed=1.5f, chaseSpeed=5.5f;
        public event Action EncounterFinished;
        public bool DynamicPatrol;
        public float dynamicDuration=65;
        public Vector3 LastKnownPlayerPosition=>lastKnown;
        float activeTime, nextPathCheck, lastWarning;
        Vector3 requested, goal, previousPosition, encounterSpawn;
        int blockedChecks;
        bool hasGoal;
        public bool EnteredOffice => enteredOffice;
        public string Navigation => $"Destination {requested:F2}   On NavMesh {agent.isOnNavMesh}\nPath {(agent.isOnNavMesh ? agent.pathStatus.ToString() : "unavailable")}   Distance {(agent.isOnNavMesh ? agent.remainingDistance : float.PositiveInfinity):F2}";
        bool OfficeEncounter => CampaignDirector.Instance != null && CampaignDirector.Instance.Stage == CampaignStage.SurviveOffice;
        NavMeshAgent agent;
        SlicePlayer player;
        float timer, searchWait, lostSight, hearingCooldown;
        Vector3 lastKnown;
        bool sawHide, enteredOffice;
        int patrol, looks;
        float pause;
        readonly System.Collections.Generic.List<Vector3> stops = new System.Collections.Generic.List<Vector3>();
        // A route walked once from end to end (the last chase); lastStops is asked for more just before he gives up and leaves.
        bool once; Func<System.Collections.Generic.IEnumerable<Vector3>> lastStops;
        Renderer[] visuals;
        void Awake() { agent=GetComponent<NavMeshAgent>(); visuals=GetComponentsInChildren<Renderer>(); State=Mode.Dormant; }
        void Start() { if(CampaignDirector.Instance!=null) Dormant(); }
        public void Begin() { if(SliceSession.Instance!=null) BeginEncounter(transform.position,officePoint,departurePoint,patrolPoints); }
        public bool BeginEncounter(Vector3 spawn,Transform inspection,Transform departure,Transform[] route)
        {
            player=SliceSession.Instance!=null?SliceSession.Instance.player:null;
            if(player==null||inspection==null||departure==null) return false;
            officePoint=inspection; departurePoint=departure; patrolPoints=route??Array.Empty<Transform>();
            if(!NavMesh.SamplePosition(spawn,out var hit,1.5f,agent.areaMask)) { CampaignDirector.Instance?.Notify("Ghost spawn has no navigation surface. Rebuild the scene NavMesh."); return false; }
            if (!agent.Warp(hit.position) || !agent.isOnNavMesh) return false; agent.isStopped=false; agent.speed=patrolSpeed;
            stops.Clear(); foreach(var p in patrolPoints) if(p!=null) stops.Add(p.position);
            once=false; lastStops=null; pause=0; looks=0;
            DynamicPatrol=false;activeTime=0; encounterSpawn=hit.position; blockedChecks=0;
            sawHide=enteredOffice=false; patrol=0; lostSight=hearingCooldown=0;
            foreach(var r in visuals) r.enabled=true;
            Change(Mode.Patrol); Destination(officePoint.position); return true;
        }
        public void Dormant()
        {
            Change(Mode.Dormant);
            if(agent!=null&&agent.isOnNavMesh) { agent.isStopped=true; agent.ResetPath(); }
            if(CampaignDirector.Instance!=null&&visuals!=null) foreach(var r in visuals) r.enabled=false;
        }
        bool Frozen=>player==null||player.ControlsBlocked||(SliceSession.Instance!=null&&SliceSession.Instance.Finished);
        public bool SeesPlayer()
        {
            if(player==null||Mathf.Abs(player.transform.position.y-transform.position.y)>2.5f) return false;
            Vector3 eye=transform.position+Vector3.up*1.65f, offset=player.view.transform.position-eye;
            if(offset.magnitude>visionRange||Vector3.Angle(transform.forward,offset)>fieldOfView*.5f) return false;
            if(Physics.Raycast(eye,offset.normalized,out var hit,offset.magnitude+.05f,~0,QueryTriggerInteraction.Ignore)) return hit.collider.GetComponentInParent<SlicePlayer>()==player;
            return true;
        }
        public void ObserveHiding() { if(State!=Mode.Dormant) sawHide=SeesPlayer(); }
        void Change(Mode mode) { State=mode; timer=searchWait=pause=0; looks=0; }
        void Destination(Vector3 position)
        {
            requested = position;
            hasGoal = (NavMesh.SamplePosition(position, out var point, 1.25f, agent.areaMask) || NavMesh.SamplePosition(position, out point, 2.5f, agent.areaMask)) &&
                      agent.isOnNavMesh && agent.SetDestination(point.position);
            goal = hasGoal ? point.position : position;
        }
        void RetryBlockedRoute()
        {
            if (Time.time < nextPathCheck || agent.pathPending || State == Mode.Detection) return;
            nextPathCheck = Time.time + 1.5f;
            bool stalled = Vector3.Distance(previousPosition, transform.position) < .1f;
            previousPosition = transform.position;
            if (Arrived || (hasGoal && agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete && !stalled))
            { blockedChecks = 0; return; }
            // Still walking, only the far end is out of reach for now (a door on the way has not swung open yet): ask again, do not give up.
            if (!stalled) { Destination(requested); return; }
            blockedChecks++;
            if (Time.time >= lastWarning)
            {
                Debug.LogWarning($"Ghost {State} retrying route from {transform.position} to {requested}. {Navigation}", this);
                lastWarning = Time.time + 8;
            }
            // An optional patrol marker can be obstructed by furniture. Resume inspection
            // at its verified entry point; departure still requires physical arrival.
            if (OfficeEncounter && enteredOffice && State == Mode.Patrol && timer >= 8)
            { Change(Mode.Depart); Destination(departurePoint.position); }
            else if (State == Mode.Depart && blockedChecks >= 3 &&
                     Vector3.Distance(transform.position, encounterSpawn) > 2f)
            {
                // The original approach is also a legitimate, outside-room exit.
                var path = new NavMeshPath();
                if (agent.CalculatePath(encounterSpawn, path) && path.status == NavMeshPathStatus.PathComplete)
                    Destination(encounterSpawn);
                else Destination(requested);
            }
            else if ((DynamicPatrol || once) && State == Mode.Patrol && blockedChecks >= 3) { blockedChecks = 0; NextStop(); }
            else Destination(requested);
            if (blockedChecks == 10 && OfficeEncounter)
                CampaignDirector.Instance.Notify("The professor's route is obstructed. Pause, return to the title and continue from the checkpoint.", 8);
        }
        public void Investigate(Vector3 position) { if(State==Mode.Dormant) return; lastKnown=position; Change(Mode.Search); Destination(position); }
        public void Route(System.Collections.Generic.IEnumerable<Vector3> points) { stops.Clear(); stops.AddRange(points); patrol=0; }
        public void RouteOnce(System.Collections.Generic.IEnumerable<Vector3> points, Func<System.Collections.Generic.IEnumerable<Vector3>> more) { Route(points); once=true; lastStops=more; }
        public void RedirectPatrol(System.Collections.Generic.IEnumerable<Vector3> points) { Route(points); pause=0; if(stops.Count>0) NextStop(); }
        void NextStop()
        {
            if(once&&patrol>=stops.Count&&lastStops!=null) { stops.AddRange(lastStops()); lastStops=null; }
            if(stops.Count==0||(once?patrol>=stops.Count:DynamicPatrol&&activeTime>=dynamicDuration)) { Change(Mode.Depart); Destination(departurePoint.position); return; }
            Destination(stops[patrol++%stops.Count]);
        }
        // Another spot a few steps from where he lost the trail, so he searches the room instead of standing in its doorway.
        bool LookAround()
        {
            var path=new NavMeshPath();
            for(int i=0;i<10;i++)
            {
                var at=lastKnown+Quaternion.Euler(0,UnityEngine.Random.Range(0f,360f),0)*Vector3.forward*UnityEngine.Random.Range(2.5f,5f);
                if(!NavMesh.SamplePosition(at,out var hit,.6f,agent.areaMask)||Mathf.Abs(hit.position.y-transform.position.y)>.4f) continue;
                if(!agent.CalculatePath(hit.position,path)||path.status!=NavMeshPathStatus.PathComplete||RoomSweep.Length(path)>9) continue;
                Destination(hit.position); return true;
            }
            return false;
        }
        // The doorway his path goes through next. Closed doors carve the floor, so every door he may open carries a link across its threshold.
        bool Doorway(out Vector3 at)
        {
            var link=agent.isOnOffMeshLink?agent.currentOffMeshLinkData:agent.nextOffMeshLinkData;
            at=link.valid?(link.startPos+link.endPos)*.5f:Vector3.zero; return link.valid;
        }
        public bool HeadsThrough(Vector3 door)
        {
            if(State==Mode.Dormant||agent==null||!agent.isOnNavMesh||!Doorway(out var at)) return false;
            at.y=door.y; return Vector3.Distance(at,door)<1f&&Vector3.Distance(transform.position,at)<(State==Mode.Chase?5.5f:3.2f);
        }
        bool DoorStillShut()
        {
            if(!Doorway(out var at)) return false;
            var door=CampaignInteractable.DoorAt(at); var gap=at-transform.position; gap.y=0;
            return door!=null&&!door.PassageClear&&gap.magnitude<1.45f;
        }
        bool Arrived => hasGoal && !agent.pathPending &&
            Vector3.Distance(transform.position, goal) <= agent.stoppingDistance + .35f &&
            (!agent.hasPath || agent.pathStatus == NavMeshPathStatus.PathComplete);
        void Capture() { if(CampaignDirector.Instance!=null) CampaignDirector.Instance.OnCaught(); else SliceSession.Instance.Catch(); }
        void Update()
        {
            if(agent==null || State==Mode.Dormant) return;
            if (!agent.isOnNavMesh)
            {
                if (Time.time >= lastWarning)
                {
                    Debug.LogWarning($"Ghost {State} has lost its NavMesh at {transform.position}. Pending destination {requested}.", this);
                    lastWarning = Time.time + 8;
                    // Rebind in place only when navigation has returned directly under the agent.
                    var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                    if (NavMesh.SamplePosition(transform.position, out _, .12f, filter))
                    {
                        agent.enabled = false;
                        agent.enabled = true;
                        if (agent.isOnNavMesh) Destination(requested);
                    }
                }
                return;
            }
            if(Frozen) { agent.isStopped=true; return; }
            agent.isStopped=State==Mode.Detection||DoorStillShut(); timer+=Time.deltaTime; hearingCooldown-=Time.deltaTime;
            activeTime+=Time.deltaTime;
            RetryBlockedRoute();
            if(!player.Hidden) sawHide=false;
            float distance=Vector3.Distance(transform.position,player.transform.position);
            bool visible=(!player.Hidden||sawHide)&&SeesPlayer();
            bool mic=SliceSession.Instance.microphone!=null&&SliceSession.Instance.microphone.Loud;
            bool heard=Mathf.Abs(transform.position.y-player.transform.position.y)<2&&distance<(player.Noise>.8f?10:4)&&(player.Noise>.1f||mic);
            if(heard&&Physics.Linecast(transform.position+Vector3.up,player.view.transform.position,out var obstruction,~0,QueryTriggerInteraction.Ignore)&&obstruction.collider.GetComponentInParent<SlicePlayer>()==null) heard=distance<2.5f;
            if(visible)
            {
                lastKnown=player.Hidden?player.HideEntrance:player.transform.position; lostSight=0;
                if(State!=Mode.Detection&&State!=Mode.Chase) { Change(Mode.Detection); agent.isStopped=true; CampaignDirector.Instance?.Caption("[The footsteps stop. He has seen you.]"); }
            }
            else lostSight+=Time.deltaTime;
            if(State==Mode.Detection)
            {
                if(visible)
                {
                    Vector3 look=player.transform.position-transform.position; look.y=0;
                    if(look.sqrMagnitude>.01f) transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(look),180*Time.deltaTime);
                    if(timer>=detectionDelay) { Change(Mode.Chase); agent.isStopped=false; agent.speed=chaseSpeed; Destination(lastKnown); }
                }
                else { agent.isStopped=false; agent.speed=patrolSpeed; Change(Mode.Search); Destination(lastKnown); }
                return;
            }
            if(State==Mode.Chase)
            {
                if(heard) lastKnown=player.Hidden?player.HideEntrance:player.transform.position;
                Destination(lastKnown);
                if(distance<1.25f&&(visible||(player.Hidden&&sawHide&&Arrived))) { Capture(); return; }
                if(!visible&&lostSight>1.25f) { agent.speed=patrolSpeed; Change(Mode.Search); Destination(lastKnown); }
                return;
            }
            if(heard&&hearingCooldown<=0)
            {
                lastKnown=player.Hidden?player.HideEntrance:player.transform.position;
                if(player.Hidden) sawHide=true;
                Change(Mode.Search); Destination(lastKnown); hearingCooldown=.6f;
            }
            if(State==Mode.Search)
            {
                if(sawHide&&player.Hidden&&distance<4.5f&&Arrived) { Capture(); return; }
                // Only standing still counts as searching: the walk to the place does not use the time up.
                if(Arrived || blockedChecks >= 3) searchWait+=Time.deltaTime;
                if(looks<3 && searchWait>=searchDuration*.2f) { looks++; searchWait=0; LookAround(); }
                else if(searchWait>=searchDuration*.4f)
                {
                    bool resumeOffice = OfficeEncounter && !enteredOffice;
                    bool resumeRoaming = DynamicPatrol && activeTime < dynamicDuration && stops.Count > 0;
                    if(resumeOffice) { Change(Mode.Patrol); Destination(officePoint.position); }
                    else if(resumeRoaming || once) { Change(Mode.Patrol); NextStop(); }
                    else { Change(Mode.Depart); Destination(departurePoint.position); }
                }
            }
            else if(State==Mode.Patrol)
            {
                if(Arrived)
                {
                    if(!enteredOffice) { enteredOffice=true; timer=0; }
                    // At every stop he stands for a moment and turns his head over the room.
                    pause+=Time.deltaTime;
                    if((DynamicPatrol||once)&&pause<2.6f) { transform.Rotate(0,Mathf.Cos(pause*2.4f)*62*Time.deltaTime,0); return; }
                    pause=0;
                    if(once) NextStop();
                    else if(DynamicPatrol?activeTime>=dynamicDuration:timer>=8) { Change(Mode.Depart); Destination(departurePoint.position); }
                    else if(stops.Count>0) NextStop();
                }
            }
            else if(State==Mode.Depart && (Arrived || (!OfficeEncounter&&timer>5&&distance>15&&GhostEncounterDirector.HiddenFromPlayer(player.view,transform.position))))
            {
                if(DynamicPatrol&&stops.Count>0&&!GhostEncounterDirector.HiddenFromPlayer(player.view,transform.position)) { Change(Mode.Patrol); NextStop(); return; }
                if(SliceSession.Instance!=null) SliceSession.Instance.EncounterComplete=true;
                Dormant(); EncounterFinished?.Invoke();
            }
        }
    }
}
