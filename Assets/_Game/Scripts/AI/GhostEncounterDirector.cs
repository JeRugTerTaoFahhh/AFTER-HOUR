using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
namespace AfterHours
{
    public class GhostEncounterDirector : MonoBehaviour
    {
        public float minimumInterval=90,maximumInterval=180,minimumQuiet=40,patrolDuration=65;
        public float minimumSpawnDistance=14,maximumSpawnDistance=42;
        public string Status="Waiting for H07";
        [SerializeField, Min(1)] float maximumCooldown = 180;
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
        public void ResetQuiet(bool firstPatrol = false)
        {
            float cap = Mathf.Max(minimumQuiet, maximumCooldown);
            float earliest = Mathf.Clamp(minimumInterval, minimumQuiet, cap);
            remaining = firstPatrol ? minimumQuiet : Random.Range(earliest, Mathf.Clamp(maximumInterval, earliest, cap));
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
            var g=CampaignDirector.Instance;if(g==null||g.InputBlocked||g.Stage<CampaignStage.FloorThree||g.Stage>=CampaignStage.Ending)return;
            if(g.GhostActive)
            {
                if(ownEncounter&&g.ghost.DynamicPatrol&&g.CurrentFloor!=routeFloor&&g.CurrentFloor!=4&&g.ghost.State==SliceGhost.Mode.Patrol)
                { routeFloor=g.CurrentFloor;BuildRoute(routeFloor);g.ghost.RedirectPatrol(route); }
                Status=ownEncounter?"Dynamic patrol / "+g.ghost.State:"Scripted encounter";return;
            }
            if(ownEncounter){ResetQuiet();return;}
            if(g.Stage==CampaignStage.SendHelp&&!g.ChaseSurvived)return;
            remaining-=Time.deltaTime;Status="Quiet / next attempt in "+Mathf.CeilToInt(remaining)+"s";
            if(remaining>0||g.CurrentFloor==4)return;
            var registry=GetComponent<FloorRegistry>();if(registry!=null&&registry.OnStairs)return;
            BuildRoute(g.CurrentFloor);
            foreach(var anchor in anchors)
            {
                Vector3 candidate = new Vector3(anchor.x, BuildingLayout.Y(g.CurrentFloor), anchor.y);
                float d=Vector3.Distance(candidate,g.player.transform.position);
                if(d<minimumSpawnDistance||d>maximumSpawnDistance||!HiddenFromPlayer(g.player.view,candidate))continue;
                if(!NavMesh.SamplePosition(candidate,out var point,.8f,NavMesh.AllAreas)||Mathf.Abs(point.position.y-BuildingLayout.Y(g.CurrentFloor))>.4f)continue;
                if (!HiddenFromPlayer(g.player.view,point.position)) continue;
                var path=new NavMeshPath();Vector3 target=g.player.Hidden?g.player.HideEntrance:g.player.transform.position;
                
                if (!NavMesh.SamplePosition(target,out var playerNav,.8f,NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(point.position, playerNav.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                // Patrol the nearest gallery junction, without tracking the player through walls.
                route[1].position = new Vector3(Mathf.Clamp(playerNav.position.x,-45,45),point.position.y,2.5f);
                if(g.ghost.BeginEncounter(point.position,route[1],route[0],route))
                {g.ghost.DynamicPatrol=true;g.ghost.dynamicDuration=patrolDuration;ownEncounter=true;routeFloor=g.CurrentFloor;Status="Dynamic patrol started";return;}
            }
            remaining=3;Status="No unseen reachable spawn; retry deferred";
        }
        void BuildRoute(int floor)
        {
            float y=BuildingLayout.Y(floor);route[0].position=new Vector3(-43,y,2.5f);route[1].position=new Vector3(-8,y,2.5f);route[2].position=new Vector3(40,y,2.5f);
        }
    }
}
