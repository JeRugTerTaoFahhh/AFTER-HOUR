using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    // Seeing him without being hunted. He never touches the player here; the hunting is SliceGhost's.
    //   Crossing (H15): on floor 5 the player comes to the corner where the lobby opens into the side corridor. Far off, where it meets the main
    //   corridor, he walks across from left to right and is gone behind the corner, on into a locked classroom. Once in a game, and the first
    //   time he is ever seen. No light falls on him (the owner's wish), and the torch does not reach that far: an old tube round the corner
    //   comes on, the wall behind him is a little paler for it, and he is a black shape against that. It dies when he has gone by.
    //   Glass: a face behind the pane of a locked room that draws back and slips away when it is looked at. Seldom, and nowhere in particular.
    // The torch is never touched and he never blinks out of sight: he always leaves through something.
    public class GhostSightings : MonoBehaviour
    {
        public enum Kind { None, Crossing, Glass }
        public Kind Now { get; private set; }
        public int Seen { get; private set; }
        public bool Active => Now != Kind.None;
        public float minimumPause = 80, maximumPause = 160;
        float wait = 60;
        CampaignDirector game; CampaignInteractable room; Light tube;
        void Start() { game = GetComponent<CampaignDirector>(); if (Figure != null && Figure.GetComponent<ProfessorGaze>() == null) Figure.AddComponent<ProfessorGaze>(); }
        GameObject Figure => game.sightingFigure;
        // The last of the moon on a face behind glass. Off again the moment he is gone.
        Light lamp;
        void Lamp(Vector3 at, float power, float range)
        {
            if (lamp == null) { lamp = new GameObject("Sighting light").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.type = LightType.Point; lamp.color = new Color(.80f, .93f, 1); lamp.shadows = LightShadows.None; }
            lamp.transform.position = at; lamp.intensity = power; lamp.range = range; lamp.enabled = true;
        }
        void OnDisable() { if (lamp != null) lamp.enabled = false; if (tube != null) tube.enabled = false; }

        void Update()
        {
            if (game == null || Figure == null || game.InputBlocked || Active || !game.ScareAllowed || game.Stage < CampaignStage.ResearchNotice || game.Stage >= CampaignStage.Ending || game.Stage == CampaignStage.SurviveOffice || game.horror.IsEventRunning || game.player.Hidden) return;
            if (game.CurrentFloor == 5 && !game.Events.Contains("H15") && AtCorner()) { game.Events.Add("H15"); StartCoroutine(Crossing()); return; }
            var registry = GetComponent<FloorRegistry>(); if (registry != null && registry.OnStairs || game.CurrentFloor == 4) return;
            wait -= Time.deltaTime; if (wait > 0 || game.SinceShown < 12) return;
            if (!Try(Kind.Glass)) wait = 2;
        }
        public bool Try(Kind kind) => kind == Kind.Glass && Glass();
        void Begin(Kind kind) { Now = kind; Seen++; game.horror.GetComponent<NightLighting>()?.YieldToStoryEvent(); }
        void End() { Figure.SetActive(false); if (lamp != null) lamp.enabled = false; Now = Kind.None; wait = Random.Range(minimumPause, maximumPause) * (game.Stage < CampaignStage.OfficeKey ? 1.2f : 1); }
        void Place(Vector3 at, Vector3 towards) { var to = towards - at; to.y = 0; Figure.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to)); Figure.GetComponent<ProfessorGaze>()?.Forget(); Figure.SetActive(true); }

        // ---- across the far end of the side corridor of floor 5
        const float Line = 1.8f, Corner = -17.5f, DoorX = -9.8f;   // where he walks (z), the corner he goes behind, and the locked classroom past it
        static Vector3 On5(float x, float z) => new Vector3(x, BuildingLayout.Y(5), z);
        static Vector3[] From(float x) => new[] { On5(x, Line), On5(Corner, Line), On5(DoorX - .7f, 2.1f), On5(DoorX, 3.1f), On5(DoorX, 5.2f) };
        public static Vector3[] Way => From(-29);
        public CampaignInteractable Door
        {
            get { if (room == null) foreach (var d in game.LockedClassrooms()) if (Mathf.Abs(d.transform.position.x - DoorX) < 1 && Mathf.Abs(d.transform.position.y - 1.095f - BuildingLayout.Y(5)) < .6f) room = d; return room; }
        }
        // The far end has just come into view, and they are looking that way.
        bool AtCorner()
        {
            var eye = game.player.view.transform; if (eye.position.z > -9 || Door == null) return false;
            foreach (float x in new[] { -21f, -18.6f })
            {
                var to = On5(x, Line) + Vector3.up * 1.3f - eye.position; var flat = to; flat.y = 0; var ahead = eye.forward; ahead.y = 0;
                if (Vector3.Angle(ahead, flat) > 42 || Physics.Linecast(eye.position, eye.position + to, ~0, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }
        void Tube(float power)
        {
            if (tube == null) { tube = new GameObject("Old tube round the corner").AddComponent<Light>(); tube.transform.SetParent(transform, false); tube.transform.position = On5(-12.2f, 1.2f) + Vector3.up * 2.6f; tube.type = LightType.Point; tube.color = new Color(.80f, .93f, 1); tube.range = 20; tube.shadows = LightShadows.Soft; }
            tube.enabled = power > 0; tube.intensity = power;
        }
        IEnumerator Crossing()
        {
            const float glow = 4.5f; Begin(Kind.Crossing); var audio = game.audioDirector; audio.DuckAmbience = true; var at = On5(-12.2f, 1.2f) + Vector3.up * 2.6f;
            // The starter clicks, the tube catches: something to look at. Then he comes.
            audio.PlayAt("click", at, .8f, 45); foreach (float p in new[] { .5f, .1f, .8f, .45f }) { Tube(glow * p); yield return new WaitForSeconds(.09f); }
            Tube(glow); yield return new WaitForSeconds(.5f);
            float x = -20; while (x > -30 && !GhostEncounterDirector.HiddenFromPlayer(game.player.view, On5(x, Line))) x -= .3f;
            var path = From(x - .5f); GameObject bar = null; var who = Figure.transform; Place(path[0], path[1]); bool seen = false, opened = false; float foot = 0; int leg = 1;
            while (leg < path.Length)
            {
                yield return null; if (game.WorldFrozen) continue;
                var gap = who.position - game.player.transform.position; gap.y = 0;
                // Run after him and he is through the door first.
                float speed = Mathf.Lerp(3.6f, 1.25f, Mathf.InverseLerp(3, 8, gap.magnitude)), step = speed * Time.deltaTime; foot += step;
                if (tube.enabled && who.position.x > Corner + 1.6f && GhostEncounterDirector.HiddenFromPlayer(game.player.view, who.position)) { Tube(0); audio.PlayAt("click", at, .7f, 45); }
                var to = path[leg] - who.position; if (to.magnitude <= step) { who.position = path[leg++]; continue; }
                who.position += to.normalized * step; who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(to), 1 - Mathf.Exp(-7 * Time.deltaTime));
                if (foot > .58f) { foot = 0; audio.PlayAt("ghost_close_step", who.position, .9f, 45); }
                if (!opened && leg >= 3 && (who.position - path[3]).magnitude < 1.7f)
                {
                    // Nobody slips in behind him: the room is locked.
                    opened = true; bar = new GameObject("Doorway bar"); bar.transform.position = Door.transform.position; bar.AddComponent<BoxCollider>().size = new Vector3(1.6f, 2.4f, .5f); bar.layer = 2;
                    Door.Swing(true, who.position); audio.PlayDoor(true, Door.transform.position);
                }
                if (!seen && !GhostEncounterDirector.HiddenFromPlayer(game.player.view, who.position)) { seen = true; audio.PlayScare("impact", .45f, false); game.Caption("[Someone is walking past the end of the corridor.]"); }
            }
            // He walks on into the dark of the room until the leaf has closed.
            Tube(0); Door.Slam(); for (float t = 0; t < .6f; t += Time.deltaTime) { who.position += Vector3.forward * (1.25f * Time.deltaTime); yield return null; }
            Figure.SetActive(false); if (bar != null) Destroy(bar);
            yield return new WaitForSeconds(.8f); audio.PlayLockedDoor(Door.transform.position); audio.DuckAmbience = false; End();
        }

        // ---- behind the glass of a locked room: he draws back when he is looked at
        bool Glass()
        {
            foreach (var door in game.LockedClassrooms())
            {
                var at = door.transform.position; if (Mathf.Abs(at.y - 1.095f - BuildingLayout.Y(game.CurrentFloor)) > .6f) continue;
                var to = at + Vector3.up * .35f - game.player.view.transform.position; float d = to.magnitude; if (d < 2 || d > 6.5f || Vector3.Angle(game.player.view.transform.forward, to) > 50 || Vector3.Angle(game.player.view.transform.forward, to) < 12) continue;
                StartCoroutine(BehindGlass(at)); return true;
            }
            return false;
        }
        IEnumerator BehindGlass(Vector3 door)
        {
            Begin(Kind.Glass); var stand = new Vector3(door.x, BuildingLayout.Y(game.CurrentFloor), BuildingLayout.CorridorNorth + .42f); Place(stand, stand + Vector3.back); var gaze = Figure.GetComponent<ProfessorGaze>(); gaze.eyes = game.player.view.transform; gaze.pressed = true; gaze.pane = new Vector3(door.x, BuildingLayout.Y(game.CurrentFloor) + ProfessorGaze.PaneHeight, door.z);
            game.audioDirector.PlayAt("glass_tap", door + Vector3.up * .35f, .8f, 12);   // a fingernail, so that somebody looks
            // ProfessorGaze keeps his face in the pane from wherever they come; a breath of light on it, too weak to leave the room.
            const float pale = .03f; Lamp(new Vector3(door.x, stand.y + ProfessorGaze.PaneHeight + .06f, door.z + .05f), pale, 1);
            float looked = 0; var glass = door + Vector3.up * .35f;
            for (float t = 0; t < 12; t += Time.deltaTime)
            {
                yield return null; if (game.WorldFrozen) continue; var eye = game.player.view.transform; var to = glass - eye.position; if (to.magnitude > 9) break;
                looked = Vector3.Angle(eye.forward, to) < 17 ? looked + Time.deltaTime : 0; if (looked > .55f) break;
            }
            if (looked > 0) { game.audioDirector.PlayAt("breath", glass, .9f, 10); game.Caption("[Someone steps back from the glass.]"); }
            yield return SlipAway(gaze, lamp); gaze.Forget(); End();
        }
        // Back from the pane, and then sideways out of it: from the corridor he is simply no longer in the window.
        public static IEnumerator SlipAway(ProfessorGaze gaze, Light light = null)
        {
            var pane = gaze.pane.Value; float behind = gaze.behind, power = light != null ? light.intensity : 0;
            for (float t = 0; t < .9f; t += Time.deltaTime)
            {
                gaze.behind = behind + .7f * Mathf.SmoothStep(0, 1, t / .7f); gaze.pane = pane + Vector3.right * (1.1f * Mathf.SmoothStep(0, 1, (t - .3f) / .6f)); if (light != null) light.intensity = power * (1 - t / .9f); yield return null;
            }
        }
    }
}
