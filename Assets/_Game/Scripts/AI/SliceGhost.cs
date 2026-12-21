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
        public float visionRange=12, fieldOfView=100, detectionDelay=.8f, searchDuration=8, patrolSpeed=1.5f, chaseSpeed=5.6f;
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
        // ---- what he knows
        // Awareness: how sure he is that what he half sees is a person. Far away, crouched or without a torch it fills slowly.
        public float Awareness { get; private set; }
        // Hot: he has just lost a player he was running after. Only then does he pull people out from under desks he merely suspects.
        public bool Hot => Time.time<hotUntil;
        float hotUntil=-1, hunting, stare;
        CampaignInteractable checking; Vector3 checkFrom; float bending=-1;
        readonly System.Collections.Generic.List<CampaignInteractable> suspects=new System.Collections.Generic.List<CampaignInteractable>();
        // Places the player has used before: he learns where this one likes to hide.
        readonly System.Collections.Generic.Dictionary<CampaignInteractable,int> habits=new System.Collections.Generic.Dictionary<CampaignInteractable,int>();
        SliceInteractable lastHide; ProfessorMotion motion;
        // Seconds without a sign of the player. A patrol that has found nothing for dynamicDuration is over: he is gone as soon as nobody
        // can see it happen, and GhostEncounterDirector lets him come back somewhere else.
        public float Unnoticed { get; private set; }
        public bool KnowsTheDesk => sawHide;
        public CampaignInteractable Checking => checking;
        void Awake() { agent=GetComponent<NavMeshAgent>(); visuals=GetComponentsInChildren<Renderer>(); State=Mode.Dormant; }
        void Start() { Stand(); if(CampaignDirector.Instance!=null) Dormant(); }
        // In the built game he is loaded before the floors he walks on, and then has no legs until he is switched off and on. In the Editor this never happens.
        void Stand() { if(agent==null||agent.isOnNavMesh) return; agent.enabled=false; agent.enabled=true; }
        public void Begin() { if(SliceSession.Instance!=null) BeginEncounter(transform.position,officePoint,departurePoint,patrolPoints); }
        public bool BeginEncounter(Vector3 spawn,Transform inspection,Transform departure,Transform[] route)
        {
            player=SliceSession.Instance!=null?SliceSession.Instance.player:null;
            if(player==null||inspection==null||departure==null) return false;
            officePoint=inspection; departurePoint=departure; patrolPoints=route??Array.Empty<Transform>();
            if(!NavMesh.SamplePosition(spawn,out var hit,1.5f,agent.areaMask)) { Debug.LogWarning("Ghost spawn has no navigation surface. Rebuild the scene NavMesh.", this); return false; }
            if(!agent.isOnNavMesh) { transform.position=hit.position; Stand(); }
            if (!agent.Warp(hit.position) || !agent.isOnNavMesh) return false; agent.isStopped=false; agent.speed=patrolSpeed;
            stops.Clear(); foreach(var p in patrolPoints) if(p!=null) stops.Add(p.position);
            once=false; lastStops=null; pause=0; looks=0;
            DynamicPatrol=false;activeTime=0; encounterSpawn=hit.position; blockedChecks=0;
            sawHide=enteredOffice=false; patrol=0; lostSight=hearingCooldown=0; Awareness=Unnoticed=0; hotUntil=-1; StopChecking();
            foreach(var r in visuals) r.enabled=true;
            Change(Mode.Patrol); Destination(officePoint.position); return true;
        }
        public void Dormant()
        {
            Change(Mode.Dormant); StopChecking(); Awareness=0; hotUntil=-1;
            if(agent!=null&&agent.isOnNavMesh) { agent.isStopped=true; agent.ResetPath(); }
            if(CampaignDirector.Instance!=null&&visuals!=null) foreach(var r in visuals) r.enabled=false;
        }
        // Not there any more. Only where the player cannot see it.
        public void Vanish()
        {
            if(SliceSession.Instance!=null) SliceSession.Instance.EncounterComplete=true;
            Dormant(); EncounterFinished?.Invoke();
        }
        // Called by a shout from somewhere on this floor: he does not wander, he goes there.
        public void Summon(Vector3 at) { if(player.Hidden) Betrayed(); else Investigate(at); }
        // The player's voice came from under a desk. He goes straight to it, fast, and pulls them out; only leaving the desk helps now.
        void Betrayed()
        {
            sawHide=true; hotUntil=Time.time+25; lastKnown=player.HideEntrance;
            if(State==Mode.Detection||State==Mode.Chase||(State==Mode.Search&&requested==lastKnown)) return;
            StopChecking(); stare=0; Change(Mode.Search); Destination(lastKnown); agent.speed=3.4f; if(CampaignDirector.Instance!=null) CampaignDirector.Instance.OnHeard(transform.position);
        }
        bool Frozen=>player==null||player.ControlsBlocked||(SliceSession.Instance!=null&&SliceSession.Instance.Finished);
        public bool SeesPlayer()
        {
            if(player==null||Mathf.Abs(player.transform.position.y-transform.position.y)>2.5f) return false;
            Vector3 eye=transform.position+Vector3.up*1.65f, offset=player.view.transform.position-eye;
            // A torch gives its owner away from much farther off; somebody crouching in the dark is hard to make out. Right beside him
            // it hardly matters which way he is facing.
            float range=visionRange*(player.Lit?1.5f:player.Crouched?.6f:1), angle=offset.magnitude<1.7f?220:fieldOfView;
            if(offset.magnitude>range||Vector3.Angle(transform.forward,offset)>angle*.5f) return false;
            if(Physics.Raycast(eye,offset.normalized,out var hit,offset.magnitude+.05f,~0,QueryTriggerInteraction.Ignore)) return hit.collider.GetComponentInParent<SlicePlayer>()==player;
            return true;
        }
        public void ObserveHiding() { if(State!=Mode.Dormant) sawHide=SeesPlayer()&&(State==Mode.Chase||State==Mode.Detection||Awareness>.35f); }
        // A noise somewhere in the building. Walls halve how far it carries (a voice gets through better), and he only knows roughly where
        // it came from.
        public bool Hear(Vector3 at,float range,float throughWalls=.5f)
        {
            if(State==Mode.Dormant||State==Mode.Detection||player==null||Mathf.Abs(at.y-transform.position.y)>2.4f) return false;
            float d=Vector3.Distance(transform.position,at); if(d>range) return false;
            bool walls=Physics.Linecast(transform.position+Vector3.up*1.5f,at+Vector3.up*.6f,out var hit,~0,QueryTriggerInteraction.Ignore)&&Vector3.Distance(hit.point,at)>1.6f;
            if(walls&&d>range*throughWalls) return false;
            if(State==Mode.Chase) { if(lostSight>0) lastKnown=at; return true; }
            if(hearingCooldown>0) return true; hearingCooldown=.6f;
            var off=UnityEngine.Random.insideUnitSphere*(walls?Mathf.Min(2.2f,d*.16f):0); off.y=0; lastKnown=at+off; StopChecking(); Change(Mode.Search); Destination(lastKnown); return true;
        }
        void Change(Mode mode) { if(mode!=State&&(mode==Mode.Detection||mode==Mode.Chase||mode==Mode.Dormant||mode==Mode.Depart)) StopChecking(); State=mode; timer=searchWait=pause=0; looks=0; if(agent!=null) agent.speed=mode==Mode.Chase?chaseSpeed*.82f:mode==Mode.Search?(Hot?2.7f:1.9f):patrolSpeed; }
        void StopChecking() { suspects.Clear(); checking=null; if(bending>=0&&motion!=null) motion.Act(null); bending=-1; }
        // The desks he will look under, nearest the trail first. Favourites of the player come before the others.
        void Suspect(Vector3 around,int count,float radius)
        {
            suspects.Clear(); var all=new System.Collections.Generic.List<CampaignInteractable>();
            foreach(var h in CampaignInteractable.HidingPlaces) if(h!=null&&Mathf.Abs(h.transform.position.y-transform.position.y)<1.5f&&Vector3.Distance(h.transform.position,around)<radius) all.Add(h);
            float Rank(CampaignInteractable h) => Vector3.Distance(h.transform.position,around)-(habits.TryGetValue(h,out int n)?Mathf.Min(n,3)*1.5f:0);
            all.Sort((a,b)=>Rank(a).CompareTo(Rank(b))); for(int i=0;i<all.Count&&suspects.Count<count;i++) if(Hot||all[i]!=player.HidingIn) suspects.Add(all[i]);
        }
        static bool Beside(CampaignInteractable desk,Vector3 from,int mask,out Vector3 at)
        {
            at=default; float best=float.MaxValue; var path=new NavMeshPath(); var t=desk.transform;
            foreach(var side in new[]{t.forward,-t.forward,t.right,-t.right})
                if(NavMesh.SamplePosition(t.position+side*1.15f,out var hit,.55f,mask)&&Mathf.Abs(hit.position.y-t.position.y)<.4f&&NavMesh.CalculatePath(from,hit.position,mask,path)&&path.status==NavMeshPathStatus.PathComplete&&RoomSweep.Length(path)<best) { best=RoomSweep.Length(path); at=hit.position; }
            return best<14;
        }
        // Goes to the next desk on his list, bends down and looks. True while he is busy with it.
        bool LookUnder()
        {
            if(bending>=0)
            {
                bending+=Time.deltaTime; agent.isStopped=true; var to=checking.transform.position-transform.position; to.y=0;
                if(to.sqrMagnitude>.01f) transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(to),200*Time.deltaTime);
                if(bending>.95f&&player.Hidden&&player.HidingIn==checking) { Capture(); return true; }
                if(bending>2.3f) { bending=-1; checking=null; agent.isStopped=false; if(motion!=null) motion.Act(null); }
                return true;
            }
            if(checking==null)
            {
                while(suspects.Count>0&&checking==null) { var next=suspects[0]; suspects.RemoveAt(0); if(next!=null&&Beside(next,transform.position,agent.areaMask,out checkFrom)) checking=next; }
                if(checking==null) return false; Destination(checkFrom); return true;
            }
            if(Arrived||blockedChecks>=3) { bending=0; blockedChecks=0; if(motion==null) motion=GetComponent<ProfessorMotion>(); if(motion!=null) motion.Act("Peer"); }
            return true;
        }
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
                CampaignDirector.Instance.Warn(Lang.T("เกมติดขัด กด Esc กลับหน้าแรก แล้วเล่นต่อจากจุดบันทึก", "Something is stuck. Press Esc, go back to the title and continue from the checkpoint."), 8);
        }
        public void Investigate(Vector3 position) { if(State==Mode.Dormant) return; StopChecking(); lastKnown=position; Change(Mode.Search); Destination(position); }
        public void Route(System.Collections.Generic.IEnumerable<Vector3> points) { stops.Clear(); stops.AddRange(points); patrol=0; }
        public void RouteOnce(System.Collections.Generic.IEnumerable<Vector3> points, Func<System.Collections.Generic.IEnumerable<Vector3>> more) { Route(points); once=true; lastStops=more; }
        public void RedirectPatrol(System.Collections.Generic.IEnumerable<Vector3> points) { Route(points); pause=0; if(stops.Count>0) NextStop(); }
        void NextStop()
        {
            if(once&&patrol>=stops.Count&&lastStops!=null) { stops.AddRange(lastStops()); lastStops=null; }
            if(stops.Count==0||(once?patrol>=stops.Count:DynamicPatrol&&Unnoticed>=dynamicDuration)) { Change(Mode.Depart); Destination(departurePoint.position); return; }
            // Never wanders at the far end of the floor for long: something always draws him back towards the player, though not to them.
            if(DynamicPatrol&&!once&&activeTime>12&&player!=null&&Vector3.Distance(transform.position,player.transform.position)>20&&UnityEngine.Random.value<.6f)
            {
                var near=player.Hidden?player.HideEntrance:player.transform.position; float way=Mathf.Sign(transform.position.x-near.x);
                var drawn=near.z<-1?new Vector3(-22.6f,near.y,Mathf.Clamp(near.z+6,-18,1.8f)):new Vector3(Mathf.Clamp(near.x+way*7,-46,46),near.y,2.3f);
                if(Mathf.Abs(near.y-transform.position.y)<1) { Destination(drawn); return; }
            }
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
            activeTime+=Time.deltaTime; Unnoticed+=Time.deltaTime;
            RetryBlockedRoute();
            if(!player.Hidden) { sawHide=false; lastHide=null; }
            else if(player.HidingIn!=lastHide) { lastHide=player.HidingIn; if(lastHide is CampaignInteractable used) habits[used]=habits.TryGetValue(used,out int n)?n+1:1; }
            float distance=Vector3.Distance(transform.position,player.transform.position);
            bool visible=(!player.Hidden||sawHide)&&SeesPlayer();
            // What he hears. Footsteps carry a few metres, running carries across half a floor, and a voice as far as it is loud.
            var ear=SliceSession.Instance.microphone; bool voice=ear!=null&&ear.Loud; float carry=player.Noise>.8f?13:player.Noise>.1f?4.5f:0; if(voice) carry=Mathf.Max(carry,Mathf.Lerp(8,60,ear.Strength));
            bool heard=carry>0&&(State==Mode.Detection||Hear(player.Hidden?player.HideEntrance:player.transform.position,carry,voice?.7f:.5f));
            if(heard) Unnoticed=Mathf.Min(Unnoticed,dynamicDuration*.5f);
            // Somebody who speaks under a desk near him, or shouts there from anywhere he can hear it, tells him which desk.
            if(heard&&voice&&player.Hidden&&(distance<9||ear.Strength>=.5f)) Betrayed();
            if(visible)
            {
                lastKnown=player.Hidden?player.HideEntrance:player.transform.position; lostSight=0;
                Awareness=Mathf.Min(1,Awareness+Time.deltaTime*Mathf.Lerp(5,1.1f,Mathf.InverseLerp(3,14,distance))*(player.Crouched?.6f:1));
                if(State!=Mode.Detection&&State!=Mode.Chase)
                {
                    if(Awareness>=1) { Change(Mode.Detection); agent.isStopped=true; if(CampaignDirector.Instance!=null) CampaignDirector.Instance.OnSpotted(); }
                    else
                    {
                        // Not sure yet: he stops and turns towards it. A player who gets out of sight now is only looked for.
                        agent.isStopped=true; stare=1.4f; if(bending>=0) { bending=-1; checking=null; if(motion!=null) motion.Act(null); }
                        var to=player.transform.position-transform.position; to.y=0; if(to.sqrMagnitude>.01f) transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(to),120*Time.deltaTime); return;
                    }
                }
            }
            else { lostSight+=Time.deltaTime; Awareness=Mathf.Max(0,Awareness-Time.deltaTime*.3f); }
            if(stare>0&&State!=Mode.Detection&&State!=Mode.Chase) { stare-=Time.deltaTime; if(stare>0) { agent.isStopped=true; return; } Investigate(lastKnown); return; }
            stare=0;
            if(State==Mode.Detection||State==Mode.Chase) Unnoticed=0;
            else if(DynamicPatrol&&Unnoticed>=dynamicDuration&&!sawHide&&bending<0)
            {
                // The time is up and he has found nobody.
                if(distance>10&&GhostEncounterDirector.HiddenFromPlayer(player.view,transform.position)) { Vanish(); return; }
                if(State!=Mode.Depart) { Change(Mode.Depart); Destination(departurePoint.position); }
            }
            // From the far end of the floor he comes at a longer stride.
            if(State==Mode.Patrol&&DynamicPatrol) agent.speed=distance>20?2.2f:patrolSpeed;
            if(State==Mode.Detection)
            {
                if(visible)
                {
                    Vector3 look=player.transform.position-transform.position; look.y=0;
                    if(look.sqrMagnitude>.01f) transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(look),260*Time.deltaTime);
                    if(timer>=detectionDelay) { Change(Mode.Chase); hunting=0; agent.isStopped=false; Destination(lastKnown); }
                }
                else if(lostSight>.35f) { Change(Mode.Chase); hunting=0; agent.isStopped=false; Destination(lastKnown); }   // a step behind a corner does not save anybody
                return;
            }
            if(State==Mode.Chase)
            {
                // He gathers speed; a player who keeps turning corners can stay ahead for a while.
                hunting+=Time.deltaTime; agent.speed=Mathf.Lerp(chaseSpeed*.82f,chaseSpeed,hunting/5);
                if(lostSight<1.1f&&!player.Hidden) lastKnown=player.transform.position;   // he still hears which way they went
                // Runs to where they will be, not to where they are.
                Destination(visible&&!player.Hidden?lastKnown+Vector3.ClampMagnitude(player.Velocity,5)*Mathf.Clamp(distance/9,0,.7f):lastKnown);
                if(distance<1.25f&&(visible||(player.Hidden&&sawHide&&lostSight>.2f))) { Capture(); return; }
                if(player.Hidden&&sawHide&&Vector3.Distance(transform.position,player.HideEntrance)<1.5f) { Capture(); return; }
                if(!visible&&lostSight>1.6f&&(Arrived||lostSight>6||blockedChecks>=3))
                {
                    // The trail ends here. He looks under the desks nearest to it, one after another.
                    hotUntil=Time.time+26; Unnoticed=dynamicDuration*.45f; Change(Mode.Search); Destination(lastKnown); Suspect(lastKnown,3,7.5f);
                }
                return;
            }
            if(State==Mode.Search)
            {
                if(sawHide&&player.Hidden&&Vector3.Distance(transform.position,player.HideEntrance)<(Arrived?2.9f:1.7f)) { Capture(); return; }
                if((checking!=null||suspects.Count>0)&&(checking!=null||Arrived||blockedChecks>=3)&&LookUnder()) return;
                // Only standing still counts as searching: the walk to the place does not use the time up.
                if(Arrived || blockedChecks >= 3) searchWait+=Time.deltaTime;
                if(looks<3 && searchWait>=searchDuration*.2f) { looks++; searchWait=0; if(looks==1&&!OfficeEncounter) Suspect(lastKnown,Hot?2:1,6); if(suspects.Count==0) LookAround(); }
                else if(searchWait>=searchDuration*.4f)
                {
                    bool resumeOffice = OfficeEncounter && !enteredOffice;
                    bool resumeRoaming = DynamicPatrol && Unnoticed < dynamicDuration && stops.Count > 0;
                    if(resumeOffice) { Change(Mode.Patrol); Destination(officePoint.position); }
                    else if(resumeRoaming || once) { Change(Mode.Patrol); NextStop(); }
                    else { Change(Mode.Depart); Destination(departurePoint.position); }
                }
            }
            else if(State==Mode.Patrol)
            {
                if(checking!=null||suspects.Count>0) { if(LookUnder()) return; NextStop(); return; }
                if(Arrived)
                {
                    if(!enteredOffice) { enteredOffice=true; timer=0; }
                    // At every stop he stands for a moment and turns his head over the room.
                    pause+=Time.deltaTime;
                    if((DynamicPatrol||once)&&pause<2.6f&&checking==null) { transform.Rotate(0,Mathf.Cos(pause*2.4f)*62*Time.deltaTime,0); return; }
                    // Where this player has hidden again and again he no longer walks past.
                    if(DynamicPatrol) foreach(var h in habits) if(h.Value>=3&&h.Key!=null&&Vector3.Distance(h.Key.transform.position,transform.position)<6) suspects.Add(h.Key);
                    pause=0;
                    if(once) NextStop();
                    else if(DynamicPatrol?Unnoticed>=dynamicDuration:timer>=8) { Change(Mode.Depart); Destination(departurePoint.position); }
                    else if(stops.Count>0) NextStop();
                }
            }
            else if(State==Mode.Depart && (Arrived || (!OfficeEncounter&&timer>5&&distance>15&&GhostEncounterDirector.HiddenFromPlayer(player.view,transform.position))))
            {
                if(DynamicPatrol&&stops.Count>0&&!GhostEncounterDirector.HiddenFromPlayer(player.view,transform.position)) { Unnoticed=dynamicDuration*.7f; Change(Mode.Patrol); NextStop(); return; }   // being watched: another few steps first
                Vanish();
            }
        }
    }
}
