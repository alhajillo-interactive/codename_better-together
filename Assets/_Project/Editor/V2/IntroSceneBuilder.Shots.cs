// The shot list of the intro animatic, one block per shot of Docs/v2/intro-guion-v5.md (v5.3, with the QA pass of
// Docs/v2/qa-intro-campista.md). Each block places the shot's
// camera and stages only what that camera sees: positions are cinema cheats, valid for that shot alone. Screen direction: the
// motorhome always travels +X (left to right, cameras on the -Z side); the gnomes look at it towards -X (screen left).
using BetterTogether.Cinematics;
using BetterTogether.Cinematics.Intro;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        // Comic colours by sound family (v4 lettering): impacts orange/yellow, bounces turquoise, falls and small sounds white.
        private const string Impact = "#FF8A1E", Bounce = "#3FE0D0", Plain = "#FFFFFF", Alarm = "#FF3B3B", Music = "#FFE45C";

        private static Vector3 C(float x, float y, float z) => Clearing + new Vector3(x, y, z);
        private static Vector3 K(float x, float y, float z) => Cab + new Vector3(x, y, z);
        private static Vector3 R(float x, float y = 0f, float z = 0f) => new(x, y, z);

        private static readonly Vector3 NoTurn = Vector3.zero;
        private static readonly Vector3 FaceCamera = new(0f, 180f, 0f);
        private static readonly Vector3 FaceVan = Vector3.zero;

        private static void Car(Cut cut, float fromX, float toX, IntroEase ease = IntroEase.Linear, float from = 0f, float to = 1f) =>
            Move(_caravan, cut, R(fromX), R(toX), NoTurn, NoTurn, ease, from, to);

        /// <summary>All four wheels roll forward (+X) for <paramref name="turns"/> turns. A wheel turned 180° on its own Y axis
        /// spins the other way round its local Z, so the sign comes from where its local Z points.</summary>
        private static void Spin(Cut cut, float turns = 3f)
        {
            foreach (var wheel in _wheels)
            {
                var rest = wheel == _wheelFront ? new Vector3(0f, 180f, 0f) : _wheelRest(wheel);
                var sign = Vector3.Dot(Quaternion.Euler(rest) * Vector3.forward, Vector3.forward) < 0f ? -1f : 1f;
                Turn(wheel, cut, rest, rest + new Vector3(0f, 0f, sign * 360f * turns), IntroEase.Linear);
            }
        }

        private static Vector3 _wheelRest(Transform wheel) => new(0f, Mathf.Round(wheel.localEulerAngles.y), 0f);

        /// <summary>What the goggle lenses show for a part of a cut. The gnomes have no painted eyes: awake = a glint on each lens
        /// (Open), a single flash on one lens (Wink), asleep = dull lenses (Shut).</summary>
        private enum Look { Open, Wink, Shut }

        private static void Eyes(int gnome, Look look, Cut cut, float from = 0f, float to = 1f)
        {
            var go = look switch { Look.Shut => _gnomeEyesShut[gnome], Look.Wink => _gnomeWink[gnome], _ => _gnomeEyesOpen[gnome] };
            Show(go, cut, from, to);
        }

        /// <summary>A gnome's eyes for a whole run of cuts (from the start of one to the end of another).</summary>
        private static void EyesFrom(int gnome, Look look, Cut first, float from, Cut last, float to)
        {
            var go = look switch { Look.Shut => _gnomeEyesShut[gnome], Look.Wink => _gnomeWink[gnome], _ => _gnomeEyesOpen[gnome] };
            var track = (UnityEngine.Timeline.ActivationTrack)Track<UnityEngine.Timeline.ActivationTrack>(go, "active", go, _castGroup, false);
            var clip = track.CreateDefaultClip();
            clip.start = first.At(from);
            clip.duration = System.Math.Max(1.0 / 60.0, last.At(to) - clip.start);
            clip.displayName = first.Id;
        }

        /// <summary>The gnome's eyebrow: its hat tip rotates (X: negative perks it up, positive droops it forward; Z: sideways).</summary>
        private static void Cap(int gnome, Cut cut, Vector3 from, Vector3 to, IntroEase ease, float start, float end)
        {
            if (_gnomeHat[gnome] != null)
                Turn(_gnomeHat[gnome], cut, from, to, ease, start, end);
        }

        /// <summary>The goggle glints pop or squint (scale of the glint pivot).</summary>
        private static void Glints(int gnome, Cut cut, Vector3 from, Vector3 to, IntroEase ease, float start, float end) =>
            Squash(_gnomeEyes[gnome], cut, from, to, ease, start, end);

        /// <summary>A shiver: short shake clips back to back (each fades out, so the tremble keeps restarting) at about 20 Hz.</summary>
        private static void Tremble(Transform part, Cut cut, Vector3 position, Vector3 euler, float amplitude, float start, float end, int parts = 4)
        {
            var step = (end - start) / parts;
            for (var k = 0; k < parts; k++)
                Move(part, cut, position, position, euler, euler, IntroEase.Linear, start + k * step, start + (k + 1) * step, 0f, amplitude).ShakeFrequency = 20f;
        }

        private static void Gnome(int i, Cut cut, Vector3 position, Vector3 euler, float from = 0f, float to = 1f) => Hold(_gnomes[i], cut, position, euler, from, to);

        /// <summary>The three gnomes in a row, facing <paramref name="euler"/>.</summary>
        private static void Row(Cut cut, float z, Vector3 euler, float spacing = 0.7f)
        {
            for (var i = 0; i < 3; i++)
                Gnome(i, cut, C((i - 1) * spacing, 0f, z), euler);
        }

        /// <summary>Old man sitting in the cab, facing the windshield (+X).</summary>
        private static void InCab(Cut cut, PuppetPose pose, float crooked = 0f)
        {
            Hold(_puppet.transform, cut, K(-0.2f, 0f, 0f), new Vector3(0f, 90f, 0f));
            Pose(_puppet, cut, pose, false, crooked);
        }

        /// <summary>Back-and-forth rotation of a part (a waving arm or hand), as alternating clips.</summary>
        private static void Wave(Transform part, Cut cut, Vector3 a, Vector3 b, int swings, float from, float to)
        {
            var step = (to - from) / swings;
            for (var i = 0; i < swings; i++)
                Turn(part, cut, i % 2 == 0 ? a : b, i % 2 == 0 ? b : a, IntroEase.InOut, from + i * step, from + (i + 1) * step);
        }

        /// <summary>His own hand in the foreground of a point-of-view shot, waving (a child of the shot's camera).</summary>
        private static void WavingHand(Cut cut)
        {
            var skin = Mat("Piel", "#F3C9A8");
            // C3.D: inside the view lens (centred on the screen), not at the bottom left outside it.
            var hand = Pivot(cut.Camera.transform, "ManoSaludo", new Vector3(0.08f, -0.15f, 0.5f));
            hand.localScale = Vector3.one * 0.7f;
            Prim(hand, "Manga", PrimitiveType.Capsule, new Vector3(0f, -0.14f, 0f), new Vector3(0.07f, 0.12f, 0.07f), _white);
            Prim(hand, "Palma", PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0f), new Vector3(0.1f, 0.12f, 0.04f), skin);
            for (var i = 0; i < 4; i++)
                Prim(hand, "Dedo", PrimitiveType.Capsule, new Vector3(-0.036f + i * 0.024f, 0.12f, 0f), new Vector3(0.02f, 0.035f, 0.02f), skin);
            Prim(hand, "Pulgar", PrimitiveType.Capsule, new Vector3(0.06f, 0.05f, 0f), new Vector3(0.02f, 0.03f, 0.02f), skin, new Vector3(0f, 0f, -50f));
            Show(hand.gameObject, cut);
            Wave(hand, cut, new Vector3(0f, 0f, 22f), new Vector3(0f, 0f, -22f), 6, 0.1f, 0.95f);
        }

        /// <summary>The rabbit's eyes pop wide (the cartoon take) or settle back.</summary>
        private static void Eyes(Cut cut, float fromSize, float toSize, float from = 0f, float to = 1f, IntroEase ease = IntroEase.OutBack) =>
            Squash(_rabbitEyes, cut, Vector3.one * fromSize, Vector3.one * toSize, ease, from, to);

        /// <summary>C9.B: scales the camp props (grill, table, chair, cooler, tent) to zero for the cut, so a close-up has a clean
        /// background; the next cut that needs them puts the scale back.</summary>
        private static void HideCampProps(Cut cut, bool chairToo)
        {
            for (var i = 0; i < _campProps.Count; i++)
                if (i != 2 || chairToo)
                    Squash(_campProps[i], cut, Vector3.zero, Vector3.zero, IntroEase.Linear);
        }

        private static void Shots()
        {
            // ================= Act 1 — The road: the rabbit =================

            // The opening (shots 1-2), composed like the classic Cotopaxi photographs: the volcano owns the upper frame, the
            // Limpiopungo mirrors it in the middle ground, golden páramo in front, the road and the tiny van crossing between.
            var craneFrom = new Vector3(-300f, Hills(-300f, -110f) + 30f, -110f);
            var craneTo = new Vector3(OpeningX, Hills(OpeningX, -26f) + 6f, -26f);
            var volcanoLook = new Vector3(-150f, craneFrom.y + 330f, 2200f);
            OpeningForeground(Group("Set_Apertura"), craneTo, volcanoLook);
            OpeningHeroes(Group("Set_ApertureHeroes"), craneTo);
            // QA G9: a glimpse of the impossible colours on the horizon of the normal valley (the payoff comes after the bend),
            // on the right of the opening's frame and far down the road behind the rabbit.
            var hints = Group("Set_HorizonteMagico");
            // Far and small: a speck of impossible colour on the horizon, a promise, not a reveal of the forest.
            MagicHint(hints, craneTo, volcanoLook, 1100f, 20f, 30f);
            // The crane descends through the valley: nothing may stand on its path (a tree there blanks whole frames).
            for (var i = _forest.Count - 1; i >= 0; i--)
            {
                var tree = _forest[i].tree;
                if (tree == null)
                    continue;
                var p = new Vector2(tree.position.x, tree.position.z);
                var a = new Vector2(craneFrom.x, craneFrom.z);
                var ab = new Vector2(craneTo.x, craneTo.z) - a;
                var k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(p, a + ab * k) < 14f)
                {
                    Object.DestroyImmediate(tree.gameObject);
                    _forest.RemoveAt(i);
                }
            }
            // Plano 1 (approved idea, 2026-11-29): replaces the old black screen and aerial crane (IntroSceneBuilder.Opening.cs).
            var s1 = OpeningShot();

            var s3 = Shot("3", 2.0f, "G lateral, travelling paralelo", "A toda velocidad; el mapa enorme tapa el parabrisas desde dentro.", "Motor.",
                R(-237f, 1.8f, -14f), R(-235f, 1.6f, 0f), 40f);
            CameraMove(s3, R(-193f, 1.8f, -14f), R(-191f, 1.6f, 0f), ease: IntroEase.Linear);
            Car(s3, -240f, -196f);
            Spin(s3, 8f);
            // The owner's carelessness stays on the van in the next road shot (same side faces the camera).
            Show(_carelessDetails[0], s1);
            Show(_carelessDetails[0], s3);
            // C3.C5: the llama by the scarecrow follows the van with its head (it faces the road; the van drives to its left).
            if (_watchLlama != null)
                Turn(_watchLlama, s3, new Vector3(0f, -55f, 0f), new Vector3(0f, 60f, 0f), IntroEase.InOut, 0f, 1f);

            // C5.A: "he drives with his knees". Seen from outside, high enough to clear the door: his knees under the wheel, both
            // hands busy holding the map up to his nose (the legs are shown only in this cut).
            var s4 = Shot("4", 1.8f, "PP por la ventanilla", "Lee el mapa con la nariz pegada y conduce con las rodillas.", "Papel.",
                K(0.6f, 1.75f, -2.5f), K(0.2f, 1.15f, 0f), 34f);
            Hold(_puppet.transform, s4, K(-0.2f, 0f, 0f), new Vector3(0f, 90f, 0f));
            Pose(_puppet, s4, PuppetPose.Sit, true);
            Show(_mapHands, s4);
            var faceAt = _cabEyes + new Vector3(0.2f, -0.04f, 0f);
            Move(_map, s4, faceAt + new Vector3(0.1f, 0f, 0f), faceAt + new Vector3(0.07f, 0.02f, 0.02f), new Vector3(0f, 68f, 0f), new Vector3(4f, 68f, 6f), IntroEase.InOut);
            Squash(_map, s4, Vector3.one * 1.1f, Vector3.one * 1.1f, IntroEase.Linear);
            Backdrop(s4, "#A9BCD3", 3.4f); // C10.A: plain light cold cabin colour (the dark violet backdrop swallowed his nose and the map)

            var s5 = Shot("5", 2.6f, "SUBJ a través de sus gafas", "El mapa nítido, pegado a los ojos. Lo baja: la carretera es un borrón con una manchita marrón (el conejo). Lo vuelve a subir.",
                "Respiración y papel.", R(-185.6f, 2.3f, -0.4f), R(-120f, 1.6f, -0.4f), 40f);
            CameraMove(s5, R(-175.6f, 2.3f, -0.4f), R(-110f, 1.6f, -0.4f), ease: IntroEase.Linear);
            Overlay(s5, IntroScreenKind.Glasses);
            Show(_mapHands, s5);
            Car(s5, -190f, -180f);
            Squash(_map, s5, Vector3.one, Vector3.one, IntroEase.Linear);
            {
                // The map travels with the eye: up, lowered, held down, raised again.
                Vector3 Up(float t) => R(-185.25f + 10f * t, 2.3f, -0.4f);
                Vector3 Down(float t) => R(-185.25f + 10f * t, 1.75f, -0.4f);
                var e = new Vector3(0f, 90f, 0f);
                Move(_map, s5, Up(0f), Up(0.3f), e, e, IntroEase.Linear, 0f, 0.3f);
                Move(_map, s5, Up(0.3f), Down(0.45f), e, e + new Vector3(0f, 0f, 8f), IntroEase.InOut, 0.3f, 0.45f);
                Move(_map, s5, Down(0.45f), Down(0.78f), e + new Vector3(0f, 0f, 8f), e + new Vector3(0f, 0f, 8f), IntroEase.Linear, 0.45f, 0.78f);
                Move(_map, s5, Down(0.78f), Up(0.92f), e + new Vector3(0f, 0f, 8f), e, IntroEase.InOut, 0.78f, 0.92f);
                Move(_map, s5, Up(0.92f), Up(1f), e, e, IntroEase.Linear, 0.92f, 1f);
            }

            var rabbitSouth = FaceCamera;
            var s6 = Shot("6", 1.8f, "GG de la carretera vacía, simétrico", "La carretera como eje. En medio, diminuto, el conejo come una flor.", "Pájaros; el motor, muy lejano.",
                R(-59f, 1.0f, 0.05f), R(-70f, 0.62f, 0f), 50f); // C4.A: on the road axis, 11 m from him: he is one tenth of the frame height
            Hold(_rabbit, s6, Rabbit, rabbitSouth);
            Show(_rabbitFlower, s6);
            Eyes(s6, 1f, 1f, 0f, 1f, IntroEase.Linear);
            // Each eye has its own scale track (used in 21): this first clip pins both open, because a track holds its first clip
            // before it starts.
            OpenEye(false, s6, 1f, 1f, IntroEase.Linear, 0f, 1f);
            OpenEye(true, s6, 1f, 1f, IntroEase.Linear, 0f, 1f);
            Turn(_rabbitEarL, s6, new Vector3(-65f, 0f, -20f), new Vector3(-65f, 0f, -20f), IntroEase.Linear);
            Turn(_rabbitEarR, s6, new Vector3(-65f, 0f, 20f), new Vector3(-65f, 0f, 20f), IntroEase.Linear);
            Slide(_rabbitJaw, s6, new Vector3(0f, -0.09f, 0.09f), new Vector3(0f, -0.09f, 0.09f), IntroEase.Linear, 0f, 1f, 0.012f);

            var s7 = Shot("7", 1.0f, "PM del conejo a ras de suelo", "Levanta las orejas y deja de masticar.", "El motor sube.",
                R(-70f, 0.55f, -2.3f), R(-70f, 0.68f, 0f), 35f);
            Hold(_rabbit, s7, Rabbit, rabbitSouth);
            Show(_rabbitFlower, s7);
            Slide(_rabbitJaw, s7, new Vector3(0f, -0.09f, 0.09f), new Vector3(0f, -0.09f, 0.09f), IntroEase.Linear, 0f, 0.3f, 0.012f);
            Turn(_rabbitEarL, s7, new Vector3(-65f, 0f, -20f), new Vector3(8f, 0f, -4f), IntroEase.OutBack, 0.2f, 0.45f);
            Turn(_rabbitEarR, s7, new Vector3(-65f, 0f, 20f), new Vector3(8f, 0f, 4f), IntroEase.OutBack, 0.25f, 0.5f);
            Word(s7, "!", Plain, new Vector2(0.56f, 0.8f), 0.3f, 1f, 0.8f, 6f);

            // Over his shoulder and far enough back that both hands (at the map's sides) stay in frame while it turns over.
            var s8 = Shot("8", 0.8f, "PD de las manos", "Gira el mapa al revés y asiente, satisfecho.", "Papel.",
                _cabEyes + new Vector3(0.05f, 0.22f, -0.42f), _cabEyes + new Vector3(0.62f, -0.18f, 0.02f), 58f);
            InCab(s8, PuppetPose.ReadMap);
            Show(_mapHands, s8);
            Move(_map, s8, _cabEyes + new Vector3(0.62f, -0.1f, 0f), _cabEyes + new Vector3(0.62f, -0.1f, 0f), new Vector3(0f, 90f, 0f), new Vector3(0f, 90f, 180f), IntroEase.OutBack, 0.1f, 0.6f);
            Squash(_map, s8, Vector3.one, Vector3.one, IntroEase.Linear);

            // The alternating montage grows strictly (QA G3): 9 is the farthest step, a quarter of the frame on the tele lens, from
            // the same low axis as 13 and 17; the grille filling the frame is saved for 19.
            var s9 = Shot("9", 0.7f, "G frontal, tele, a ras de suelo", "La caravana aparece al fondo de la recta: una cuarta parte del cuadro.", "El motor ruge.",
                R(-74f, 0.6f, 0.25f), R(-104f, 1.5f, 0f), 20f);
            CameraMove(s9, R(-74f, 0.6f, 0.25f), R(-104f, 1.5f, 0f), shake: 0.012f);
            Car(s9, -105.3f, -101.3f); // C13.A: 25 % of the frame height (was 15 %; C4.A: van ~3 m high, tele 20 degrees) (van ~3 m high, tele 20 degrees, ~57 m away)
            Spin(s9, 2f);

            // His right eye, measured on the model (the old guessed point was his nose).
            var eyeBall = _rabbitEyes.Find("OjoD");
            var eye = Rabbit + Quaternion.Euler(rabbitSouth) * (_rabbit.InverseTransformPoint(eyeBall.position) * _rabbit.localScale.x);
            var s10 = Shot("10", 1.0f, "PPP del ojo del conejo, dolly zoom", "En su pupila, la caravana reflejada se hace cada vez más grande.", "Un tono agudo que sube.",
                eye + new Vector3(0f, 0f, -0.44f), eye, 18f);
            // Dolly zoom that keeps one eye filling the frame (a real PPP: no second eye, no nose).
            CameraMove(s10, eye + new Vector3(0f, 0f, -0.22f), eye, 36f, IntroEase.Linear);
            Hold(_rabbit, s10, Rabbit, rabbitSouth);
            Show(_rabbitReflection.gameObject, s10);
            Eyes(s10, 1.3f, 1.3f, 0f, 1f, IntroEase.Linear);
            Squash(_rabbitReflection, s10, Vector3.one * 0.2f, Vector3.one * 0.8f, IntroEase.In); // C13.A: 0.2 -> 0.8 of the iris; C7.A: it grows inside the pupil, never past it
            EyelidFrame(s10);
            Turn(_rabbitEarL, s10, new Vector3(8f, 0f, -4f), new Vector3(8f, 0f, -4f), IntroEase.Linear);
            Turn(_rabbitEarR, s10, new Vector3(8f, 0f, 4f), new Vector3(8f, 0f, 4f), IntroEase.Linear);

            var s11 = Shot("11", 0.5f, "PD de las gafas", "Ojos nadando tras el cristal. Parpadea, feliz.", "—",
                _cabEyes + new Vector3(0.95f, -0.04f, 0.02f), _cabEyes + new Vector3(0f, -0.02f, 0f), 30f);
            // C7.A: pulled back so the frame, the glass and the glints read (a slow push-in), on a pale backdrop, not black.
            CameraMove(s11, _cabEyes + new Vector3(0.78f, -0.04f, 0.02f), _cabEyes + new Vector3(0f, -0.02f, 0f), 30f, IntroEase.Linear);
            GlassesShine(s11);
            InCab(s11, PuppetPose.Idle);
            Hold(_map, s11, K(0.4f, 0.9f, 0f), new Vector3(60f, 90f, 0f));

            var s12 = Shot("12", 1.1f, "PM del conejo, frontal", "Toma de cartoon: las pupilas se convierten en dos caravanitas y se le cae la mandíbula hasta el suelo.",
                "«Clonc» de la mandíbula.", R(-70f, 0.6f, -2.3f), R(-70f, 0.62f, 0f), 35f);
            Hold(_rabbit, s12, Rabbit, rabbitSouth);
            // C2.A1 (critique 3): anticipation (eyes 0.8, body 0.9), eyes pop to 1.8 and settle to 1.55, the van-pupils come in,
            // the jaw falls with In all the way to the asphalt (measured), a 0.03 rebound and CLONC, then a rigid hold with the ears
            // vibrating +-4 degrees at about 25 Hz.
            // C13.A (critique point 4): anticipation 0-0.2 (pupils 0.5, body 0.9), the take at 0.25 (van-pupils, body stretched 1.2,
            // ears straight up), the jaw drops to the asphalt in 2 frames at 0.55-0.61 (0.06 of 1.1 s), rigid hold from 0.6.
            Show(_rabbitCaravanPupils, s12, 0.25f, 1f);
            Squash(_rabbitCaravanPupils.transform, s12, Vector3.one * 0.2f, Vector3.one, IntroEase.OutBack, 0.25f, 0.33f);
            Squash(_rabbit, s12, RabbitScale(1f, 1f, 1f), RabbitScale(1.08f, 0.9f, 1.08f), IntroEase.InOut, 0f, 0.2f);
            Squash(_rabbit, s12, RabbitScale(1.08f, 0.9f, 1.08f), RabbitScale(0.88f, 1.2f, 0.88f), IntroEase.Out, 0.2f, 0.26f);
            Squash(_rabbit, s12, RabbitScale(0.88f, 1.2f, 0.88f), RabbitScale(0.88f, 1.2f, 0.88f), IntroEase.Linear, 0.26f, 0.5f);
            Squash(_rabbit, s12, RabbitScale(0.88f, 1.2f, 0.88f), RabbitScale(1f, 1f, 1f), IntroEase.InOut, 0.5f, 0.62f);
            Eyes(s12, 1f, 0.5f, 0f, 0.2f, IntroEase.InOut);
            Eyes(s12, 0.5f, 1.8f, 0.2f, 0.26f, IntroEase.Out);
            Eyes(s12, 1.8f, 1.55f, 0.26f, 0.4f, IntroEase.InOut);
            Eyes(s12, 1.55f, 1.55f, 0.4f, 1f, IntroEase.Linear);
            var jawRest = new Vector3(0f, -0.09f, 0.09f);
            Slide(_rabbitJaw, s12, jawRest, jawRest, IntroEase.Linear, 0f, 0.55f);
            Slide(_rabbitJaw, s12, jawRest, new Vector3(0f, JawFloorY, 0.09f), IntroEase.In, 0.55f, 0.61f);
            Slide(_rabbitJaw, s12, new Vector3(0f, JawFloorY, 0.09f), new Vector3(0f, JawFloorY + 0.03f, 0.09f), IntroEase.Out, 0.61f, 0.65f);
            Slide(_rabbitJaw, s12, new Vector3(0f, JawFloorY + 0.03f, 0.09f), new Vector3(0f, JawFloorY, 0.09f), IntroEase.In, 0.65f, 0.69f);
            Slide(_rabbitJaw, s12, new Vector3(0f, JawFloorY, 0.09f), new Vector3(0f, JawFloorY, 0.09f), IntroEase.Linear, 0.69f, 1f);
            var mouthFloor = -(JawFloorY + 0.09f);
            Squash(_rabbitMouth, s12, new Vector3(1f, 0.001f, 1f), new Vector3(1f, 0.001f, 1f), IntroEase.Linear, 0f, 0.55f);
            Squash(_rabbitMouth, s12, new Vector3(1f, 0.001f, 1f), new Vector3(1f, mouthFloor, 1f), IntroEase.In, 0.55f, 0.61f);
            Squash(_rabbitMouth, s12, new Vector3(1f, mouthFloor, 1f), new Vector3(1f, mouthFloor - 0.03f, 1f), IntroEase.Out, 0.61f, 0.65f);
            Squash(_rabbitMouth, s12, new Vector3(1f, mouthFloor - 0.03f, 1f), new Vector3(1f, mouthFloor, 1f), IntroEase.In, 0.65f, 0.69f);
            Squash(_rabbitMouth, s12, new Vector3(1f, mouthFloor, 1f), new Vector3(1f, mouthFloor, 1f), IntroEase.Linear, 0.69f, 1f);
            Turn(_rabbitEarL, s12, new Vector3(8f, 0f, -4f), new Vector3(8f, 0f, -4f), IntroEase.Linear, 0f, 0.2f);
            Turn(_rabbitEarR, s12, new Vector3(8f, 0f, 4f), new Vector3(8f, 0f, 4f), IntroEase.Linear, 0f, 0.2f);
            Turn(_rabbitEarL, s12, new Vector3(8f, 0f, -4f), new Vector3(-6f, 0f, -1f), IntroEase.OutBack, 0.2f, 0.27f);
            Turn(_rabbitEarR, s12, new Vector3(8f, 0f, 4f), new Vector3(-6f, 0f, 1f), IntroEase.OutBack, 0.2f, 0.27f);
            Turn(_rabbitEarL, s12, new Vector3(-6f, 0f, -1f), new Vector3(-6f, 0f, -1f), IntroEase.Linear, 0.27f, 0.61f);
            Turn(_rabbitEarR, s12, new Vector3(-6f, 0f, 1f), new Vector3(-6f, 0f, 1f), IntroEase.Linear, 0.27f, 0.61f);
            Shiver(_rabbitEarL, s12, new Vector3(-8f, 0f, -4f), new Vector3(4f, 0f, -4f), 25f, 0.61f, 1f);
            Shiver(_rabbitEarR, s12, new Vector3(-8f, 0f, 4f), new Vector3(4f, 0f, 4f), 25f, 0.61f, 1f);

            // Beside the impact, never over the body.
            Word(s12, "CLONK!", Plain, new Vector2(0.8f, 0.24f), 0.6f, 1f, 0.55f, 10f);

            var s13 = Shot("13", 0.6f, "G frontal, tele, a ras de suelo", "La caravana por la carretera; el bull bar ya ocupa medio cuadro.", "El motor sube.",
                R(-89f, 0.6f, 0.25f), R(-103f, 1.6f, 0f), 22f);
            CameraMove(s13, R(-89f, 0.6f, 0.25f), R(-103f, 1.6f, 0f), shake: 0.025f);
            Car(s13, -108f, -102f); // C13.A: 50 % of the frame height (was 45 %)
            Spin(s13);

            var s14 = Shot("14", 0.8f, "PM del conejo, picado suave", "Un rayo de luz desde arriba. Junta las patas y reza mirando al cielo.", "Coro celestial cortito.",
                R(-70f, 0.75f, -2.3f), R(-70f, 0.88f, 0f), 38f);
            // C13.A (critique point 11): the ray lights at 0.1; at 0.2 he looks up (+30 degrees), joins the paws (body stretched
            // 1.1) and his ears go straight up, so the prayer reads as hope, not sadness.
            Show(_rabbitPaws, s14, 0.2f, 1f);
            Squash(_rabbit, s14, RabbitScale(1f, 1f, 1f), RabbitScale(1f, 1f, 1f), IntroEase.Linear, 0f, 0.2f);
            Squash(_rabbit, s14, RabbitScale(1f, 1f, 1f), RabbitScale(0.95f, 1.1f, 0.95f), IntroEase.OutBack, 0.2f, 0.32f);
            Squash(_rabbit, s14, RabbitScale(0.95f, 1.1f, 0.95f), RabbitScale(0.95f, 1.1f, 0.95f), IntroEase.Linear, 0.32f, 1f);
            Turn(_rabbitEarL, s14, new Vector3(8f, 0f, -4f), new Vector3(8f, 0f, -4f), IntroEase.Linear, 0f, 0.2f);
            Turn(_rabbitEarR, s14, new Vector3(8f, 0f, 4f), new Vector3(8f, 0f, 4f), IntroEase.Linear, 0f, 0.2f);
            Turn(_rabbitEarL, s14, new Vector3(8f, 0f, -4f), new Vector3(-8f, 0f, -1f), IntroEase.OutBack, 0.2f, 0.32f);
            Turn(_rabbitEarR, s14, new Vector3(8f, 0f, 4f), new Vector3(-8f, 0f, 1f), IntroEase.OutBack, 0.2f, 0.32f);
            Turn(_rabbitEarL, s14, new Vector3(-8f, 0f, -1f), new Vector3(-8f, 0f, -1f), IntroEase.Linear, 0.32f, 1f);
            Turn(_rabbitEarR, s14, new Vector3(-8f, 0f, 1f), new Vector3(-8f, 0f, 1f), IntroEase.Linear, 0.32f, 1f);
            Squash(_rabbitPaws.transform, s14, Vector3.one, Vector3.one, IntroEase.Linear); // pins the paws' scale before 18 (a track holds its first clip)
            Squash(_rabbitMouth, s14, new Vector3(1f, 0.001f, 1f), new Vector3(1f, 0.001f, 1f), IntroEase.Linear);
            Eyes(s14, 1.3f, 1.3f, 0f, 1f, IntroEase.Linear);
            // He stays facing us (paws joined on his chest, face lit) and only tips his head back to the sky: tilting the whole
            // body showed us his back.
            Hold(_rabbit, s14, Rabbit, rabbitSouth, 0f, 0.2f);
            Move(_rabbit, s14, Rabbit, Rabbit + new Vector3(0f, 0.12f, 0f), rabbitSouth, rabbitSouth + new Vector3(-10f, 0f, 0f), IntroEase.OutBack, 0.2f, 0.4f);
            Hold(_rabbit, s14, Rabbit + new Vector3(0f, 0.12f, 0f), rabbitSouth + new Vector3(-10f, 0f, 0f), 0.4f, 1f);
            Turn(_rabbitHead, s14, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.2f);
            Turn(_rabbitHead, s14, NoTurn, new Vector3(-30f, 0f, 0f), IntroEase.OutBack, 0.2f, 0.32f);
            Turn(_rabbitHead, s14, new Vector3(-30f, 0f, 0f), new Vector3(-30f, 0f, 0f), IntroEase.Linear, 0.32f, 1f);
            Slide(_rabbitJaw, s14, new Vector3(0f, -0.09f, 0.09f), new Vector3(0f, -0.09f, 0.09f), IntroEase.Linear);
            Show(_holyLight, s14, 0.1f, 1f);
            Word(s14, "♪", Music, new Vector2(0.7f, 0.86f), 0.2f, 1f, 0.7f, 0f);

            var s15 = Shot("15", 0.5f, "PD de las ruedas, a ras de asfalto", "Las ruedas todoterreno cruzan el cuadro rozando la cámara, levantando gravilla.", "Motor y gravilla.",
                R(-86f, 0.55f, -2.3f), R(-86f, 0.55f, -1.1f), 40f, 0f, 1.5f);
            Car(s15, -92f, -80f);
            Spin(s15, 4f);

            var s16 = Shot("16", 0.9f, "G del conejo", "Intenta huir: las piernas giran como un molinillo y levantan polvo… y no avanza ni un centímetro.", "Piernas acelerando.",
                R(-70.2f, 0.6f, -2.6f), R(-70.2f, 0.45f, 0f), 40f);
            Show(_rabbitBlur, s16, 0.1f, 1f);
            Show(_rabbitDust, s16, 0.1f, 1f);
            Eyes(s16, 1.45f, 1.45f, 0f, 1f, IntroEase.Linear);
            // Three-quarters to the lens (running right, away from the van): we see his panicked face and the blurred wheel of legs.
            // C2.A1 (critique 10): he leans back 10 degrees (anticipation), lunges forward 25 with a Z stretch of 1.15, the ears
            // stream back 50 degrees and flutter, the legs spin from 0.15 and the body bounces; ZUUUM becomes a skid.
            var fleeing = new Vector3(0f, 125f, 0f);
            Move(_rabbit, s16, Rabbit, Rabbit, fleeing, fleeing + new Vector3(-10f, 0f, 0f), IntroEase.InOut, 0f, 0.12f);
            Move(_rabbit, s16, Rabbit, Rabbit, fleeing + new Vector3(-10f, 0f, 0f), fleeing + new Vector3(25f, 0f, 0f), IntroEase.Out, 0.12f, 0.2f);
            Move(_rabbit, s16, Rabbit, Rabbit, fleeing + new Vector3(25f, 0f, 0f), fleeing + new Vector3(25f, 0f, 0f), IntroEase.Linear, 0.2f, 1f, 0f, 0.02f);
            Squash(_rabbit, s16, RabbitScale(1f, 1f, 1f), RabbitScale(1f, 1f, 1f), IntroEase.Linear, 0f, 0.12f);
            Squash(_rabbit, s16, RabbitScale(1f, 1f, 1f), RabbitScale(0.94f, 0.94f, 1.15f), IntroEase.Out, 0.12f, 0.2f);
            Squash(_rabbit, s16, RabbitScale(0.94f, 0.94f, 1.15f), RabbitScale(1f, 1f, 1f), IntroEase.InOut, 0.2f, 0.32f);
            Turn(_rabbitHead, s16, NoTurn, NoTurn, IntroEase.Linear);
            Turn(_rabbitLegs, s16, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.15f);
            Turn(_rabbitLegs, s16, NoTurn, new Vector3(4320f, 0f, 0f), IntroEase.In, 0.15f, 1f);
            Turn(_rabbitEarL, s16, new Vector3(8f, 0f, -4f), new Vector3(-50f, 0f, -6f), IntroEase.Out, 0.12f, 0.2f);
            Turn(_rabbitEarR, s16, new Vector3(8f, 0f, 4f), new Vector3(-50f, 0f, 6f), IntroEase.Out, 0.12f, 0.2f);
            Shiver(_rabbitEarL, s16, new Vector3(-42f, 0f, -6f), new Vector3(-58f, 0f, -6f), 8f, 0.2f, 1f);
            Shiver(_rabbitEarR, s16, new Vector3(-58f, 0f, 6f), new Vector3(-42f, 0f, 6f), 8f, 0.2f, 1f);
            Word(s16, "ZUUUM", Plain, new Vector2(0.2f, 0.78f), 0.2f, 0.5f, 0.55f, -4f);
            Word(s16, "ZZZIP!", Plain, new Vector2(0.2f, 0.78f), 0.5f, 1f, 0.5f, 4f);

            var s17 = Shot("17", 0.4f, "G frontal, tele, a ras de suelo", "La caravana llena casi todo el cuadro: ya está encima.", "El motor ruge.",
                R(-71.5f, 0.5f, 0.25f), R(-80.5f, 1.6f, 0f), 22f);
            CameraMove(s17, R(-71.5f, 0.5f, 0.25f), R(-80.5f, 1.6f, 0f), shake: 0.04f);
            Car(s17, -82.2f, -81.6f); // C4.A: 85 % of the frame height (9 m away)
            Spin(s17, 1f);

            // Lying on his back ALONG the road line (head to screen left in the top shot), so from above he reads as lying down,
            // not as standing seen from the top.
            var lying = new Vector3(-90f, 90f, 0f);
            var lyingAt = Rabbit + new Vector3(0f, 0.25f, 0f);
            var s18 = Shot("18", 1.4f, "PM cenital del conejo", "Se rinde: rosa en la boca, bocarriba sobre la línea, patas cruzadas, ojos cerrados.", "Un violín triste.",
                R(-70.3f, 1.25f, -2.6f), R(-70.3f, 0.15f, 0f), 40f); // C6.A: seen from the side and above so the gesture reads (rose in mouth, paws crossed, eyes shut) with the roadside behind him
            // C2.A1 (critique 9), step by step: he sighs (Y 0.85, ears down 60), the rose pops in, he falls like a board (In) with a
            // 0.02 rebound, crosses the paws, closes his eyes, hold.
            Hold(_rabbit, s18, Rabbit, new Vector3(0f, 90f, 0f), 0f, 0.3f);
            Move(_rabbit, s18, Rabbit, lyingAt, new Vector3(0f, 90f, 0f), lying, IntroEase.In, 0.3f, 0.5f);
            Move(_rabbit, s18, lyingAt, lyingAt + new Vector3(0f, 0.02f, 0f), lying, lying, IntroEase.Out, 0.5f, 0.53f);
            Move(_rabbit, s18, lyingAt + new Vector3(0f, 0.02f, 0f), lyingAt, lying, lying, IntroEase.In, 0.53f, 0.56f);
            Hold(_rabbit, s18, lyingAt, lying, 0.56f, 1f);
            Squash(_rabbit, s18, RabbitScale(1f, 1f, 1f), RabbitScale(1.06f, 0.85f, 1.06f), IntroEase.InOut, 0f, 0.2f);
            Squash(_rabbit, s18, RabbitScale(1.06f, 0.85f, 1.06f), RabbitScale(1f, 1f, 1f), IntroEase.OutBack, 0.2f, 0.3f);
            Turn(_rabbitEarL, s18, new Vector3(8f, 0f, -4f), new Vector3(60f, 0f, -6f), IntroEase.InOut, 0f, 0.2f);
            Turn(_rabbitEarR, s18, new Vector3(8f, 0f, 4f), new Vector3(60f, 0f, 6f), IntroEase.InOut, 0f, 0.2f);
            Turn(_rabbitEarL, s18, new Vector3(60f, 0f, -6f), new Vector3(60f, 0f, -6f), IntroEase.Linear, 0.2f, 1f);
            Turn(_rabbitEarR, s18, new Vector3(60f, 0f, 6f), new Vector3(60f, 0f, 6f), IntroEase.Linear, 0.2f, 1f);
            Turn(_rabbitLegs, s18, NoTurn, NoTurn, IntroEase.Linear);
            Slide(_rabbitJaw, s18, new Vector3(0f, -0.09f, 0.09f), new Vector3(0f, -0.09f, 0.09f), IntroEase.Linear);
            Show(_rabbitRose, s18, 0.2f, 1f);
            Squash(_rabbitRose.transform, s18, Vector3.zero, Vector3.one, IntroEase.OutBack, 0.2f, 0.3f);
            Show(_rabbitPaws, s18, 0.55f, 1f);
            Squash(_rabbitPaws.transform, s18, Vector3.one * 0.3f, Vector3.one, IntroEase.OutBack, 0.55f, 0.7f);
            // Eyes open until 0.75, then they close.
            Eyes(s18, 1f, 1f, 0f, 0.75f, IntroEase.Linear);
            Squash(_rabbitEyes, s18, Vector3.one, new Vector3(1.1f, 0.1f, 1f), IntroEase.InOut, 0.75f, 0.85f);
            Squash(_rabbitEyes, s18, new Vector3(1.1f, 0.1f, 1f), new Vector3(1.1f, 0.1f, 1f), IntroEase.Linear, 0.85f, 1f);

            var s19 = Shot("19", 0.3f, "PD de la parrilla, casi tocando el objetivo", "—", "El motor al máximo. Corte en seco al silencio.",
                R(-73.3f, 1.0f, -0.15f), R(-74.2f, 1.0f, 0f), 30f);
            Car(s19, -78.4f, -78f);

            // C5.A: ground-level profile. He lies stiff on his back in the middle of the frame (rose on his chest like at a funeral,
            // eyes wide open), a huge wheel at each edge, and the violet chassis with its orange springs cuts the top third; the
            // light behind shows the gap between the chassis and his belly.
            // C6.A: "the decal" (Tex Avery). The gap under the chassis can't be shown, so the van stays BEHIND the lens: front camera at
            // his eye height, he fills a third of the frame, sees it coming (anticipation), is flattened to a decal while its shadow
            // darkens the frame and the wind lines rush past, then pops back with bristling fur and the flower reduced to a stem.
            var s20 = Shot("20", 1.9f, "G frontal a ras de asfalto, a la altura de los ojos", "Ve llegar la caravana (detrás de la cámara), se aplasta como una pegatina bajo su sombra y vuelve con un POP, con el pelo erizado y la flor sin pétalos.",
                "Rugido que pasa, efecto Doppler.", R(-70.95f, 1.7f, -3.0f), R(-70.95f, 0.05f, 0f), 34f);
            // C10.A: the camera looks down at ~30 degrees so the flattened rabbit reads as a sticker (his whole silhouette, rose and eyes)
            // on the grey asphalt, not as a sliver seen edge-on.
            // The van is out of frame (it runs behind the camera's side in this beat); 20b starts it from -50.
            Hold(_caravan, s20, R(-20f), NoTurn);
            // C7.A: continuity with 18 and 21. He is still lying on his back (paws crossed, rose in the mouth); the decal presses him
            // onto the asphalt (the root drops to the ground because the flattening is about its origin) and the pop brings him back.
            var decalAt = lyingAt + new Vector3(0f, -0.2f, 0f);
            Hold(_rabbit, s20, lyingAt, lying, 0f, 0.4f);
            Move(_rabbit, s20, lyingAt, decalAt, lying, lying, IntroEase.In, 0.4f, 0.46f);
            Hold(_rabbit, s20, decalAt, lying, 0.46f, 0.7f);
            Move(_rabbit, s20, decalAt, lyingAt, lying, lying, IntroEase.OutBack, 0.7f, 0.78f);
            Hold(_rabbit, s20, lyingAt, lying, 0.78f, 1f);
            Show(_rabbitRose, s20);
            Show(_rabbitPaws, s20);
            Squash(_rabbitPaws.transform, s20, Vector3.one, Vector3.one, IntroEase.Linear);
            Squash(_rabbitRose.transform, s20, Vector3.one, Vector3.one, IntroEase.Linear);
            Slide(_rabbitJaw, s20, new Vector3(0f, -0.09f, 0.09f), new Vector3(0f, -0.09f, 0.09f), IntroEase.Linear, 0f, 0.3f, 0.012f);
            // Anticipation 0.3-0.38: eyes pop wide, ears shoot up, a quick rise on tiptoe. Squash 0.4-0.46: flattened to 10 % of his height
            // (and wider, a pancake). Hold flat until 0.7. Pop 0.7-0.78 with overshoot, settle to 0.86.
            // C7.A: the eyes were shut at the end of 18: they open as he sees it coming.
            Squash(_rabbitEyes, s20, new Vector3(1.1f, 0.1f, 1f), new Vector3(1.1f, 0.1f, 1f), IntroEase.Linear, 0f, 0.1f);
            Squash(_rabbitEyes, s20, new Vector3(1.1f, 0.1f, 1f), Vector3.one, IntroEase.OutBack, 0.1f, 0.2f);
            Eyes(s20, 1f, 1f, 0.2f, 0.3f, IntroEase.Linear);
            Eyes(s20, 1f, 1.55f, 0.3f, 0.37f, IntroEase.OutBack);
            Eyes(s20, 1.55f, 1.55f, 0.37f, 0.7f, IntroEase.Linear);
            Eyes(s20, 1.55f, 1.25f, 0.7f, 0.85f, IntroEase.Out);
            Squash(_rabbit, s20, RabbitScale(1f, 1f, 1f), RabbitScale(1f, 1f, 1f), IntroEase.Linear, 0f, 0.3f);
            // C7.A: he lies on his back, so the local Z axis is the vertical one: that is the axis that flattens (a sticker on the asphalt).
            Squash(_rabbit, s20, RabbitScale(1f, 1f, 1f), RabbitScale(0.92f, 0.92f, 1.14f), IntroEase.Out, 0.3f, 0.38f);
            Squash(_rabbit, s20, RabbitScale(0.92f, 0.92f, 1.14f), RabbitScale(2.1f, 1.4f, 0.08f), IntroEase.In, 0.4f, 0.46f);
            Squash(_rabbit, s20, RabbitScale(2.1f, 1.4f, 0.08f), RabbitScale(2.1f, 1.4f, 0.08f), IntroEase.Linear, 0.46f, 0.7f);
            Squash(_rabbit, s20, RabbitScale(2.1f, 1.4f, 0.08f), RabbitScale(1.18f, 1.18f, 1.3f), IntroEase.OutBack, 0.7f, 0.78f);
            Squash(_rabbit, s20, RabbitScale(1.18f, 1.18f, 1.3f), RabbitScale(1f, 1f, 1f), IntroEase.InOut, 0.78f, 0.86f);
            // C7.A: the ears start flopped (60 degrees) as at the end of 18.
            Turn(_rabbitEarL, s20, new Vector3(60f, 0f, -6f), new Vector3(60f, 0f, -6f), IntroEase.Linear, 0f, 0.3f);
            Turn(_rabbitEarR, s20, new Vector3(60f, 0f, 6f), new Vector3(60f, 0f, 6f), IntroEase.Linear, 0f, 0.3f);
            Turn(_rabbitEarL, s20, new Vector3(60f, 0f, -6f), new Vector3(-12f, 0f, -14f), IntroEase.OutBack, 0.3f, 0.37f);
            Turn(_rabbitEarR, s20, new Vector3(60f, 0f, 6f), new Vector3(-12f, 0f, 14f), IntroEase.OutBack, 0.3f, 0.37f);
            Turn(_rabbitEarL, s20, new Vector3(-12f, 0f, -14f), new Vector3(-12f, 0f, -14f), IntroEase.Linear, 0.37f, 0.7f);
            Turn(_rabbitEarR, s20, new Vector3(-12f, 0f, 14f), new Vector3(-12f, 0f, 14f), IntroEase.Linear, 0.37f, 0.7f);
            // Bristling fur after the pop: ears splayed like a startled cat's, then they relax a little.
            Turn(_rabbitEarL, s20, new Vector3(-12f, 0f, -14f), new Vector3(-8f, 0f, -48f), IntroEase.OutBack, 0.7f, 0.78f);
            Turn(_rabbitEarR, s20, new Vector3(-12f, 0f, 14f), new Vector3(-8f, 0f, 48f), IntroEase.OutBack, 0.7f, 0.78f);
            Turn(_rabbitEarL, s20, new Vector3(-8f, 0f, -48f), new Vector3(-8f, 0f, -48f), IntroEase.Linear, 0.78f, 1f);
            Turn(_rabbitEarR, s20, new Vector3(-8f, 0f, 48f), new Vector3(-8f, 0f, 48f), IntroEase.Linear, 0.78f, 1f);
            Squash(_rabbitHead, s20, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.7f);
            Squash(_rabbitHead, s20, Vector3.one, new Vector3(1.22f, 1f, 1.1f), IntroEase.OutBack, 0.7f, 0.78f); // bristled, wider head
            Squash(_rabbitHead, s20, new Vector3(1.22f, 1f, 1.1f), new Vector3(1.22f, 1f, 1.1f), IntroEase.Linear, 0.78f, 1f);
            // The flower loses its petals at the pop (they fly off, below) and keeps only the stem.
            var bloom = _rabbitRose.transform.Find("Flor");
            if (bloom != null)
            {
                var bloomScale = bloom.localScale;
                Squash(bloom, s20, bloomScale, bloomScale, IntroEase.Linear, 0f, 0.7f);
                Squash(bloom, s20, bloomScale, Vector3.zero, IntroEase.In, 0.7f, 0.72f);
                Squash(bloom, s20, Vector3.zero, Vector3.zero, IntroEase.Linear, 0.72f, 1f);
            }

            var petalsAt = lyingAt + new Vector3(-0.85f, 0.35f, -0.15f);
            var petalSet = Group("Set_C6A_Petalos");
            for (var i = 0; i < 7; i++)
            {
                var petal = Prim(petalSet, "PetaloVolando", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.09f, 0.05f, 0.09f), i % 2 == 0 ? _pink : _yellow);
                var a = i * 51f;
                var drift = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 1.3f, 0.5f + (i % 3) * 0.35f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.5f - 0.35f);
                Show(petal.gameObject, s20, 0.7f, 0.97f);
                Move(petal, s20, petalsAt, petalsAt + drift, NoTurn, new Vector3(120f, 200f, 90f), IntroEase.Out, 0.7f, 0.97f, 0.35f);
            }

            // The van's shadow arrives from behind the lens: the frame darkens (dark violet, never black) from the anticipation
            // and clears after the pop. Horizontal wind lines rush past while he is flat.
            Tint(s20, "#3A3052", 0f, 0.35f, 0.28f, 0.46f, IntroEase.In);
            Tint(s20, "#3A3052", 0.35f, 0.35f, 0.46f, 0.68f, IntroEase.Linear);
            Tint(s20, "#3A3052", 0.35f, 0f, 0.68f, 0.82f, IntroEase.Out);
            var wind = Pivot(s20.Camera.transform, "VientoLineas", new Vector3(0f, 0f, 0.6f));
            var windMat = Translucent("LineaViento", "#FFFFFF", 0.5f);
            for (var i = 0; i < 9; i++)
            {
                var streak = Prim(wind, "Linea", PrimitiveType.Quad, new Vector3(0f, i % 2 == 0 ? 0.1f + (i / 2) * 0.02f : -0.17f + (i / 2) * 0.012f, 0f), new Vector3(0.22f + (i % 3) * 0.1f, 0.0025f, 1f), windMat); // C10.A: thin lines at the top and bottom edges only
                streak.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var lag = (i % 4) * 0.03f;
                Show(streak.gameObject, s20, 0.44f + lag, 0.72f);
                Slide(streak, s20, new Vector3(0.5f + (i % 2) * 0.1f, streak.localPosition.y, 0f), new Vector3(-0.5f, streak.localPosition.y, 0f), IntroEase.Linear, 0.44f + lag, 0.72f);
            }

            Word(s20, "VRRROOM!", Impact, new Vector2(0.22f, 0.86f), 0.3f, 0.7f, 0.8f, -6f);
            Word(s20, "POP!", Bounce, new Vector2(0.72f, 0.78f), 0.74f, 1f, 0.9f, 8f);

            // 20b (QA G2): the slipstream tears the map out of the driver's window, it tumbles back towards the rabbit and he
            // grabs at the air too late. It sets up the FLAP (22) and the empty sky he sees without his map (26).
            var tail = R(-55f, 0.5f, -1.6f);
            var s20b = Shot("20b", 0.8f, "G trasero a ras de carretera", "La caravana se aleja; el rebufo arranca el mapa por la ventanilla del conductor, da dos vueltas y vuelve hacia el conejo. Él cierra la mano en el aire, tarde.",
                "Papel que restalla y un «¡eh!» lejano.", R(-55.5f, 0.7f, -1.9f), R(-42f, 1.9f, -0.3f), 44f);
            Car(s20b, -50f, -36f, IntroEase.Linear);
            Spin(s20b, 4f);
            var window = new Vector3(2.4f, 1.9f, -1.35f);
            Move(_map, s20b, R(-50f) + window, R(-50f) + window, new Vector3(0f, 90f, 0f), new Vector3(0f, 90f, 0f), IntroEase.Linear, 0f, 0.15f);
            // C4.A: from 0.15 on the sheet unrolls into a wavy ribbon (the strip) that streams out of the window towards the lens.
            Squash(_map, s20b, Vector3.one * 1.3f, Vector3.one * 1.3f, IntroEase.Linear, 0f, 0.15f);
            Squash(_map, s20b, Vector3.zero, Vector3.zero, IntroEase.Linear, 0.15f, 1f);
            Show(_mapStrip.gameObject, s20b, 0.15f, 1f);
            Move(_mapStrip, s20b, R(-50f) + window, tail + new Vector3(3.4f, 0.9f, 1.2f), new Vector3(0f, -75f, 0f), new Vector3(25f, -112f, -35f), IntroEase.Out, 0.15f, 1f, 0.8f);
            Squash(_mapStrip, s20b, new Vector3(0.7f, 0.7f, 0.3f), new Vector3(1.2f, 1.2f, 1.4f), IntroEase.Out, 0.15f, 0.6f);
            Squash(_mapStrip, s20b, new Vector3(1.2f, 1.2f, 1.4f), new Vector3(1.2f, 1.2f, 1.4f), IntroEase.Linear, 0.6f, 1f);
            // C5.A: the loose end of the paper streamer flutters.
            Wave(_mapStripTip, s20b, new Vector3(-30f, 0f, 0f), new Vector3(30f, 0f, 12f), 10, 0.15f, 1f);
            Show(_windowPuppet.gameObject, s20b, 0.2f, 1f);
            Pose(_windowPuppet, s20b, PuppetPose.FixGlasses, false, 0f, 1f, 0.2f, 1f);
            Word(s20b, "!", Alarm, new Vector2(0.66f, 0.56f), 0.45f, 1f, 1.2f, 8f);

            // 21-22, same frame as the animatic: the rabbit faces us, the road runs away behind him and the van shrinks into it.
            var rabbitWest = new Vector3(0f, -90f, 0f);
            var relief = R(-73.6f, 0.95f, 0.75f);
            var reliefLook = R(-69.4f, 0.95f, 0.25f);
            var s21 = Shot("21", 2.1f, "PM del conejo", "La caravana se aleja. Abre un ojo, se palpa, está entero, escupe la rosa y salta de alegría.",
                "«¿Eh?» y un «¡yupi!» sin palabras.", relief, reliefLook, 35f);
            // The van shrinks down the road behind him, clear of his head (the camera sits a little higher than his eyes).
            Car(s21, -30f, -8f, IntroEase.Out);
            // C2.A1 (critique 5), plan 2.1 s: hold 0-0.12, right eye opens 0.12-0.22 and the left 0.25-0.32, he sits up 0.3-0.45
            // (OutBack), pats himself 4 times 0.45-0.65, puffs his cheeks 0.65-0.72 (X 1.15), spits the rose 0.72-0.8, crouches
            // 0.8-0.86 (Y 0.75) and leaps 0.86-1 with a 1.25 stretch and a 360 spin.
            Hold(_rabbit, s21, lyingAt, lying, 0f, 0.3f);
            Move(_rabbit, s21, lyingAt, Rabbit, lying, rabbitWest, IntroEase.OutBack, 0.3f, 0.45f);
            Hold(_rabbit, s21, Rabbit, rabbitWest, 0.45f, 0.86f);
            Move(_rabbit, s21, Rabbit, Rabbit + new Vector3(0f, 1.0f, 0f), rabbitWest, rabbitWest + new Vector3(0f, 360f, 0f), IntroEase.Out, 0.86f, 1f);
            Show(_rabbitRose, s21, 0f, 0.86f);
            // The rose is spat out: it flies off forward and up out of the frame.
            Slide(_rabbitRose.transform, s21, new Vector3(0f, -0.08f, 0.15f), new Vector3(0f, -0.08f, 0.15f), IntroEase.Linear, 0f, 0.72f);
            Slide(_rabbitRose.transform, s21, new Vector3(0f, -0.08f, 0.15f), new Vector3(0.1f, 0.6f, 1.4f), IntroEase.Out, 0.72f, 0.86f);
            // The ears were down since 18: they spring up when he sits up.
            Turn(_rabbitEarL, s21, new Vector3(60f, 0f, -6f), new Vector3(60f, 0f, -6f), IntroEase.Linear, 0f, 0.3f);
            Turn(_rabbitEarR, s21, new Vector3(60f, 0f, 6f), new Vector3(60f, 0f, 6f), IntroEase.Linear, 0f, 0.3f);
            Turn(_rabbitEarL, s21, new Vector3(60f, 0f, -6f), new Vector3(8f, 0f, -4f), IntroEase.OutBack, 0.3f, 0.45f);
            Turn(_rabbitEarR, s21, new Vector3(60f, 0f, 6f), new Vector3(8f, 0f, 4f), IntroEase.OutBack, 0.32f, 0.47f);
            // Eyes: the pivot stays 1.1 x 1.1 and each eye is shut by itself (0.0909 = the old 0.1 slit), so the right one can open first.
            Squash(_rabbitEyes, s21, new Vector3(1.1f, 1.1f, 1f), new Vector3(1.1f, 1.1f, 1f), IntroEase.Linear, 0f, 0.3f);
            Squash(_rabbitEyes, s21, new Vector3(1.1f, 1.1f, 1f), Vector3.one * 1.3f, IntroEase.OutBack, 0.3f, 0.4f);
            OpenEye(true, s21, ShutEye, 1f, IntroEase.OutBack, 0.12f, 0.22f);
            OpenEye(false, s21, ShutEye, 1f, IntroEase.OutBack, 0.25f, 0.32f);
            // Four pats on the chest (the paws), cheeks puffed, then the crouch and the leap on the root's scale.
            Show(_rabbitPaws, s21, 0f, 0.65f); // C7.A: the crossed paws of 18 and 20 stay until he sits up and pats himself
            for (var i = 0; i < 4; i++)
            {
                var a = 0.45f + i * 0.05f;
                Slide(_rabbitPaws.transform, s21, new Vector3(0f, 0.3f, 0.2f), new Vector3(0f, 0.26f, 0.2f), IntroEase.In, a, a + 0.025f);
                Slide(_rabbitPaws.transform, s21, new Vector3(0f, 0.26f, 0.2f), new Vector3(0f, 0.3f, 0.2f), IntroEase.Out, a + 0.025f, a + 0.05f);
            }

            Squash(_rabbitHead, s21, Vector3.one, new Vector3(1.15f, 1f, 1.05f), IntroEase.Out, 0.65f, 0.72f);
            Squash(_rabbitHead, s21, new Vector3(1.15f, 1f, 1.05f), Vector3.one, IntroEase.In, 0.72f, 0.76f);
            Squash(_rabbit, s21, RabbitScale(1f, 1f, 1f), RabbitScale(1.1f, 0.75f, 1.1f), IntroEase.InOut, 0.8f, 0.86f);
            Squash(_rabbit, s21, RabbitScale(1.1f, 0.75f, 1.1f), RabbitScale(0.85f, 1.25f, 0.85f), IntroEase.Out, 0.86f, 0.9f);
            Squash(_rabbit, s21, RabbitScale(0.85f, 1.25f, 0.85f), RabbitScale(1f, 1f, 1f), IntroEase.InOut, 0.9f, 1f);

            Word(s21, "?", Plain, new Vector2(0.62f, 0.7f), 0.12f, 0.42f, 0.9f, 8f);
            Word(s21, "!", Music, new Vector2(0.6f, 0.78f), 0.86f, 1f, 1f, -6f);

            var s22 = Shot("22", 1.0f, "PM del conejo (mismo encuadre)", "En pleno salto, el mapa le cae encima y lo envuelve.", "FLAP!",
                relief, reliefLook, 35f);
            // He is still in the air when the giant map comes down spinning, swallows him and drops with him; only his ears stick out.
            // C3.D gag 1: the map falls 0-0.15 (In) and wraps him 0.15-0.22 (bulge 1.15/0.85 + FLAP) while he drops with it; the
            // bundle shivers 0.22-0.5 (+-0.01 at 12 Hz), his ears pierce the paper 0.55-0.62 ("riip"), it turns 15 deg to us 0.7-1.
            var mapAir = Rabbit + new Vector3(0f, 1.0f, 0f);
            var spun = rabbitWest + new Vector3(0f, 360f, 0f);
            var mapFacing = new Vector3(0f, 90f, 0f);
            var wrapped = Rabbit + new Vector3(-0.72f, 0.5f, 0f);
            // He keeps falling inside the paper and lands at 0.22; the bundle falls on the same curve, so it never floats.
            // C13.A (critique point 5): he hangs still at the top of the jump 0-0.3 (looks up, eyes 1.3 at 0.2), the map comes
            // down 0.15-0.3 and wraps him in mid-air at 0.3-0.37 (squash 0.7), the bundle hangs, then falls 0.5-0.62 and bounces
            // once (0.62-0.82); the ears pierce the paper at 0.85-0.92 and it turns 15 degrees to us 0.9-1. The map's shadow on the
            // ground is not built (no decal object): the map itself grows 0.6 -> 1.35 as it approaches.
            var bundleAir = mapAir;
            var jumpTop = mapAir;
            Hold(_rabbit, s22, jumpTop, spun, 0f, 0.5f);
            Move(_rabbit, s22, jumpTop, Rabbit, spun, spun, IntroEase.In, 0.5f, 0.62f);
            Move(_rabbit, s22, Rabbit, Rabbit + new Vector3(0f, 0.3f, 0f), spun, spun, IntroEase.Out, 0.62f, 0.72f);
            Move(_rabbit, s22, Rabbit + new Vector3(0f, 0.3f, 0f), Rabbit, spun, spun, IntroEase.In, 0.72f, 0.82f);
            Hold(_rabbit, s22, Rabbit, spun, 0.82f, 1f);
            Eyes(s22, 1f, 1f, 0f, 0.2f, IntroEase.Linear);
            Eyes(s22, 1f, 1.3f, 0.2f, 0.26f, IntroEase.OutBack);
            Eyes(s22, 1.3f, 1.3f, 0.26f, 1f, IntroEase.Linear);
            var wrappedAir = wrapped + new Vector3(0f, mapAir.y - Rabbit.y, 0f);
            Hold(_map, s22, Rabbit + new Vector3(-0.8f, 3.4f, -1.4f), new Vector3(70f, 90f, 200f), 0f, 0.15f);
            Move(_map, s22, Rabbit + new Vector3(-0.8f, 3.4f, -1.4f), mapAir + new Vector3(-0.72f, 0.18f, 0f), new Vector3(70f, 90f, 200f), mapFacing, IntroEase.In, 0.15f, 0.3f);
            Move(_map, s22, mapAir + new Vector3(-0.72f, 0.18f, 0f), wrappedAir, mapFacing, mapFacing, IntroEase.In, 0.3f, 0.37f);
            Hold(_map, s22, wrappedAir, mapFacing, 0.37f, 1f);
            Squash(_map, s22, Vector3.one * 0.6f, Vector3.one * 0.6f, IntroEase.Linear, 0f, 0.15f);
            Squash(_map, s22, Vector3.one * 0.6f, Vector3.one * 1.35f, IntroEase.Out, 0.15f, 0.3f);
            // The flat sheet folds round him into a crumpled paper bundle (a rigid panel did not wrap anything).
            Squash(_map, s22, Vector3.one * 1.35f, Vector3.zero, IntroEase.In, 0.3f, 0.35f);
            Squash(_map, s22, Vector3.zero, Vector3.zero, IntroEase.Linear, 0.35f, 1f);
            Show(_mapWrap.gameObject, s22, 0.3f, 1f);
            var bundleEuler = new Vector3(0f, 90f, 0f);
            Hold(_mapWrap, s22, bundleAir, bundleEuler, 0f, 0.5f);
            Move(_mapWrap, s22, bundleAir, Rabbit, bundleEuler, bundleEuler, IntroEase.In, 0.5f, 0.62f);
            Move(_mapWrap, s22, Rabbit, Rabbit + new Vector3(0f, 0.3f, 0f), bundleEuler, bundleEuler, IntroEase.Out, 0.62f, 0.72f);
            Move(_mapWrap, s22, Rabbit + new Vector3(0f, 0.3f, 0f), Rabbit, bundleEuler, bundleEuler, IntroEase.In, 0.72f, 0.82f);
            Hold(_mapWrap, s22, Rabbit, bundleEuler, 0.82f, 0.9f);
            Move(_mapWrap, s22, Rabbit, Rabbit, bundleEuler, new Vector3(-15f, 90f, 0f), IntroEase.InOut, 0.9f, 1f);
            // The bundle is wider than he is front to back, so his face never pokes out of the paper.
            var bundle = new Vector3(1.15f, 1.1f, 1.7f);
            Squash(_mapWrap, s22, Vector3.Scale(bundle, new Vector3(1.3f, 0.55f, 1.3f)), Vector3.Scale(bundle, new Vector3(1.15f, 0.7f, 1.15f)), IntroEase.Out, 0.3f, 0.37f);
            Squash(_mapWrap, s22, Vector3.Scale(bundle, new Vector3(1.15f, 0.7f, 1.15f)), bundle, IntroEase.OutElastic, 0.37f, 0.5f);
            Squash(_mapWrap, s22, bundle, bundle, IntroEase.Linear, 0.5f, 0.62f);
            Squash(_mapWrap, s22, bundle, Vector3.Scale(bundle, new Vector3(1.25f, 0.7f, 1.25f)), IntroEase.Out, 0.62f, 0.65f); // landing squash
            Squash(_mapWrap, s22, Vector3.Scale(bundle, new Vector3(1.25f, 0.7f, 1.25f)), bundle, IntroEase.OutBack, 0.65f, 0.72f);
            Squash(_mapWrap, s22, bundle, Vector3.Scale(bundle, new Vector3(1.15f, 0.85f, 1.15f)), IntroEase.Out, 0.82f, 0.85f);
            Squash(_mapWrap, s22, Vector3.Scale(bundle, new Vector3(1.15f, 0.85f, 1.15f)), bundle, IntroEase.OutBack, 0.85f, 0.92f);
            // The ears were swallowed with him (0.3-0.32); they pierce the paper at 0.85-0.92 with a "riip".
            foreach (var rabbitEar in new[] { _rabbitEarL, _rabbitEarR })
            {
                Squash(rabbitEar, s22, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.3f);
                Squash(rabbitEar, s22, Vector3.one, new Vector3(1f, 0.02f, 1f), IntroEase.In, 0.3f, 0.32f);
                Squash(rabbitEar, s22, new Vector3(1f, 0.02f, 1f), new Vector3(1f, 0.02f, 1f), IntroEase.Linear, 0.32f, 0.85f);
                Squash(rabbitEar, s22, new Vector3(1f, 0.02f, 1f), Vector3.one, IntroEase.OutBack, 0.85f, 0.92f);
            }

            Word(s22, "FLAP!", Plain, new Vector2(0.76f, 0.78f), 0.3f, 0.65f, 1f, -10f);
            Word(s22, "riip", Plain, new Vector2(0.68f, 0.86f), 0.85f, 1f, 0.6f, 6f);

            // C9.A: clean backgrounds as in the animatic (sky, mountains, meadow, a far forest row; no trees, agaves, llamas or poles
            // behind the subject). The limit is the radius, in metres, of the set objects switched off for that cut.
            foreach (var (clean, limit) in new[] { (s3, 130f), (s5, 40f), (s6, 130f), (s7, 130f), (s9, 130f), (s12, 130f), (s13, 130f), (s14, 130f), (s15, 60f), (s16, 110f),
                         (s17, 60f), (s18, 110f), (s20, 110f), (s20b, 70f), (s21, 100f), (s22, 100f) })
            {
                ClearBehind(clean, limit);
                ClearFar(clean); // C10.A/C11: act 1 shows the open moor and the road; the magic forest on the horizon is a surprise kept for the bend (24)
            }
            // The map on the windshield leaves with the slipstream (20b).
            ShowFrom(_windshieldMap.gameObject, s1, 0f, s20b.At(0.15f));

            // ================= Act 2 — The bend and the flight =================

            var s23 = Shot("23", 1.8f, "PD de la cuneta", "Un bejín junto a la curva, en la cuneta del valle. Una ardilla salta encima y sale disparada al cielo como de un trampolín.",
                "Un «boing» pequeñito y el grito de la ardilla alejándose.", Puffball + new Vector3(-0.9f, 0.5f, -3.4f), Puffball + new Vector3(0.2f, 1.7f, 0f), 56f);
            ClearFar(s23); // C11: the magic forest stays hidden until the bend (24)
            // C4.A: the squirrel is seen IN THE AIR (vertical smear) above the squashed mushroom, with a 0.3 s hold at the top.
            // Timeline (1.8 s): hop on 0.12-0.32, rides the cap down 0.32-0.4 (mushroom squashes), launch 0.4-0.62 (stretched), hold at
            // the apex 0.62-0.79 (0.3 s) while the mushroom stays squashed, shoots out 0.79-1. The mushroom springs back from 0.7.
            Vector3 Sq(float x, float y, float z) => new Vector3(x, y, z) * 2.5f;
            var squirrelStart = Puffball + new Vector3(-1.5f, 0f, -0.3f);
            var squirrelTop = Puffball + new Vector3(0f, 0.86f, 0f);
            var squirrelLow = squirrelTop - new Vector3(0f, 0.86f * 0.35f, 0f);
            var squirrelApex = squirrelTop + new Vector3(0.25f, 0.6f, 0f);
            var faceEast = new Vector3(0f, 90f, 0f);
            Move(_squirrel, s23, squirrelStart, squirrelStart, faceEast, faceEast, IntroEase.Linear, 0f, 0.12f);
            Move(_squirrel, s23, squirrelStart, squirrelTop, faceEast, faceEast, IntroEase.Linear, 0.12f, 0.32f, 0.6f);
            Move(_squirrel, s23, squirrelTop, squirrelLow, faceEast, faceEast, IntroEase.In, 0.32f, 0.4f);
            Move(_squirrel, s23, squirrelLow, squirrelApex, faceEast, new Vector3(360f, 90f, 0f), IntroEase.Out, 0.4f, 0.62f);
            Hold(_squirrel, s23, squirrelApex, new Vector3(360f, 90f, 0f), 0.62f, 0.79f);
            Move(_squirrel, s23, squirrelApex, squirrelApex + new Vector3(1.5f, 18f, 0f), new Vector3(360f, 90f, 0f), new Vector3(360f, 90f, 0f), IntroEase.In, 0.79f, 1f);
            Squash(_squirrel, s23, Sq(1f, 1f, 1f), Sq(1f, 1f, 1f), IntroEase.Linear, 0f, 0.32f);
            Squash(_squirrel, s23, Sq(1f, 1f, 1f), Sq(1.25f, 0.75f, 1.25f), IntroEase.In, 0.32f, 0.4f);
            Squash(_squirrel, s23, Sq(1.25f, 0.75f, 1.25f), Sq(0.7f, 1.7f, 0.7f), IntroEase.Out, 0.4f, 0.5f);
            Squash(_squirrel, s23, Sq(0.7f, 1.7f, 0.7f), Sq(0.9f, 1.25f, 0.9f), IntroEase.Out, 0.5f, 0.62f);
            Squash(_squirrel, s23, Sq(0.9f, 1.25f, 0.9f), Sq(1.1f, 0.9f, 1.1f), IntroEase.OutBack, 0.62f, 0.68f);
            Squash(_squirrel, s23, Sq(1.1f, 0.9f, 1.1f), Sq(1f, 1f, 1f), IntroEase.InOut, 0.68f, 0.79f);
            Squash(_squirrel, s23, Sq(1f, 1f, 1f), Sq(0.65f, 1.9f, 0.65f), IntroEase.In, 0.79f, 0.9f);
            Squash(_squirrel, s23, Sq(0.65f, 1.9f, 0.65f), Sq(0.65f, 1.9f, 0.65f), IntroEase.Linear, 0.9f, 1f);
            Squash(_puffball, s23, Vector3.one, new Vector3(1.25f, 0.65f, 1.25f), IntroEase.In, 0.32f, 0.4f);
            Squash(_puffball, s23, new Vector3(1.25f, 0.65f, 1.25f), new Vector3(1.25f, 0.65f, 1.25f), IntroEase.Linear, 0.4f, 0.7f);
            Squash(_puffball, s23, new Vector3(1.25f, 0.65f, 1.25f), Vector3.one, IntroEase.OutElastic, 0.7f, 1f);
            Word(s23, "boing", Bounce, new Vector2(0.7f, 0.3f), 0.4f, 0.85f, 0.7f, 8f);

            // From outside the bend, close to the warning sign so it stands big in the left foreground; the bend turns away up the
            // frame, the puffball waits on the straight line and the van crosses left to right.
            var s24 = Shot("24", 1.5f, "G fijo desde fuera de la curva", "La señal en primer término; la curva gira; el bejín en la línea recta. La caravana llega, no gira y sigue recta.",
                "Motor.", R(6.5f, 1.6f, -12f), R(4f, 1.2f, 4f), 45f);
            Car(s24, -16f, 14f); // C4.A: enters through the left third at mid-shot
            Spin(s24, 6f);

            var s25 = Shot("25", 0.8f, "PD de la rueda, contrapicado", "La rueda aplasta el bejín (squash), se pega un instante y sale rebotada.", "BOING!",
                Puffball + new Vector3(1.4f, 0.3f, -1.9f), Puffball + new Vector3(-0.4f, 0.7f, 0f), 40f);
            // C2.A1 (critique 6): squash 0.3-0.55, hold squashed 0.55-0.65, then release; the van squashes 1.1 / 0.85 as it leans on it,
            // its wheel sinks with the crown and it stretches 1.15 in Y on the way out.
            Car(s25, 6f, 8.2f, IntroEase.Linear, 0f, 0.3f);
            Move(_caravan, s25, R(8.2f), R(8.2f, -0.12f), NoTurn, NoTurn, IntroEase.In, 0.3f, 0.55f);
            Move(_caravan, s25, R(8.2f, -0.12f), R(8.2f, -0.12f), NoTurn, NoTurn, IntroEase.Linear, 0.55f, 0.65f);
            Move(_caravan, s25, R(8.2f, -0.12f), R(12f, 3.5f), NoTurn, new Vector3(0f, 0f, 22f), IntroEase.Out, 0.65f, 1f);
            Squash(_caravan, s25, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.3f);
            Squash(_caravan, s25, Vector3.one, new Vector3(1.1f, 0.85f, 1.1f), IntroEase.Out, 0.3f, 0.55f);
            Squash(_caravan, s25, new Vector3(1.1f, 0.85f, 1.1f), new Vector3(1.1f, 0.85f, 1.1f), IntroEase.Linear, 0.55f, 0.65f);
            Squash(_caravan, s25, new Vector3(1.1f, 0.85f, 1.1f), new Vector3(0.95f, 1.15f, 0.95f), IntroEase.Out, 0.65f, 0.8f);
            Squash(_caravan, s25, new Vector3(0.95f, 1.15f, 0.95f), Vector3.one, IntroEase.InOut, 0.8f, 1f);
            Squash(_puffball, s25, Vector3.one, new Vector3(1.5f, 0.25f, 1.5f), IntroEase.Out, 0.3f, 0.55f);
            Squash(_puffball, s25, new Vector3(1.5f, 0.25f, 1.5f), new Vector3(1.5f, 0.25f, 1.5f), IntroEase.Linear, 0.55f, 0.65f);
            Squash(_puffball, s25, new Vector3(1.5f, 0.25f, 1.5f), Vector3.one, IntroEase.OutElastic, 0.65f, 1f);
            Spin(s25, 2f);
            // In the sky above the wheel, never over the squash.
            Word(s25, "BOING!", Bounce, new Vector2(0.74f, 0.82f), 0.62f, 1f, 1.1f, -12f);

            // 26a (QA G8): what he sees, from his seat through the windshield: nothing but sky and clouds. No map any more.
            var s26a = Shot("26a", 0.4f, "SUBJ por el parabrisas", "Por el cristal: solo cielo y nubes, con el marco del parabrisas y el limpiaparabrisas; un pájaro pasa a la altura del cristal y mira dentro, extrañado.", "Silencio.",
                _cabEyes + new Vector3(0.05f, 0f, 0f), _cabEyes + new Vector3(3f, 0.3f, 0.05f), 62f);
            // The camera sits where his eyes are: his own puppet steps out of the way for this cut.
            Hold(_puppet.transform, s26a, K(-0.2f, -4f, 0f), new Vector3(0f, 90f, 0f));
            Pose(_puppet, s26a, PuppetPose.Idle, false);
            // C7.A: no map and no road any more: only sky, clouds, the wiper and a puzzled bird (see SkyForEmptyShot).
            SkyForEmptyShot(s26a);

            // 2.0 s instead of 1.4 (QA G7): the dolly zoom first, then the frozen take with the glasses hopping off his nose and
            // falling back; while they are up we see his real eyes, two tiny dots.
            var s26 = Shot("26", 2.0f, "PP interior por el parabrisas, dolly zoom", "Ve el vacío. Toma congelada: las gafas saltan y vuelven a caer; sin ellas, dos puntitos diminutos.",
                "Silencio y un «tuing» de las gafas.", _cabEyes + new Vector3(2.6f, 0.1f, 0f), _cabEyes + new Vector3(0f, 0.1f, 0f), 22f);
            // C2.A1 (critique 8): dolly zoom 0-0.35, total silent hold 0.35-0.48, anticipation 0.48-0.52 (head sinks to 0.92), the
            // glasses jump 0.3 with overshoot 0.52-0.6, stay up 0.6-0.8 (two blinks), fall with In 0.8-0.86 and land crooked
            // 8 degrees with an elastic bounce 0.86-1, where the "tuing" sounds.
            // C13.A (critique point 7): dolly zoom 0-0.3, anticipation 0.3-0.33, the glasses jump 0.3 of the head height in 2 frames
            // (0.33-0.37), the dot eyes show 0.35-0.6 (one blink), the glasses fall at 0.65 and land crooked, with the "tuing".
            CameraMove(s26, _cabEyes + new Vector3(0.9f, 0.1f, 0f), _cabEyes + new Vector3(0f, 0.1f, 0f), 55f, IntroEase.InOut, 0f, 0.3f);
            Hold(_puppet.transform, s26, K(-0.2f, 0f, 0f), new Vector3(0f, 90f, 0f));
            Pose(_puppet, s26, PuppetPose.Idle, false, 0f, 1f, 0f, 0.3f);
            Pose(_puppet, s26, PuppetPose.Idle, false, 0f, 0f, 0.3f, 0.33f);
            var liftUp = Pose(_puppet, s26, PuppetPose.Idle, false, 0f, 0f, 0.33f, 0.37f);
            (liftUp.LiftRange, liftUp.LiftFrom, liftUp.LiftTo, liftUp.LiftEase) = (true, 0f, 0.3f, IntroEase.OutBack);
            var liftHold = Pose(_puppet, s26, PuppetPose.Idle, false, 0f, 0f, 0.37f, 0.65f);
            (liftHold.LiftRange, liftHold.LiftFrom, liftHold.LiftTo, liftHold.LiftEase) = (true, 0.3f, 0.3f, IntroEase.Linear);
            var liftFall = Pose(_puppet, s26, PuppetPose.Idle, false, 0f, 0f, 0.65f, 0.71f);
            (liftFall.LiftRange, liftFall.LiftFrom, liftFall.LiftTo, liftFall.LiftEase) = (true, 0.3f, 0f, IntroEase.In);
            var land = Pose(_puppet, s26, PuppetPose.Idle, false, 0.6f, 0f, 0.71f, 1f);
            (land.LiftRange, land.LiftFrom, land.LiftTo, land.LiftEase) = (true, 0.04f, 0f, IntroEase.OutElastic);
            var seat = _puppet.transform.localScale;
            Squash(_puppet.transform, s26, seat, seat, IntroEase.Linear, 0f, 0.3f);
            Squash(_puppet.transform, s26, seat, new Vector3(seat.x * 1.03f, seat.y * 0.92f, seat.z * 1.03f), IntroEase.InOut, 0.3f, 0.33f);
            Squash(_puppet.transform, s26, new Vector3(seat.x * 1.03f, seat.y * 0.92f, seat.z * 1.03f), seat, IntroEase.OutBack, 0.33f, 0.4f);
            Squash(_realEyes, s26, Vector3.one * 2.4f, Vector3.one * 2.4f, IntroEase.Linear); // C7.A: bigger dots so the take reads
            Show(_realEyes.gameObject, s26, 0.35f, 0.47f);
            Show(_realEyes.gameObject, s26, 0.5f, 0.6f);
            Word(s26, "!?", Plain, new Vector2(0.74f, 0.82f), 0.15f, 0.33f, 1f, 6f);
            Word(s26, "tuing", Plain, new Vector2(0.62f, 0.86f), 0.71f, 1f, 0.5f, -6f);

            var s27 = Shot("27", 2.0f, "GG contra el cielo", "Sale disparada en un arco enorme sobre el bosque mágico; de la ventanilla salen volando los dados de peluche.", "Un grito lejano.",
                FlightAt(0f) + new Vector3(3f, -2f, -15f), FlightAt(0f) + new Vector3(1.5f, 1.4f, 0f), 40f);
            // C4.A: the camera flies along with the van (same legs and easing as the arc), so it fills a third of the frame; the puffs
            // behind it draw the arc and the dice are smeared.
            {
                var lookOffset = new Vector3(1.5f, 1.4f, 0f);
                var camA = FlightAt(0f) + new Vector3(3f, -2f, -15f);
                var camB = FlightAt(0.55f) + new Vector3(3f, -6f, -15f);
                var camC = FlightAt(1f) + new Vector3(3f, -8f, -15f);
                var e0 = s27.Camera.transform.eulerAngles;
                var e1 = Unwrap(e0, Quaternion.LookRotation(FlightAt(0.55f) + lookOffset - camB, Vector3.up).eulerAngles);
                var e2 = Unwrap(e1, Quaternion.LookRotation(FlightAt(1f) + lookOffset - camC, Vector3.up).eulerAngles);
                Move(s27.Camera.transform, s27, camA, camB, e0, e1, IntroEase.Out, 0f, 0.55f);
                Move(s27.Camera.transform, s27, camB, camC, e1, e2, IntroEase.In, 0.55f, 1f);
            }
            FlightTrail(s27);
            // C2.A1 (critique 13): Out up to the apex at 0.55 (stretched, with a 15 degree twist at the top), In coming down.
            Move(_caravan, s27, R(12f, 3.5f), R(76f, 62.75f), new Vector3(0f, 0f, 22f), new Vector3(20f, 0f, 10f), IntroEase.Out, 0f, 0.55f);
            Move(_caravan, s27, R(76f, 62.75f), R(140f, 12f), new Vector3(20f, 0f, 10f), new Vector3(40f, 0f, -28f), IntroEase.In, 0.55f, 1f);
            Squash(_caravan, s27, Vector3.one, new Vector3(1.12f, 0.92f, 0.95f), IntroEase.Out, 0f, 0.15f);
            Squash(_caravan, s27, new Vector3(1.12f, 0.92f, 0.95f), Vector3.one, IntroEase.InOut, 0.15f, 0.55f);
            FlightDice(s27);
            Squash(_flyingDice, s27, Vector3.one * 3f, new Vector3(4.6f, 2.4f, 3f), IntroEase.Out, 0f, 0.4f);
            Squash(_flyingDice, s27, new Vector3(4.6f, 2.4f, 3f), Vector3.one * 3f, IntroEase.InOut, 0.4f, 1f);
            // The scream sits next to its source: the van at the top of its arc.
            Word(s27, "AAAAH!", Plain, new Vector2(0.72f, 0.82f), 0.3f, 0.9f, 0.6f, -6f);

            // C7.A: the cab end is the subject. WindowAt gives where the old man's head is at a fraction of the cut (the van's own slow
            // tumble, same legs as below); the camera floats ~5 m off the driver's side and drifts along with it, so he is readable.
            Vector3 WindowAt(float u) => Vector3.Lerp(R(75f, 58f), R(80.4f, 58.9f), u) +
                Quaternion.Euler(Mathf.Lerp(0f, 49.5f, u), 0f, Mathf.Lerp(6f, -6.6f, u)) *
                Vector3.Scale(_caravan.InverseTransformPoint(_windowPuppet.Head.position), _caravan.lossyScale);
            var chaseFrom = new Vector3(-0.8f, 0.4f, -3.8f);
            var chaseTo = new Vector3(-0.3f, 0.5f, -3.6f);
            var s28 = Shot("28", 4.0f, "G aéreo a cámara lenta", "Todo se ralentiza: la caravana gira muy despacio; el abuelo asoma por la ventanilla, boquiabierto. Los dados de peluche flotan a su lado y la ardilla, a escala normal, pasa volando y lo saluda.",
                "Un vals clásico a todo volumen; al final, un rayado de disco lo corta en seco.", WindowAt(0f) + chaseFrom, WindowAt(0f) + new Vector3(0.3f, -0.2f, 0f), 40f);
            // C2.A1 (critique 13): everything runs slowly until 0.9, then FREEZES (the camera, the van, the dice, the squirrel) and
            // the old man snaps to the take pose; the record scratch cuts it. Same rates as before, just stopped at 0.9.
            CameraMove(s28, WindowAt(0.9f) + chaseTo, WindowAt(0.9f) + new Vector3(0.3f, -0.2f, 0f), ease: IntroEase.Linear, from: 0f, to: 0.9f);
            Move(_caravan, s28, R(75f, 58f), R(80.4f, 58.9f), new Vector3(0f, 0f, 6f), new Vector3(49.5f, 0f, -6.6f), IntroEase.Linear, 0f, 0.9f);
            Hold(_caravan, s28, R(80.4f, 58.9f), new Vector3(49.5f, 0f, -6.6f), 0.9f, 1f);
            Show(_windowPuppet.gameObject, s28);
            Tint(s28, "#D99A68", 0.24f, 0.24f, 0f, 0.92f, IntroEase.Linear); // C7.A: a less burnt sky (golden, not white)
            Pose(_windowPuppet, s28, PuppetPose.Flail, false, 0f, 0.12f, 0f, 0.9f);
            Pose(_windowPuppet, s28, PuppetPose.Starfish, false, 0f, 0f, 0.9f, 1f);
            Move(_flyingDice, s28, R(77.6f, 60.6f, -2.4f), R(82.64f, 61.5f, -2.76f), new Vector3(10f, 20f, 0f), new Vector3(55f, 101f, 36f), IntroEase.Linear, 0f, 0.9f);
            Hold(_flyingDice, s28, R(82.64f, 61.5f, -2.76f), new Vector3(55f, 101f, 36f), 0.9f, 1f);
            Squash(_flyingDice, s28, Vector3.one * 0.7f, Vector3.one * 0.7f, IntroEase.Linear); // C7.A: smaller, the camera is closer now
            ShowFrom(_flyingDice.gameObject, s27, 0f, s28.At(1f)); // C11: the plush dice were on all along and hung as a pink blob over the road in 3, 21, 22 and 23
            {
                // C7.A: the squirrel, at normal scale, floats right beside the old man's head (towards the front of the van and the
                // lens), facing us and waving; it follows the head all along the cut.
                var from = WindowAt(0.12f) + new Vector3(-1.2f, 0.3f, 0.1f);
                var to = WindowAt(0.9f) + new Vector3(-1.0f, 0.3f, 0.1f);
                var faceFrom = Quaternion.LookRotation(WindowAt(0.12f) + chaseFrom - from).eulerAngles;
                var faceTo = Unwrap(faceFrom, Quaternion.LookRotation(WindowAt(0.9f) + chaseTo - to).eulerAngles);
                Move(_squirrel, s28, from, to, faceFrom + new Vector3(0f, 0f, 10f), faceTo + new Vector3(0f, 0f, -10f), IntroEase.Linear, 0.12f, 0.9f, 0.15f);
            }
            Squash(_squirrel, s28, Vector3.one * 1.2f, Vector3.one * 1.2f, IntroEase.Linear);
            Wave(_squirrelArm, s28, new Vector3(0f, 0f, -20f), new Vector3(0f, 0f, -110f), 8, 0.3f, 0.9f);
            Word(s28, "♪ ♫ ♪", Music, new Vector2(0.5f, 0.82f), 0.05f, 0.9f, 0.7f, 0f);
            Word(s28, "SKRITCH!", Plain, new Vector2(0.5f, 0.5f), 0.9f, 1f, 1.1f, -14f);

            var s29a = Shot("29a", 0.5f, "Montaje a ras de copas, holandés", "Una copa se dobla al paso de la caravana.", "Ramas.",
                R(145f, 9.5f, -10.5f), R(150f, 10.2f, -4f), 55f, 15f, 1.8f);
            Turn(_crownTree, s29a, NoTurn, new Vector3(0f, 0f, -28f), IntroEase.OutElastic, 0.2f, 1f);
            Move(_caravan, s29a, R(136f, 15f, -2f), R(162f, 13f, -2f), new Vector3(0f, 0f, -12f), new Vector3(20f, 0f, -18f), IntroEase.Linear);
            var s29b = Shot("29b", 0.5f, "Montaje a ras de copas, holandés", "Una bandada de pájaros sale disparada.", "Aleteos.",
                R(168f, 11f, -7f), R(171.5f, 12.5f, -2f), 55f, -15f, 1.8f);
            Move(_flock, s29b, R(171.2f, 10.8f, -2.2f), R(172.6f, 13f, -4f), NoTurn, new Vector3(-20f, 30f, 0f), IntroEase.Out);
            Squash(_flock, s29b, Vector3.one * 1.6f, Vector3.one * 1.6f, IntroEase.Linear);
            var s29c = Shot("29c", 0.5f, "Montaje a ras de copas, holandés", "Una seta gigante se aplasta y recupera la forma.", "«Boing».",
                R(183f, 8.5f, -7f), R(190f, 9.5f, 3f), 55f, 15f, 1.8f);
            Squash(_giantMushroom, s29c, Vector3.one, new Vector3(1.3f, 0.55f, 1.3f), IntroEase.Out, 0f, 0.3f);
            Squash(_giantMushroom, s29c, new Vector3(1.3f, 0.55f, 1.3f), Vector3.one, IntroEase.OutElastic, 0.3f, 1f);
            Move(_caravan, s29c, R(184f, 12.5f, 3f), R(198f, 17f, 3f), new Vector3(0f, 0f, -20f), new Vector3(-10f, 0f, 15f), IntroEase.Out);
            // Not BOING! again (25): a new word for a new bounce.
            Word(s29c, "SPROING!", Bounce, new Vector2(0.45f, 0.62f), 0.25f, 1f, 0.9f, 10f);

            var s30 = Shot("30", 0.6f, "PD de una rueda en el aire", "La rueda gira, centrada (match cut con el diente de león).", "El silbido del giro.",
                R(208.2f, 20.6f, -2.8f), R(208f, 20.56f, -1.1f), 35f);
            Hold(_caravan, s30, R(205f, 20f), NoTurn);
            Spin(s30, 2f);

            // ================= Act 3 — The gnomes expect a monster =================

            var g1Stones = C(-1.5f, 0f, -1.25f);
            var g2Sleep = C(0.5f, 0.3f, -0.4f);
            var g3Flower = C(1.65f, 0f, -1.15f);
            var sleeping = new Vector3(-90f, 90f, 0f);
            // The sleeper rolls over on his mushroom (a roll round his long axis) and goes on sleeping.
            var rolled = sleeping + new Vector3(0f, 0f, 35f);
            void Calm(Cut cut)
            {
                Gnome(0, cut, g1Stones, new Vector3(0f, 160f, 0f));
                Gnome(1, cut, g2Sleep, sleeping);
                Gnome(2, cut, g3Flower, Facing(g3Flower, C(1.9f, 0f, -1.0f)));
            }

            var s31 = Shot("31", 2.0f, "PD → G a ras de suelo (match cut)", "Un diente de león girando; abre al claro: un gnomo apila piedrecitas, otro duerme sobre una seta y el tercero huele una flor.",
                "Música dulce.", C(-0.4f, 0.33f, -3.55f), C(-0.4f, 0.32f, -3.2f), 35f);
            CameraMove(s31, C(-0.2f, 0.45f, -6.4f), C(0f, 0.3f, -0.6f), 45f, IntroEase.InOut, 0.25f, 1f);
            Turn(_dandelionPuff, s31, NoTurn, new Vector3(0f, 0f, -900f), IntroEase.Out);
            Calm(s31);
            // The flower that will be armed grows in its own spot until the gnomes recruit it (34c).
            Hold(_guardFlower, s31, Clearing + new Vector3(1.3f, 0f, -1.2f), NoTurn);
            Hold(_caravan, s31, C(0.8f, 80f, 1.9f), NoTurn);
            Word(s31, "zzz", Plain, OnScreen(s31, g2Sleep + new Vector3(-0.2f, 0.45f, 0f)) + new Vector2(0f, 0.05f), 0.55f, 1f, 0.45f, 8f);

            // QA 32: a real ear to twitch (the hat and the beard hid the gnome's), framed from the side of his head.
            var earRotation = Quaternion.Euler(0f, 160f, 0f);
            var earLocal = _gnomeEars[0].localPosition + _gnomeEars[0].Find("OrejaD").localPosition;
            var ear = g1Stones + earRotation * earLocal;
            var s32 = Shot("32", 0.8f, "PD de la oreja de un gnomo", "La oreja se mueve.", "Un rugido lejano (el motor), fuera de campo.",
                ear + earRotation * new Vector3(0.3f, 0.04f, 0.1f), ear, 32f);
            Backdrop(s32, "#E7F3E9", 1.15f); // C9.B: the animatic has the ear against a flat pale card, nothing else in frame
            Gnome(1, s32, g2Sleep, sleeping);
            Gnome(2, s32, g3Flower, Facing(g3Flower, C(1.9f, 0f, -1.0f)));
            Gnome(0, s32, g1Stones, new Vector3(0f, 160f, 0f));
            // C2.A2 (14): two quick flicks of 0.05 s, at 0.3 and 0.6, with a hold between them.
            var flick = new Vector3(0f, 0f, 22f);
            Turn(_gnomeEars[0], s32, Vector3.zero, flick, IntroEase.Out, 0.3f, 0.33f);
            Turn(_gnomeEars[0], s32, flick, Vector3.zero, IntroEase.In, 0.33f, 0.3625f);
            Turn(_gnomeEars[0], s32, Vector3.zero, flick, IntroEase.Out, 0.6f, 0.63f);
            Turn(_gnomeEars[0], s32, flick, Vector3.zero, IntroEase.In, 0.63f, 0.6625f);
            // C13.B (10): a flash on the lens at 0.7 (the glints pop and settle).
            Glints(0, s32, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.7f);
            Glints(0, s32, Vector3.one, Vector3.one * 1.8f, IntroEase.Out, 0.7f, 0.76f);
            Glints(0, s32, Vector3.one * 1.8f, Vector3.one, IntroEase.InOut, 0.76f, 0.9f);

            // QA G1: only the two awake gnomes turn their heads; the sleeper, behind them on his mushroom, rolls over and snores.
            var row = -1.2f;
            var awakeL = C(-0.55f, 0f, row);
            var awakeR = C(0.55f, 0f, row);
            var s33 = Shot("33", 0.8f, "PM de los tres, de frente", "Los dos despiertos giran la cabeza a la vez hacia la izquierda (de donde viene la caravana). El dormido se da la vuelta en su seta y sigue durmiendo.",
                "Un «tsk» al unísono y un ronquido.", C(0f, 0.34f, -2.9f), C(0f, 0.3f, -1.0f), 35f);
            // C2.A2 (14): a sharp 0.08 s turn (0.35-0.45); the hat tip arrives late, overshoots 18° and settles by 0.65.
            // C13.B (10): hold to 0.35, then only the heads snap round (2 frames at 0.4) with a 10 degree overshoot settling in 0.1 s.
            foreach (var (who, spot) in new[] { (0, awakeL), (2, awakeR) })
            {
                Hold(_gnomes[who], s33, spot, FaceCamera, 0f, 0.4f);
                Move(_gnomes[who], s33, spot, spot, FaceCamera, new Vector3(0f, 260f, 0f), IntroEase.Out, 0.4f, 0.43f);
                Move(_gnomes[who], s33, spot, spot, new Vector3(0f, 260f, 0f), new Vector3(0f, 250f, 0f), IntroEase.InOut, 0.43f, 0.5f);
                Hold(_gnomes[who], s33, spot, new Vector3(0f, 250f, 0f), 0.5f, 1f);
                var lag = new Vector3(0f, 0f, 18f);
                Cap(who, s33, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.43f);
                Cap(who, s33, NoTurn, lag, IntroEase.Out, 0.43f, 0.5f);
                Cap(who, s33, lag, NoTurn, IntroEase.InOut, 0.5f, 0.62f);
            }
            Move(_gnomes[1], s33, g2Sleep, g2Sleep, sleeping, rolled, IntroEase.OutBack, 0.55f, 0.85f);
            Word(s33, "tsk", Plain, new Vector2(0.38f, 0.78f), 0.4f, 0.9f, 0.5f, 0f);
            Word(s33, "zzz", Plain, OnScreen(s33, g2Sleep + new Vector3(0f, 0.45f, 0f)), 0.6f, 1f, 0.45f, 8f);

            // The epic montage, rule of three: a) the stone stacker sharpens a twig, b) the flower smeller puts on an acorn helmet,
            // c) the two of them arm a flower; behind, the sleeper snores with a bubble that pops on the last beat.
            var s34a = Shot("34a", 0.5f, "Montaje épico, contrapicado heroico", "El de las piedrecitas afila una ramita.", "Música épica de película de acción.",
                C(-0.3f, 0.2f, -2.75f), C(-0.55f, 0.36f, row), 40f);
            // C4.B: the whole gnome against the lit clearing (no flat card), the sharpened twig big in the foreground, a warm
            // glow over the picture.
            CameraMove(s34a, C(-0.35f, 0.14f, -2.45f), C(-0.55f, 0.4f, row), ease: IntroEase.Out);
            Tint(s34a, "#FFC46B", 0.12f, 0.12f);
            Backdrop(s34a, "#FFE9C7", 2.3f); // C9.B: flat warm card behind the gnome, as in the animatic
            Squash(_twig, s34a, Vector3.one * 1.9f, Vector3.one * 1.9f, IntroEase.Linear);
            Gnome(1, s34a, g2Sleep, rolled);
            Gnome(2, s34a, awakeR, FaceCamera);
            Wave(_twig, s34a, new Vector3(-10f, 0f, -40f), new Vector3(-35f, 0f, -20f), 5, 0f, 1f);
            Show(_sparks.gameObject, s34a, 0.1f, 1f);
            Squash(_sparks, s34a, Vector3.one * 0.4f, Vector3.one * 1.6f, IntroEase.Out, 0.1f, 1f);
            Move(_gnomes[0], s34a, awakeL, awakeL, FaceCamera, FaceCamera, IntroEase.Linear, 0f, 1f, 0f, 0.01f);

            var s34b = Shot("34b", 0.5f, "Montaje épico, contrapicado heroico", "El de la flor se pone una cáscara de bellota por casco.", "Música épica.",
                C(0.3f, 0.2f, -2.75f), C(0.55f, 0.4f, row), 40f);
            CameraMove(s34b, C(0.35f, 0.14f, -2.45f), C(0.55f, 0.44f, row), ease: IntroEase.Out);
            Tint(s34b, "#FFC46B", 0.12f, 0.12f);
            Backdrop(s34b, "#FFE9C7", 2.3f); // C9.B
            Squash(_twig, s34b, Vector3.one, Vector3.one, IntroEase.Linear);
            Squash(_acorn, s34b, Vector3.one * 2f, Vector3.one * 2f, IntroEase.Linear, 0f, 0.7f);
            Squash(_acorn, s34b, Vector3.one * 2f, Vector3.one, IntroEase.InOut, 0.7f, 1f);
            Gnome(0, s34b, awakeL, FaceCamera);
            Gnome(1, s34b, g2Sleep, rolled);
            Gnome(2, s34b, awakeR, FaceCamera);
            var helmetOn = _hatTip + new Vector3(0f, -0.035f, 0f);
            Slide(_acorn, s34b, helmetOn + new Vector3(0f, 0.45f, 0f), helmetOn, IntroEase.OutBounce, 0f, 0.7f);

            var flowerAt = C(0f, 0f, row - 0.05f);
            var s34c = Shot("34c", 0.5f, "Montaje épico, contrapicado heroico", "Rompen el patrón: los dos arman a una flor, con casquito de bellota y lanza. Detrás, el dormido ronca con una pompa que crece y explota.",
                "La música épica, en plan trompeta; la pompa hace «plop» en el último golpe.", C(0f, 0.12f, -2.35f), C(0.1f, 0.36f, -0.9f), 40f);
            CameraMove(s34c, C(0f, 0.2f, -2.35f), C(0.1f, 0.38f, -0.9f), ease: IntroEase.Out);
            Backdrop(s34c, "#FFE3F0", 2.75f); // C9.B: flat pink card just behind the snoring sleeper (he and his bubble stay in front of it)
            Gnome(0, s34c, C(-0.42f, 0f, row), new Vector3(0f, 125f, 0f));
            Gnome(1, s34c, g2Sleep, rolled);
            Gnome(2, s34c, C(0.42f, 0f, row), new Vector3(0f, 235f, 0f));
            Hold(_guardFlower, s34c, flowerAt, NoTurn);
            Slide(_flowerHelmet, s34c, new Vector3(-0.3f, 0.12f, 0f), new Vector3(0f, 0.08f, 0f), IntroEase.OutBounce, 0.25f, 0.6f);
            Squash(_guardFlower, s34c, Vector3.one, new Vector3(0.9f, 1.15f, 0.9f), IntroEase.OutElastic, 0.6f, 1f);
            Show(_sleepBubble.gameObject, s34a, 0f, 1f);
            Show(_sleepBubble.gameObject, s34b, 0f, 1f);
            Show(_sleepBubble.gameObject, s34c, 0f, 0.92f);
            Squash(_sleepBubble, s34a, Vector3.one * 0.4f, Vector3.one * 0.8f, IntroEase.InOut);
            Squash(_sleepBubble, s34b, Vector3.one * 0.8f, Vector3.one * 1.3f, IntroEase.InOut);
            Squash(_sleepBubble, s34c, Vector3.one * 1.3f, Vector3.one * 2.4f, IntroEase.In, 0f, 0.92f);
            Word(s34c, "plop", Plain, OnScreen(s34c, g2Sleep + new Vector3(0f, 0.35f, 0f)), 0.9f, 1f, 0.45f, -8f);

            // The awake two and the flower look up as a huge shadow covers them; it keeps on spreading towards the sleeper, who
            // snores on. 2.0 s so the shadow really grows (QA, improvement 7).
            var s35 = Shot("35", 2.0f, "PM contrapicado de los dos y la flor", "Una sombra enorme los cubre y miran arriba. La sombra sigue creciendo hacia el dormido, que no se entera.",
                "La música se corta. Silencio; solo el ronquido.", C(0f, 0.08f, -2.4f), C(0.1f, 0.45f, -1.0f), 42f);
            Backdrop(s35, "#BFE0F7", 7f); // C10.B: the animatic has the gnomes against a flat sky; the purple jungle is gone and the cold shadow is the subject
            // C13.B (6): a double take at 0.25 (look up, back, and 0.15 s later up again) while they shrink to 0.85.
            var lookUp = new Vector3(-28f, 180f, 0f);
            foreach (var (who, spot, lag) in new[] { (0, awakeL, 0f), (2, awakeR, 0.03f) })
            {
                Hold(_gnomes[who], s35, spot, FaceCamera, 0f, 0.25f + lag);
                Move(_gnomes[who], s35, spot, spot, FaceCamera, lookUp, IntroEase.OutBack, 0.25f + lag, 0.31f + lag);
                Move(_gnomes[who], s35, spot, spot, lookUp, FaceCamera, IntroEase.InOut, 0.31f + lag, 0.37f + lag);
                Hold(_gnomes[who], s35, spot, FaceCamera, 0.37f + lag, 0.445f + lag);
                Move(_gnomes[who], s35, spot, spot, FaceCamera, lookUp, IntroEase.OutBack, 0.445f + lag, 0.5f + lag);
                Hold(_gnomes[who], s35, spot, lookUp, 0.5f + lag, 1f);
                var shrunk = new Vector3(1.05f, 0.85f, 1.05f);
                Squash(_gnomes[who], s35, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.25f + lag);
                Squash(_gnomes[who], s35, Vector3.one, shrunk, IntroEase.Out, 0.25f + lag, 0.32f + lag);
                Squash(_gnomes[who], s35, shrunk, shrunk, IntroEase.Linear, 0.32f + lag, 1f);
            }
            Gnome(1, s35, g2Sleep, rolled);
            Hold(_guardFlower, s35, flowerAt, NoTurn);
            Turn(_guardHead, s35, NoTurn, new Vector3(-35f, 0f, 0f), IntroEase.OutBack, 0.42f, 0.6f);
            // C13.B (6): the darkness is not linear: it barely moves, then swells fast to 0.6 by 0.7 and holds with the snore.
            Tint(s35, "#1A1430", 0f, 0.08f, 0f, 0.25f, IntroEase.Linear);
            Tint(s35, "#1A1430", 0.08f, 0.6f, 0.25f, 0.7f, IntroEase.In);
            Tint(s35, "#1A1430", 0.6f, 0.6f, 0.7f, 1f, IntroEase.Linear);
            var shadow = Prim(Group("SombraCaravana"), "Sombra", PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Translucent("SombraSuelo", "#14102A", 0.8f));
            shadow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(shadow.gameObject, s35);
            Move(shadow, s35, C(-0.4f, 0.02f, row + 0.2f), C(0.45f, 0.02f, -0.4f), NoTurn, NoTurn, IntroEase.In, 0f, 0.7f);
            Hold(shadow, s35, C(0.45f, 0.02f, -0.4f), NoTurn, 0.7f, 1f);
            Squash(shadow, s35, new Vector3(0.6f, 0.002f, 0.4f), new Vector3(6.4f, 0.002f, 5f), IntroEase.In, 0f, 0.7f);
            Squash(shadow, s35, new Vector3(6.4f, 0.002f, 5f), new Vector3(6.4f, 0.002f, 5f), IntroEase.Linear, 0.7f, 1f);
            Word(s35, "zzz", Plain, OnScreen(s35, g2Sleep + new Vector3(0f, 0.45f, 0f)), 0.3f, 1f, 0.45f, 8f);
            var sunRay = Quaternion.Euler(52f, -30f, 0f) * Vector3.forward;
            var overGnomes = C(0f, 0.3f, row);
            Move(_caravan, s35, overGnomes - sunRay * 32f, overGnomes - sunRay * 16f, NoTurn, new Vector3(0f, 0f, -15f), IntroEase.In);
            Squash(_caravan, s35, Vector3.one * 0.7f, Vector3.one * 1.8f, IntroEase.In);

            var s36 = Shot("36", 0.7f, "G contrapicado desde el suelo, FOV 70", "La caravana cae hacia el objetivo hasta llenar el cuadro.", "Un pitido creciente.",
                C(0.2f, 0.1f, -1.2f), C(0.95f, 3.3f, 0.9f), 70f); // C9.B: aimed up and to the right, where the van's body ends up // C8: the lens aims where the van ends up, centred
            // C4.B: a worm's-eye view of the flank and the nose-down front of the van (rolled towards the lens so the lit side shows,
            // not the dark belly), growing from 0.1 to 1.5 as it dives, with speed lines and a sky that turns red at the end.
            Move(_caravan, s36, C(0.92f, 7.5f, 3.9f), C(1.08f, 3.87f, 1.28f), // C8: it dives along the lens axis and stops 3.4 m from the lens, never touching it
                 new Vector3(-52f, 0f, 0f), new Vector3(-58f, 0f, 8f), IntroEase.Linear); // C10.B: nose-down towards the lens, so the pale front reads (the roll showed the dark belly)
            // C9.B: the animatic has only the sky and the van growing: the gnomes (an orange one covered the corner) are out of this
            // worm's-eye frame, and the van ends bigger so the lower half is not empty sky.
            for (var i = 0; i < 3; i++)
                Hold(_gnomes[i], s36, C(0f, -40f, 0f), NoTurn);
            Hold(_guardFlower, s36, C(0f, -40f, 0f), NoTurn);
            Squash(_caravan, s36, Vector3.one * 1.2f, Vector3.one * 2.6f, IntroEase.Linear); // C6.B: bigger and earlier, so it covers the sky at the end
            SpeedLines(s36, "#FFFFFF", 0.25f, 1f, 0.7f, 1f);
            Tint(s36, "#FF2A3A", 0f, 0.5f, 0.45f, 1f, IntroEase.In);

            // We watch it come down (it starts inside the frame), slam, squash and throw up dust a metre from the sleeper.
            var s37 = Shot("37", 1.8f, "GG picado", "La caravana aterriza a un metro del gnomo dormido, perfectamente aparcada; polvo.", "CRAAASH!",
                C(-1.3f, 0.5f, -2.3f), C(0.7f, 0.8f, 0.3f), 48f);
            // C7.B: low and close from the -Z side: the sleeper and the van's flank share the third, a hand's width apart.
            CameraMove(s37, C(-1.3f, 0.5f, -2.3f), C(0.7f, 0.8f, 0.3f), shake: 0.6f, from: 0.12f, to: 0.4f); // C13.B (9): landing at 0.12, dust and shake until 0.4, hold from 0.45
            Gnome(0, s37, g1Stones, new Vector3(0f, 160f, 0f));
            Gnome(2, s37, g3Flower, Facing(g3Flower, C(1.9f, 0f, -1.0f)));
            // C2.A2 (7): it drops the last 3 m (0-0.1), slams 1.2 x 0.5 (0.1-0.2), bounces twice on its suspension (15 cm, then 5)
            // between 0.2 and 0.55, the handbrake clicks at 0.6 and it holds perfectly parked.
            var up = Vector3.up;
            Move(_caravan, s37, Landing + up * 3f, Landing, new Vector3(0f, 0f, -6f), NoTurn, IntroEase.In, 0f, 0.12f);
            Hold(_caravan, s37, Landing, NoTurn, 0.12f, 0.2f);
            Move(_caravan, s37, Landing, Landing + up * 0.15f, NoTurn, NoTurn, IntroEase.Out, 0.2f, 0.28f);
            Move(_caravan, s37, Landing + up * 0.15f, Landing, NoTurn, NoTurn, IntroEase.In, 0.28f, 0.35f);
            Move(_caravan, s37, Landing, Landing + up * 0.04f, NoTurn, NoTurn, IntroEase.Out, 0.35f, 0.4f);
            Move(_caravan, s37, Landing + up * 0.04f, Landing, NoTurn, NoTurn, IntroEase.In, 0.4f, 0.45f);
            Hold(_caravan, s37, Landing, NoTurn, 0.45f, 1f);
            // C13.B (9): contact at 0.12 with squash 0.8, the suspension rebounds to 1.05 at 0.25 and settles by 0.35.
            Squash(_caravan, s37, Vector3.one, new Vector3(0.92f, 1.1f, 0.92f), IntroEase.In, 0f, 0.12f);
            Squash(_caravan, s37, new Vector3(0.92f, 1.1f, 0.92f), new Vector3(1.1f, 0.8f, 1.1f), IntroEase.Out, 0.12f, 0.2f);
            Squash(_caravan, s37, new Vector3(1.1f, 0.8f, 1.1f), new Vector3(0.97f, 1.05f, 0.97f), IntroEase.Out, 0.2f, 0.25f);
            Squash(_caravan, s37, new Vector3(0.97f, 1.05f, 0.97f), Vector3.one, IntroEase.OutElastic, 0.25f, 0.35f);
            Show(_dust, s37, 0.12f, 1f);
            // C7.B: the dust cloud rolls over the sleeper (the emitter drifts from the van's flank to him).
            Move(_dust.transform, s37, Landing, Landing + new Vector3(-0.3f, 0.2f, -1.5f), NoTurn, NoTurn, IntroEase.Out, 0.12f, 0.7f);
            Word(s37, "CRAAASH!", Impact, new Vector2(0.24f, 0.82f), 0.12f, 0.7f, 1.0f, -6f);
            Word(s37, "clic", Plain, new Vector2(0.64f, 0.34f), 0.6f, 0.9f, 0.5f, 4f);
            // The sleeper is thrown 25 cm, rigid, lands back on his mushroom and lets out a zzz.
            Hold(_gnomes[1], s37, g2Sleep, sleeping, 0f, 0.12f);
            Move(_gnomes[1], s37, g2Sleep, g2Sleep + up * 0.25f, sleeping, sleeping, IntroEase.Out, 0.12f, 0.3f);
            Move(_gnomes[1], s37, g2Sleep + up * 0.25f, g2Sleep, sleeping, sleeping, IntroEase.In, 0.3f, 0.42f);
            Hold(_gnomes[1], s37, g2Sleep, sleeping, 0.42f, 1f);
            Word(s37, "zzz", Plain, OnScreen(s37, g2Sleep + new Vector3(0f, 0.45f, 0f)), 0.6f, 1f, 0.45f, 8f);

            // QA G1 / 38 + C2.A2 (1): he wakes up only now. Still, a flash on one lens and the hat tip perks up (20°); he inhales
            // (0.4-0.65), exhales (0.65-0.85) and the hat tip drops 30°; hold. He lies on his back: his local Z is "up".
            var s38 = Shot("38", 1.0f, "PP del gnomo dormido", "Se despierta por fin: abre un ojo, ve la caravana al lado y suspira de alivio. Pausa.", "Un suspiro.",
                C(-0.7f, 0.62f, -1.8f), C(0.4f, 0.36f, -0.2f), 22f);
            Backdrop(s38, "#B9E48F", 2.4f); // C9.B: the animatic has the sleeper against a flat green; tighter lens, card behind him
            // C10.B: "he sees the van beside him": a giant wheel of the van slides in at the edge of the frame as he looks (a child of the lens).
            var wheelSrc = _caravan.Find("Rueda_DD");
            if (wheelSrc != null)
            {
                var wheel38 = Object.Instantiate(wheelSrc.gameObject, s38.Camera.transform, false).transform;
                wheel38.name = "RuedaGigante";
                var wheelOutward = Quaternion.Inverse(wheelSrc.rotation) * (_caravan.rotation * new Vector3(0f, 0f, Mathf.Sign(wheelSrc.localPosition.z)));
                wheel38.localRotation = Quaternion.Euler(0f, -25f, 0f) * Quaternion.FromToRotation(wheelOutward, Vector3.back); // hub towards the lens, a little yaw for depth
                wheel38.localScale = wheelSrc.lossyScale * 0.6f;
                var wheelOut = new Vector3(1.3f, -0.12f, 1.25f);
                var wheelIn = new Vector3(0.42f, -0.12f, 1.25f);
                wheel38.localPosition = wheelOut;
                Show(wheel38.gameObject, s38);
                Slide(wheel38, s38, wheelOut, wheelOut, IntroEase.Linear, 0f, 0.3f);
                Slide(wheel38, s38, wheelOut, wheelIn, IntroEase.OutBack, 0.3f, 0.5f);
                Slide(wheel38, s38, wheelIn, wheelIn, IntroEase.Linear, 0.5f, 1f);
            }
            Gnome(0, s38, g1Stones, new Vector3(0f, 160f, 0f));
            Gnome(2, s38, g3Flower, Facing(g3Flower, C(1.9f, 0f, -1.0f)));
            Hold(_caravan, s38, Landing, NoTurn);
            // C13.B (2): one lens lights at 0.2, the head turns in 3 frames at 0.35 and looks at the van for 0.2 s, then the sigh.
            var turned = sleeping + new Vector3(0f, 0f, 25f);
            Hold(_gnomes[1], s38, g2Sleep, sleeping, 0f, 0.35f);
            Move(_gnomes[1], s38, g2Sleep, g2Sleep, sleeping, turned, IntroEase.Out, 0.35f, 0.4f);
            Hold(_gnomes[1], s38, g2Sleep, turned, 0.4f, 0.85f);
            Move(_gnomes[1], s38, g2Sleep, g2Sleep, turned, sleeping, IntroEase.InOut, 0.85f, 1f);
            Cap(1, s38, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.2f);
            Cap(1, s38, NoTurn, new Vector3(-20f, 0f, 0f), IntroEase.OutBack, 0.2f, 0.3f);
            Cap(1, s38, new Vector3(-20f, 0f, 0f), new Vector3(-20f, 0f, 0f), IntroEase.Linear, 0.3f, 0.55f);
            Cap(1, s38, new Vector3(-20f, 0f, 0f), new Vector3(30f, 0f, 0f), IntroEase.InOut, 0.55f, 0.85f);
            Cap(1, s38, new Vector3(30f, 0f, 0f), new Vector3(30f, 0f, 0f), IntroEase.Linear, 0.85f, 1f);
            Glints(1, s38, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.2f);
            Glints(1, s38, Vector3.one * 0.2f, Vector3.one * 1.5f, IntroEase.Out, 0.2f, 0.27f);
            Glints(1, s38, Vector3.one * 1.5f, Vector3.one, IntroEase.InOut, 0.27f, 0.35f);
            Squash(_gnomes[1], s38, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.55f);
            Squash(_gnomes[1], s38, Vector3.one, Vector3.one * 0.9f, IntroEase.InOut, 0.55f, 0.95f);
            Squash(_gnomes[1], s38, Vector3.one * 0.9f, Vector3.one * 0.9f, IntroEase.Linear, 0.95f, 1f);
            Word(s38, "fiuuu…", Plain, new Vector2(0.3f, 0.78f), 0.55f, 0.95f, 0.5f, 4f);

            // The hubcap prop lies in the sky from its build position: park it under the ground for the shots that see that sky.
            foreach (var parked in new[] { s35, s36, s37, s38 })
                Hold(_hubcap, parked, C(0f, -40f, 0f), NoTurn);
            // C4.B: wider and lower than 38, so the hubcap is seen spinning in the air above the sleeper with a shadow growing on him
            // before it lands; then his take (goggles pop, hat flattened).
            var s39 = Shot("39", 1.1f, "PP del gnomo dormido (picado bajo)", "Un tapacubos gira en el aire sobre él, su sombra crece, le da en la cabeza y él hace un take.", "CLONK!",
                C(-0.7f, 0.62f, -1.8f), C(0.4f, 0.38f, -0.2f), 26f);
            Backdrop(s39, "#B9E48F", 2.4f); // C9.B: same flat green as 38
            Gnome(0, s39, g1Stones, new Vector3(0f, 160f, 0f));
            Gnome(2, s39, g3Flower, Facing(g3Flower, C(1.9f, 0f, -1.0f)));
            Gnome(1, s39, g2Sleep, sleeping, 0f, 0.35f);
            var head = C(0.19f, 0.42f, -0.4f);
            // C2.A2 (4) + C4.B: falls spinning two turns (0-0.3), holds in contact (0.3-0.36) with the gnome squashed like an accordion
            // (he lies on his back, so the height is his local Z), rolls off (0.36-0.55) and ends dancing like a coin (20° to 0, ever faster).
            var tilt0 = new Vector3(20f, 0f, 10f);
            // C13.B (2): the hubcap enters at 0.15 and hits at 0.35.
            Move(_hubcap, s39, head + new Vector3(0f, 2.2f, 0f), head + new Vector3(0f, 1.0f, 0f), tilt0, tilt0 + new Vector3(0f, 180f, 0f), IntroEase.Linear, 0f, 0.15f);
            Move(_hubcap, s39, head + new Vector3(0f, 1.0f, 0f), head, tilt0 + new Vector3(0f, 180f, 0f), tilt0 + new Vector3(0f, 720f, 0f), IntroEase.In, 0.15f, 0.35f);
            Hold(_hubcap, s39, head, tilt0, 0.35f, 0.41f);
            var coin = C(0.9f, 0.02f, -0.9f);
            Move(_hubcap, s39, head, coin, tilt0, new Vector3(0f, 540f, 0f), IntroEase.Out, 0.41f, 0.6f, 0.3f);
            var wobble = new[] { (0.67f, 20f), (0.74f, -16f), (0.8f, 11f), (0.85f, -7f), (0.89f, 4f), (0.92f, -2f), (0.94f, 0f) };
            var wobbleFrom = 0.6f;
            var tiltFrom = 0f;
            foreach (var (until, degrees) in wobble)
            {
                var lift = coin + new Vector3(0f, 0.18f * Mathf.Sin(Mathf.Abs(degrees) * Mathf.Deg2Rad), 0f);
                var back = coin + new Vector3(0f, 0.18f * Mathf.Sin(Mathf.Abs(tiltFrom) * Mathf.Deg2Rad), 0f);
                Move(_hubcap, s39, back, lift, new Vector3(tiltFrom, 540f, 0f), new Vector3(degrees, 540f, 0f), IntroEase.InOut, wobbleFrom, until);
                wobbleFrom = until;
                tiltFrom = degrees;
            }

            Hold(_hubcap, s39, coin, new Vector3(0f, 540f, 0f), 0.94f, 1f);
            // The shadow of the hubcap grows on the sleeper as it comes down (a flat translucent disc just above his head).
            var capShadow = Prim(Group("SombraTapacubos"), "Sombra", PrimitiveType.Cylinder, head + new Vector3(0f, 0.04f, 0f), new Vector3(0.05f, 0.002f, 0.05f),
                Translucent("SombraTapacubos", "#2A2238", 0.55f));
            capShadow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(capShadow.gameObject, s39, 0.15f, 0.35f);
            Squash(capShadow, s39, new Vector3(0.05f, 0.002f, 0.05f), new Vector3(0.5f, 0.002f, 0.5f), IntroEase.In, 0.15f, 0.35f);
            Move(_gnomes[1], s39, g2Sleep, g2Sleep, sleeping, sleeping, IntroEase.Linear, 0.35f, 1f, 0f, 0.02f);
            Word(s39, "CLONK!", Plain, new Vector2(0.76f, 0.78f), 0.35f, 0.95f, 0.9f, 10f);
            // C13.B (2): body down to 0.75 for 2 frames, rebound to 1.1, settle; the hat tip folds like an accordion (0.55).
            var sleeperSquash = new Vector3(1.15f, 1.15f, 0.75f);
            Squash(_gnomes[1], s39, Vector3.one * 0.9f, Vector3.one, IntroEase.Out, 0f, 0.05f);
            Squash(_gnomes[1], s39, Vector3.one, Vector3.one, IntroEase.Linear, 0.05f, 0.35f);
            Squash(_gnomes[1], s39, Vector3.one, sleeperSquash, IntroEase.Out, 0.35f, 0.37f);
            Squash(_gnomes[1], s39, sleeperSquash, sleeperSquash, IntroEase.Linear, 0.37f, 0.4f);
            Squash(_gnomes[1], s39, sleeperSquash, new Vector3(0.95f, 0.95f, 1.1f), IntroEase.Out, 0.4f, 0.46f);
            Squash(_gnomes[1], s39, new Vector3(0.95f, 0.95f, 1.1f), Vector3.one, IntroEase.InOut, 0.46f, 0.6f);
            if (_gnomeHat[1] != null)
            {
                Squash(_gnomeHat[1], s39, Vector3.one, new Vector3(1.25f, 0.55f, 1.25f), IntroEase.Out, 0.35f, 0.37f);
                Squash(_gnomeHat[1], s39, new Vector3(1.25f, 0.55f, 1.25f), new Vector3(1.25f, 0.55f, 1.25f), IntroEase.Linear, 0.37f, 0.5f);
                Squash(_gnomeHat[1], s39, new Vector3(1.25f, 0.55f, 1.25f), Vector3.one, IntroEase.OutElastic, 0.5f, 0.85f);
            }

            // The take: both goggle glints pop wide and settle; the lenses stay crooked for 0.3 s (0.4-0.7).
            Glints(1, s39, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.4f);
            Glints(1, s39, Vector3.one, Vector3.one * 2.2f, IntroEase.OutBack, 0.4f, 0.47f);
            Glints(1, s39, Vector3.one * 2.2f, Vector3.one, IntroEase.InOut, 0.47f, 0.7f);
            Turn(_gnomeEyes[1], s39, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.37f);
            Turn(_gnomeEyes[1], s39, NoTurn, new Vector3(0f, 0f, 20f), IntroEase.Out, 0.37f, 0.41f);
            Turn(_gnomeEyes[1], s39, new Vector3(0f, 0f, 20f), new Vector3(0f, 0f, 20f), IntroEase.Linear, 0.41f, 0.7f);
            Turn(_gnomeEyes[1], s39, new Vector3(0f, 0f, 20f), NoTurn, IntroEase.InOut, 0.7f, 0.8f);
            // The hat tip is flattened by the blow (it was drooping from shot 38) and recovers late; the bump swells (0.45-0.6)
            // and stays for the rest of the intro.
            Cap(1, s39, new Vector3(30f, 0f, 0f), new Vector3(30f, 0f, 0f), IntroEase.Linear, 0f, 0.35f);
            Cap(1, s39, new Vector3(30f, 0f, 0f), new Vector3(60f, 0f, 0f), IntroEase.Out, 0.35f, 0.4f);
            Cap(1, s39, new Vector3(60f, 0f, 0f), new Vector3(60f, 0f, 0f), IntroEase.Linear, 0.4f, 0.58f);
            Cap(1, s39, new Vector3(60f, 0f, 0f), NoTurn, IntroEase.OutElastic, 0.58f, 0.95f);
            if (_bump != null)
                Squash(_bump, s39, Vector3.one * 0.01f, Vector3.one, IntroEase.OutElastic, 0.5f, 0.65f);

            var behind = -1.7f;
            // The armed flower stands with the gang from now on, in the gap between the first two gnomes and a step towards the
            // van, so every shot of the three (40, 42, 45, 50) has it in frame.
            var flowerPost = C(-0.35f, 0f, behind + 0.25f);
            // The ex-sleeper holds the hubcap that hit him as a shield, in front of his chest (towards the van).
            // Held low at his side (towards screen right from the van), angled out: it reads as a shield without hiding his face.
            void Shield(Cut cut, Vector3 gnome) => Hold(_hubcap, cut, gnome + new Vector3(-0.2f, 0.17f, 0.1f), new Vector3(90f, -55f, 0f));
            void ShieldTremble(Cut cut, Vector3 gnome, float amplitude, float start, float end, int parts) =>
                Tremble(_hubcap, cut, gnome + new Vector3(-0.2f, 0.17f, 0.1f), new Vector3(90f, -55f, 0f), amplitude, start, end, parts);
            var s40 = Shot("40", 1.2f, "PM de los tres de espaldas, mirando la caravana", "Los gnomos en primer término, armas en alto; la caravana humeando detrás.", "Música de monstruo, en grave.",
                C(0f, 0.3f, -4.4f), C(0.3f, 1.65f, 1.6f), 40f);
            Row(s40, behind, FaceVan);
            Hold(_guardFlower, s40, flowerPost, new Vector3(0f, 180f, 0f));
            Turn(_guardHead, s40, NoTurn, NoTurn, IntroEase.Linear);
            Turn(_twig, s40, new Vector3(-20f, 0f, -30f), new Vector3(-60f, 0f, -10f), IntroEase.OutBack, 0f, 0.4f);
            Shield(s40, C(0f, 0f, behind));
            Show(_smoke, s40);

            var doorAt = Landing + new Vector3(-0.06f, 0.8f, -1.17f);
            var s41 = Shot("41", 2.0f, "PM de la puerta a contraluz, empuje lento", "La escalera eléctrica se despliega (bip, bip, bip); la puerta se abre y una silueta enorme proyecta su sombra en el humo.",
                "Pitidos y la música de monstruo que crece.", doorAt + new Vector3(0.5f, 1.2f, -4.4f), doorAt + new Vector3(0.5f, 1.3f, 0f), 42f);
            // C4.B: so close that the doorway is taller than the frame; the shot creeps in.
            CameraMove(s41, doorAt + new Vector3(0.5f, 1.15f, -3.3f), doorAt + new Vector3(0.5f, 1.25f, 0f), ease: IntroEase.InOut); // C6.B: higher, so the raised cane stays in frame // C5.B: the whole silhouette in frame
            // C4.B: a warm halo behind the silhouette, so the smoke in front of the doorway glows with coloured light.
            var halo = Prim(Group("HaloPuerta"), "Halo", PrimitiveType.Quad, new Vector3(Landing.x + 0.3f, doorAt.y + 0.05f, Landing.z - 1.36f), new Vector3(4.2f, 4.6f, 1f),
                SoftLight("HaloSuave", "#FFB35A", 0.55f, false)); // C6.B: radial glow, no straight edges
            halo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(halo.gameObject, s41, 0.45f, 1f);
            // C10.B: the doorway is a rectangle of intense warm light, nearly white, with light smoke drifting over it; the dark silhouette stands on top.
            // C11: a flat violet wall just in front of the van's flank (and the plants above it), so behind the door of light there are no
            // stripes, half a van or edges: only the lit doorway, the smoke and the silhouette over one even penumbra.
            var penumbra = Prim(Group("LuzPuerta"), "Penumbra", PrimitiveType.Quad, Landing + new Vector3(0.4f, 2.2f, -1.3f), new Vector3(16f, 8f, 1f), PenumbraMaterial());
            penumbra.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(penumbra.gameObject, s41);
            // An opaque wall also hides the van and the plants from the ink-outline pass, which would otherwise draw their edges across the light.
            Material PenumbraMaterial()
            {
                var penumbraPath = Folder + "/IntroPenumbraPuerta.mat";
                var wallMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(penumbraPath);
                if (wallMaterial == null)
                {
                    wallMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    UnityEditor.AssetDatabase.CreateAsset(wallMaterial, penumbraPath);
                }

                wallMaterial.SetColor("_BaseColor", StyleTestBuilder.Hex("#43375F"));
                UnityEditor.EditorUtility.SetDirty(wallMaterial);
                return wallMaterial;
            }
            var darkFrame = Prim(Group("LuzPuerta"), "Marco", PrimitiveType.Quad, Landing + new Vector3(0.4f, 1.7f, -1.32f), new Vector3(3.8f, 4.0f, 1f), SoftLight("PuertaOscura", "#2B2140", 0.85f, true));
            darkFrame.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(darkFrame.gameObject, s41, 0.4f, 1f);
            var lightPanel = Prim(Group("LuzPuerta"), "Luz", PrimitiveType.Quad, Landing + new Vector3(0.4f, 1.7f, -1.34f), new Vector3(2.4f, 3.1f, 1f), SoftLight("PuertaIntensa", "#FFE9A0", 1f, true));
            lightPanel.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(lightPanel.gameObject, s41, 0.4f, 1f);
            var smokeLight = SoftLight("HumoClaro", "#FFFFFF", 0.7f, false);
            var smokeSpots = new[] { new Vector3(0.05f, 0.9f, -1.4f), new Vector3(0.95f, 1.3f, -1.4f), new Vector3(0.4f, 0.5f, -1.4f), new Vector3(0.85f, 0.45f, -1.4f) };
            for (var k = 0; k < smokeSpots.Length; k++)
            {
                var smokeAt = Landing + smokeSpots[k];
                var smokePuff = Prim(Group("LuzPuerta"), "HumoClaro" + k, PrimitiveType.Quad, smokeAt, new Vector3(1.5f + 0.2f * k, 1.2f + 0.15f * k, 1f), smokeLight);
                smokePuff.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Show(smokePuff.gameObject, s41, 0.4f, 1f);
                Slide(smokePuff, s41, smokeAt, smokeAt + new Vector3(0.1f * (k % 2 * 2 - 1), 0.35f, 0f), IntroEase.Out, 0.4f, 1f);
            }
            Show(_smoke, s41);
            // The door swings out on its hinge to an angle that still reads as a door (past 90° it turned edge-on and vanished).
            Turn(_door, s41, NoTurn, new Vector3(0f, 78f, 0f), IntroEase.OutBack, 0.45f, 0.7f);
            Show(_doorLight.gameObject, s41, 0.45f, 1f);
            // QA G10: the "monster" is the old man's own silhouette (hunch, nose, visor) blown up by the backlight, arms up like
            // claws, flattened against the smoke in the doorway; it swells as the music grows.
            var silhouetteAt = Landing + new Vector3(0.45f, 0.82f, -1.45f);
            Show(_silhouette.gameObject, s41, 0.55f, 1f);
            Hold(_silhouette, s41, silhouetteAt, FaceCamera + new Vector3(-26f, -42f, 0f)); // C11: leaned back, so the stoop reads standing in the doorway instead of folded forward; // C8: three quarters, so hunch, cap, nose and both lenses read // C5.B: three quarters, so the hunch shows in profile
            Pose(_silhouettePuppet, s41, PuppetPose.Menace, true, 0f, 0.3f);
            Squash(_silhouette, s41, new Vector3(0.9f, 0.9f, 0.9f), new Vector3(1.1f, 1.1f, 1.1f), IntroEase.Out, 0.55f, 1f); // C8: no flattening, the profile needs its depth
            Show(_doorway.gameObject, s41, 0.45f, 1f);
            Word(s41, "bip", Plain, new Vector2(0.3f, 0.3f), 0.05f, 0.17f, 0.4f, 0f);
            Word(s41, "bip", Plain, new Vector2(0.36f, 0.27f), 0.2f, 0.32f, 0.4f, 0f);
            Word(s41, "bip", Plain, new Vector2(0.42f, 0.24f), 0.35f, 0.47f, 0.4f, 0f);

            var gnomeFaces = C(0.15f, 0.45f, -0.35f);
            var s42 = Shot("42", 0.6f, "CP de los gnomos", "Tiemblan.", "—", gnomeFaces, C(0f, 0.35f, behind), 40f);
            // C2.A2 (11): a 3 cm shiver at about 20 Hz, hat tips rocking +-8° and the acorn rattling on its owner.
            for (var i = 0; i < 3; i++)
            {
                var p = C((i - 1) * 0.7f, 0f, behind);
                Tremble(_gnomes[i], s42, p, FaceVan, 0.03f, 0f, 1f, 3);
                var tipFrom = NoTurn;
                for (var k = 0; k < 10; k++)
                {
                    var tipTo = k == 9 ? NoTurn : new Vector3(0f, 0f, k % 2 == 0 ? 8f : -8f);
                    Cap(i, s42, tipFrom, tipTo, IntroEase.InOut, k * 0.1f, (k + 1) * 0.1f);
                    tipFrom = tipTo;
                }
            }

            var rattleFrom = NoTurn;
            for (var k = 0; k < 12; k++)
            {
                var rattleTo = k == 11 ? NoTurn : new Vector3(0f, 0f, k % 2 == 0 ? 7f : -7f);
                Turn(_acorn, s42, rattleFrom, rattleTo, IntroEase.InOut, k / 12f, (k + 1) / 12f);
                rattleFrom = rattleTo;
            }

            Show(_smoke, s42);
            Tremble(_guardFlower, s42, flowerPost, new Vector3(0f, 180f, 0f), 0.03f, 0f, 1f, 3);
            ShieldTremble(s42, C(0f, 0f, behind), 0.03f, 0f, 1f, 3);

            var stairTop = Landing + new Vector3(0.35f, 0.8f, -1.55f);
            var stairBottom = Landing + new Vector3(0.35f, 0.45f, -2.0f);
            // C4.B: in profile with the whole staircase in frame. He feels his way down (0-0.65), and the last step is not there:
            // he hangs with his foot in the air for 0.35 s (a forward lean and a small sag, the walk pose frozen mid-stride).
            var stairLook = Landing + new Vector3(0.35f, 0.6f, -1.8f);
            var s43 = Shot("43", 1.0f, "PD de los pies, de perfil", "Sandalias con calcetines. Baja tanteando… y el último escalón no existe: pisa aire.", "La música se corta.",
                stairLook + new Vector3(-4.2f, 0.25f, -0.9f), stairLook + new Vector3(0.05f, 0.4f, -0.1f), 30f); // C5.B: farther and tighter so the whole staircase and the missing step read
            // C8: the cyan flash on the ground is the cyan halo of the Alturas guide's crumbs (Guia/Migas): it has no place in this camp.
            var s43Crumbs = _root.Find("Set_Claro/BosqueAlturas/Vestido/Guia/Migas");
            if (s43Crumbs != null)
                Object.DestroyImmediate(s43Crumbs.gameObject); // C10.B: the whole crumb trail goes (the blue lamp-mushrooms), not only the halos: one stood under the stairs
            // C13.B (3): the foot feels its way down 0.2-0.5, hangs over the void 0.55-0.85 (the walk pose frozen mid-stride, leaning
            // forward) and the step is gone in 2 frames at 0.85, lurching out of the frame.
            var stairMid = Vector3.Lerp(stairTop, stairBottom, 0.9f);
            var hung = stairBottom + new Vector3(0f, -0.05f, -0.03f);
            Hold(_puppet.transform, s43, stairTop, FaceCamera, 0f, 0.2f);
            Move(_puppet.transform, s43, stairTop, stairMid, FaceCamera, FaceCamera, IntroEase.InOut, 0.2f, 0.5f);
            Move(_puppet.transform, s43, stairMid, stairBottom, FaceCamera, FaceCamera, IntroEase.OutBack, 0.5f, 0.55f);
            Move(_puppet.transform, s43, stairBottom, hung, FaceCamera, new Vector3(10f, 180f, 0f), IntroEase.OutBack, 0.55f, 0.6f);
            Hold(_puppet.transform, s43, hung, new Vector3(10f, 180f, 0f), 0.6f, 0.85f);
            Move(_puppet.transform, s43, hung, hung + new Vector3(0f, -0.35f, -0.25f), new Vector3(10f, 180f, 0f), new Vector3(35f, 180f, 0f), IntroEase.In, 0.85f, 0.9f);
            Hold(_puppet.transform, s43, hung + new Vector3(0f, -0.35f, -0.25f), new Vector3(35f, 180f, 0f), 0.9f, 1f);
            Pose(_puppet, s43, PuppetPose.Walk, true, 0f, 0.5f, 0f, 0.5f);
            Pose(_puppet, s43, PuppetPose.Walk, true, 0f, 0.05f, 0.5f, 1f);
            Word(s43, "?", Plain, new Vector2(0.78f, 0.62f), 0.58f, 0.9f, 1.1f, 8f);
            Show(_smoke, s43);

            var faceDown = new Vector3(90f, 180f, 0f);
            var floor = Landing + new Vector3(0.35f, 0f, -2.2f);
            // C9.B: measure the lying old man first, so the camera frames him (glasses end, dust, squirrel) from his measured box.
            var tPuppet = _puppet.transform;
            var (puppetAt, puppetRot) = (tPuppet.position, tPuppet.rotation);
            tPuppet.SetPositionAndRotation(floor, Quaternion.Euler(faceDown));
            _puppet.Evaluate(PuppetPose.Lying, 1f);
            var lyingBounds = BetterTogether.EditorTools.V2.StyleTestBuilder.MeasureBounds(tPuppet.gameObject);
            // C10.B: where the glasses sit on the lying face and where they land (beside his head, towards the lens, lenses facing it).
            var s44Cam = lyingBounds.center + new Vector3(1.1f, 0.55f, -2.15f);
            var lentes = System.Array.Find(tPuppet.GetComponentsInChildren<Transform>(true), t => t.name == "Lentes");
            var tossLocal = Vector3.zero;
            var spinTo = Vector3.zero;
            if (lentes != null)
            {
                var toLens = s44Cam - lentes.position;
                toLens.y = 0f;
                toLens.Normalize();
                var landing = lentes.position + toLens * 0.3f + Vector3.Cross(Vector3.up, toLens) * 0.1f;
                landing.y = Landing.y + 0.07f; // the ground (the lying box dips below it)
                tossLocal = lentes.parent.InverseTransformVector(landing - lentes.position);
                var upright = Quaternion.LookRotation(toLens + Vector3.up * 0.35f, Vector3.up);
                spinTo = (Quaternion.Inverse(lentes.rotation) * upright).eulerAngles + new Vector3(0f, 0f, 360f);
            }
            tPuppet.SetPositionAndRotation(puppetAt, puppetRot);
            var s44 = Shot("44", 1.2f, "G", "Cae de cara, rígido como una tabla. Es un viejito diminuto.", "SPLAT!",
                s44Cam, lyingBounds.center + new Vector3(-0.3f, 0.1f, 0f), 30f); // C10.B: closer, so he fills a third of the frame // C8: low three-quarter view from the head end, so the board pose and the glasses read // C6.B: low, from the head end: the glasses on the ground in front, the squirrel up on his back
            // C2.A2 (12): falls like a board, pivoting on his feet from 0 to 90° with a cubic In (0-0.3); impact (0.3-0.36) flattens him
            // to length 1.15 and height 0.8 (face down: his local Y is the length and local Z the height); one 4 cm rebound.
            // C13.B (3): leans slowly 0-20 degrees (0-0.35, ease in), snaps to 90 (0.35-0.45), SPLAT at 0.45 (squash 0.7, a 2 cm
            // rebound), hold from 0.5.
            var leaning = new Vector3(20f, 180f, 0f);
            Move(_puppet.transform, s44, stairBottom, stairBottom, FaceCamera, leaning, IntroEase.In, 0f, 0.35f);
            Move(_puppet.transform, s44, stairBottom, floor, leaning, faceDown, IntroEase.In, 0.35f, 0.45f);
            Hold(_puppet.transform, s44, floor, faceDown, 0.45f, 0.5f);
            Move(_puppet.transform, s44, floor, floor + new Vector3(0f, 0.02f, 0f), faceDown, faceDown, IntroEase.Out, 0.5f, 0.54f);
            Move(_puppet.transform, s44, floor + new Vector3(0f, 0.02f, 0f), floor, faceDown, faceDown, IntroEase.In, 0.54f, 0.58f);
            Hold(_puppet.transform, s44, floor, faceDown, 0.58f, 1f);
            Squash(_puppet.transform, s44, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.45f);
            Squash(_puppet.transform, s44, Vector3.one, new Vector3(1f, 1.2f, 0.7f), IntroEase.Out, 0.45f, 0.48f);
            Squash(_puppet.transform, s44, new Vector3(1f, 1.2f, 0.7f), Vector3.one, IntroEase.OutElastic, 0.5f, 0.75f);
            Pose(_puppet, s44, PuppetPose.Idle, true, 0f, 1f, 0f, 0.45f);
            // C3.C3: the glasses bounce off the face at impact (0.3-0.33, 10 cm) and land 0.1 s (0.083 of the shot) after it (0.33-0.383);
            // then a single finger twitches at 0.85 (see ViejitoPuppet Lying).
            // C10.B: they leap off the face (0.3-0.42, half a metre up, spinning) and land beside his head (0.42-0.6), lenses to the camera.
            // C13.B (3 + gag): the glasses are flung high at the SPLAT (0.45) and come down from the sky 0.3 s later (0.7), bounce once on
            // the back of his neck (0.7-0.82) and rest crooked with a "tuing" (the echo of shot 26).
            var glassesBounce = Pose(_puppet, s44, PuppetPose.Lying, true, 1f, 1f, 0.45f, 0.6f);
            (glassesBounce.LiftRange, glassesBounce.LiftFrom, glassesBounce.LiftTo, glassesBounce.LiftEase) = (true, 0f, 1.1f, IntroEase.Out);
            (glassesBounce.TossRange, glassesBounce.TossFrom, glassesBounce.TossTo, glassesBounce.SpinFrom, glassesBounce.SpinTo) = (true, Vector3.zero, tossLocal * 0.3f, Vector3.zero, spinTo * 0.3f);
            var glassesFall = Pose(_puppet, s44, PuppetPose.Lying, true, 1f, 1f, 0.6f, 0.7f);
            (glassesFall.LiftRange, glassesFall.LiftFrom, glassesFall.LiftTo, glassesFall.LiftEase) = (true, 1.1f, 0f, IntroEase.In);
            (glassesFall.TossRange, glassesFall.TossFrom, glassesFall.TossTo, glassesFall.SpinFrom, glassesFall.SpinTo) = (true, tossLocal * 0.3f, tossLocal * 0.6f, spinTo * 0.3f, spinTo * 0.6f);
            var glassesHop = Pose(_puppet, s44, PuppetPose.Lying, true, 1f, 1f, 0.7f, 0.78f);
            (glassesHop.LiftRange, glassesHop.LiftFrom, glassesHop.LiftTo, glassesHop.LiftEase) = (true, 0f, 0.15f, IntroEase.Out);
            (glassesHop.TossRange, glassesHop.TossFrom, glassesHop.TossTo, glassesHop.SpinFrom, glassesHop.SpinTo) = (true, tossLocal * 0.6f, tossLocal * 0.8f, spinTo * 0.6f, spinTo * 0.8f);
            var glassesDrop = Pose(_puppet, s44, PuppetPose.Lying, true, 1f, 1f, 0.78f, 0.85f);
            (glassesDrop.LiftRange, glassesDrop.LiftFrom, glassesDrop.LiftTo, glassesDrop.LiftEase) = (true, 0.15f, 0f, IntroEase.In);
            (glassesDrop.TossRange, glassesDrop.TossFrom, glassesDrop.TossTo, glassesDrop.SpinFrom, glassesDrop.SpinTo) = (true, tossLocal * 0.8f, tossLocal, spinTo * 0.8f, spinTo);
            var glassesRest = Pose(_puppet, s44, PuppetPose.Lying, true, 1f, 1f, 0.85f, 1f);
            (glassesRest.TossRange, glassesRest.TossFrom, glassesRest.TossTo, glassesRest.SpinFrom, glassesRest.SpinTo) = (true, tossLocal, tossLocal, spinTo, spinTo);
            Row(s44, behind, FaceVan);
            Show(_smoke, s44);
            Shield(s44, C(0f, 0f, behind));
            // C9.B: the SPLAT kicks up real puffs of dust around where he lies (measured from his lying pose; the contact sheet does
            // not simulate particles, so these are cartoon puffs: cream spheres that pop out and settle).
            var dustGroup = Group("PolvoSplat");
            var dustMat = Mat("PolvoSplat", "#EEE3CC");
            for (var k = 0; k < 12; k++)
            {
                // C10.B: a ring of puffs round the whole body (an ellipse measured from his lying box) that rolls outwards, not one loose ball.
                var a = k / 12f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var at = lyingBounds.center + new Vector3(dir.x * (lyingBounds.extents.x + 0.15f), 0f, dir.z * (lyingBounds.extents.z + 0.2f));
                at.y = lyingBounds.min.y + 0.1f;
                var puff = Prim(dustGroup, "Puff" + k, PrimitiveType.Sphere, at, Vector3.one * 0.01f, dustMat);
                puff.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Show(puff.gameObject, s44, 0.45f, 1f);
                var size = Vector3.one * (0.34f + 0.06f * (k % 3));
                Squash(puff, s44, Vector3.one * 0.02f, size, IntroEase.OutBack, 0.45f, 0.58f);
                Squash(puff, s44, size, size * 1.35f, IntroEase.Out, 0.58f, 1f);
                Slide(puff, s44, at, at + dir * 0.35f + Vector3.up * 0.05f, IntroEase.Out, 0.45f, 1f);
            }
            // Beside the impact, clear of the stairs.
            Word(s44, "SPLAT!", Plain, new Vector2(0.24f, 0.82f), 0.45f, 1f, 1f, -6f);
            Word(s44, "tuing", Bounce, new Vector2(0.7f, 0.5f), 0.7f, 1f, 0.6f, 8f);

            var s45 = Shot("45", 1.2f, "PM de los tres", "Bajan las armas y se miran: «?».", "Un grillo.", gnomeFaces, C(0f, 0.35f, behind), 40f);
            Gnome(0, s45, C(-0.7f, 0f, behind), FaceVan, 0f, 0.3f);
            Move(_gnomes[0], s45, C(-0.7f, 0f, behind), C(-0.7f, 0f, behind), FaceVan, new Vector3(0f, 60f, 0f), IntroEase.OutBack, 0.3f, 0.45f);
            Gnome(1, s45, C(0f, 0f, behind), FaceVan);
            Gnome(2, s45, C(0.7f, 0f, behind), FaceVan, 0f, 0.3f);
            Move(_gnomes[2], s45, C(0.7f, 0f, behind), C(0.7f, 0f, behind), FaceVan, new Vector3(0f, -60f, 0f), IntroEase.OutBack, 0.3f, 0.45f);
            Turn(_twig, s45, new Vector3(-60f, 0f, -10f), new Vector3(-20f, 0f, -30f), IntroEase.InOut, 0f, 0.15f); // C13.B (12): weapons down at 0.15
            // C13.B gag: at 0.7 the flower soldier looks at the lens, shrugs with its leaves (a quick squash and stretch) and its spear bends.
            Turn(_guardHead, s45, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.7f);
            Turn(_guardHead, s45, NoTurn, new Vector3(0f, 60f, 0f), IntroEase.OutBack, 0.7f, 0.78f);
            Squash(_guardFlower, s45, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.74f);
            Squash(_guardFlower, s45, Vector3.one, new Vector3(1.1f, 0.88f, 1.1f), IntroEase.Out, 0.74f, 0.8f);
            Squash(_guardFlower, s45, new Vector3(1.1f, 0.88f, 1.1f), Vector3.one, IntroEase.OutElastic, 0.8f, 0.95f);
            if (_flowerSpear != null)
            {
                Turn(_flowerSpear, s45, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.8f);
                Turn(_flowerSpear, s45, NoTurn, new Vector3(0f, 0f, 38f), IntroEase.OutBack, 0.8f, 0.9f);
            }
            Hold(_puppet.transform, s45, floor, faceDown);
            Hold(_guardFlower, s45, flowerPost, new Vector3(0f, 180f, 0f));
            Shield(s45, C(0f, 0f, behind));
            Pose(_puppet, s45, PuppetPose.Lying, true, 1f);
            // Over their heads, never through the acorn helmet.
            Word(s45, "?", Plain, new Vector2(0.22f, 0.88f), 0.4f, 1f, 0.9f, -8f);
            Word(s45, "?", Plain, new Vector2(0.5f, 0.9f), 0.45f, 1f, 0.9f, 4f);
            Word(s45, "?", Plain, new Vector2(0.78f, 0.88f), 0.5f, 1f, 0.9f, 10f);

            // ================= Act 4 — The city camp =================

            var standing = Landing + new Vector3(0.3f, 0f, -2.3f);
            var s46 = Shot("46", 1.4f, "SUBJ a través de sus gafas", "Tres manchas de colores. Saluda con la mano a las manchas.", "Un «hola» murmurado (sin palabras).",
                standing + new Vector3(0.15f, 1.4f, -0.95f), C(0.6f, 0.6f, behind), 60f);
            Overlay(s46, IntroScreenKind.Glasses);
            WavingHand(s46);
            Row(s46, behind, FaceVan);
            Shield(s46, C(0f, 0f, behind));
            Hold(_puppet.transform, s46, standing, FaceCamera);
            Pose(_puppet, s46, PuppetPose.Idle);

            // Framed from his raised phone to the dish on the roof (measured on the van), so the copycat dish is in the shot.
            var dish = Landing + _caravan.InverseTransformPoint(_dish.GetComponent<Renderer>().bounds.center);
            var phoneUp = standing + new Vector3(0f, 1.9f, 0f);
            var dishMid = Vector3.Lerp(standing + Vector3.up * 0.9f, dish, 0.5f);
            var s47 = Shot("47", 2.0f, "PM con la parabólica", "Levanta el móvil buscando señal y da una vuelta; la parabólica gira con él, imitándolo. Wifi vacío.",
                "Pitidos de error.", dishMid + new Vector3(1.6f, 0.9f, -4.6f), dishMid + new Vector3(0f, 0.1f, 0f), 42f);
            Move(_puppet.transform, s47, standing, standing, FaceCamera, FaceCamera + new Vector3(0f, 360f, 0f), IntroEase.InOut, 0.1f, 0.9f);
            Pose(_puppet, s47, PuppetPose.PhoneUp);
            // C2.A2 (15): the dish turns over 0.3-1 with an OutBack feel: it overshoots by 20° and settles, stopping after him.
            Turn(_dish, s47, NoTurn, new Vector3(0f, 380f, 0f), IntroEase.Out, 0.3f, 0.9f);
            Turn(_dish, s47, new Vector3(0f, 380f, 0f), new Vector3(0f, 360f, 0f), IntroEase.InOut, 0.9f, 1f);
            Hold(_puppet.transform, s47, standing, FaceCamera + new Vector3(0f, 360f, 0f), 0.9f, 1f);
            Row(s47, behind - 0.6f, FaceVan);
            Shield(s47, C(0f, 0f, behind - 0.6f));
            var wifiAt = OnScreen(s47, phoneUp + Vector3.up * 0.35f);
            Word(s47, "WIFI ?", Plain, new Vector2(Mathf.Clamp(wifiAt.x, 0.15f, 0.85f), Mathf.Clamp(wifiAt.y, 0.2f, 0.86f)), 0.35f, 1f, 0.6f, 4f);
            // The gnomes hide out of the camp's frame while it unpacks (they peek again in 50).
            var hiding = C(3.6f, 0f, -4.6f);

            var campCamera = C(-1.8f, 1.5f, -6.2f);
            var campLook = C(-2.8f, 0.6f, 1.2f);
            var props = new[] { "parrilla", "mesa", "silla", "nevera", "tienda" };
            var unpack = new Cut[_campProps.Count];
            // C2.A2 (2): the jump cuts get shorter (0.55, 0.42, 0.32, 0.24) and the tent takes 0.8 s to open.
            var unpackLength = new[] { 0.55f, 0.42f, 0.32f, 0.24f, 0.8f };
            for (var i = 0; i < _campProps.Count && i < props.Length; i++)
            {
                var id = "48" + (char)('a' + i);
                var cut = Shot(id, unpackLength[i], "G fijo, mismo encuadre (jump cut)", $"La caravana escupe la {props[i]}: cae ya colocada" + (i == 4 ? " y la tienda se abre de golpe." : "."),
                    "Un POP! por objeto, cada vez más agudo.", campCamera, campLook, 45f);
                unpack[i] = cut;
                var size = _campProps[i].localScale;
                if (i < 4)
                {
                    // Pop in 0-0.3: overshoots to 1.25 and settles. C4.B: 1.7 times bigger in its own cut so it reads in the jump cut
                    // (it goes back to its real size in shot 49).
                    Squash(_campProps[i], cut, size * 0.05f, size * 1.7f * 1.25f, IntroEase.Out, 0f, 0.2f);
                    Squash(_campProps[i], cut, size * 1.7f * 1.25f, size * 1.7f, IntroEase.InOut, 0.2f, 0.3f);
                    Squash(_campProps[i], cut, size * 1.7f, size * 1.7f, IntroEase.Linear, 0.3f, 1f);
                }
                else
                {
                    // The tent: folded flat (0-0.35), snaps open to Y 1.4 (0.35-0.5), settles elastically.
                    var folded = Vector3.Scale(size, new Vector3(1f, 0.12f, 1f));
                    Squash(_campProps[i], cut, size * 0.05f, folded, IntroEase.Out, 0f, 0.35f);
                    Squash(_campProps[i], cut, folded, Vector3.Scale(size, new Vector3(1f, 1.4f, 1f)), IntroEase.Out, 0.35f, 0.5f);
                    Squash(_campProps[i], cut, Vector3.Scale(size, new Vector3(1f, 1.4f, 1f)), size, IntroEase.OutElastic, 0.5f, 1f);
                }

                // C3.D gag 4: the POPs climb 3 semitones each (see the sound pass) and the tent answers with a low FUMP at size 1.6.
                if (i < 4)
                    Word(cut, "POP!", Music, new Vector2(0.3f + i * 0.09f, 0.62f + i * 0.04f), 0.05f, 0.7f, 0.6f + i * 0.175f, -10f + i * 5f);
                else
                    Word(cut, "FUMP!", Impact, new Vector2(0.55f, 0.66f), 0.35f, 0.95f, 1.6f, -8f);
                // He turns (0, 90, 180, 270 degrees) between jump cuts, so no two shots read the same.
                Hold(_puppet.transform, cut, Landing + new Vector3(-0.4f, 0f, -1.9f), new Vector3(0f, 230f + 90f * (i % 4), 0f));
                // A different moment of the windmill throw in each jump cut, so he is never frozen in one pose.
                Pose(_puppet, cut, PuppetPose.Throw, true, 0f, 1f + i * 0.37f);
                for (var g = 0; g < 3; g++)
                    Gnome(g, cut, hiding + new Vector3((g - 1) * 0.7f, 0f, 0f), FaceVan);
                Shield(cut, hiding);
                // C10.B: flat sky card behind the props and the loose plants of the clearing off, so each object reads on clear ground.
                Backdrop(cut, "#CFE3F5", 11f);
                ClaroHide(cut, 16f);
            }

            var s49 = Shot("49", 1.5f, "GG, grúa lenta hacia arriba", "El campamento de ciudad completo, con LED, invadiendo el claro. Se encienden las luces.", "Un «ding» de electrodoméstico.",
                C(-4f, 1.8f, -9f), C(-2f, 1f, 1f), 55f);
            CameraMove(s49, C(-4.5f, 9f, -13f), C(-2f, 0.3f, 1f), ease: IntroEase.InOut);
            for (var i = 0; i < 4 && i < _campProps.Count; i++)
                Squash(_campProps[i], s49, _campProps[i].localScale * 1.7f, _campProps[i].localScale, IntroEase.Linear, 0f, 0.02f);
            Move(_sun.transform, s49, Vector3.zero, Vector3.zero, new Vector3(52f, -30f, 0f), new Vector3(34f, -45f, 0f), IntroEase.InOut);
            Hold(_puppet.transform, s49, Landing + new Vector3(-0.4f, 0f, -1.9f), new Vector3(0f, 230f, 0f));
            Pose(_puppet, s49, PuppetPose.Idle);
            Row(s49, -3.2f, FaceVan);
            Shield(s49, C(0f, 0f, -3.2f));
            Hold(_guardFlower, s49, C(-0.35f, 0f, -2.95f), new Vector3(0f, 180f, 0f));
            Word(s49, "DING!", Music, new Vector2(0.62f, 0.7f), 0.3f, 0.8f, 0.7f, 8f);

            var s50 = Shot("50", 1.2f, "CP de los gnomos", "Vuelven a levantar las armas, más asustados que antes; uno se esconde detrás de otro.", "La música de monstruo vuelve, más fuerte.",
                C(0.35f, 0.06f, -0.55f), C(-0.15f, 0.5f, behind + 0.1f), 55f);
            // C8 (error §10): the pale faceted cone firs of the copied Alturas forest stood behind the gnomes. Clear the wedge this lens sees.
            var s50Cam = C(0.35f, 0.06f, -0.55f);
            var s50Fwd = new Vector3(C(-0.15f, 0.5f, behind + 0.1f).x - s50Cam.x, 0f, C(-0.15f, 0.5f, behind + 0.1f).z - s50Cam.z).normalized;
            var s50Half = Mathf.Atan(Mathf.Tan(55f * 0.5f * Mathf.Deg2Rad) * 16f / 9f) * Mathf.Rad2Deg + 10f;
            var s50Claro = _root.Find("Set_Claro/BosqueAlturas");
            if (s50Claro != null)
            {
                var s50Doomed = new System.Collections.Generic.List<GameObject>();
                foreach (var t in s50Claro.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null || t.name != "AbetoGorro")
                        continue;
                    var flat = new Vector3(t.position.x - s50Cam.x, 0f, t.position.z - s50Cam.z);
                    if (flat.magnitude > 4f && Vector3.Angle(s50Fwd, flat.normalized) < s50Half)
                        s50Doomed.Add(t.gameObject);
                }

                foreach (var go in s50Doomed)
                    Object.DestroyImmediate(go);
                Debug.Log($"{LogPrefix} C8 shot 50: {s50Doomed.Count} cone firs cleared from the frame.");
                // The rest of the cones come already fused in the Alturas scene (DecoradoFusionado chunks, shared mesh assets): give
                // each fir chunk its own copy of the mesh without the triangles that stand in the wedge (the asset itself stays intact).
                var s50Dropped = 0;
                foreach (var filter in s50Claro.GetComponentsInChildren<MeshFilter>(true))
                {
                    var chunk = filter.GetComponent<MeshRenderer>();
                    if (chunk == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable || !filter.name.StartsWith("AlturasBosque_")
                        || chunk.sharedMaterial.name.Contains("Parasol") || chunk.sharedMaterial.name.Contains("Farolillo"))
                        continue;
                    var src = filter.sharedMesh;
                    var verts = src.vertices;
                    var toWorld = filter.transform.localToWorldMatrix;
                    var copyMesh = Object.Instantiate(src);
                    copyMesh.name = src.name + "_C8";
                    var changed = false;
                    for (var sub = 0; sub < src.subMeshCount; sub++)
                    {
                        var tris = src.GetTriangles(sub);
                        var kept = new System.Collections.Generic.List<int>(tris.Length);
                        for (var k = 0; k + 2 < tris.Length; k += 3)
                        {
                            var centre = toWorld.MultiplyPoint3x4((verts[tris[k]] + verts[tris[k + 1]] + verts[tris[k + 2]]) / 3f);
                            var flat = new Vector3(centre.x - s50Cam.x, 0f, centre.z - s50Cam.z);
                            if (centre.y > s50Cam.y + 0.9f && flat.magnitude > 4f && Vector3.Angle(s50Fwd, flat.normalized) < s50Half)
                            {
                                s50Dropped++;
                                changed = true;
                                continue;
                            }

                            kept.Add(tris[k]);
                            kept.Add(tris[k + 1]);
                            kept.Add(tris[k + 2]);
                        }

                        copyMesh.SetTriangles(kept, sub);
                    }

                    if (!changed)
                    {
                        Object.DestroyImmediate(copyMesh);
                        continue;
                    }

                    _meshes.Add(copyMesh);
                    filter.sharedMesh = copyMesh;
                }

                Debug.Log($"{LogPrefix} C8 shot 50: {s50Dropped} fused fir triangles dropped from the frame.");
            }

            // C4.B: a new low angle (looking up at them from the grass), so it is not shot 42/45 again; the lens is on the stem line.
            // C2.A2 (11): a fright that beats shot 42. Jump (0-0.08, stretch Y 1.3, 8 cm up), landing squash 0.8 (0.08-0.18), a 5 cm
            // shiver and stiff hats (+15°); the third gnome hides behind another (0.2-0.4, OutBack).
            // C3.D gag 2: the direction from the lens through the flower's stem (they stand along it, so the stem "hides" them).
            var stemLine = new Vector3(flowerPost.x - C(0.35f, 0.06f, -0.55f).x, 0f, flowerPost.z - C(0.35f, 0.06f, -0.55f).z).normalized;
            for (var i = 0; i < 3; i++)
            {
                var p = C((i - 1) * 0.7f, 0f, behind);
                var air = p + new Vector3(0f, 0.08f, 0f);
                Move(_gnomes[i], s50, p, air, FaceVan, FaceVan, IntroEase.Out, 0f, 0.08f);
                if (i != 1)
                {
                    // C3.D gag 2: the two scared gnomes line up behind the thin stem of the flower soldier (0.15-0.3, OutBack), as seen
                    // from the lens, and shiver there.
                    Move(_gnomes[i], s50, air, p, FaceVan, FaceVan, IntroEase.In, 0.08f, 0.15f);
                    var spot = flowerPost + stemLine * (i == 0 ? 0.4f : 0.8f);
                    Move(_gnomes[i], s50, p, spot, FaceVan, FaceVan, IntroEase.OutBack, 0.15f, 0.3f);
                    Tremble(_gnomes[i], s50, spot, FaceVan, 0.05f, 0.3f, 1f, 5);
                }
                else
                {
                    Move(_gnomes[i], s50, air, p, FaceVan, FaceVan, IntroEase.In, 0.08f, 0.18f);
                    Tremble(_gnomes[i], s50, p, FaceVan, 0.05f, 0.18f, 1f, 5);
                }

                Squash(_gnomes[i], s50, Vector3.one, new Vector3(0.88f, 1.3f, 0.88f), IntroEase.Out, 0f, 0.08f);
                Squash(_gnomes[i], s50, new Vector3(0.88f, 1.3f, 0.88f), new Vector3(1.15f, 0.8f, 1.15f), IntroEase.In, 0.08f, 0.18f);
                Squash(_gnomes[i], s50, new Vector3(1.15f, 0.8f, 1.15f), Vector3.one, IntroEase.OutElastic, 0.18f, 0.35f);
                var stiff = new Vector3(-15f, 0f, 0f);
                Cap(i, s50, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.08f);
                Cap(i, s50, NoTurn, stiff, IntroEase.OutBack, 0.08f, 0.18f);
                Cap(i, s50, stiff, stiff, IntroEase.Linear, 0.18f, 1f);
            }

            Turn(_twig, s50, new Vector3(-20f, 0f, -30f), new Vector3(-70f, 0f, -5f), IntroEase.OutBack, 0.1f, 0.4f);
            Word(s50, "!!", Alarm, new Vector2(0.5f, 0.88f), 0.15f, 1f, 1f, 0f);
            // C3.D gag 2: the flower shivers (0-0.4), turns its head 60° to look at them (0.4-0.55), takes a hop and hides behind them
            // (0.6-0.75) and shivers again.
            var flowerEuler = new Vector3(0f, 180f, 0f);
            var flowerHide = flowerPost + stemLine * 1.4f;
            Tremble(_guardFlower, s50, flowerPost, flowerEuler, 0.05f, 0f, 0.4f, 3);
            Hold(_guardFlower, s50, flowerPost, flowerEuler, 0.4f, 0.6f);
            Move(_guardFlower, s50, flowerPost, flowerHide, flowerEuler, flowerEuler, IntroEase.OutBack, 0.6f, 0.75f, 0.2f);
            Tremble(_guardFlower, s50, flowerHide, flowerEuler, 0.05f, 0.75f, 1f, 3);
            var shieldAt = C(0f, 0f, behind) + new Vector3(-0.2f, 0.17f, 0.1f);
            var shieldEuler = new Vector3(90f, -55f, 0f);
            Move(_hubcap, s50, shieldAt, shieldAt + new Vector3(0f, 0.08f, 0f), shieldEuler, shieldEuler, IntroEase.Out, 0f, 0.08f);
            Move(_hubcap, s50, shieldAt + new Vector3(0f, 0.08f, 0f), shieldAt, shieldEuler, shieldEuler, IntroEase.In, 0.08f, 0.18f);
            ShieldTremble(s50, C(0f, 0f, behind), 0.05f, 0.18f, 1f, 5);
            Turn(_guardHead, s50, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.4f);
            Turn(_guardHead, s50, NoTurn, new Vector3(0f, 60f, 0f), IntroEase.OutBack, 0.4f, 0.55f);
            Turn(_guardHead, s50, new Vector3(0f, 60f, 0f), new Vector3(0f, 60f, 0f), IntroEase.Linear, 0.55f, 1f);

            // ================= Act 5 — The punchline =================

            var chair = _campProps.Count > 2 ? _campProps[2] : null;
            var chairAt = chair != null ? chair.position : C(-2f, 0f, -0.4f);
            var chairYaw = chair != null ? chair.eulerAngles.y : 200f;
            var seated = chairAt + new Vector3(0f, 0.42f - _puppet.HipHeight, 0f);
            var seatedEuler = new Vector3(0f, chairYaw, 0f);
            var behindChair = chairAt + Quaternion.Euler(0f, chairYaw, 0f) * new Vector3(0.35f, 0f, -0.7f);
            var peekEuler = seatedEuler;
            var forward = Quaternion.Euler(0f, chairYaw, 0f) * Vector3.forward;
            var headAt = seated + Vector3.up * 1.5f + forward * 0.25f;

            // The gnome rises from behind the chair on the side away from the selfie arm, beside his shoulder, so it is in the
            // frame (it rose straight behind the backrest, hidden by him).
            var peekAt = chairAt + Quaternion.Euler(0f, chairYaw, 0f) * new Vector3(-0.55f, 0f, -0.45f);
            var s51 = Shot("51", 2.0f, "PM del selfi", "En su silla, estira el brazo al máximo para hacerse un selfi; detrás, un gnomo asoma muy despacio.", "—",
                headAt + forward * 3.6f + new Vector3(0f, -0.2f, 0f), Vector3.Lerp(headAt, peekAt + Vector3.up * 0.5f, 0.4f) + new Vector3(0f, -0.35f, 0f), 35f);
            Hold(_puppet.transform, s51, seated, seatedEuler);
            Pose(_puppet, s51, PuppetPose.Phone);
            // C2.A2 (15): he rises in three steps with a hold between them (0.25-0.35, 0.5-0.6, 0.75-0.82), then his goggles flash at 0.85.
            // C13.B (1): the selfie arm stretches like gum (x1.4) over 0-0.25; the gnome creeps up very slowly (0.3-0.9, linear) and
            // stops dead at 0.9, looking at the lens (hold 0.2 s), and only then do his goggles flash.
            var selfieArm = System.Array.Find(_puppet.GetComponentsInChildren<Transform>(true), t => t.name == "BrazoD");
            if (selfieArm != null)
            {
                Squash(selfieArm, s51, Vector3.one, new Vector3(1f, 1.4f, 1f), IntroEase.Out, 0f, 0.25f);
                Squash(selfieArm, s51, new Vector3(1f, 1.4f, 1f), new Vector3(1f, 1.4f, 1f), IntroEase.Linear, 0.25f, 1f);
            }

            Hold(_gnomes[0], s51, peekAt + new Vector3(0f, -0.55f, 0f), peekEuler, 0f, 0.3f);
            Move(_gnomes[0], s51, peekAt + new Vector3(0f, -0.55f, 0f), peekAt, peekEuler, peekEuler, IntroEase.Linear, 0.3f, 0.9f);
            Hold(_gnomes[0], s51, peekAt, peekEuler, 0.9f, 1f);
            Glints(0, s51, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.9f);
            Glints(0, s51, Vector3.one, Vector3.one * 2f, IntroEase.Out, 0.9f, 0.94f);
            Glints(0, s51, Vector3.one * 2f, Vector3.one, IntroEase.InOut, 0.94f, 1f);
            Gnome(1, s51, C(-1f, 0f, -6f), FaceVan);
            Gnome(2, s51, C(-0.4f, 0f, -6f), FaceVan);
            Backdrop(s51, "#CFE3F5", 6.5f); // C10.B: the forest behind the selfie is a flat sky; the van stays as the only thing behind him
            ClaroHide(s51, 9f);

            var s52 = Shot("52", 1.2f, "PD de la pantalla del móvil", "Sale la foto: él sonriendo y el gnomo mirando a cámara. Flash.", "Obturador.",
                PhoneSet + new Vector3(0f, 0f, -1.5f), PhoneSet, 40f);
            Backdrop(s52, "#FF6A13", 4f);
            // C5.B: the photo develops after the flash (not before), the flash is full white at the shutter and falls off fast, and the photo
            // has a white print border (side bars and a thick bottom strip, as a camera-roll polaroid) so it reads as "a photo".
            Show(_photoGnome.gameObject, s52, 0.12f, 1f);
            Overlay(s52, IntroScreenKind.Flash, 0.1f, 0.5f, 1f, 0f, IntroEase.Out);
            var print = Translucent("FotoMarco", "#FFFFFF", 1f);
            var printAt = PhoneSet + new Vector3(0f, 0f, -0.1f);
            var printFrame = Group("MarcoFoto");
            foreach (var (name, offset, size) in new[]
                     {
                         ("Izq", new Vector3(-0.43f, 0f, 0f), new Vector3(0.06f, 1.2f, 1f)),
                         ("Der", new Vector3(0.43f, 0f, 0f), new Vector3(0.06f, 1.2f, 1f)),
                         ("Abajo", new Vector3(0f, -0.43f, 0f), new Vector3(0.92f, 0.2f, 1f)),
                     })
            {
                var bar = Prim(printFrame, name, PrimitiveType.Quad, printAt + offset, size, print);
                bar.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Show(bar.gameObject, s52, 0.12f, 1f);
            }
            Word(s52, "CLIC!", Plain, new Vector2(0.72f, 0.78f), 0.1f, 0.6f, 0.6f, 8f);

            var s53 = Shot("53", 1.6f, "SUBJ a través de sus gafas, mirando la pantalla", "El gnomo de la foto es una mancha que se convierte en un mapache: las gafas azules se vuelven el antifaz.",
                "Un tono de alarma.", PhoneSet + new Vector3(0.2f, -0.08f, -0.95f), PhoneSet + new Vector3(0.2f, -0.08f, 0f), 30f); // C7.B: the photo centred in the right lens
            Backdrop(s53, "#CFE3F5", 4f);
            Overlay(s53, IntroScreenKind.Glasses);
            // C7.B: three clean steps: blot (the gnome, blurred by the lenses, 0-0.3), mask (0.3), striped coonTail (0.62).
            Show(_photoGnome.gameObject, s53, 0f, 0.3f);
            Show(_photoRaccoon.gameObject, s53, 0.3f, 1f);
            var coonTail = Group("ColaMapache");
            coonTail.SetParent(_photoRaccoon, false);
            for (var ring = 0; ring < 4; ring++)
                Prim(coonTail, "Anillo" + ring, PrimitiveType.Sphere, new Vector3(0.1f + ring * 0.03f, -0.06f + ring * 0.045f, 0.005f),
                    Vector3.one * (0.06f - ring * 0.007f), ring % 2 == 0 ? _grey : _black);
            Show(coonTail.gameObject, s53, 0.62f, 1f);
            Squash(coonTail, s53, new Vector3(0.1f, 0.1f, 1f), Vector3.one, IntroEase.OutBack, 0.62f, 0.74f);
            // C4.B: the mask appears over the goggles with a smear (stretched sideways, then settles).
            Squash(_photoRaccoon, s53, new Vector3(2.2f, 0.35f, 1f), new Vector3(0.9f, 1.15f, 1f), IntroEase.Out, 0.3f, 0.37f);
            Squash(_photoRaccoon, s53, new Vector3(0.9f, 1.15f, 1f), Vector3.one, IntroEase.OutElastic, 0.37f, 0.6f);
            Word(s53, "!", Alarm, new Vector2(0.86f, 0.8f), 0.62f, 1f, 1f, 8f);

            var s54 = Shot("54", 1.2f, "PP del abuelo", "Odia a los mapaches: frunce el ceño, se le hincha una vena y agita el puño.", "Un gruñido de viejo cascarrabias.",
                headAt + forward * 2.1f + new Vector3(0f, -0.1f, 0f), headAt + new Vector3(0f, -0.2f, 0f), 34f);
            // C4.B: more open (shoulders and the shaking fist at the edge of the frame), the vein still on his temple.
            CameraMove(s54, headAt + forward * 1.7f + new Vector3(0f, -0.1f, 0f), headAt + new Vector3(0f, -0.2f, 0f), ease: IntroEase.Out, shake: 0.015f);
            Backdrop(s54, "#FFD9D0", 2.5f);
            HideCampProps(s54, false); // C9.B: the animatic has only his head against a flat pink; the table, laptop and poles go
            Hold(_puppet.transform, s54, seated, seatedEuler);
            // C13.B (1): 0-0.2 anticipation (squash 0.85, brows down); 0.25 both fists snap up in 2 frames, the vein goes 0 to 1 in 0.1 s
            // and the body stretches to 1.15; 0.3-0.9 the fists tremble at 12 Hz (see PuppetPose.Rage).
            Pose(_puppet, s54, PuppetPose.Sit, false, 0f, 1f, 0f, 0.25f);
            Pose(_puppet, s54, PuppetPose.Rage, false, 0f, 1f, 0.25f, 1f);
            var crouch = new Vector3(1.05f, 0.85f, 1.05f);
            var tall = new Vector3(0.95f, 1.15f, 0.95f);
            Squash(_puppet.transform, s54, Vector3.one, crouch, IntroEase.InOut, 0f, 0.2f);
            Squash(_puppet.transform, s54, crouch, crouch, IntroEase.Linear, 0.2f, 0.25f);
            Squash(_puppet.transform, s54, crouch, tall, IntroEase.Out, 0.25f, 0.28f);
            Squash(_puppet.transform, s54, tall, tall, IntroEase.Linear, 0.28f, 1f);
            Show(_angerVein.gameObject, s54, 0.25f, 1f);
            Squash(_angerVein, s54, Vector3.one * 0.01f, Vector3.one * 1.3f, IntroEase.OutBack, 0.25f, 0.37f);
            // C3.D: up in the top right corner, out of his lenses (it covered them).
            Word(s54, "GRRR!", Alarm, new Vector2(0.84f, 0.88f), 0.25f, 0.95f, 0.9f, -8f);

            // A cutaway, so the gnome is cheated out from behind the chair to beside it: clear of the chair frame, facing the lens
            // (guion v5.2, plano 55: offended and arms crossed, then a sly smile). It turns its head to the old man and back.
            var besideChair = chairAt + Quaternion.Euler(0f, chairYaw, 0f) * new Vector3(0.8f, 0f, -0.15f);
            var gnomeFace = besideChair + new Vector3(0f, 0.32f, 0f);
            var towardHim = peekEuler + new Vector3(-15f, -40f, 0f);
            var headDown = peekEuler + new Vector3(12f, 0f, 0f);
            var s55 = Shot("55", 1.2f, "PP del gnomo", "Se ofende y se cruza de brazos; luego entorna los ojos y sonríe con picardía: si quiere un mapache, tendrá un mapache.",
                "«Hmpf» y una risita traviesa.", gnomeFace + Quaternion.Euler(0f, 8f, 0f) * forward * 1.15f + Vector3.up * 0.0f,
                gnomeFace + new Vector3(0f, -0.06f, 0f) + Vector3.Cross(Vector3.up, -(Quaternion.Euler(0f, 8f, 0f) * forward)) * 0.02f, 36f); // C7.B: gnome in the left third // C6.B: further back and lower, so the folded arms show
            // The card sits just behind the gnome (it is 1 m from the lens), so the van's chassis never shows behind him.
            Backdrop(s55, "#CFE3F5", 1.5f);
            HideCampProps(s55, true); // C9.B: nothing but the gnome against the flat sky
            // C2.A2 (1), "HMPF": anticipation (0-0.1, squash 0.92), snap to the offended pose (0.1-0.3: stretch 1.1, chin up 15°, face
            // turned 40°, OutBack), hold (0.3-0.55), head down 12° (0.58-0.65), the lens glint sweeps bottom to top (0.62-0.72), the
            // hat curls 25° and bounces twice (0.72-1). The gnomes have no eyes: glints, hat tip and body do the acting.
            Move(_gnomes[0], s55, besideChair, besideChair, peekEuler, peekEuler, IntroEase.Linear, 0f, 0.1f);
            Move(_gnomes[0], s55, besideChair, besideChair, peekEuler, towardHim, IntroEase.OutBack, 0.1f, 0.3f);
            Hold(_gnomes[0], s55, besideChair, towardHim, 0.3f, 0.58f);
            Move(_gnomes[0], s55, besideChair, besideChair, towardHim, headDown, IntroEase.InOut, 0.58f, 0.65f);
            Hold(_gnomes[0], s55, besideChair, headDown, 0.65f, 1f);
            var squat = new Vector3(1.06f, 0.92f, 1.06f);
            var stretch = new Vector3(0.94f, 1.1f, 0.94f);
            Squash(_gnomes[0], s55, Vector3.one, squat, IntroEase.In, 0f, 0.1f);
            Squash(_gnomes[0], s55, squat, stretch, IntroEase.OutBack, 0.1f, 0.3f);
            Squash(_gnomes[0], s55, stretch, stretch, IntroEase.Linear, 0.3f, 0.45f);
            Squash(_gnomes[0], s55, stretch, Vector3.one, IntroEase.InOut, 0.45f, 0.58f);
            var glintAt = _gnomeEyes[0].localPosition;
            Slide(_gnomeEyes[0], s55, glintAt, glintAt, IntroEase.Linear, 0f, 0.62f);
            Slide(_gnomeEyes[0], s55, glintAt + new Vector3(0f, -0.025f, 0f), glintAt + new Vector3(0f, 0.025f, 0f), IntroEase.InOut, 0.62f, 0.72f);
            Slide(_gnomeEyes[0], s55, glintAt + new Vector3(0f, 0.025f, 0f), glintAt, IntroEase.InOut, 0.72f, 0.8f);
            // Then the sly smile: the glints narrow, looking straight at us.
            Glints(0, s55, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.72f);
            Glints(0, s55, Vector3.one, new Vector3(1.3f, 0.28f, 1f), IntroEase.OutBack, 0.72f, 0.82f);
            Glints(0, s55, new Vector3(1.3f, 0.28f, 1f), new Vector3(1.3f, 0.28f, 1f), IntroEase.Linear, 0.82f, 1f);
            Cap(0, s55, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.72f);
            Cap(0, s55, NoTurn, new Vector3(-25f, 0f, 10f), IntroEase.OutBack, 0.72f, 0.8f); // C11: the hat leans to one side
            Cap(0, s55, new Vector3(-25f, 0f, 10f), new Vector3(-8f, 0f, 24f), IntroEase.InOut, 0.8f, 0.9f);
            Cap(0, s55, new Vector3(-8f, 0f, 24f), new Vector3(-14f, 0f, 24f), IntroEase.InOut, 0.9f, 1f);
            Hold(_puppet.transform, s55, seated, seatedEuler);
            CrossArms(0, s55, 0.1f, 0.3f, 0f, IntroEase.OutBack);
            Squash(_twig, s55, Vector3.zero, Vector3.zero, IntroEase.Linear); // C6.B: the twig is put away (it hid the arms) // C6.B: the arms fold across the chest on the "HMPF" snap
            Word(s55, "HMPF!", Plain, new Vector2(0.3f, 0.74f), 0.1f, 0.5f, 0.7f, -8f);
            Word(s55, "HEHE", Music, new Vector2(0.62f, 0.76f), 0.62f, 1f, 0.7f, 8f);
            // C11: no bead smile (it read as a necklace). The mischief is the narrowed glints sliding sideways, the beard puffing up and
            // rising (a soft puff in the beard's own material, scaled and lifted) and the hat leaning to one side, as a small take.
            var lensHalf = Mathf.Abs(_gnomeEyes[0].Find("Abiertos").GetChild(0).localPosition.x);
            var glintHome = _gnomeEyes[0].localPosition;
            var glintSide = glintHome + new Vector3(lensHalf * 0.45f, 0f, 0f);
            Slide(_gnomeEyes[0], s55, glintHome, glintSide, IntroEase.OutBack, 0.8f, 0.88f);
            Slide(_gnomeEyes[0], s55, glintSide, glintSide, IntroEase.Linear, 0.88f, 1f);
            Squash(_gnomes[0], s55, Vector3.one, new Vector3(0.96f, 1.05f, 0.96f), IntroEase.Out, 0.72f, 0.78f);
            Squash(_gnomes[0], s55, new Vector3(0.96f, 1.05f, 0.96f), Vector3.one, IntroEase.InOut, 0.78f, 0.9f);
            Material beardMaterial = null;
            foreach (var skin in _gnomes[0].GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skin.name == "Cube.010")
                    beardMaterial = skin.sharedMaterial;
            var beardPuff = Pivot(_gnomes[0], "BarbaInflada", glintHome + new Vector3(0f, -lensHalf * 1.75f, lensHalf * 0.3f));
            Prim(beardPuff, "Nube", PrimitiveType.Sphere, Vector3.zero, new Vector3(3.8f, 1.2f, 1.2f) * lensHalf, beardMaterial != null ? beardMaterial : Mat("BarbaInflada", "#E8EAF2"))
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Show(beardPuff.gameObject, s55, 0.72f, 1f);
            Squash(beardPuff, s55, new Vector3(0.9f, 0.8f, 0.9f), new Vector3(1.15f, 1.3f, 1.1f), IntroEase.OutBack, 0.72f, 0.84f);
            Squash(beardPuff, s55, new Vector3(1.15f, 1.3f, 1.1f), new Vector3(1.08f, 1.15f, 1.05f), IntroEase.InOut, 0.84f, 1f);
            var beardHome = beardPuff.localPosition;
            Slide(beardPuff, s55, beardHome, beardHome + new Vector3(0f, lensHalf * 0.2f, 0f), IntroEase.OutBack, 0.72f, 0.84f);
            Slide(beardPuff, s55, beardHome + new Vector3(0f, lensHalf * 0.2f, 0f), beardHome + new Vector3(0f, lensHalf * 0.2f, 0f), IntroEase.Linear, 0.84f, 1f);

            // Three hats in the grass in the foreground (the cheeky one, in the middle, faces us), the rabbit back with the map as
            // a cape (QA G5), sunset light, and before the iris closes the cheeky gnome paints a raccoon mask on with mud (G11).
            var hats = C(0f, -0.2f, -6.6f);
            var s56 = Shot("56", 3.0f, "GG final al atardecer, iris", "Tres gorros de gnomo asoman de la hierba en primer término; el conejo, con el mapa de capa; la caravana y el campamento al fondo. Cae el título y rebota. El gnomo pícaro se pinta un antifaz de barro y el iris se cierra sobre él.",
                "Fanfarria y un golpe final.", C(0.2f, 0.32f, -8.3f), C(-1.2f, 1.75f, 2f), 50f);
            for (var i = 0; i < _campProps.Count; i++)
                Squash(_campProps[i], s56, _campProps[i].localScale, _campProps[i].localScale, IntroEase.Linear); // C9.B: back after 54-55
            Gnome(0, s56, hats + new Vector3(-0.7f, 0f, 0.05f), FaceVan);
            // C4.B: the cheeky gnome much closer to the lens (he owns the frame), the rabbit a step back on the right, seen from
            // behind in three quarters so the map cape reads, and the title above everything.
            var cheeky = hats + new Vector3(-0.15f, 0.38f, -0.6f);
            Gnome(1, s56, cheeky, FaceCamera);
            Gnome(2, s56, hats + new Vector3(0.75f, 0f, 0.1f), FaceVan);
            // C2.A2 (extra): the iris closes to 0.12 round him (0.62-0.82), holds (0.82-0.94) while he looks at us and his goggles go
            // "ting", then snaps shut (0.94-1). The hat tip perks up on the ting.
            // C3.D: the iris now starts at 0.75, so the "ting" and the perked hat tip move into its hold (0.88-0.96).
            Glints(1, s56, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.89f);
            Glints(1, s56, Vector3.one, Vector3.one * 2.2f, IntroEase.Out, 0.89f, 0.92f);
            Glints(1, s56, Vector3.one * 2.2f, Vector3.one, IntroEase.InOut, 0.92f, 0.97f);
            Cap(1, s56, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.88f);
            Cap(1, s56, NoTurn, new Vector3(-18f, 0f, 0f), IntroEase.OutBack, 0.88f, 0.95f);
            Show(_raccoonMask.gameObject, s56, 0.45f, 1f);
            Squash(_raccoonMask, s56, new Vector3(0.1f, 1f, 1f), Vector3.one, IntroEase.OutBack, 0.45f, 0.58f);
            var caped = C(0.8f, 0f, -6.3f);
            Hold(_rabbit, s56, caped, Facing(caped, C(0.2f, 0f, -8.3f)) + new Vector3(0f, 140f, 0f));
            Show(_rabbitCape.gameObject, s56);
            // C13.B gag: the rabbit turns the map-cape upside down (0.3-0.4) and nods, satisfied, twice, like the old man in shot 8.
            Turn(_rabbitCape, s56, NoTurn, NoTurn, IntroEase.Linear, 0f, 0.3f);
            Turn(_rabbitCape, s56, NoTurn, new Vector3(0f, 0f, 180f), IntroEase.OutBack, 0.3f, 0.4f);
            var nodDown = new Vector3(1.04f, 0.9f, 1.04f);
            Squash(_rabbit, s56, Vector3.one, Vector3.one, IntroEase.Linear, 0f, 0.42f);
            Squash(_rabbit, s56, Vector3.one, nodDown, IntroEase.InOut, 0.42f, 0.47f);
            Squash(_rabbit, s56, nodDown, Vector3.one, IntroEase.InOut, 0.47f, 0.52f);
            Squash(_rabbit, s56, Vector3.one, nodDown, IntroEase.InOut, 0.52f, 0.57f);
            Squash(_rabbit, s56, nodDown, Vector3.one, IntroEase.InOut, 0.57f, 0.62f);
            Squash(_rabbitEyes, s56, Vector3.one, Vector3.one, IntroEase.Linear);
            Move(_sun.transform, s56, Vector3.zero, Vector3.zero, new Vector3(34f, -45f, 0f), new Vector3(14f, -62f, 0f), IntroEase.Out);
            Tint(s56, "#FF8A3D", 0.05f, 0.22f, 0f, 0.6f, IntroEase.Out);
            Hold(_puppet.transform, s56, seated, seatedEuler);
            Pose(_puppet, s56, PuppetPose.Sit);
            var title = Overlay(s56, IntroScreenKind.Title, 0.05f, 0.62f); // C7.B: gone before the close-up of the mask
            title.Kind = IntroScreenKind.Title;
            title.Text = "GnoMore Campers";
            title.Size = 1f;
            title.Tilt = -7f;
            title.Size = 0.6f; // C5.B: whole title inside the 10 % safe margin (centre at 0.74 of the height)
            title.Position = new Vector2(0.5f, 0.84f); // C7.B: top centre, over free sky
            // C7.B: before the iris the camera pushes in to a close-up of the muddy mask; the iris closes on the centre of that frame.
            var cheekyHead = cheeky + new Vector3(0f, 0.32f, 0f);
            CameraMove(s56, C(0.2f, 0.32f, -8.3f), cheekyHead, 24f, IntroEase.InOut, 0.5f, 0.74f);
            var irisAt = new Vector2(0.5f, 0.5f);
            foreach (var (a, b, radiusFrom, radiusTo, ease) in new[]
                     {
                         (0.75f, 0.88f, 1.3f, 0.12f, IntroEase.InOut),
                         (0.88f, 0.96f, 0.12f, 0.12f, IntroEase.Linear),
                         (0.96f, 1f, 0.12f, 0f, IntroEase.In),
                     })
            {
                var iris = Overlay(s56, IntroScreenKind.Iris, a, b, radiusFrom, radiusTo, ease, irisAt);
                iris.Text = string.Empty;
            }

            // C3.D: the rival animator's gags that add props (they need every cut to exist first).
            GagSignBends(s17);
            GagMapShadow(s21);
            GagSquirrelLands(s44, s23, s28, floor, faceDown);
            GagHatTips(unpack, Landing + new Vector3(0.35f, 0f, -2.0f));

            // ================= Sound: provisional pass with the project's own cues =================
            // Real sound per shot is on the slate; what the project lacks (waltz, record scratch, choir, engine loop) is
            // approximated or left silent. Music cuts follow the script: silence before the blow (35, 43), music back for the camp.
            const string calm = "Assets/_Project/Audio/Music/Music_Lobby.asset";
            const string epic = "Assets/_Project/Audio/Music/Music_Match.asset";
            Bed(_ambienceTrack, "Assets/_Project/Audio/Ambience/Amb_Day.asset", s1, 0f, s56, 1f, 0.55f, 0.8, 1.0);
            Bed(_musicTrack, calm, s1, 0f, s5, 1f, 0.5f, 1.0, 0.6);
            Bed(_musicTrack, calm, s28, 0f, s28, 0.9f, 0.9f, 0.4, 0.05);
            Bed(_musicTrack, calm, s31, 0f, s33, 1f, 0.45f, 0.5, 0.3);
            Bed(_musicTrack, epic, s34a, 0f, s34c, 1f, 0.8f, 0.05, 0.1);
            Bed(_musicTrack, epic, s40, 0f, s42, 1f, 0.35f, 0.3, 0.1);
            Bed(_musicTrack, calm, unpack[0], 0f, s49, 1f, 0.55f, 0.2, 0.3);
            Bed(_musicTrack, epic, s50, 0f, s50, 1f, 0.55f, 0.05, 0.2);
            Bed(_musicTrack, calm, s51, 0f, s52, 0.5f, 0.4f, 0.3, 0.2);

            // Act 1 — the road
            Sfx(s1, "Horn", 0.6f, 0.25f);
            Sfx(s6, "Eat", 0.1f, 0.7f);
            Sfx(s7, "Eat", 0f, 0.6f);
            Sfx(s9, "Horn", 0f, 0.8f);
            Sfx(s12, "KickHit", 0.5f, 0.9f);
            Sfx(s13, "Horn", 0f, 0.7f);
            Sfx(s14, "MissionStep", 0.1f, 0.7f);
            Sfx(s15, "BushSearch", 0f, 0.9f);
            Sfx(s16, "Swarm", 0.05f, 0.7f, 0.85f);
            Sfx(s17, "Horn", 0f, 1f);
            Sfx(s18, "Lose", 0.15f, 0.6f, 1.2f);
            Sfx(s20, "Horn", 0.1f, 1f);
            Sfx(s20, "StrainCamper", 0.2f, 0.6f);
            Sfx(s20b, "BushHide", 0.15f, 0.8f);
            Sfx(s22, "BushHide", 0.15f, 1f);
            SfxPitched(s22, "BushSearch", 0.55f, 5, 0.9f);
            // Act 2 — the bend and the flight
            Sfx(s23, "BalloonPop", 0.45f, 0.5f);
            Sfx(s25, "BalloonPop", 0.5f, 1f);
            Sfx(s25, "KickHit", 0.5f, 0.6f);
            Sfx(s26, "LockedTick", 0.4f, 1f);
            Sfx(s27, "StrainCamper", 0.3f, 0.8f);
            Sfx(s28, "KickSwing", 0.9f, 1f);
            Sfx(s29a, "BushSearch", 0.1f, 0.9f);
            Sfx(s29b, "Swarm", 0f, 0.8f, 0.5f);
            Sfx(s29c, "BalloonPop", 0.25f, 0.9f);
            Sfx(s30, "KickSwing", 0f, 0.7f);
            // Act 3 — the gnomes expect a monster
            Sfx(s32, "Horn", 0.3f, 0.2f);
            Sfx(s33, "UiClick", 0.4f, 0.8f);
            Sfx(s34a, "Match", 0.1f, 0.9f);
            Sfx(s34b, "CeramicClink", 0.5f, 0.9f);
            Sfx(s34c, "GnomePing", 0.5f, 0.9f);
            Sfx(s36, "Watched", 0f, 0.9f);
            Sfx(s37, "StatueBoom", 0.1f, 1f);
            Sfx(s37, "LandCamper", 0.1f, 1f);
            Sfx(s37, "UiClick", 0.6f, 0.8f);
            Sfx(s39, "ImpactBucket", 0.35f, 1f);
            Sfx(s41, "UiClick", 0.05f, 0.8f);
            Sfx(s41, "UiClick", 0.2f, 0.8f);
            Sfx(s41, "UiClick", 0.35f, 0.8f);
            Sfx(s41, "CageOpen", 0.45f, 0.9f);
            Sfx(s44, "LogDrop", 0.45f, 1f);
            SfxPitched(s44, "UiClick", 0.7f, 7, 0.9f);
            // Act 4 — the city camp
            Sfx(s47, "LockedTick", 0.35f, 0.8f);
            Sfx(s47, "LockedTick", 0.65f, 0.8f);
            for (var i = 0; i < unpack.Length; i++)
                if (unpack[i] != null)
                {
                    // C3.D gag 4: the rule of three broken in sound too: each POP 3 semitones above the last, then the tent's low FUMP.
                    if (i < 4)
                        SfxPitched(unpack[i], "BalloonPop", 0.05f, i * 3, 0.8f);
                    else
                        SfxPitched(unpack[i], "StatueBoom", 0.35f, -5, 1f);
                }
            Sfx(s49, "MissionStep", 0.3f, 0.8f);
            // Act 5 — the punchline
            Sfx(s52, "PhotoShutter", 0.1f, 1f);
            Sfx(s53, "Watched", 0.45f, 0.9f);
            Sfx(s54, "StrainCamper", 0.15f, 0.9f);
            Sfx(s55, "GnomePing", 0.6f, 0.6f);
            Sfx(s56, "Win", 0.05f, 0.9f, 3f);
            Sfx(s56, "GnomePing", 0.89f, 0.9f);
            Sfx(s56, "StatueBoom", 0.98f, 0.5f);

            // Lens glints: the awake two all along; the sleeper's lenses are dull until 38 (0.25), flash on one lens (0.25-0.4), then
            // both glint.
            EyesFrom(0, Look.Open, s31, 0f, s56, 1f);
            EyesFrom(2, Look.Open, s31, 0f, s56, 1f);
            EyesFrom(1, Look.Shut, s31, 0f, s38, 0.2f);
            EyesFrom(1, Look.Wink, s38, 0.2f, s38, 0.62f);
            EyesFrom(1, Look.Open, s38, 0.62f, s56, 1f);
            if (_bump != null)
                ShowFrom(_bump.gameObject, s39, 0.5f, s56.End);

            // Props that stay once they appear: the camp from its jump cut on, the LEDs from shot 49, smoke over the landing.
            for (var i = 0; i < unpack.Length; i++)
                if (unpack[i] != null)
                    ShowFrom(_campProps[i].gameObject, unpack[i], 0f, s56.End);
            if (unpack.Length > 0 && unpack[0] != null)
            {
                if (_awningPart != null)
                    ShowFrom(_awningPart.gameObject, unpack[0], 0f, s56.End);
                if (_awningPoles != null)
                    ShowFrom(_awningPoles.gameObject, unpack[0], 0.3f, s56.End);
            }
            // The staircase (and the hook-up cable) unfold when he opens the door, never while driving.
            if (_stairs != null)
                ShowFrom(_stairs.gameObject, s42, 0f, s56.End); // C12.A: not in 41, where its steel stringer stood in frame like a pole
            ShowFrom(_leds.gameObject, s49, 0.3f, s56.End);
            ShowFrom(_twig.gameObject, s34a, 0f, s56.End);
            ShowFrom(_acorn.gameObject, s34b, 0f, s56.End);
            ShowFrom(_flowerHelmet.gameObject, s34c, 0.25f, s56.End);
            ShowFrom(_flowerSpear.gameObject, s34c, 0.55f, s56.End);
            ApplyClaroHides(); // C10.B
        }
    }
}
