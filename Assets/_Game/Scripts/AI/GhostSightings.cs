using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    // Seeing him without being hunted. He never touches the player here; the hunting is SliceGhost's.
    //   Crossing (H15): on floor 5 the player comes to the corner where the lobby opens into the side corridor, and he walks out from behind it,
    //   across the lobby to the right, into the locked department office. He does not look round, and the door falls shut behind him. Once in
    //   a game, and the first time he is ever seen. He brings no light of his own (the owner's wish): the torch finds him or it does not.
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
        CampaignDirector game; CampaignInteractable office; bool searched;
        void Start() { game = GetComponent<CampaignDirector>(); if (Figure != null && Figure.GetComponent<ProfessorGaze>() == null) Figure.AddComponent<ProfessorGaze>(); }
        GameObject Figure => game.sightingFigure;
        // The last of the moon on a face behind glass. Off again the moment he is gone.
        Light lamp;
        void Lamp(Vector3 at, float power, float range)
        {
            if (lamp == null) { lamp = new GameObject("Sighting light").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.type = LightType.Point; lamp.color = new Color(.80f, .93f, 1); lamp.shadows = LightShadows.None; }
            lamp.transform.position = at; lamp.intensity = power; lamp.range = range; lamp.enabled = true;
        }
        void OnDisable() { if (lamp != null) lamp.enabled = false; }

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

        // ---- across the lobby of floor 5
        static readonly Vector2 hidden = new Vector2(-27.2f, -12.4f), mouth = new Vector2(-26.0f, -15.6f), lobby = new Vector2(-22.6f, -18.5f), before = new Vector2(-15.9f, -20.2f), inside = new Vector2(-12.2f, -20.2f);
        static Vector3 On5(Vector2 p) => new Vector3(p.x, BuildingLayout.Y(5), p.y);
        public static Vector3[] Way => new[] { On5(hidden), On5(mouth), On5(lobby), On5(before), On5(inside) };
        void FindDoors()
        {
            searched = true; foreach (var d in FindObjectsByType<CampaignInteractable>()) if (d.action == CampaignInteractable.Action.Door && d.requiredKey == "office_key" && Mathf.Abs(d.transform.position.z - BuildingLayout.OfficeDoorZ) < 1) office = d;
        }
        // The side corridor has just come into view: the player looks past the corner, sees where he will step out, and not yet where he waits.
        bool AtCorner()
        {
            if (!searched) FindDoors(); if (office == null || office.IsOpen || game.HasItem("office_key")) return false;
            var eye = game.player.view.transform; var to = On5(mouth) + Vector3.up * 1.2f - eye.position; var flat = to; flat.y = 0; var ahead = eye.forward; ahead.y = 0;
            return flat.magnitude > 2.8f && flat.magnitude < 7.5f && Vector3.Angle(ahead, flat) < 55 && !Physics.Linecast(eye.position, eye.position + to, ~0, QueryTriggerInteraction.Ignore) && GhostEncounterDirector.HiddenFromPlayer(game.player.view, On5(hidden));
        }
        IEnumerator Crossing()
        {
            Begin(Kind.Crossing); var audio = game.audioDirector; audio.DuckAmbience = true; var path = Way; GameObject bar = null; var who = Figure.transform; Place(path[0], path[1]);
            bool seen = false, opened = false; float foot = 0; int leg = 1; audio.PlayAt("ghost_close_step", path[0], .8f, 24);
            while (leg < path.Length)
            {
                yield return null; if (game.WorldFrozen) continue;
                var gap = who.position - game.player.transform.position; gap.y = 0;
                // Run after him and he is through the door first.
                float speed = Mathf.Lerp(3.6f, 1.3f, Mathf.InverseLerp(1.6f, 2.6f, gap.magnitude)), step = speed * Time.deltaTime; foot += step;
                var to = path[leg] - who.position; if (to.magnitude <= step) { who.position = path[leg++]; continue; }
                who.position += to.normalized * step; who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(to), 1 - Mathf.Exp(-7 * Time.deltaTime));
                // Somebody in his way: he goes round them.
                if (leg < path.Length - 1 && gap.magnitude < 1.25f && gap.magnitude > .01f) who.position += gap.normalized * (1.25f - gap.magnitude);
                if (foot > .58f) { foot = 0; audio.PlayAt("ghost_close_step", who.position, .8f, 24); }
                if (!opened && leg >= 3 && (who.position - path[3]).magnitude < 1.7f)
                {
                    // Nobody slips in behind him: the office is locked, and stays a puzzle.
                    opened = true; bar = new GameObject("Doorway bar"); bar.transform.position = office.transform.position; bar.AddComponent<BoxCollider>().size = new Vector3(.5f, 2.4f, 1.6f); bar.layer = 2; 
                    office.Swing(true, who.position); audio.PlayDoor(true, office.transform.position);
                }
                if (!seen && !GhostEncounterDirector.HiddenFromPlayer(game.player.view, who.position)) { seen = true; audio.PlayScare("impact", .45f, false); game.Caption("[Someone is crossing the lobby.]"); }
            }
            // He walks on into the dark of the room until the leaf has closed.
            office.Slam(); for (float t = 0; t < .6f; t += Time.deltaTime) { who.position += Vector3.right * (1.3f * Time.deltaTime); yield return null; }
            Figure.SetActive(false); if (bar != null) Destroy(bar);
            yield return new WaitForSeconds(.8f); audio.PlayLockedDoor(office.transform.position); game.Caption("[The lock turns.]"); audio.DuckAmbience = false; End();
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
