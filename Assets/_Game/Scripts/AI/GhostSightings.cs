using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AfterHours
{
    // Seeing him without being hunted: his back going round a corner and nobody there when you follow, a figure far down the corridor that
    // is gone a moment later, a face behind the glass of a locked room that draws back into the dark. He never touches the player here;
    // the hunting is SliceGhost's. Nothing is scripted to a place: every few dozen seconds it looks for a spot that works from where
    // the player is standing. Only the first corner on floor 5 (H15) is certain to happen.
    public class GhostSightings : MonoBehaviour
    {
        public enum Kind { None, Corner, FarFigure, Glass }
        public Kind Now { get; private set; }
        public int Seen { get; private set; }
        public bool Active => Now != Kind.None;
        public float minimumPause = 28, maximumPause = 60;
        float wait = 30; Kind last;
        // Floor plans are the same on every storey. Each way round a corner: where he is first seen, the corner itself, where he is going.
        static readonly Vector2[][] corners = {
            new[] { new Vector2(-21.0f, -4.2f), new Vector2(-19.4f, 1.1f), new Vector2(-9f, 1.9f) },        // out of the side corridor, to the east
            new[] { new Vector2(-24.2f, -4.2f), new Vector2(-25.8f, 1.1f), new Vector2(-36f, 1.9f) },       // ... to the west
            new[] { new Vector2(-16.0f, 1.9f), new Vector2(-19.6f, 1.0f), new Vector2(-22.0f, -9f) },       // along the gallery from the east, into the side corridor
            new[] { new Vector2(-29.2f, 1.9f), new Vector2(-25.6f, 1.0f), new Vector2(-23.2f, -9f) },       // ... from the west
            new[] { new Vector2(-22.6f, -12.6f), new Vector2(-24.6f, -17.4f), new Vector2(-32.5f, -18.3f) } }; // down to the stairs
        CampaignDirector game;
        void Start() { game = GetComponent<CampaignDirector>(); if (Figure != null && Figure.GetComponent<ProfessorGaze>() == null) Figure.AddComponent<ProfessorGaze>(); }
        GameObject Figure => game.sightingFigure;
        // Out there the corridors are black and the torch reaches a dozen metres, so he brings his own light: a dying tube that wakes as he
        // passes under it, or the last of the moon on a face behind glass. Off again the moment he is gone.
        Light lamp;
        Light Lamp(Vector3 at, float power, float range, bool tube = false)
        {
            if (lamp == null) { lamp = new GameObject("Sighting light").AddComponent<Light>(); lamp.transform.SetParent(transform, false); lamp.type = LightType.Point; lamp.color = new Color(.80f, .93f, 1); lamp.shadows = LightShadows.None; }
            lamp.type = tube ? LightType.Spot : LightType.Point; lamp.spotAngle = 150; lamp.innerSpotAngle = 90; lamp.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);   // a tube lights the floor, not the ceiling it hangs on
            lamp.transform.position = at; lamp.intensity = power; lamp.range = range; lamp.enabled = true; return lamp;
        }
        // A tube that tries to start: mostly on, now and then not. Steady with reduced flashing.
        void Stutter(float power) { lamp.intensity = power * (game.ReducedFlashing ? 1 : Mathf.PerlinNoise(Time.time * 7, .3f) > .36f ? 1 : .12f); }
        void OnDisable() { if (lamp != null) lamp.enabled = false; }

        void Update()
        {
            if (game == null || Figure == null || game.InputBlocked || Active || !game.ScareAllowed || game.Stage < CampaignStage.Explore || game.Stage >= CampaignStage.Ending || game.Stage == CampaignStage.SurviveOffice || game.horror.IsEventRunning || game.player.Hidden) return;
            var registry = GetComponent<FloorRegistry>(); if (registry != null && registry.OnStairs || game.CurrentFloor == 4) return;
            // The first time they walk up the side corridor of floor 5.
            if (game.CurrentFloor == 5 && !game.Events.Contains("H15") && game.player.transform.position.z > -14.5f && game.player.transform.position.z < -8.5f && Round(0)) { game.Events.Add("H15"); return; }
            wait -= Time.deltaTime; if (wait > 0 || game.SinceShown < 12) return;
            // Three things it can do; the one seen last comes only if nothing else fits here.
            var order = new List<Kind> { Kind.Corner, Kind.FarFigure, Kind.Glass }; for (int i = 0; i < 3; i++) { int j = Random.Range(i, 3); (order[i], order[j]) = (order[j], order[i]); }
            if (order.Remove(last)) order.Add(last);
            foreach (var k in order) if (Try(k)) return;
            wait = 2;
        }
        public bool Try(Kind kind)
        {
            if (kind == Kind.Corner) { int from = Random.Range(0, corners.Length); for (int i = 0; i < corners.Length; i++) if (Round((from + i) % corners.Length)) return true; return false; }
            if (kind == Kind.FarFigure) return Far();
            return kind == Kind.Glass && Glass();
        }
        Vector3 Floor(Vector2 p) => new Vector3(p.x, BuildingLayout.Y(game.CurrentFloor), p.y);
        bool InView(Vector3 at, float within)
        {
            var eye = game.player.view.transform; var to = at + Vector3.up * 1.3f - eye.position;
            return Vector3.Angle(eye.forward, to) < within && !Physics.Linecast(eye.position, at + Vector3.up * 1.3f, ~0, QueryTriggerInteraction.Ignore) && !Physics.Linecast(eye.position, at + Vector3.up * 1.7f, ~0, QueryTriggerInteraction.Ignore);
        }
        void Begin(Kind kind) { Now = last = kind; Seen++; game.horror.GetComponent<NightLighting>()?.YieldToStoryEvent(); }
        void End() { Figure.SetActive(false); if (lamp != null) lamp.enabled = false; Now = Kind.None; wait = Random.Range(minimumPause, maximumPause) * (game.Stage < CampaignStage.OfficeKey ? 1.2f : 1); }
        void Place(Vector3 at, Vector3 towards) { var to = towards - at; to.y = 0; Figure.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to)); Figure.GetComponent<ProfessorGaze>()?.Forget(); Figure.SetActive(true); }

        // ---- his back, going round a corner
        bool Round(int way)
        {
            var path = corners[way]; Vector3 a = Floor(path[0]), b = Floor(path[1]), c = Floor(path[2]); var me = game.player.transform.position; float d = Vector3.Distance(me, a);
            // He has to be in front of them, walking away, and the corner has to hide what lies beyond it.
            if (d < 5 || d > 19 || Vector3.Dot((a - me).normalized, (b - a).normalized) < .35f || !InView(a, 34) || !GhostEncounterDirector.HiddenFromPlayer(game.player.view, c)) return false;
            StartCoroutine(Corner(a, b, c)); return true;
        }
        IEnumerator Corner(Vector3 a, Vector3 b, Vector3 c)
        {
            Begin(Kind.Corner); bool first = game.CurrentFloor == 5 && !game.Events.Contains("H15"); var audio = game.audioDirector; audio.DuckAmbience = true; Place(a, b); game.Caption("[Slow footsteps ahead.]"); const float tube = 5.5f; Lamp(b + Vector3.up * 2.85f, tube, 10, true); audio.PlayAt("hum", lamp.transform.position, .35f, 22);
            // A rounded turn through the corner rather than two straight lines.
            float whole = Vector3.Distance(a, b) + Vector3.Distance(b, c), gone = 0, foot = 0, hidden = 0; var who = Figure.transform;
            Vector3 At(float s) { float t = Mathf.Clamp01(s / whole), turn = Vector3.Distance(a, b) / whole; return t < turn * .6f ? Vector3.Lerp(a, b, t / turn) : t > turn * 1.4f ? Vector3.Lerp(b, c, (t - turn) / (1 - turn)) : Bend(Vector3.Lerp(a, b, .6f), b, Vector3.Lerp(b, c, turn * .4f / (1 - turn)), (t - turn * .6f) / (turn * .8f)); }
            while (gone < whole)
            {
                yield return null; if (game.WorldFrozen) continue; Stutter(tube);
                var gap = who.position - game.player.transform.position; gap.y = 0;
                // Follow him and he is never any nearer.
                float speed = Mathf.Lerp(2.9f, 1.05f, Mathf.InverseLerp(4.5f, 8.5f, gap.magnitude)); gone += speed * Time.deltaTime; foot += speed * Time.deltaTime;
                var next = At(gone); var step = next - who.position; step.y = 0; if (step.sqrMagnitude > 1e-6f) who.rotation = Quaternion.Slerp(who.rotation, Quaternion.LookRotation(step), 1 - Mathf.Exp(-7 * Time.deltaTime)); who.position = next;
                if (foot > .7f) { foot = 0; audio.PlayAt("step", next, .55f, 24); }
                hidden = GhostEncounterDirector.HiddenFromPlayer(game.player.view, next) ? hidden + Time.deltaTime : 0;
                if (hidden > .25f && gone > Vector3.Distance(a, b) * .8f) break;
                if (gap.magnitude < 2.4f) { yield return game.horror.Blackout(.35f); break; }
            }
            Figure.SetActive(false); lamp.enabled = false; audio.PlayAt("click", lamp.transform.position, .7f, 24);
            // The footsteps stop dead. Whoever goes after him finds an empty corridor.
            var corner = b; float until = first ? 14 : 5; bool looked = false;
            for (float t = 0; t < until && !looked; t += Time.deltaTime) { yield return null; var to = game.player.transform.position - corner; to.y = 0; looked = to.magnitude < 2.6f && !game.InputBlocked; }
            if (looked && first) { yield return new WaitForSeconds(.9f); var back = -game.player.view.transform.forward; back.y = 0; game.Caption("[Nobody. Then a breath, behind you.]"); audio.PlayAt("breath", game.player.transform.position + back.normalized * 1.3f + Vector3.up * 1.5f, .9f, 8); yield return new WaitForSeconds(2); }
            audio.DuckAmbience = false; End();
        }
        static Vector3 Bend(Vector3 a, Vector3 b, Vector3 c, float t) => Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);

        // ---- far down the corridor, with his back to them; the light over him fails and he is gone
        bool Far()
        {
            var me = game.player.transform.position; var ahead = game.player.view.transform.forward; if (me.z < .2f || me.z > BuildingLayout.CorridorNorth || Mathf.Abs(ahead.x) < .75f) return false;
            for (float d = 18; d > 11; d -= 2)
            {
                var at = new Vector3(me.x + Mathf.Sign(ahead.x) * d, BuildingLayout.Y(game.CurrentFloor), 1.9f); if (Mathf.Abs(at.x) > 47 || !InView(at, 30)) continue;
                StartCoroutine(FarFigure(at)); return true;
            }
            return false;
        }
        IEnumerator FarFigure(Vector3 at)
        {
            Begin(Kind.FarFigure); Place(at, at + (at - game.player.transform.position)); var who = Figure.transform; float watched = 0; bool turned = false;
            for (float t = 0; t < 14; t += Time.deltaTime)
            {
                yield return null; if (game.WorldFrozen) continue; bool sees = InView(who.position, 26); if (sees) watched += Time.deltaTime;
                var to = game.player.transform.position - who.position; to.y = 0;
                // Once he has been looked at for a while he slowly begins to turn round.
                if (watched > 1.6f) { if (!turned) { turned = true; game.audioDirector.PlayAt("breath", who.position + Vector3.up * 1.5f, .7f, 26); } who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(to), 38 * Time.deltaTime); }
                if (to.magnitude < 8 || watched > 4.2f || (watched > .4f && !sees)) break;
            }
            yield return game.horror.TubeOut(who.position, .5f, () => Figure.SetActive(false)); End();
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
            Begin(Kind.Glass); var stand = new Vector3(door.x, BuildingLayout.Y(game.CurrentFloor), BuildingLayout.CorridorNorth + .42f); Place(stand, stand + Vector3.back); var gaze = Figure.GetComponent<ProfessorGaze>(); if (gaze != null) { gaze.eyes = game.player.view.transform; gaze.pressed = true; gaze.pane = new Vector3(door.x, BuildingLayout.Y(game.CurrentFloor) + ProfessorGaze.PaneHeight, door.z); }
            // ProfessorGaze keeps his face in the pane from wherever they come; a breath of light on it, too weak to leave the room.
            void Follow(float back) { if (gaze != null) gaze.behind = .2f + back; Figure.transform.position = stand + Vector3.forward * back; }
            Follow(0); const float pale = .03f; Lamp(new Vector3(door.x, stand.y + ProfessorGaze.PaneHeight + .06f, door.z + .05f), pale, 1);
            float looked = 0; var glass = door + Vector3.up * .35f;
            for (float t = 0; t < 12; t += Time.deltaTime)
            {
                yield return null; if (game.WorldFrozen) continue; var eye = game.player.view.transform; var to = glass - eye.position; if (to.magnitude > 9) break;
                looked = Vector3.Angle(eye.forward, to) < 17 ? looked + Time.deltaTime : 0; if (looked > .55f) break;
            }
            if (looked > 0)
            {
                game.audioDirector.PlayAt("breath", glass, .9f, 10); game.Caption("[Someone steps back from the glass.]");
                for (float t = 0; t < .9f; t += Time.deltaTime) { Follow(1.7f * Mathf.SmoothStep(0, 1, t / .9f)); lamp.intensity = pale * (1 - t / .9f); yield return null; }
            }
            if (gaze != null) gaze.Forget(); End();
        }
    }
}
