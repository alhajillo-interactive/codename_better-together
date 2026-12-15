using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>
    /// Builds the final camper's animation set the way the gnome's was built (GnomeCoopAnimations): a real motion underneath,
    /// cartoon timing and poses on top. Every state starts from one of the Mixamo clips in CampistaAnimations/Mixamo, cut to the
    /// part that matters and re-timed with cartoon keys (fast snaps, holds, steps); then pose layers push it further (offsets on
    /// the humanoid muscles, poses blended in with a weight, or a blend toward another clip so a state ends exactly where the
    /// next one starts). States with no source (dash, skid, fidget, aim, photo) are hand-keyed poses over the Mixamo idle.
    /// Every number that shapes a clip lives in the tables of this file: tweak one, run the menu item again and the clips, mask
    /// and controller are rewritten in place (GUIDs are kept, so prefabs keep their references).
    /// Muscle values follow Unity's humanoid muscle space (-1..1). Key times are normalized (0..1); base keys map them to
    /// seconds of the source clip.
    /// </summary>
    public static partial class CampistaFinalAnimationBuilder
    {
        [MenuItem("GnoMore/V2/Campista/Generar animaciones del campista final")]
        public static void Build()
        {
            GroundSpeeds.Clear();
            if (!AssetDatabase.IsValidFolder(OutputFolder.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/_Project/Models/V2/CampistaFinal", "Animaciones");

            // ---- Locomotion: the Mixamo cycles, pushed (amplify = how much the motion grows around its average pose).
            // Idle: the first half of the 12 s Mixamo idle (it starts and ends in the same pose), with a bigger belly breath.
            // The body's sway stays in the pose (Stand): as root motion it was thrown away and slid both feet. The legs keep
            // the source's weight shift (LegAmplify 1): amplified, it walked the feet 6 cm around in place.
            var idleSpan = Span("reposo", 0f, 6.5f, 1.5f);
            idleSpan.LegAmplify = 1f;
            var cIdle = Write("Campista_Idle", GroundFeet(Stand(Resample(idleSpan, 6.5f, true, add: new Dictionary<string, K[]>
            {
                ["Chest Front-Back"] = Loop(0f, 0.12f, 0f, 3),
                ["Head Nod Down-Up"] = Loop(0f, 0.08f, 0.15f, 3),
                ["Spine Left-Right"] = Loop(0f, 0.05f, 0f, 1),
                // Arms let down from the Mixamo "tray": the silhouette keeps its arms at a distance.
                ["Left Arm Down-Up"] = Constant(-0.3f), ["Right Arm Down-Up"] = Constant(-0.3f),
                ["Left Forearm Stretch"] = Constant(0.3f), ["Right Forearm Stretch"] = Constant(0.3f),
            }))));
            _groundIdle = cIdle;
            // Old man in a hurry: the Mixamo walk already hunches; push it, chin out, and a late head bob.
            // Two Mixamo cycles in one clip (4 steps, like the drunk run): the locomotion tree blends walk and run foot for
            // foot (see WalkCycleOffset). Same motion and cadence as one cycle.
            var walk = Crouch(Loop(0.08f, 0.06f, 0f, 4)); // a soft knee bob on every step
            walk["Spine Front-Back"] = Constant(0.1f);
            walk["Head Nod Down-Up"] = Loop(-0.1f, 0.12f, 0.35f, 4); // late, after the step (overlap)
            walk["Spine Left-Right"] = Loop(0f, 0.08f, 0.25f, 2);   // hip sway
            // Arms let down: the swing is already in the Mixamo base, only the "tray" pose is removed.
            walk["Left Arm Down-Up"] = walk["Right Arm Down-Up"] = Constant(-0.3f);
            walk["Left Forearm Stretch"] = walk["Right Forearm Stretch"] = Constant(0.3f);
            // LiftSwing: the short legs dragged the toes through each swing (1.6 cm); a knee bend over the swing clears it.
            // Stride: the body's surge and sway go into the pose so the stance foot travels back at one steady speed.
            var cWalk = Write("Campista_Caminar", Stride(LiftSwing(GroundFeet(InPlace(Resample(
                Warp("andar", 1.3f, k(0, 0f), snap(0.5f, 1.2667f), step(0.5001f, 0f), snap(1, 1.2667f)), 2.3f, true, add: walk)))), "Campista_Caminar"));
            // The drunk run reads as a panicked old man: faster, chest thrown ahead.
            // Face up (the glasses lead, the cap no longer hides them), hips twisting, arms flapping up and down out of phase
            // with the panic hands spread.
            var run = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = Constant(0.35f),
                ["Head Nod Down-Up"] = Constant(0.15f),
                ["Spine Twist Left-Right"] = Loop(0f, 0.2f, 0f, 2),
                ["Left Arm Down-Up"] = Loop(0.25f, 0.25f, 0f, 4),
                ["Right Arm Down-Up"] = Loop(0.25f, 0.25f, 0.5f, 4),
            };
            Spread(run, "Left");
            Spread(run, "Right");
            var cRun = Write("Campista_Correr", Stride(Resample(Span("correr_borracho", 0f, 1.8333f, 1.25f), 1.35f, true, add: run), "Campista_Correr", allowLift: true));
            // Jog: the walk and the run mixed half and half (what the locomotion tree shows at Movement 0.75), grounded. Between
            // two grounded cycles the tree's own mix lets the feet dip into the floor; with this halfway clip each blend spans
            // half the difference, and the dip goes with it.
            // It is also the normal walking speed now (Movement 0.5, see the locomotion tree), so it is grounded exactly: one
            // foot always on the floor, no float in the air (lift-only grounding kept the run's flight and looked hovering).
            // On top of the mix: longer strides (amplify), a shorter cycle, a bounce on every contact, chest ahead, chin out a
            // beat late, elbows bent at 90 degrees pumping against the legs, fists. LocomotionCadence's jog speed is measured
            // on this clip (MeasureFootSpeed).
            var jogMix = Mix(cWalk, cRun, 0.5f);
            var jog = Crouch(Loop(0.12f, 0.12f, 0f, 4));
            jog["Spine Front-Back"] = Constant(0.25f);
            jog["Spine Twist Left-Right"] = Loop(0f, 0.15f, 0f, 2);
            jog["Head Nod Down-Up"] = Loop(0.1f, 0.12f, 0.3f, 4);
            jog["Left Arm Front-Back"] = Loop(0f, 0.45f, 0.5f, 2);
            jog["Right Arm Front-Back"] = Loop(0f, 0.45f, 0f, 2);
            jog["Left Forearm Stretch"] = jog["Right Forearm Stretch"] = Constant(-0.45f);
            Fist(jog, "Left", Constant(-0.6f));
            Fist(jog, "Right", Constant(-0.6f));
            var cJog = Write("Campista_Trote", Stride(Resample(new Base { Clip = jogMix, Amplify = 1.25f, Time = new[] { k(0, 0), snap(1, jogMix.length) } },
                1.45f, true, add: jog), "Campista_Trote"));

            // ---- Airborne. The game launches the body on the press: the Mixamo crouch is skipped, the body height is flat
            // (the CharacterController does the jump) and the legs tuck under it. GroundMesh lifts the frames whose pointed
            // toes would reach below the take-off ground (the blend from the ground pose would push them into it).
            var cJump = Write("Campista_Salto", GroundMesh(FlatRoot(Resample(Warp("salto", 1.2f, k(0, 0.72f), snap(0.3f, 0.92f), k(0.6f, 1.05f), k(1, 1.1f)), 0.45f, false,
                add: new Dictionary<string, K[]>
                {
                    // Stretch on the way up: arms thrown up and held there (the silhouette of the stretch), toes pointed; then
                    // a tuck. The arms' snap lands after the take-off blend (Reaction) so the blend doesn't soften it, and the
                    // toes point once the feet have left the ground (they start flat, as on the ground).
                    ["Left Arm Down-Up"] = new[] { k(0, 0.4f), snap(0.2f, 0.6f), k(0.5f, 0.6f), k(1, 0.15f) },
                    ["Right Arm Down-Up"] = new[] { k(0, 0.4f), snap(0.2f, 0.6f), k(0.5f, 0.6f), k(1, 0.15f) },
                    ["Left Foot Up-Down"] = new[] { k(0, 0f), k(0.2f, -0.4f), k(0.5f, -0.4f), k(1, 0f) },
                    ["Right Foot Up-Down"] = new[] { k(0, 0f), k(0.2f, -0.4f), k(0.5f, -0.4f), k(1, 0f) },
                    ["Left Upper Leg Front-Back"] = new[] { k(0, 0f), k(0.5f, 0f), k(1, 0.35f) },
                    ["Right Upper Leg Front-Back"] = new[] { k(0, 0f), k(0.5f, 0f), k(1, 0.25f) },
                    ["Left Lower Leg Stretch"] = new[] { k(0, 0f), k(0.5f, 0f), k(1, -0.5f) },
                    ["Right Lower Leg Stretch"] = new[] { k(0, 0f), k(0.5f, 0f), k(1, -0.4f) },
                }))));
            // Falling: the Mixamo flail, bigger, both arms up in a Y waving out of phase, legs pedalling, face up so the gnomes
            // below see the glasses (one cycle per loop: faster reads as noise).
            var cFall = Write("Campista_Caida", GroundFeet(FlatRoot(Resample(Span("caida", 0f, 0.7f, 1.45f), 0.7f, true, add: new Dictionary<string, K[]>
            {
                ["Head Nod Down-Up"] = Constant(0.2f),
                ["Left Arm Down-Up"] = Loop(0.45f, 0.1f, 0f, 1),
                ["Right Arm Down-Up"] = Loop(0.45f, 0.1f, 0.5f, 1),
                ["Left Upper Leg Front-Back"] = Loop(0.1f, 0.3f, 0f, 1),
                ["Right Upper Leg Front-Back"] = Loop(0.1f, 0.3f, 0.5f, 1),
                ["Spine Front-Back"] = Constant(-0.15f),
            })), allowLift: true));
            // Landing from the first contact (legs reaching for the ground, hips at the fall's height, so the fall hands over
            // without a drop): knees give hard and hold (the weight), then spring back to the idle.
            var cLand = Write("Campista_Aterrizaje", GroundMesh(GroundFeet(Stand(Resample(Warp("aterrizaje", 1.15f, k(0, 0.3f), k(0.2f, 0.48f), k(0.4f, 0.56f), k(1, 1.0667f)), 0.55f, false,
                add: Land(),
                toward: Span("reposo", 0f, 0f), towardWeight: new[] { k(0, 0), k(0.6f, 0), k(1, 1) })))));

            // ---- Ground reactions fired by CamperAnimationCues: hand-keyed poses over the Mixamo idle.
            var idleBase = Span("reposo", 0f, 1.2f);
            var cDash = Write("Campista_Arranque", GroundMesh(GroundFeet(Stand(Resample(idleBase, 0.42f, false, add: DashLegs(), pose: DashPose())))));
            var cSkid = Write("Campista_Derrape", GroundMesh(GroundFeet(Stand(Resample(idleBase, 0.55f, false, add: SkidLegs(), pose: SkidPose())))));
            var cFidget = Write("Campista_Impaciencia", GroundMesh(GroundFeet(Stand(Resample(Span("reposo", 0f, 2.8f), 2.8f, false, pose: FidgetPose())))));
            // Gag: the Mixamo stumble with its somersault, crash held a beat, then he scrambles up into the idle.
            var cTrip = Write("Campista_Tropezon", GroundMesh(Resample(
                Warp("tropezon", 1.1f, k(0, 0.2f), k(0.12f, 0.5f), snap(0.3f, 1.3f), k(0.45f, 1.75f), k(0.62f, 1.75f), k(0.82f, 3.3f), k(1, 3.7f)), 2.3f, false,
                add: new Dictionary<string, K[]>
                {
                    // Dazed on the ground: the head wobbles while he lies there.
                    ["Head Turn Left-Right"] = Tremble(0.45f, 0.62f, 0.25f, 0f),
                },
                toward: Span("reposo", 0f, 0f), towardWeight: new[] { k(0, 0), k(0.8f, 0), k(1, 1) })));
            // Kick (the existing kick clip): the wind-up is held longer, then the strike snaps through.
            var kick = Source("campista_kick.fbx");
            var kickLength = kick.length;
            // The game hits on the click, so the strike lands fast (0.12 s, CamperKick's anticipation) and the extreme pose is
            // what holds: leg up, body thrown back, arms out, wobbling on one foot; then he settles. PlayerMovement keeps him
            // planted through it (_kickSlowTime).
            var cKick = Write("Campista_Patada", GroundMesh(GroundFeet(Stand(Resample(new Base
            {
                Clip = kick, Amplify = 1.45f,
                Time = new[] { k(0, 0.3f * kickLength), snap(0.08f, 0.42f * kickLength), snap(0.13f, 0.62f * kickLength), k(0.5f, 0.66f * kickLength), k(1, kickLength) },
            }, kickLength * 0.95f, false,
                // The step back to the stance happens in the clip, as a lifted step of the back foot: blended in the exit it
                // dragged that foot 30 cm along the ground.
                add: new Dictionary<string, K[]>
                {
                    ["Left Upper Leg Front-Back"] = new[] { k(0, 0), snap(0.13f, 0.35f), k(0.45f, 0.3f), k(0.6f, 0), k(1, 0) },
                    // The source's thigh twist saturates (-0.9) while the leg is up: the knee turned under the hip-ankle line
                    // (a knee bent backwards, 10-14 cm). Untwisted while the leg is up, the knee points up and forward.
                    ["Left Upper Leg Twist In-Out"] = new[] { k(0, 0), k(0.06f, 0), snap(0.13f, 0.9f), k(0.5f, 0.9f), k(0.65f, 0), k(1, 0) },
                    ["Spine Front-Back"] = new[] { k(0, 0), snap(0.08f, 0.25f), snap(0.13f, -0.35f), k(0.45f, -0.3f), k(0.6f, 0.1f), k(1, 0) },
                    ["Head Nod Down-Up"] = new[] { k(0, 0), snap(0.08f, -0.2f), snap(0.15f, 0.3f), k(0.45f, 0.25f), k(0.65f, -0.1f), k(1, 0) },
                    ["Left Arm Down-Up"] = new[] { k(0, 0), snap(0.13f, 0.45f), k(0.45f, 0.4f), k(0.65f, 0), k(1, 0) },
                    ["Right Arm Down-Up"] = new[] { k(0, 0), snap(0.13f, 0.45f), k(0.45f, 0.4f), k(0.65f, 0), k(1, 0) },
                    ["Spine Left-Right"] = Tremble(0.2f, 0.45f, 0.06f, 0f),
                    ["Right Upper Leg Front-Back"] = new[] { k(0, 0), k(0.65f, 0), k(0.75f, 0.25f), k(0.85f, 0), k(1, 0) },
                    ["Right Lower Leg Stretch"] = new[] { k(0, 0), k(0.65f, 0), k(0.75f, -0.45f), k(0.85f, 0), k(1, 0) },
                },
                toward: Span("reposo", 0f, 0f), towardWeight: new[] { k(0, 0), k(0.65f, 0), k(0.9f, 1), k(1, 1) },
                towardFilter: muscle => muscle.Contains("Leg") || muscle.Contains("Foot") || muscle.Contains("Toes"))))),
                // The clip is placed so its support (right) foot starts where the idle's stands: the 0.05 s entry blend
                // popped that foot 7-8 cm in one frame (QA no-IK, phase 5). The strike (the left leg) keeps its timing.
                startOnIdleFoot: 1);

            // ---- Lift: the Mixamo squat to grab something off the floor (fast down, strain), then the same squat played
            // backwards as an explosive stand-up, ending in the carry clip's arms (so the hand-off to Cargando doesn't pop).
            var cLift = Write("Campista_AlzarGnomo", GroundMesh(GroundFeet(Stand(Resample(
                Warp("alzar", 1.15f, k(0, 0.5f), snap(0.15f, 1.6f), k(0.55f, 2.4f), snap(0.66f, 0.9f), k(1, 0.5f)), 1.3f, false,
                add: LiftOverlay(), pose: GripHands(),
                toward: Span("cargar", 0f, 0f), towardWeight: new[] { k(0, 0), k(0.55f, 0), snap(0.68f, 1), k(1, 1) }, towardFilter: IsUpperBody)))), endOnIdleFeet: true);
            // Carry: the Mixamo carry (body leaning back, arms out front), with a rubbery out-of-phase wobble. The hands are
            // placed on the load at runtime by CamperIK.
            // One heavy sag per cycle: the load drops, he holds it there, then hauls it back up with a jerk.
            var carry = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = new[] { k(0, -0.15f), snap(0.08f, 0.3f), k(0.2f, 0.3f), snap(0.3f, -0.3f), k(0.45f, -0.2f), k(1, -0.15f) },
                ["Spine Left-Right"] = Loop(0f, 0.35f, 0.25f, 1),
                ["Chest Left-Right"] = Loop(0f, 0.18f, 0.45f, 1),
                ["Head Nod Down-Up"] = new[] { k(0, 0.05f), snap(0.08f, -0.35f), k(0.2f, -0.35f), snap(0.3f, 0.25f), k(1, 0.05f) },
                ["Left Arm Down-Up"] = new[] { k(0, 0), snap(0.08f, -0.2f), k(0.2f, -0.2f), snap(0.3f, 0.1f), k(1, 0) },
                ["Right Arm Down-Up"] = new[] { k(0, 0), snap(0.08f, -0.2f), k(0.2f, -0.2f), snap(0.3f, 0.1f), k(1, 0) },
            };
            // The hands are an absolute grip pose (GripHands), not an offset on Mixamo's fanned-out fingers.
            var cCarry = Write("Campista_Cargar", GroundFeet(Stand(Resample(Span("cargar", 0f, 3f, 1.2f), 1.2f, true, add: carry, pose: GripHands()))));
            // Interact: the Mixamo reach, cocked back first (anticipation), a two-frame jab past the target, hold, recoil.
            // The elbow goes up and back in the wind-up (not down: that read as scratching), then an accusing index finger jabs
            // three impatient times.
            var interact = new Dictionary<string, K[]>
            {
                ["Right Arm Down-Up"] = new[] { k(0, 0), k(0.22f, 0.4f), k(0.3f, 0.4f), snap(0.36f, 0.15f), k(1, 0) },
                ["Right Forearm Stretch"] = new[] { k(0, 0), k(0.22f, -0.8f), k(0.3f, -0.8f), snap(0.36f, 0.8f), k(0.75f, 0.6f), k(1, 0) },
                ["Right Arm Front-Back"] = new[] { k(0, 0), k(0.22f, -0.2f), k(0.3f, -0.2f), snap(0.36f, 0.35f), k(0.42f, 0.2f), snap(0.46f, 0.35f), k(0.52f, 0.2f), snap(0.56f, 0.35f), k(0.75f, 0.1f), k(1, 0) },
                ["Right Shoulder Down-Up"] = new[] { k(0, 0), k(0.3f, 0.4f), snap(0.36f, -0.2f), k(1, 0) },
                ["Spine Twist Left-Right"] = new[] { k(0, 0), k(0.3f, -0.4f), snap(0.36f, 0.3f), k(0.6f, 0.15f), k(1, 0) },
                ["Spine Front-Back"] = new[] { k(0, 0), k(0.3f, -0.15f), snap(0.36f, 0.3f), k(0.6f, 0.2f), k(1, 0) },
                ["Head Nod Down-Up"] = new[] { k(0, 0), k(0.3f, -0.15f), snap(0.38f, 0.25f), k(1, 0) },
            };
            Fist(interact, "Right", new[] { k(0, 0), k(0.3f, -0.8f), snap(0.36f, -1f), k(0.75f, -1f), k(1, 0) });
            var index = new[] { k(0, 0), k(0.3f, -0.8f), snap(0.36f, 1f), k(0.75f, 1f), k(1, 0) };
            foreach (var joint in new[] { "1", "2", "3" })
                interact["RightHand.Index." + joint + " Stretched"] = index;
            var cInteract = Write("Campista_Interactuar", GroundFeet(Stand(Resample(
                Warp("interactuar", 1.2f, k(0, 0.5f), k(0.3f, 0.7f), snap(0.38f, 1.05f), k(0.62f, 1.9f), k(1, 2.6f)), 0.75f, false,
                add: interact))));
            // Camera: hand-keyed over the idle (no Mixamo source). The head and chest are turned toward the aim at runtime.
            var cAim = Write("Campista_ApuntarCamara", GroundFeet(Stand(Resample(Span("reposo", 0f, 1.4f), 1.4f, true, pose: AimPose()))));
            var cPhoto = Write("Campista_SacarFoto", GroundMesh(GroundFeet(Stand(Resample(Span("reposo", 0f, 0.55f), 0.55f, false, pose: PhotoPose())))));

            // ---- Getting up after the ragdoll (CamperRagdoll picks one by the way the body lies). The Mixamo get-ups end in a
            // boxing guard: they are cut before it and blended into the idle, so the state hands over without a pop.
            // The camper is thicker than the Mixamo dummy: GroundMesh lifts every frame that would sink into the floor.
            var cUpBack = Write("Campista_LevantarseEspalda", GroundMesh(Resample(
                Warp("levantarse_espalda", 1.1f, k(0, 2.3f), k(0.12f, 2.9f), k(0.22f, 2.4f), snap(0.55f, 4.7f), k(0.8f, 5.5f), k(1, 5.8f)), 1.4f, false,
                add: new Dictionary<string, K[]> { ["Head Turn Left-Right"] = Tremble(0.02f, 0.15f, 0.3f, 0f) },
                toward: Span("reposo", 0f, 0f), towardWeight: new[] { k(0, 0), k(0.62f, 0), k(1, 1) })));
            var cUpFront = Write("Campista_LevantarseBarriga", GroundMesh(Resample(
                Warp("levantarse_barriga", 1.1f, k(0, 1.3f), k(0.12f, 2.6f), k(0.22f, 1.8f), snap(0.6f, 4.6f), k(0.82f, 5.4f), k(1, 5.8f)), 1.4f, false,
                add: new Dictionary<string, K[]> { ["Head Turn Left-Right"] = Tremble(0.02f, 0.15f, 0.3f, 0f) },
                toward: Span("reposo", 0f, 0f), towardWeight: new[] { k(0, 0), k(0.62f, 0), k(1, 1) })));

            var mask = UpperBodyMask();
            BuildController(new Clips
            {
                Idle = cIdle, Walk = cWalk, Jog = cJog, Run = cRun, Jump = cJump, Fall = cFall, Land = cLand, Kick = cKick, Lift = cLift,
                Carry = cCarry, Interact = cInteract, Aim = cAim, Photo = cPhoto, Dash = cDash, Skid = cSkid, Fidget = cFidget,
                Trip = cTrip, GetUpBack = cUpBack, GetUpFront = cUpFront,
            }, mask);
            EnsureRuntimeComponents();
            AssetDatabase.SaveAssets();
            foreach (var pair in GroundSpeeds)
                Debug.Log($"[CampistaFinal] {pair.Key}: velocidad natural (pie de apoyo) {pair.Value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)} m/s");
            Debug.Log("[CampistaFinal] Animaciones y controlador generados en " + OutputFolder);
        }

        // ---------------------------------------------------------------- pose tables

        // Lift on top of the Mixamo squat: grabbing low, a trembling strain, then the body thrown back past upright (overshoot).
        private static Dictionary<string, K[]> LiftOverlay()
        {
            var p = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = new[] { k(0, 0), k(0.22f, 0.2f), k(0.5f, 0.15f), snap(0.68f, -0.8f), k(0.8f, -0.8f), k(0.9f, -0.15f), k(1, -0.1f) },
                ["Chest Front-Back"] = new[] { k(0, 0), k(0.5f, 0.1f), snap(0.68f, -0.45f), k(0.76f, -0.45f), k(0.9f, -0.1f), k(1, -0.05f) },
                ["Head Nod Down-Up"] = new[] { k(0, 0), k(0.22f, 0.2f), k(0.5f, -0.25f), snap(0.7f, -0.45f), k(1, 0.05f) },
                ["Spine Left-Right"] = Tremble(0.2f, 0.55f, 0.15f, 0f),
                ["Head Turn Left-Right"] = Tremble(0.2f, 0.55f, 0.08f, 0f),
                // The hands grab at gnome height, not through the floor (the Mixamo squat reaches the ground).
                ["Left Arm Down-Up"] = new[] { k(0, 0), k(0.2f, 0.25f), k(0.5f, 0.3f), k(0.62f, 0.5f), k(0.75f, 0.25f), k(1, 0) },
                ["Right Arm Down-Up"] = new[] { k(0, 0), k(0.2f, 0.25f), k(0.5f, 0.3f), k(0.62f, 0.5f), k(0.75f, 0.25f), k(1, 0) },
                ["Left Forearm Stretch"] = new[] { k(0, 0), k(0.2f, -0.25f), k(0.75f, -0.25f), k(1, 0) },
                ["Right Forearm Stretch"] = new[] { k(0, 0), k(0.2f, -0.25f), k(0.75f, -0.25f), k(1, 0) },
            };
            return p;
        }

        // Both hands shaped to hold a load by its sides (CamperIK lays the palms on them and lifts any finger that sinks into
        // the face): fingers together (no spread), curling a little more at each joint so they press on the face and wrap its
        // edge, the thumb along the top. Absolute muscle values (positive curls this rig's fingers), so the Mixamo source's
        // fanned-out fingers are replaced, not offset.
        private static Dictionary<string, K[]> GripHands()
        {
            var p = new Dictionary<string, K[]>();
            foreach (var side in new[] { "Left", "Right" })
            {
                foreach (var finger in Fingers)
                {
                    p[side + "Hand." + finger + ".1 Stretched"] = Constant(0.1f);
                    p[side + "Hand." + finger + ".2 Stretched"] = Constant(0.2f);
                    p[side + "Hand." + finger + ".3 Stretched"] = Constant(0.3f);
                    p[side + "Hand." + finger + ".Spread"] = Constant(0f);
                }

                p[side + "Hand.Thumb.1 Stretched"] = Constant(0.2f);
                p[side + "Hand.Thumb.Spread"] = Constant(0.3f);
                p[side + "Hand.Thumb.2 Stretched"] = Constant(0f);
                p[side + "Hand.Thumb.3 Stretched"] = Constant(-0.1f);
            }

            return p;
        }

        // Landing: the knees give and hold; the arms keep flying up a beat (drag) instead of slapping the floor.
        private static Dictionary<string, K[]> Land()
        {
            var p = Crouch(new[] { k(0, 0f), k(0.2f, 0.7f), k(0.4f, 0.6f), k(0.7f, -0.1f), k(1, 0) });
            p["Left Arm Down-Up"] = p["Right Arm Down-Up"] = new[] { k(0, 0.3f), snap(0.2f, 0.55f), k(0.4f, 0.35f), k(0.7f, 0f), k(1, 0) };
            p["Left Forearm Stretch"] = p["Right Forearm Stretch"] = new[] { k(0, 0f), k(0.2f, -0.3f), k(0.5f, -0.2f), k(1, 0) };
            return p;
        }

        private static Dictionary<string, K[]> AimPose()
        {
            // Both hands bring the camera to the face; elbows out like wings, breathing wobble.
            var p = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = Loop(0.3f, 0.03f, 0f),
                ["Chest Front-Back"] = Loop(0.1f, 0.03f, 0.2f),
                ["Head Nod Down-Up"] = Constant(-0.15f), // nose in the viewfinder
                ["Spine Left-Right"] = Loop(0f, 0.06f, 0f, 1),
            };
            AddArms(p, Loop(0.55f, 0.04f, 0.1f), Loop(0.45f, 0.02f, 0f), Loop(-0.95f, 0.03f, 0.2f));
            // The right hand grips the camera with the index on the shutter, the left cradles it.
            Fist(p, "Right", Constant(-0.75f));
            foreach (var joint in new[] { "1", "2", "3" })
                p["RightHand.Index." + joint + " Stretched"] = Constant(-0.15f);
            Fist(p, "Left", Constant(-0.45f));
            p["Left Hand Down-Up"] = Loop(0.3f, 0.02f, 0f);
            p["Right Hand Down-Up"] = Loop(0.3f, 0.02f, 0f);
            p["Left Arm Twist In-Out"] = Loop(-0.3f, 0f, 0f);
            p["Right Arm Twist In-Out"] = Loop(-0.3f, 0f, 0f);
            return p;
        }

        private static Dictionary<string, K[]> PhotoPose()
        {
            // The shutter kicks like a gun: the upper body jolts back in one frame (step), holds, then overshoots forward. The
            // step comes after the snap blend that brings the camera up (55 ms > Snap), so the blend never softens it.
            var p = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = new[] { k(0, 0.15f), step(0.1f, -0.5f), k(0.22f, -0.5f), k(0.45f, 0.35f), k(0.65f, 0.1f), k(1, 0.15f) },
                ["Chest Front-Back"] = new[] { k(0, 0.1f), step(0.1f, -0.45f), k(0.22f, -0.45f), k(0.45f, 0.3f), k(0.65f, 0.05f), k(1, 0.1f) },
                ["Head Nod Down-Up"] = new[] { k(0, 0.05f), step(0.1f, -0.5f), k(0.3f, -0.5f), k(0.5f, 0.3f), k(0.7f, 0f), k(1, 0.05f) },
            };
            AddArms(p, new[] { k(0, 0.55f), step(0.1f, 0.65f), k(0.22f, 0.65f), k(0.45f, 0.2f), k(0.7f, 0.5f), k(1, 0.55f) },
                new[] { k(0, 0.45f), step(0.1f, 0.1f), k(0.22f, 0.1f), k(0.45f, 0.6f), k(1, 0.45f) },
                new[] { k(0, -0.95f), step(0.1f, -0.3f), k(0.22f, -0.3f), k(0.45f, -1f), k(1, -0.95f) });
            p["Left Hand Down-Up"] = new[] { k(0, 0.3f), step(0.1f, -0.4f), k(0.22f, -0.4f), k(0.45f, 0.4f), k(1, 0.3f) };
            p["Right Hand Down-Up"] = new[] { k(0, 0.3f), step(0.1f, -0.4f), k(0.22f, -0.4f), k(0.45f, 0.4f), k(1, 0.3f) };
            p["Left Arm Twist In-Out"] = new[] { k(0, -0.3f), k(1, -0.3f) };
            p["Right Arm Twist In-Out"] = new[] { k(0, -0.3f), k(1, -0.3f) };
            // Same grip as the aim; the index presses the shutter just before the recoil.
            Fist(p, "Right", Constant(-0.75f));
            var shutter = new[] { k(0, -0.15f), snap(0.06f, -0.85f), k(0.4f, -0.85f), k(0.55f, -0.15f), k(1, -0.15f) };
            foreach (var joint in new[] { "1", "2", "3" })
                p["RightHand.Index." + joint + " Stretched"] = shutter;
            Fist(p, "Left", Constant(-0.45f));
            return p;
        }

        private static Dictionary<string, K[]> DashPose()
        {
            // Coils back and holds a beat (anticipation), then snaps forward with the arms pumping.
            var p = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = new[] { k(0, 0), k(0.3f, -0.4f), k(0.42f, -0.4f), snap(0.55f, 0.85f), k(1, 0.4f) },
                ["Chest Front-Back"] = new[] { k(0, 0), k(0.3f, -0.35f), k(0.42f, -0.35f), snap(0.55f, 0.5f), k(1, 0.3f) },
                ["Head Nod Down-Up"] = new[] { k(0, 0), k(0.3f, -0.35f), k(0.42f, -0.35f), snap(0.55f, 0.4f), k(1, 0.1f) },
                ["Spine Twist Left-Right"] = new[] { k(0, 0), k(0.3f, 0.25f), k(0.42f, 0.25f), snap(0.6f, -0.3f), k(1, 0) },
            };
            p["Left Arm Down-Up"] = p["Right Arm Down-Up"] = new[] { k(0, -0.6f), k(0.3f, -0.2f), k(0.42f, -0.2f), snap(0.6f, -0.1f), k(1, -0.4f) };
            p["Left Arm Front-Back"] = new[] { k(0, 0.1f), k(0.3f, -0.6f), k(0.42f, -0.6f), snap(0.6f, 0.9f), k(1, 0.5f) };
            p["Right Arm Front-Back"] = new[] { k(0, 0.1f), k(0.3f, -0.6f), k(0.42f, -0.6f), snap(0.6f, -0.7f), k(1, -0.4f) };
            p["Left Forearm Stretch"] = p["Right Forearm Stretch"] = new[] { k(0, 0.9f), k(0.3f, 0.6f), k(0.42f, 0.6f), snap(0.6f, -0.2f), k(1, 0f) };
            return p;
        }

        private static Dictionary<string, K[]> DashLegs() => Crouch(new[] { k(0, 0), k(0.3f, 0.7f), k(0.42f, 0.7f), snap(0.6f, 0.1f), k(1, 0.1f) });

        private static Dictionary<string, K[]> SkidPose()
        {
            // Brakes on his heels: leans way back in one snap, arms windmilling forward, trembling while he slides; then a sigh.
            var p = new Dictionary<string, K[]>
            {
                ["Spine Front-Back"] = new[] { k(0, 0.2f), snap(0.1f, -0.75f), k(0.6f, -0.6f), k(0.8f, 0.2f), k(1, 0) },
                ["Chest Front-Back"] = new[] { k(0, 0.15f), snap(0.1f, -0.6f), k(0.6f, -0.5f), k(0.8f, 0.15f), k(1, 0) },
                ["Head Nod Down-Up"] = new[] { k(0, 0), snap(0.1f, 0.45f), k(0.6f, 0.35f), k(0.82f, -0.2f), k(1, 0) },
                ["Spine Left-Right"] = Tremble(0.15f, 0.6f, 0.08f, 0f),
            };
            p["Left Arm Down-Up"] = new[] { k(0, -0.5f), snap(0.1f, 0.6f), k(0.35f, 0.9f), k(0.6f, 0.5f), k(0.85f, -0.65f), k(1, -0.6f) };
            p["Right Arm Down-Up"] = new[] { k(0, -0.5f), snap(0.1f, 0.9f), k(0.35f, 0.5f), k(0.6f, 0.85f), k(0.85f, -0.65f), k(1, -0.6f) };
            p["Left Arm Front-Back"] = p["Right Arm Front-Back"] = new[] { k(0, 0.2f), snap(0.1f, 0.8f), k(0.6f, 0.7f), k(0.85f, 0.05f), k(1, 0.1f) };
            p["Left Forearm Stretch"] = p["Right Forearm Stretch"] = new[] { k(0, 0.6f), snap(0.1f, 1f), k(0.6f, 0.9f), k(1, 0.9f) };
            return p;
        }

        private static Dictionary<string, K[]> SkidLegs()
        {
            // Front heel dug in with a straight leg, back knee bent: the classic cartoon brake.
            // The legs ease into the brake (same key times as the upper body's snap): a linear snap from the run's stance
            // moved the feet 17 cm on the clip's first frame (a pop).
            var legs = Crouch(new[] { k(0, 0), k(0.1f, 0.8f), k(0.6f, 0.8f), k(0.85f, 0f), k(1, 0) });
            legs["Left Upper Leg Front-Back"] = new[] { k(0, 0), k(0.1f, 0.3f), k(0.6f, 0.28f), k(0.85f, 0f), k(1, 0) };
            legs["Left Lower Leg Stretch"] = new[] { k(0, 0), k(0.1f, 0.1f), k(0.6f, 0.1f), k(0.85f, 0f), k(1, 0) };
            legs["Left Foot Up-Down"] = new[] { k(0, 0), k(0.1f, -0.6f), k(0.6f, -0.6f), k(0.85f, 0f), k(1, 0) };
            legs["Right Upper Leg Front-Back"] = new[] { k(0, 0), k(0.1f, 0.1f), k(0.6f, 0.1f), k(0.85f, 0f), k(1, 0) };
            return legs;
        }

        private static Dictionary<string, K[]> FidgetPose()
        {
            // The old man, left alone: pushes the huge glasses up his nose, looks left and right (snaps with holds),
            // then grabs his lower back and arches until it cracks, and sighs.
            var p = new Dictionary<string, K[]>
            {
                ["Head Nod Down-Up"] = new[] { k(0, 0), k(0.08f, 0.15f), k(0.16f, -0.2f), k(0.24f, 0f), k(0.6f, 0f), k(0.72f, -0.7f), k(0.84f, -0.7f), k(0.9f, 0.15f), k(1, 0) },
                ["Head Turn Left-Right"] = new[] { k(0, 0), k(0.28f, 0f), snap(0.31f, 0.95f), k(0.42f, 0.95f), snap(0.45f, -0.95f), k(0.56f, -0.95f), k(0.6f, 0f), k(1, 0) },
                // The chest follows the head a beat late (overlapping action).
                ["Chest Twist Left-Right"] = new[] { k(0, 0), k(0.3f, 0f), k(0.33f, 0.28f), k(0.44f, 0.28f), k(0.47f, -0.28f), k(0.58f, -0.28f), k(0.62f, 0f), k(1, 0) },
                ["Spine Front-Back"] = new[] { k(0, 0), k(0.6f, 0f), k(0.68f, 0.15f), snap(0.76f, -0.8f), k(0.84f, -0.85f), k(0.9f, 0.3f), k(1, 0) },
                ["Chest Front-Back"] = new[] { k(0, 0), k(0.6f, 0f), snap(0.76f, -0.7f), k(0.84f, -0.75f), k(0.9f, 0.1f), k(1, 0) },
                ["Spine Left-Right"] = Tremble(0.79f, 0.83f, 0.2f, 0f),
                // Right hand to the glasses and back.
                ["Right Arm Down-Up"] = new[] { k(0, -0.6f), k(0.08f, 0.3f), k(0.18f, 0.3f), k(0.26f, -0.6f), k(0.62f, -0.6f), k(0.72f, -0.35f), k(0.88f, -0.35f), k(1, -0.6f) },
                ["Right Arm Front-Back"] = new[] { k(0, 0.1f), k(0.08f, 0.7f), k(0.18f, 0.7f), k(0.26f, 0.1f), k(0.62f, 0.1f), k(0.72f, -0.55f), k(0.88f, -0.55f), k(1, 0.1f) },
                ["Right Forearm Stretch"] = new[] { k(0, 0.9f), k(0.08f, -0.95f), k(0.18f, -0.95f), k(0.26f, 0.9f), k(0.62f, 0.9f), k(0.72f, -0.3f), k(0.88f, -0.3f), k(1, 0.9f) },
                ["Right Hand Down-Up"] = new[] { k(0, 0), k(0.1f, 0.3f), k(0.13f, -0.2f), k(0.18f, 0.3f), k(0.26f, 0), k(1, 0) },
                ["Left Arm Down-Up"] = new[] { k(0, -0.6f), k(0.62f, -0.6f), k(0.72f, -0.35f), k(0.88f, -0.35f), k(1, -0.6f) },
                ["Left Arm Front-Back"] = new[] { k(0, 0.1f), k(0.62f, 0.1f), k(0.72f, -0.55f), k(0.88f, -0.55f), k(1, 0.1f) },
                ["Left Forearm Stretch"] = new[] { k(0, 0.9f), k(0.62f, 0.9f), k(0.72f, -0.3f), k(0.88f, -0.3f), k(1, 0.9f) },
            };
            return p;
        }

        // Bent knees as offsets on the stance (amount 1 = deep squat), with GroundFeet keeping the feet down.
        private static Dictionary<string, K[]> Crouch(K[] amount)
        {
            K[] Scale(float s)
            {
                var keys = new K[amount.Length];
                for (var i = 0; i < amount.Length; i++)
                    keys[i] = new K(amount[i].T, amount[i].V * s, amount[i].E);
                return keys;
            }

            var thigh = Scale(0.6f);
            var knee = Scale(-1.15f);
            var ankle = Scale(0.35f);
            return new Dictionary<string, K[]>
            {
                ["Left Upper Leg Front-Back"] = thigh, ["Right Upper Leg Front-Back"] = thigh,
                ["Left Lower Leg Stretch"] = knee, ["Right Lower Leg Stretch"] = knee,
                ["Left Foot Up-Down"] = ankle, ["Right Foot Up-Down"] = ankle,
            };
        }

        private static void AddArms(Dictionary<string, K[]> p, K[] downUp, K[] frontBack, K[] forearm)
        {
            foreach (var side in new[] { "Left", "Right" })
            {
                p[side + " Arm Down-Up"] = downUp;
                p[side + " Arm Front-Back"] = frontBack;
                p[side + " Forearm Stretch"] = forearm;
            }
        }

        // Looping sine around a value (two cycles per clip by default so the wobble reads), phase in cycles. At least eight
        // keys per cycle.
        private static K[] Loop(float center, float amplitude, float phase, int cycles = 2)
        {
            var keys = new K[Mathf.Max(17, cycles * 8 + 1)];
            var last = keys.Length - 1f;
            for (var i = 0; i < keys.Length; i++)
            {
                var t = i / last;
                keys[i] = k(t, center + amplitude * Mathf.Sin((t * cycles + phase) * 2f * Mathf.PI));
            }

            return keys;
        }

        private static K[] Constant(float value) => new[] { k(0, value), k(1, value) };

        // Fast tremor between two normalized times.
        private static K[] Tremble(float from, float to, float amplitude, float center)
        {
            var list = new List<K> { k(0, center), k(from, center) };
            var steps = Mathf.RoundToInt((to - from) * 40f);
            for (var i = 1; i < steps; i++)
                list.Add(snap(from + (to - from) * i / steps, center + (i % 2 == 0 ? amplitude : -amplitude)));
            list.Add(k(to, center));
            list.Add(k(1, center));
            return list.ToArray();
        }

        private static bool IsUpperBody(string property) =>
            property.Contains("Arm") || property.Contains("Hand") || property.Contains("Shoulder") || property.Contains("Forearm")
            || property.Contains("Finger") || property.Contains("Thumb") || property.Contains("Index") || property.Contains("Middle")
            || property.Contains("Ring") || property.Contains("Little");
    }
}
