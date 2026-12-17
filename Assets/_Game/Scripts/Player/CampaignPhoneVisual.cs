using UnityEngine;
namespace AfterHours
{
    public class CampaignPhoneVisual : MonoBehaviour
    {
        public GameObject handset;
        public Light beam;
        bool acquired;
        void LateUpdate()
        {
            var game=CampaignDirector.Instance;
            bool has=game!=null&&game.HasItem("phone");
            if(handset.activeSelf!=has) handset.SetActive(has);
            if(!has) beam.enabled=false;
            else if(!acquired) { acquired=true;beam.enabled=true; }
        }
    }
}
