using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
namespace AfterHours
{
    public class GhostEncounterDirector : MonoBehaviour
    {
        public float minimumQuiet=35;
        // He always begins far from the player, on the same floor. The nearer distance only when the floor has no better place.
        public float farSpawnDistance=26,nearestSpawnDistance=17,farthestSpawnDistance=62;
        public const float AfterScare=20;   // quiet seconds between a scare with his figure and the hunter
        public string Status="Waiting for floor 5",Refusal="";
        // Floor 2 at the start belongs to the player (the owner's wish): he hunts only once they have been up on floor 5, and from then on
        // everywhere. How long he stays away between two rounds and how long a
        // round lasts without a trace of the player, by how far the story has come.
        static (float from,float to,float round) Pace(CampaignStage s) =>
            s<CampaignStage.OfficeKey?(45,75,50):s<CampaignStage.FloorThree?(28,52,70):s<CampaignStage.Escape?(20,42,80):(12,24,90);
        float remaining;
        static readonly Vector2[] anchors = {
            new Vector2(-43,2.5f), new Vector2(-8,2.5f), new Vector2(40,2.5f),
            new Vector2(-22.6f,-8), new Vector2(-30,-18), new Vector2(18,2.5f),
            new Vector2(-31,2.5f), new Vector2(-22.6f,-15), new Vector2(5,2.5f), new Vector2(29,2.5f)
        };
        bool ownEncounter;
        int routeFloor;
        // Somebody shouted: he comes soon, and straight to the place.
        float shouting,calledUntil=-1,otherFloor;
        public float SpawnedAt { get; private set; }   // metres from the player, the last time
        Transform[] route;
        void Start(){remaining=minimumQuiet;route=new Transform[3];for(int i=0;i<3;i++){route[i]=new GameObject("Dynamic patrol "+i).transform;route[i].SetParent(transform,false);}}
        // Something loud happened: he comes that much sooner.
        public void Attract(float seconds) { remaining=Mathf.Max(3,remaining-seconds); }
        public void ResetQuiet(bool firstPatrol = false)
        {
            var pace=Pace(CampaignDirector.Instance!=null?CampaignDirector.Instance.Stage:CampaignStage.Explore); remaining = firstPatrol ? minimumQuiet : Random.Range(pace.from,pace.to);
            ownEncounter = false;
        }
        public static bool HiddenFromPlayer(Camera camera,Vector3 point)
        {
            Vector3 eye=point+Vector3.up*1.6f;


            // A wall must conceal the whole silhouette. Test head, shoulders and lower body.
            Vector3 side = camera.transform.right * .3f;
            foreach (var sample in new[] { eye, point + Vector3.up + side, point + Vector3.up - side, point + Vector3.up * .25f })
            {
                var screen = camera.WorldToViewportPoint(sample);
                if (screen.z <= 0 || screen.x < -.1f || screen.x > 1.1f || screen.y < -.1f || screen.y > 1.1f) continue;
                if (!Physics.Linecast(camera.transform.position, sample, ~0, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }
        void Update()
        {
            var g=CampaignDirector.Instance;if(g==null||g.InputBlocked||g.Stage<CampaignStage.ResearchNotice||g.Stage==CampaignStage.SurviveOffice||g.Stage>=CampaignStage.Ending)return;
            var ear=g.microphone; bool shout=ear!=null&&ear.Loud&&ear.Strength>=(g.player.Hidden?.5f:.6f);
            shouting=shout?shouting+Time.deltaTime:Mathf.Max(0,shouting-Time.deltaTime*.5f);
            if(g.GhostActive)
            {
                // The player has left the floor and he was not after them: he does not follow on the stairs, he turns up on the new floor later.
                otherFloor=ownEncounter&&g.CurrentFloor!=routeFloor&&g.CurrentFloor!=4&&(g.ghost.State==SliceGhost.Mode.Patrol||g.ghost.State==SliceGhost.Mode.Depart)?otherFloor+Time.deltaTime:0;
                if(otherFloor>4&&HiddenFromPlayer(g.player.view,g.ghost.transform.position)) { otherFloor=0; g.ghost.Vanish(); ResetQuiet(); remaining=Random.Range(10f,20f); return; }
                Status=ownEncounter?"Dynamic patrol / "+g.ghost.State:"Scripted encounter";return;
            }
            if(ownEncounter){ResetQuiet();return;}
            if(g.Stage==CampaignStage.SendHelp&&!g.ChaseSurvived)return;
            // Noise calls him sooner, a shout at once.
            if(shouting>.35f) { calledUntil=Time.time+25; remaining=Mathf.Min(remaining,2.5f); }
            bool called=Time.time<calledUntil;
            remaining-=Time.deltaTime*(g.microphone!=null&&g.microphone.Loud?6:g.player.Noise>.8f?2.2f:1);Status="Quiet / next attempt in "+Mathf.CeilToInt(remaining)+"s";
            if(remaining>0||g.CurrentFloor==4||g.horror.IsEventRunning||g.HeIsShown||g.SinceShown<(called?6:AfterScare))return;
            var registry=GetComponent<FloorRegistry>();if(registry!=null&&registry.OnStairs)return;
            BuildRoute(g.CurrentFloor); int seen=0,off=0,cut=0; bool lost=false;
            // In no fixed order, or he would come out of the same corner every time.
            var order=new List<Vector2>(anchors); for(int i=order.Count-1;i>0;i--) { int j=Random.Range(0,i+1); (order[i],order[j])=(order[j],order[i]); }
            foreach(float nearest in new[]{farSpawnDistance,nearestSpawnDistance}) foreach(var anchor in order)
            {
                if(lost) break;
                Vector3 candidate = new Vector3(anchor.x, BuildingLayout.Y(g.CurrentFloor), anchor.y);
                float d=Vector3.Distance(candidate,g.player.transform.position);
                if(d<nearest||d>farthestSpawnDistance||!HiddenFromPlayer(g.player.view,candidate)){seen++;continue;}
                if(!NavMesh.SamplePosition(candidate,out var point,.8f,NavMesh.AllAreas)||Mathf.Abs(point.position.y-BuildingLayout.Y(g.CurrentFloor))>.4f){off++;continue;}
                if (!HiddenFromPlayer(g.player.view,point.position)) continue;
                var path=new NavMeshPath();Vector3 target=g.player.Hidden?g.player.HideEntrance:g.player.transform.position;
                
                if (!NavMesh.SamplePosition(target,out var playerNav,2f,NavMesh.AllAreas)||Mathf.Abs(playerNav.position.y-point.position.y)>.4f) {lost=true;break;}
                if (!NavMesh.CalculatePath(point.position, playerNav.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) {cut++;continue;}
                // Patrol the nearest gallery junction, without tracking the player through walls.
                route[1].position = new Vector3(Mathf.Clamp(playerNav.position.x,-45,45),point.position.y,2.5f);
                if(g.ghost.BeginEncounter(point.position,route[1],route[0],route))
                {g.ghost.Route(Stops(g,g.CurrentFloor,playerNav.position));g.ghost.DynamicPatrol=true;g.ghost.dynamicDuration=Pace(g.Stage).round;ownEncounter=true;SpawnedAt=d;if(called) { calledUntil=-1; g.ghost.Summon(target); }g.audioDirector.PlayAt("door",point.position,.4f,45);routeFloor=g.CurrentFloor;Status="Dynamic patrol started";return;}
            }
            remaining=3;Refusal=$"no spawn: {seen} in view or range, {off} off the mesh, {cut} cut off{(lost?", player off the mesh":"")} at {(g.player.Hidden?g.player.HideEntrance:g.player.transform.position):F1}";Status=Refusal;
        }
        // Through the rooms nearest the player, one after another: to the middle of each, to its far end, and out again.
        public static List<Vector3> Stops(CampaignDirector game,int floor,Vector3 near)
        {
            var stops=new List<Vector3>(); var rooms=RoomSweep.Near(floor,near,game);
            for(int i=0;i<rooms.Count&&i<3;i++) stops.AddRange(RoomSweep.Inside(rooms[i],floor));
            if(stops.Count==0) foreach(float x in new[]{-43f,-8f,40f}) stops.Add(new Vector3(x,BuildingLayout.Y(floor),2.5f));
            return stops;
        }
        void BuildRoute(int floor)
        {
            float y=BuildingLayout.Y(floor);route[0].position=new Vector3(-43,y,2.5f);route[1].position=new Vector3(-8,y,2.5f);route[2].position=new Vector3(40,y,2.5f);
        }
    }
}
