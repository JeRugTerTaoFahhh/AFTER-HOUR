using UnityEngine;
namespace AfterHours
{
    public class FloorRegistry : MonoBehaviour
    {
        public int CurrentPlayerFloor=2,CurrentGhostFloor=5;
        public bool OnStairs;
        public SliceGhost.Mode CurrentGhostState;
        public Vector3 LastKnownPlayerPosition;
        public static int At(Vector3 p,int previous,out bool stairs,out bool interior)
        {
            stairs=p.x<-33.8f&&p.x>-42&&p.z>-25&&p.z<-16;
            interior=false;
            foreach(int f in new[]{2,3,4,5})
            {
                float y=BuildingLayout.Y(f);
                if(Mathf.Abs(p.y-y)>.3f)continue;
                bool landing=p.x>-41&&p.x<-33.5f&&p.z>-19.5f&&p.z<-16.4f;
                bool hall=f!=4&&((p.x>-51&&p.x<51&&p.z>=0&&p.z<13)||(p.x>-27.8f&&p.x<-17.4f&&p.z>-16.5f&&p.z<0)||(p.x>-34&&p.x<BuildingLayout.OfficeEastF5+1&&p.z>BuildingLayout.OfficeSouthF5-1&&p.z<-16.4f));
                if(landing||hall){interior=hall;return f;}
            }
            return previous;
        }
        void Update()
        {
            var g=CampaignDirector.Instance;if(g==null||g.Stage==CampaignStage.Ending)return;
            CurrentPlayerFloor=At(g.player.transform.position,CurrentPlayerFloor,out OnStairs,out bool inside);
            g.RegisterFloor(CurrentPlayerFloor,inside);
            CurrentGhostFloor=At(g.ghost.transform.position,CurrentGhostFloor,out _,out _);
            CurrentGhostState=g.ghost.State;LastKnownPlayerPosition=g.ghost.LastKnownPlayerPosition;
        }
    }
}
