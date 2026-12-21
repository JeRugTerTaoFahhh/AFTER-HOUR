using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AfterHours
{
    // The three scenes the player watches through their own eyes: waking up in the classroom, being killed, and the ending.
    // The player object stays where it is; only its camera is moved. Nothing here cuts away from the first person until the last picture.
    public sealed class StoryScenes : MonoBehaviour
    {
        public const float Reach = .66f;   // his root to the victim's eyes while he holds them (VICTIM in build_professor.py)
        const float Standing = 1.65f;
        // What the HUD draws over the picture.
        public float Lids { get; private set; }      // 0 open, 1 shut
        public float Tunnel { get; private set; }    // the sight closing in from the edges
        public string Card { get; private set; } = "";
        public float CardAlpha { get; private set; }
        public bool CanSkip { get; private set; }
        CampaignDirector game;
        Volume blur;
        readonly List<AudioSource> loops = new List<AudioSource>();

        Transform Eye => game.player.view.transform;
        Transform Body => game.player.transform;
        void Awake() { game = GetComponent<CampaignDirector>(); }
        static bool SkipPressed()
        {
            var k = Keyboard.current; return k != null && (k.spaceKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
        }
        // Runs a scene until it ends or the player skips it; nested coroutines are stepped by hand so that a skip stops them all.
        IEnumerator Skippable(IEnumerator scene)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(scene); CanSkip = true;
            while (stack.Count > 0 && !SkipPressed())
            {
                if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                if (stack.Peek().Current is IEnumerator inner) { stack.Push(inner); continue; }
                yield return null;
            }
            CanSkip = false;
        }
        static IEnumerator Wait(float seconds) { for (float t = 0; t < seconds; t += Time.deltaTime) yield return null; }
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        void Blur(float weight)
        {
            if (blur == null)
            {
                if (weight <= 0) return;
                blur = new GameObject("Sleepy eyes").AddComponent<Volume>(); blur.isGlobal = true; blur.priority = 100; blur.profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var dof = blur.profile.Add<DepthOfField>(true); dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianStart.Override(0); dof.gaussianEnd.Override(.6f); dof.gaussianMaxRadius.Override(1.5f);
            }
            blur.weight = weight; blur.enabled = weight > .01f;
        }
        AudioSource Loop(string cue, float volume, Transform at = null, float reach = 60)
        {
            var s = game.audioDirector.StartLoop(cue, volume, at, reach); if (s != null) loops.Add(s); return s;
        }
        void Quiet() { foreach (var s in loops) if (s != null) Destroy(s.gameObject); loops.Clear(); }
        void Clear() { Lids = Tunnel = CardAlpha = 0; Card = ""; Blur(0); Quiet(); }

        // ------------------------------------------------------------------------------------------------ the beginning
        // Asleep on the writing board of a lecture chair. Somebody comes in and stops two metres away, looking down; a blink, and nobody is there.
        public IEnumerator Intro(Transform head, Transform rise)
        {
            game.player.BeginScripted(); var phone = Phone(); float yaw = Quaternion.LookRotation(Flat(phone - rise.position)).eulerAngles.y;
            yield return Skippable(Waking(head, rise, phone, yaw));
            Clear(); game.endingGhost.SetActive(false); foreach (var l in RoomLights()) l.enabled = true;
            game.SetFade(0); game.player.Teleport(rise.position, yaw);
        }
        Vector3 Phone()
        {
            foreach (var i in FindObjectsByType<CampaignInteractable>()) if (i.action == CampaignInteractable.Action.Phone) return i.transform.position;
            return game.initialSpawn.position + Vector3.left;
        }
        Light[] RoomLights() => game.horror.LightsOf("H01") ?? new Light[0];
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        IEnumerator Waking(Transform head, Transform rise, Vector3 phone, float yaw)
        {
            var audio = game.audioDirector; Lids = 1; game.SetFade(1); Blur(1);
            float door = BuildingLayout.ClassroomDoor(-45); var glass = new Vector3(door, 1.5f, BuildingLayout.CorridorNorth);
            var lecturer = new Vector3(head.position.x - 2.05f, 0, head.position.z - .25f);
            var asleep = Quaternion.LookRotation(lecturer + Vector3.up * 1.16f - head.position) * Quaternion.Euler(0, 0, 74);
            Eye.SetPositionAndRotation(head.position, asleep);
            var who = game.endingGhost; who.transform.SetPositionAndRotation(lecturer, Quaternion.LookRotation(Flat(head.position - lecturer)));
            yield return Wait(.8f);
            yield return ShowCard("อาคารวิศวกรรมไฟฟ้า\nคืนวันจันทร์ที่ 14 ธันวาคม 2569", 3.2f);
            yield return ShowCard("คุณอ่านหนังสือสอบคนเดียวจนดึก\nแล้วก็เผลอหลับไป", 3.2f);
            game.SetFade(0);
            // The phone buzzes on the teacher's desk. A first look through the lashes: a blurred room, lying on its side.
            audio.PlayAt("phone_buzz", phone, .8f, 18); game.Caption("[A phone buzzes on a desk.]");
            yield return Wait(.9f);
            yield return Blink(1, .62f, 1.1f); yield return Breathe(head.position, asleep, 1.3f); yield return Blink(.62f, 1, .5f);
            // The door opens. Steps come in, cross the front of the room and stop.
            audio.PlayDoor(true, glass); game.Caption("[The classroom door opens. Footsteps.]", 5); yield return Wait(.9f);
            for (int i = 0; i < 6; i++) { audio.PlayAt("ghost_close_step", Vector3.Lerp(new Vector3(door, .1f, 4.4f), lecturer, i / 5f), .5f + i * .07f, 26); yield return Wait(.74f); }
            who.SetActive(true);
            yield return Wait(.5f);
            yield return Blink(1, .3f, .9f, .6f); yield return Breathe(head.position, asleep, .7f); yield return Blink(.3f, .16f, .7f, .06f);
            game.Caption("[Someone is standing over you.]", 3); yield return Breathe(head.position, asleep, 1.5f);
            yield return Blink(.16f, 1, .13f);
            who.SetActive(false); foreach (var l in RoomLights()) l.enabled = false; audio.PlayAt("click", glass, .6f);
            yield return Wait(.22f);
            yield return Blink(1, .08f, .16f);
            yield return Breathe(head.position, asleep, .5f);
            foreach (var l in RoomLights()) { l.enabled = true; audio.PlayAt("click", l.transform.position, .5f); yield return Wait(.35f); }
            // Up off the desk, a look at the door as it falls shut, then towards the buzzing.
            var sat = new Vector3(head.position.x + .28f, 1.17f, head.position.z - .05f);
            var atDoor = Quaternion.LookRotation(glass - sat); var atPhone = Quaternion.LookRotation(phone - sat);
            audio.PlayAt("chair", head.position, .55f); Lids = 0;
            yield return Move(head.position, asleep, sat, atDoor, 1.5f, .02f);
            audio.PlayDoor(false, glass); yield return Breathe(sat, atDoor, 1.1f);
            audio.PlayAt("phone_buzz", phone, .9f, 18);
            yield return Wait(.35f); yield return Move(sat, atDoor, sat, atPhone, 1.1f, .01f);
            yield return Breathe(sat, atPhone, .5f);
            audio.PlayAt("chair", head.position, .6f);
            yield return Move(sat, atPhone, rise.position + Vector3.up * Standing, Quaternion.Euler(0, yaw, 0), 1.6f, .05f);
        }
        IEnumerator ShowCard(string words, float seconds)
        {
            Card = words; for (float t = 0; t < seconds; t += Time.deltaTime) { CardAlpha = Mathf.Min(Ease(t / .9f), Ease((seconds - t) / .8f)); yield return null; }
            CardAlpha = 0; yield return Wait(.5f);
        }
        IEnumerator Blink(float from, float to, float seconds, float blurTo = -1)
        {
            float b = blur != null ? blur.weight : 0;
            for (float t = 0; t < seconds; t += Time.deltaTime) { Lids = Mathf.Lerp(from, to, Ease(t / seconds)); if (blurTo >= 0) Blur(Mathf.Lerp(b, blurTo, t / seconds)); yield return null; }
            Lids = to;
        }
        // A living head is never quite still.
        IEnumerator Breathe(Vector3 at, Quaternion look, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime) { Eye.SetPositionAndRotation(at + Vector3.up * (.004f * Mathf.Sin(Time.time * 2.1f)), look * Quaternion.Euler(.35f * Mathf.Sin(Time.time * 2.1f), .25f * Mathf.Sin(Time.time * 1.3f), 0)); yield return null; }
        }
        IEnumerator Move(Vector3 from, Quaternion a, Vector3 to, Quaternion b, float seconds, float sway)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float p = Ease(t / seconds), s = Mathf.Sin(p * Mathf.PI);
                Eye.SetPositionAndRotation(Vector3.Lerp(from, to, p) + Vector3.up * (sway * s), Quaternion.Slerp(a, b, p) * Quaternion.Euler(0, 0, -5 * s * sway * 20)); yield return null;
            }
            Eye.SetPositionAndRotation(to, b);
        }

        // ------------------------------------------------------------------------------------------------ being killed
        // Both hands round the throat, lifted until his face fills the sight; the phone falls and lights him from below; then the neck
        // goes, and the last thing seen is his shoes walking away. Used when the player is caught, and by the ending.
        public IEnumerator Caught(Transform who)
        {
            foreach (var b in game.horror.bindings) if (b.shadow != null) b.shadow.SetActive(false);
            game.horror.StopAllCoroutines(); yield return Skippable(Kill(who, false)); Clear(); Restore(); game.SetFade(1); game.audioDirector.DuckAmbience = false;
        }
        IEnumerator Kill(Transform who, bool outside)
        {
            var audio = game.audioDirector; var player = game.player; var torch = player.flashlight; var beam = torch.GetComponent<HandheldBeam>();
            if (who.TryGetComponent(out NavMeshAgent agent)) agent.enabled = false;
            foreach (var r in who.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            Vector3 eye = Eye.position; var look = Eye.rotation;
            bool dragged = player.Hidden; if (dragged) player.LeaveHide();
            player.BeginScripted(); Eye.SetPositionAndRotation(eye, look);
            var gaze = who.GetComponent<ProfessorGaze>(); if (gaze == null) gaze = who.gameObject.AddComponent<ProfessorGaze>(); gaze.Forget(); gaze.eyes = Eye; gaze.pressed = true;
            float ground = Body.position.y; var way = Clear(Body.position, Flat(who.position - Body.position), Reach + .35f);
            var stand = Body.position; var hold = stand + way * Reach; var start = who.position; if ((Flat(start - stand)).magnitude > 2.4f) start = stand + way * 2.4f; start.y = ground; hold.y = ground;
            var motion = who.GetComponent<ProfessorMotion>(); var facing = Quaternion.LookRotation(way); var top = stand + Vector3.up * (Standing + .04f);
            // His face an arm's bend from theirs: from the bone at the base of his skull to the eyes.
            const float Close = .46f; void FaceToFace(float distance) => gaze.hold = Eye.position + way * distance + Vector3.down * .07f;
            // The head is wrenched round to him. The torch stays on, only weaker the nearer his face comes to it, or it would burn white.
            bool lit = torch.enabled; Drop(torch, beam); float bright = torch.intensity; torch.shadows = LightShadows.None; torch.enabled = true; audio.DuckAmbience = true;
            if (dragged) { audio.PlayAt("chair_drag", stand, 1, 20); audio.PlayAt("impact", stand, .5f, 20); }
            motion.Act("Grab"); float rush = dragged ? .5f : .3f;
            for (float t = 0; t < rush; t += Time.deltaTime)
            {
                float p = Ease(t / rush); who.SetPositionAndRotation(Vector3.Lerp(start, hold, p), Quaternion.LookRotation(-way));
                Eye.SetPositionAndRotation(Vector3.Lerp(eye, top, p), Quaternion.Slerp(look, facing, Mathf.Clamp01(p * 1.3f))); FaceToFace(Mathf.Lerp(2, Close, p)); torch.intensity = Mathf.Lerp(Mathf.Min(bright, 1.6f), .26f, p); yield return null;
            }
            who.SetPositionAndRotation(hold, Quaternion.LookRotation(-way));
            audio.PlayScare("sting", 1); audio.PlayAt("ghost_growl", hold + Vector3.up * 1.6f, 1, 12); game.Caption("[His hands close around your throat.]", 3);
            var heart = Loop("heartbeat", .75f);
            // Held: lifted off the floor, kicking. The phone slips out of the hand after a second and goes on shining from the ground.
            const float held = 3.1f; bool dropped = false; float lift = 0, fov = player.view.fieldOfView; var drop = torch.transform; sight = fov;
            Vector3 fallFrom = default; Quaternion turnFrom = default; var side = Vector3.Cross(Vector3.up, way); var land = stand + side * .34f - way * .12f; land.y = ground + .05f; float fell = 0;
            for (float t = 0; t < held; t += Time.deltaTime)
            {
                float p = t / held; lift = .17f * Ease(t / .7f); float shake = Mathf.Lerp(1.5f, .55f, p) * (1 + 1.6f * Mathf.Exp(-t * 5));
                var jolt = new Vector3(Noise(1, 9) * shake, Noise(2, 8) * shake, Noise(3, 7) * shake * 1.7f);
                Eye.SetPositionAndRotation(top + Vector3.up * lift + (side * Noise(4, 6) + Vector3.up * Noise(5, 7)) * (.012f * shake), facing * Quaternion.Euler(jolt.x - 3 * Ease(p), jolt.y, jolt.z)); FaceToFace(Close - .05f * Ease(p));
                player.view.fieldOfView = Mathf.Lerp(fov, fov - 13, Ease(p)); Tunnel = .92f * Mathf.Clamp01((p - .3f) / .7f) * (.88f + .12f * Mathf.Sin(t * 9)); game.SetFade(.25f * Ease((p - .7f) / .3f));
                if (!dropped) { drop.SetPositionAndRotation(Eye.position + Eye.right * .13f - Eye.up * .15f, Quaternion.LookRotation(hold + Vector3.up * (Standing + lift + .02f) - Eye.position - Eye.right * .13f + Eye.up * .15f)); torch.intensity = .26f; }
                if (heart != null) heart.pitch = Mathf.Lerp(1, 1.5f, p);
                if (!dropped && t > .95f)
                {
                    dropped = true; drop.SetParent(null, true); fallFrom = drop.position; turnFrom = drop.rotation;
                    var phone = player.view.GetComponent<CampaignPhoneVisual>(); if (phone != null && phone.handset != null) { PutBack(phone.handset.transform); phone.handset.transform.SetParent(drop, true); }
                }
                if (dropped && fell < 1)
                {
                    // It lands on its back and lies there, pointing up at him. It must not tumble: for half a second he would be in the dark.
                    float was = fell; fell = Mathf.Min(1, fell + Time.deltaTime / .5f); var now = Vector3.Lerp(fallFrom, land, fell) + Vector3.up * ((1 - fell) * (fallFrom.y - land.y) * fell);
                    drop.SetPositionAndRotation(now, Quaternion.Slerp(turnFrom, Quaternion.LookRotation(hold + Vector3.up * 1.6f - now), fell * 4) * Quaternion.Euler(0, 0, 200 * (1 - fell) * fell)); torch.intensity = Mathf.Lerp(.26f, 4.2f, fell);
                    if (was < .98f && fell >= .98f) audio.PlayAt("phone_drop", land, .8f, 15);
                }
                yield return null;
            }
            // The neck.
            if (heart != null) heart.Stop(); audio.PlayScare("bone_crack", 1, false); game.Caption("", .01f);
            for (float t = 0; t < .09f; t += Time.deltaTime) { Eye.rotation = facing * Quaternion.Euler(-3, 16 * t / .09f, 70 * t / .09f); yield return null; }
            game.SetFade(.82f); Tunnel = 1; yield return Wait(.28f);
            motion.Act(null); gaze.pressed = false; gaze.hold = null; torch.shadows = LightShadows.Soft;
            // Down, cheek to the floor, the eyes still open and turned to him.
            var from = Eye.position; float room = Free(stand + Vector3.up * .5f, -way, .42f); var rest = stand - way * room * .5f; rest.y = ground + .13f;
            var low = Quaternion.LookRotation((hold + way * .5f + Vector3.up * .34f) - rest) * Quaternion.Euler(0, 0, 84); var tilt = Eye.rotation; var back = hold + way * Free(hold + Vector3.up * .5f, way, .45f);
            for (float t = 0; t < .46f; t += Time.deltaTime)
            {
                float p = t / .46f; Eye.SetPositionAndRotation(Vector3.Lerp(from, rest, p * p), Quaternion.Slerp(tilt, low, p)); who.position = Vector3.Lerp(hold, back, p);
                game.SetFade(Mathf.Lerp(.82f, 0, p)); Tunnel = Mathf.Lerp(1, .22f, p); yield return null;
            }
            audio.PlayAt("body_fall", rest, 1, 20); player.view.fieldOfView = fov;
            for (float t = 0; t < .22f; t += Time.deltaTime) { Eye.SetPositionAndRotation(rest + Vector3.up * (.035f * Mathf.Sin(t / .22f * Mathf.PI)), low); yield return null; }
            Eye.SetPositionAndRotation(rest, low); Tunnel = .22f;
            yield return Wait(outside ? 1.5f : 1.2f);
            // He turns and walks off, in no hurry.
            gaze.enabled = false;
            var turn = who.rotation; float along = Free(who.position + Vector3.up * .9f, way, outside ? 9 : 3.4f) - .3f; var away = Quaternion.LookRotation(way);
            for (float t = 0; t < .8f; t += Time.deltaTime) { who.rotation = Quaternion.Slerp(turn, away, Ease(t / .8f)); yield return null; }
            float gone = outside ? 5.2f : 2.6f, step = 0;
            for (float t = 0; t < gone; t += Time.deltaTime)
            {
                who.position += way * (Mathf.Min(1.15f, Mathf.Max(0, along) * 2) * Time.deltaTime); along -= 1.15f * Time.deltaTime;
                if ((step -= Time.deltaTime) <= 0) { audio.PlayAt("ghost_close_step", who.position, .7f, 24); step = .62f; }
                game.SetFade(Mathf.Lerp(0, 1, Ease((t - gone * .4f) / (gone * .6f)))); Tunnel = Mathf.Lerp(.22f, 1, t / gone); yield return null;
            }
            game.SetFade(1); Tunnel = 0; torch.enabled = lit; audio.DuckAmbience = false; yield return Wait(.5f);
        }
        // Everything the scenes move is remembered, and put back whether they ran to the end or were skipped.
        readonly List<System.Action> undo = new List<System.Action>(); float sight;
        void PutBack(Transform t) { var parent = t.parent; var at = t.localPosition; var turn = t.localRotation; var size = t.localScale; undo.Add(() => { t.SetParent(parent, false); t.localPosition = at; t.localRotation = turn; t.localScale = size; }); }
        void Drop(Light torch, HandheldBeam beam) { PutBack(torch.transform); float power = torch.intensity; var shade = torch.shadows; undo.Add(() => { torch.intensity = power; torch.shadows = shade; if (beam != null) beam.enabled = true; }); if (beam != null) beam.enabled = false; }
        void Restore() { for (int i = undo.Count - 1; i >= 0; i--) undo[i](); undo.Clear(); if (sight > 0) game.player.view.fieldOfView = sight; sight = 0; }
        static float Noise(int lane, float speed) => Mathf.PerlinNoise(lane * 17.3f, Time.time * speed) * 2 - 1;
        static float Free(Vector3 from, Vector3 way, float wanted) => Physics.Raycast(from, way, out var hit, wanted + .15f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<SlicePlayer>() == null ? Mathf.Max(.05f, hit.distance - .15f) : wanted;
        // The side he can stand on: where he came from, or the nearest direction with room for him.
        static Vector3 Clear(Vector3 at, Vector3 wanted, float space)
        {
            if (wanted.sqrMagnitude < .01f) wanted = CampaignDirector.Instance.player.transform.forward; wanted.Normalize();
            foreach (float turn in new[] { 0f, 30, -30, 60, -60, 90, -90, 130, -130, 180 })
            {
                var way = Quaternion.Euler(0, turn, 0) * wanted;
                if (!Physics.Raycast(at + Vector3.up * 1.1f, way, out var hit, space, ~0, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<SliceGhost>() != null) return way;
            }
            return wanted;
        }

        // ------------------------------------------------------------------------------------------------ the end
        // Out of the fire door, across the forecourt towards the headlights. The message on the phone is from the number that has been
        // texting all night. Then the lamps go out, and each time they come back he is nearer.
        public bool Afterwards { get; private set; }   // the killing is over: the music of the ending may begin
        public IEnumerator Ending()
        {
            Afterwards = false;
            game.player.Teleport(game.courtyardSpawn.position + Vector3.forward * 1.2f, game.courtyardSpawn.eulerAngles.y); game.player.BeginScripted();
            if (game.endingScenery != null) game.endingScenery.Begin(game.player.view);
            yield return Skippable(Outside()); Clear(); Restore(); game.SetFade(1); game.endingGhost.SetActive(false); Afterwards = true;
            if (game.endingScenery != null && game.endingScenery.morning != null) yield return Skippable(Morning());
            Clear(); game.SetFade(1); game.audioDirector.DuckAmbience = false;
        }
        Vector3 walked; float stride;
        // One frame of walking: the head rises and dips with each step and leans a little from foot to foot.
        void Stroll(float speed, Vector3 way, Quaternion look, float hurry)
        {
            walked += way * (speed * Time.deltaTime); float before = stride; stride += speed * Time.deltaTime / .72f;
            if (Mathf.FloorToInt(stride) != Mathf.FloorToInt(before)) game.audioDirector.PlayAt("step", walked, .3f);
            float s = Mathf.Clamp01(speed / 1.4f), bob = Mathf.Abs(Mathf.Sin(stride * Mathf.PI));
            Eye.SetPositionAndRotation(walked + Vector3.up * (Standing - .045f * s * (1 - bob)) + Body.right * (.018f * s * Mathf.Sin(stride * Mathf.PI)),
                look * Quaternion.Euler(hurry * Noise(6, 1.7f) + .5f * s * bob, hurry * 1.3f * Noise(7, .9f), .5f * s * Mathf.Sin(stride * Mathf.PI)));
        }
        IEnumerator Outside()
        {
            var audio = game.audioDirector; var set = game.endingScenery; var who = game.endingGhost; var torch = game.player.flashlight;
            walked = Body.position; stride = 0; var way = Body.forward; var ahead = Quaternion.LookRotation(way + Vector3.down * .03f); game.SetFade(1); torch.enabled = true;
            audio.PlayUI("door_close"); audio.PlayAt("impact", walked - way, .35f, 20);
            var breath = Loop("ghost_heavy_breath", .34f); AudioSource engine = null; bool flashed = false; float brake = 0;
            game.Caption("[Night air. The fire door slams shut behind you.]", 4);
            // Nine metres on foot while the car comes up the road and stops at the barrier.
            for (float t = 0; t < 10.5f; t += Time.deltaTime)
            {
                game.SetFade(1 - Ease(t / 1.6f)); Stroll(Mathf.Lerp(1.75f, .9f, Ease(t / 5)) * Ease((8.6f - t) / 1.2f), way, ahead, Mathf.Lerp(2.4f, .8f, t / 8));
                if (breath != null) breath.volume = Mathf.Lerp(.34f, .12f, t / 9) * audio.SfxGain;
                if (engine == null && t > 1.4f) { set.Arrive(); audio.PlayAt("car_arrive", set.carTo, 1, 90); engine = Loop("car_idle", 0, set.car, 75); game.Caption("[Headlights at the gate. Someone has come for you.]", 5); }
                if (engine != null) { brake = Mathf.Clamp01((t - 1.4f) / set.driveTime); engine.pitch = Mathf.Lerp(1.3f, 1, brake); engine.volume = .85f * Mathf.InverseLerp(.45f, 1, brake) * audio.SfxGain; }
                if (brake >= 1 && !flashed) { flashed = true; StartCoroutine(FlashLamps()); }
                yield return null;
            }
            // The phone.
            audio.PlayAt("phone_buzz", Eye.position, .9f, 8); var phone = game.player.view.GetComponent<CampaignPhoneVisual>(); var hand = phone != null ? phone.handset.transform : null;
            Vector3 low = hand != null ? hand.localPosition : default, up = new Vector3(.012f, -.035f, .205f); Quaternion lowTurn = hand != null ? hand.localRotation : Quaternion.identity, upTurn = Quaternion.Euler(4, -3, 1);
            if (hand != null) { PutBack(hand); ShowMessage(hand.gameObject); }
            for (float t = 0; t < 4.6f; t += Time.deltaTime)
            {
                float p = Ease(t / .7f) * Ease((4.6f - t) / .6f); Stroll(0, way, Quaternion.Slerp(ahead, ahead * Quaternion.Euler(9, 4, 0), p), .7f);
                if (hand != null) { hand.localPosition = Vector3.Lerp(low, up, p); hand.localRotation = Quaternion.Slerp(lowTurn, upTurn, p); } torch.enabled = p < .5f;
                if (t > .8f && t - Time.deltaTime <= .8f) game.Caption("[+66 8x-xxx-0417: \"I can see you. Stay right there.\"]", 4);
                yield return null;
            }
            // Nothing but the crickets, and then not even those.
            torch.enabled = true; set.Lamps(false); audio.PlayUI("click"); if (breath != null) breath.Stop(); audio.DuckAmbience = true; game.Caption("[The headlights go out.]", 3);
            for (float t = 0; t < 1.1f; t += Time.deltaTime) { if (engine != null) { engine.pitch = Mathf.Lerp(1, .35f, t / .9f); engine.volume = (1 - Mathf.Clamp01(t / .9f)) * .85f * audio.SfxGain; } Stroll(0, way, ahead, .8f); yield return null; }
            if (engine != null) engine.Stop();
            yield return Stand(way, ahead, 1.1f); audio.PlayAt("door_open", set.car.position + Vector3.up, 1, 60); game.Caption("[A car door opens.]", 3);
            yield return Stand(way, ahead, 1.7f);
            var heart = Loop("heartbeat", .3f);
            // Each time the lamps come back he has walked on. He never hurries.
            foreach (var (gap, on, off) in new[] { (14f, 1.5f, 1.5f), (9f, 1.2f, 1.25f), (4.6f, 1.0f, 1.0f) })
            {
                who.transform.SetPositionAndRotation(walked + way * gap + Vector3.Cross(Vector3.up, way) * .25f, Quaternion.LookRotation(-way)); who.SetActive(true); set.Lamps(true); audio.PlayAt("click", set.car.position, .9f, 60);
                if (gap > 12) { audio.PlayScare("ghost_spotted", .5f, false); game.Caption("[He is standing in the light.]", 3); }
                if (heart != null) { heart.volume = Mathf.Lerp(.9f, .3f, gap / 15) * audio.SfxGain; heart.pitch = Mathf.Lerp(1.5f, 1, gap / 15); }
                for (float t = 0, step = .2f; t < on; t += Time.deltaTime)
                {
                    who.transform.position -= way * (1.15f * Time.deltaTime); if ((step -= Time.deltaTime) <= 0) { audio.PlayAt("ghost_close_step", who.transform.position, .9f, 40); step = .6f; }
                    Stroll(gap < 10 ? .55f : 0, -way, ahead, 1.6f); yield return null;
                }
                set.Lamps(false); audio.PlayAt("click", set.car.position, .9f, 60); who.SetActive(false);
                for (float t = 0, step = .25f; t < off; t += Time.deltaTime)
                {
                    if ((step -= Time.deltaTime) <= 0) { audio.PlayAt("ghost_close_step", walked + way * Mathf.Max(1, gap - 2.5f), 1, 40); step = .45f; }
                    Stroll(gap < 10 ? .6f : 0, -way, ahead, 2.2f); yield return null;
                }
            }
            if (heart != null) heart.Stop();
            Body.position = new Vector3(walked.x, Body.position.y, walked.z); torch.enabled = true; who.transform.position = walked + way * 1.5f; who.SetActive(true);
            StartCoroutine(LampsAfter(6.6f)); yield return Kill(who.transform, true);
        }
        IEnumerator FlashLamps() { var set = game.endingScenery; for (int i = 0; i < 2; i++) { set.Lamps(false); yield return Wait(.2f); set.Lamps(true); yield return Wait(.28f); } }
        IEnumerator LampsAfter(float seconds) { yield return Wait(seconds); game.endingScenery.Lamps(true); }
        IEnumerator Stand(Vector3 way, Quaternion look, float seconds) { for (float t = 0; t < seconds; t += Time.deltaTime) { Stroll(0, way, look, .9f); yield return null; } }
        void ShowMessage(GameObject handset)
        {
            if (game.phoneMessage == null) return;
            foreach (var r in handset.GetComponentsInChildren<Renderer>())
            {
                var all = r.materials; bool mine = false;
                foreach (var m in all) if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == game.phoneWallpaper) { m.SetTexture("_BaseMap", game.phoneMessage); if (m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") != null) m.SetTexture("_EmissionMap", game.phoneMessage); mine = true; }
                if (mine) r.materials = all;
            }
        }
        // The corridor some days later: a new notice beside the old one.
        IEnumerator Morning()
        {
            var set = game.endingScenery; var view = game.player.view; game.audioDirector.DuckAmbience = true; yield return Wait(1.6f);
            set.ShowMorning(view); game.player.flashlight.enabled = false; var hand = view.GetComponent<CampaignPhoneVisual>(); if (hand != null) { hand.enabled = false; hand.handset.SetActive(false); } var a = set.morning.position; var b = set.morningEnd.position; view.fieldOfView = 50;
            for (float t = 0; t < 9.5f; t += Time.deltaTime)
            {
                game.SetFade(1 - Mathf.Min(Ease(t / 1.8f), Ease((9.5f - t) / 1.6f))); Eye.SetPositionAndRotation(Vector3.Lerp(a, b, Ease(t / 8.5f)), set.morning.rotation * Quaternion.Euler(.2f * Noise(1, .4f), .25f * Noise(2, .35f), 0)); yield return null;
            }
        }
        void OnDestroy() { if (blur != null) { if (blur.profile != null) Destroy(blur.profile); Destroy(blur.gameObject); } }
    }
}
