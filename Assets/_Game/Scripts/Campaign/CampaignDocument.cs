using UnityEngine;
namespace AfterHours
{
    [CreateAssetMenu(menuName = "AFTER HOURS/Document")]
    public class CampaignDocument : ScriptableObject
    {
        public string id;
        public string title;
        [TextArea(5, 16)] public string body;
    }
}
