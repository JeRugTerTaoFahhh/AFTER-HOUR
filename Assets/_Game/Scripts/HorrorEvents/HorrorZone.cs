using UnityEngine;
namespace AfterHours
{
    public class HorrorZone : MonoBehaviour
    {
        public string eventId;
        public int floor;
        public CampaignStage minimumStage;
        public float radius=3;
        public bool repeatKnocking;
        public bool requireFlashlight;
        public Transform lookTarget;
        public float lookHeight=1;
        float cooldown, retry;
        void Update()
        {
            var game=CampaignDirector.Instance;
            // floor < 0: the stairwell, which belongs to no floor; the 3D distance alone decides.
            if(game==null||game.InputBlocked||(floor>=0&&game.CurrentFloor!=floor)||game.Stage<minimumStage) return;
            float distance=Vector3.Distance(game.player.transform.position,transform.position);
            if(repeatKnocking)
            {
                // From the far end of the corridor: slow knocking on a locked door. Come up to the door and it answers (once).
                // Afterwards the knocking is rare, so it never turns into wallpaper.
                cooldown-=Time.deltaTime; retry-=Time.deltaTime; bool done=game.Events.Contains(eventId);
                if(!done&&retry<=0&&distance<radius)
                {
                    var to=transform.position-game.player.transform.position; to.y=0; var ahead=game.player.view.transform.forward; ahead.y=0;
                    if(Vector3.Angle(ahead,to)<75) { game.Events.Add(eventId); game.horror.Play(eventId,transform.position); retry=15; cooldown=50; return; }
                }
                if(cooldown<=0&&distance>3.6f&&distance<(done?10:15)) { game.horror.Play(eventId+"K",transform.position); cooldown=done?Random.Range(50f,90f):Random.Range(7f,11f); }
                return;
            }
            if(distance>radius||game.Events.Contains(eventId)) return;
            if(requireFlashlight&&!game.player.flashlight.enabled) return;
            if(lookTarget!=null&&Vector3.Angle(game.player.view.transform.forward,lookTarget.position+Vector3.up*lookHeight-game.player.view.transform.position)>45) return;
            if(eventId=="H10") { game.StartFinalChase(); return; }
            game.Events.Add(eventId); game.horror.Play(eventId,transform.position);
        }
    }
}
