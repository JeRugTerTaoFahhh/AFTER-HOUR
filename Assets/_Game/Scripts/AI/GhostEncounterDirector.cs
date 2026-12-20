using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
namespace AfterHours
{
    public class GhostEncounterDirector : MonoBehaviour
    {
        public float minimumQuiet=35;
        public float minimumSpawnDistance=14,maximumSpawnDistance=42;
        public string Status="Waiting for H07",Refusal="";
        // He walks the building from the moment the player has the phone. How long he stays away between two rounds and how long a
        // round lasts, by how far the story has come: the start is light, the way out is not.
        static (float from,float to,float round) Pace(CampaignStage s) =>
            s<CampaignStage.OfficeKey?(45,75,38):s<CampaignStage.FloorThree?(28,52,65):s<CampaignStage.Escape?(20,42,80):(12,24,90);
        float remaining;
        static readonly Vector2[] anchors = {
            new Vector2(-43,2.5f), new Vector2(-8,2.5f), new Vector2(40,2.5f),
            new Vector2(-22.6f,-8), new Vector2(-30,-18), new Vector2(18,2.5f),
            new Vector2(-31,2.5f), new Vector2(-22.6f,-15)
        };
        bool ownEncounter;
        int routeFloor;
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
            var g=CampaignDirector.Instance;if(g==null||g.InputBlocked||g.Stage<CampaignStage.Explore||g.Stage==CampaignStage.SurviveOffice||g.Stage>=CampaignStage.Ending)return;
            if(g.GhostActive)
            {
                if(ownEncounter&&g.ghost.DynamicPatrol&&g.CurrentFloor!=routeFloor&&g.CurrentFloor!=4&&g.ghost.State==SliceGhost.Mode.Patrol)
                { routeFloor=g.CurrentFloor;BuildRoute(routeFloor);g.ghost.RedirectPatrol(Stops(g,routeFloor,g.player.transform.position)); }
                Status=ownEncounter?"Dynamic patrol / "+g.ghost.State:"Scripted encounter";return;
            }
            if(ownEncounter){ResetQuiet();return;}
            if(g.Stage==CampaignStage.SendHelp&&!g.ChaseSurvived)return;
            // Noise calls him sooner.
            remaining-=Time.deltaTime*(g.microphone!=null&&g.microphone.Loud?6:g.player.Noise>.8f?2.2f:1);Status="Quiet / next attempt in "+Mathf.CeilToInt(remaining)+"s";
            if(remaining>0||g.CurrentFloor==4||g.horror.IsEventRunning||(g.Sightings!=null&&g.Sightings.Active))return;
            var registry=GetComponent<FloorRegistry>();if(registry!=null&&registry.OnStairs)return;
            BuildRoute(g.CurrentFloor); int seen=0,off=0,cut=0; bool lost=false;
            foreach(var anchor in anchors)
            {
                Vector3 candidate = new Vector3(anchor.x, BuildingLayout.Y(g.CurrentFloor), anchor.y);
                float d=Vector3.Distance(candidate,g.player.transform.position);
                if(d<minimumSpawnDistance||d>maximumSpawnDistance||!HiddenFromPlayer(g.player.view,candidate)){seen++;continue;}
                if(!NavMesh.SamplePosition(candidate,out var point,.8f,NavMesh.AllAreas)||Mathf.Abs(point.position.y-BuildingLayout.Y(g.CurrentFloor))>.4f){off++;continue;}
                if (!HiddenFromPlayer(g.player.view,point.position)) continue;
                var path=new NavMeshPath();Vector3 target=g.player.Hidden?g.player.HideEntrance:g.player.transform.position;
                
                if (!NavMesh.SamplePosition(target,out var playerNav,2f,NavMesh.AllAreas)||Mathf.Abs(playerNav.position.y-point.position.y)>.4f) {lost=true;break;}
                if (!NavMesh.CalculatePath(point.position, playerNav.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) {cut++;continue;}
                // Patrol the nearest gallery junction, without tracking the player through walls.
                route[1].position = new Vector3(Mathf.Clamp(playerNav.position.x,-45,45),point.position.y,2.5f);
                if(g.ghost.BeginEncounter(point.position,route[1],route[0],route))
                {g.ghost.Route(Stops(g,g.CurrentFloor,playerNav.position));g.ghost.DynamicPatrol=true;g.ghost.dynamicDuration=Pace(g.Stage).round;ownEncounter=true;g.audioDirector.PlayAt("door",point.position,.4f,45);routeFloor=g.CurrentFloor;Status="Dynamic patrol started";return;}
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
