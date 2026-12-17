using System.Collections;
using UnityEngine;

namespace AfterHours
{
    // Intensity only: FloorVisibility and story events retain ownership of Light.enabled.
    public sealed class NightLighting : MonoBehaviour
    {
        public Light[] faultyLights = new Light[0];
        public float quietMin = 28, quietMax = 52;
        float remaining = 22, baseline;
        Light active;
        Coroutine failure;

        public void YieldToStoryEvent()
        {
            if (failure != null) StopCoroutine(failure);
            if (active != null) active.intensity = baseline;
            active = null; failure = null;
            remaining = Random.Range(quietMin, quietMax);
        }
        void Update()
        {
            var game = CampaignDirector.Instance;
            if (game == null) return;
            if (game.GhostActive || game.Stage == CampaignStage.Ending || (game.horror != null && game.horror.IsEventRunning))
            {
                if (active != null) YieldToStoryEvent();
                return;
            }
            if (game.WorldFrozen || failure != null) return;
            remaining -= Time.deltaTime;
            if (remaining > 0 || faultyLights == null || faultyLights.Length == 0) return;
            remaining = Random.Range(quietMin, quietMax);
            int start = Random.Range(0, faultyLights.Length);
            for (int i = 0; i < faultyLights.Length; i++)
            {
                var light = faultyLights[(start + i) % faultyLights.Length];
                if (light == null || !light.isActiveAndEnabled || light.intensity <= .01f) continue;
                if (Vector3.Distance(light.transform.position, game.player.transform.position) > 18) continue;
                active = light; baseline = light.intensity;
                failure = StartCoroutine(FailAndRecover(game));
                break;
            }
        }
        IEnumerator FailAndRecover(CampaignDirector game)
        {
            game.audioDirector.PlayAt("hum", active.transform.position, .09f);
            // One local dip with recovery, separated by long quiet intervals. No strobe train.
            float duration = Random.Range(1.2f, 2.6f);
            float minimum = game.ReducedFlashing ? .65f : (Random.value < .35f ? 0 : .25f);
            for (float elapsed = 0; elapsed < duration;)
            {
                if (active == null || !active.isActiveAndEnabled) break;
                if (game.WorldFrozen) { yield return null; continue; }
                minimum = game.ReducedFlashing ? Mathf.Max(.65f, minimum) : minimum;
                float t = elapsed / duration;
                // Smooth fall, short low plateau, smooth recovery; reduced mode stays shallow.
                float envelope = t < .3f ? Mathf.SmoothStep(0, 1, t / .3f) : t > .65f ? Mathf.SmoothStep(1, 0, (t - .65f) / .35f) : 1;
                active.intensity = baseline * Mathf.Lerp(1, minimum, envelope);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (active != null) active.intensity = baseline;
            active = null; failure = null;
        }
        void OnDisable() { YieldToStoryEvent(); }
    }
}
