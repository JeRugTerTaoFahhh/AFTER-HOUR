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
        float cooldown;
        void Update()
        {
            var game=CampaignDirector.Instance;
            // floor < 0: the stairwell, which belongs to no floor; the 3D distance alone decides.
            if(game==null||game.InputBlocked||(floor>=0&&game.CurrentFloor!=floor)||game.Stage<minimumStage) return;
            float distance=Vector3.Distance(game.player.transform.position,transform.position);
            if(repeatKnocking)
            {
                cooldown-=Time.deltaTime;
                if(distance>2.5f&&distance<8&&cooldown<=0) { game.horror.Play("H03",transform.position); cooldown=12; }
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
