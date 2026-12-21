using UnityEngine;
namespace AfterHours
{
    [CreateAssetMenu(menuName = "AFTER HOURS/Document")]
    public class CampaignDocument : ScriptableObject
    {
        public string id;
        public string title;
        [TextArea(5, 16)] public string body;
        public string titleEnglish;
        [TextArea(5, 16)] public string bodyEnglish;
        public string Title => Lang.T(title, titleEnglish);
        public string Body => Lang.T(body, bodyEnglish);
        [Tooltip("The printed sheet itself (Prints/*.png), shown full size when the player reads it. The body becomes the transcript.")]
        public Texture2D image;
        [Tooltip("Optional 3D model: the player holds it up, turns it round and opens the body as a description.")]
        public GameObject model;
    }
}
