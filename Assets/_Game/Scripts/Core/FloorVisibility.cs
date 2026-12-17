using UnityEngine;
namespace AfterHours
{
    // Keep collision/navigation loaded, but render only the floor the player occupies.
    public class FloorVisibility : MonoBehaviour
    {
        public int floor;
        Renderer[] renderers;
        Light[] lights;
        bool[] lightStates;
        bool visible=true;
        void Start()
        {
            renderers=GetComponentsInChildren<Renderer>(true);lights=GetComponentsInChildren<Light>(true);lightStates=new bool[lights.Length];
            for(int i=0;i<lights.Length;i++)lightStates[i]=lights[i].enabled;
            UpdateVisibility();
        }
        void Update() { UpdateVisibility(); }
        void UpdateVisibility()
        {
            var game=CampaignDirector.Instance;if(game==null||renderers==null)return;
            bool show=game.CurrentFloor==floor&&game.Stage!=CampaignStage.Ending;
            if(show==visible)return;
            foreach(var r in renderers)if(r!=null)r.forceRenderingOff=!show;
            for(int i=0;i<lights.Length;i++)
            {
                if(lights[i]==null)continue;
                if(!show){lightStates[i]=lights[i].enabled;lights[i].enabled=false;}
                else lights[i].enabled=lightStates[i]&&(game.horror==null||!game.horror.IsPermanentlyOff(lights[i]));
            }
            visible=show;
        }
    }
}
