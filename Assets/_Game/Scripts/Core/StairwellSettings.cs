using UnityEngine;
namespace AfterHours
{
    [CreateAssetMenu(menuName="AFTER HOURS/Stairwell settings")]
    public class StairwellSettings:ScriptableObject
    {
        [Range(.15f,.18f)]public float targetRiser=.18f;
        [Range(.28f,.3f)]public float tread=.3f;
        [Range(1.2f,1.6f)]public float clearWidth=1.5f;
    }
}
