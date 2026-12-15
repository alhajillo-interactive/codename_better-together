#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BetterTogether.Player;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace BetterTogether.Diagnostics.AnimQa
{
    /// <summary>The scenarios of the manual's test list (2.4), numbered as there.</summary>
    public static partial class AnimQaSuite
    {
        private const float TransitionStep = 0.05f;

        // Flat-floor lane i (the rigs of a batch walk side by side towards +Z).
        private static Vector3 Lane(int i, float z = -280f) => new Vector3(-140f + 5f * (i % 56), 0.001f, z + 150f * (i / 56));

        private static string Clip(string name, out float length)
        {
            length = 0f;
            var controller = CamperQaRig.Prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            foreach (var clip in controller.animationClips)
            {
                if (clip.name == name)
                {
                    length = clip.length;
                    return name;
                }
            }

            return null;
        }

        /// <summary>Seconds of one cycle of the game's walk (Movement 0.5 = the Trote clip, played at PasoVelocidad).</summary>
        private static float WalkCycle(bool sprint)
        {
            var m = CamperQaRig.Movement;
            object cadence = m.Cadence;
            var range = CamperQaRig.Get<Vector2>(cadence, "_range");
            Clip(sprint ? "Campista_Correr" : "Campista_Trote", out var length);
            var natural = CamperQaRig.Get<float>(cadence, sprint ? "_runSpeed" : "_jogSpeed");
            var speed = sprint ? m.SprintSpeed : m.WalkSpeed;
            return length / Mathf.Clamp(speed / natural, range.x, range.y);
        }

        private static int Offsets(float cycle) => Mathf.Max(1, Mathf.CeilToInt(cycle / TransitionStep - 1e-3f));

        // ---------------------------------------------------------------- 2. Clip aislado

        private static IEnumerator Test02()
        {
            var metrics = new AnimQaMetrics(_thresholds, 2, "02_clip_aislado") { JudgeWeights = false, PureClip = true };
            using var csv = OpenCsv("02_clip_aislado");
            var runs = new List<QaRun>();
            var controller = CamperQaRig.Prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            object cadence = CamperQaRig.Movement.Cadence;
            var seen = new HashSet<AnimationClip>();
            var i = 0;
            foreach (var clip in controller.animationClips)
            {
                if (!seen.Add(clip))
                    continue;
                // The locomotion clips move at the ground speed LocomotionCadence says they have; the rest stand still.
                var speed = clip.name switch
                {
                    "Campista_Caminar" => CamperQaRig.Get<float>(cadence, "_walkSpeed"),
                    "Campista_Trote" => CamperQaRig.Get<float>(cadence, "_jogSpeed"),
                    "Campista_Correr" => CamperQaRig.Get<float>(cadence, "_runSpeed"),
                    _ => 0f,
                };
                var c = clip;
                runs.Add(new QaRun
                {
                    Name = clip.name, Start = Lane(i++), WithIK = false, WithDriver = false, CheckRestJitter = false,
                    Steps = $"Reproducir {clip.name} solo (PlayableGraph, sin máquina de estados ni IK, Foot IK apagado) 3 veces; raíz a {speed:0.00} m/s",
                    Script = ctx => PlayClip(ctx, c, speed),
                    Exempt = ClipException(clip.name),
                });
            }

            yield return Batch(runs, metrics, csv);
            yield return Close("02_clip_aislado", "Prueba 2 — Clip aislado",
                "Cada clip del controller reproducido sin máquina de estados ni CamperIK (PlayableGraph con Foot IK apagado, como los estados), 3 ciclos; los clips de locomoción con la raíz avanzando a la velocidad natural de LocomotionCadence (la que usa PasoVelocidad). Mide el contacto del clip puro: si desliza aquí, el problema es del clip (etapa 4) o del valor de velocidad natural.",
                metrics, runs);
        }

        // Style exceptions APPROVED by the lead for test 2 (phase 4 gate, 2026-12-15). Each one skips only the named metric for
        // the named clip (and, where said, only some frames or one leg); the skipped frames are counted in the test's notes.
        // REJECTED (still judged): Derrape's pop and rotation jumps, the ~28° rotation jumps of Caminar/Trote, Patada's pops
        // on the supporting leg and AlzarGnomo's pops.
        private const float KickStrikeFrom = 0.05f, KickStrikeTo = 0.16f; // s from the clip's start: the snaps keyed at 0.08 and 0.13 s
        private const float FloorHips = 0.6f;                             // hips below this × leg length = body on the floor

        private static Func<QaMetric, IReadOnlyList<ProbeFrame>, int, bool, bool> ClipException(string clip)
        {
            var legLength = _thresholds.K * 0.9f;
            switch (clip)
            {
                // The skid slides on purpose (both feet brace and skate): slide and drift only.
                case "Campista_Derrape":
                    return (m, frames, i, left) => m == QaMetric.Slide || m == QaMetric.Drift;
                // Feet in the air for the whole clip (IK curves 0): contact metrics measure nothing real there.
                case "Campista_Salto":
                case "Campista_Caida":
                    return (m, frames, i, left) => m == QaMetric.Slide || m == QaMetric.Drift || m == QaMetric.Float;
                // The feet scrape while the camper tumbles / lies and gets up: slide only while the body is on the floor.
                case "Campista_Tropezon":
                case "Campista_LevantarseEspalda":
                case "Campista_LevantarseBarriga":
                    return (m, frames, i, left) => m == QaMetric.Slide && frames[i].HipsHeight < FloorHips * legLength;
                // The strike snap (Bryan's approved smear): pop and rotation jump of the kicking leg (left) in the strike frames only.
                case "Campista_Patada":
                    return (m, frames, i, left) =>
                    {
                        if (!left || (m != QaMetric.Pop && m != QaMetric.RotationJump))
                            return false;
                        var t = frames[i].Time - frames[0].Time;
                        return t >= KickStrikeFrom && t <= KickStrikeTo;
                    };
                default:
                    return null;
            }
        }

        private static IEnumerator PlayClip(QaCtx ctx, AnimationClip clip, float speed)
        {
            var graph = PlayableGraph.Create("QA_" + clip.name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            var output = AnimationPlayableOutput.Create(graph, "QA", ctx.A);
            output.SetSourcePlayable(playable);
            graph.Play();
            var length = Mathf.Max(clip.length, 0.1f);
            var root = ctx.Rig.Root.transform;
            // Looping clips play 3 cycles (the seam is part of what is measured); a one-shot clip plays once, because
            // restarting it would be a jump the game never shows.
            var cycles = clip.isLooping ? 3 : 1;
            for (var cycle = 0; cycle < cycles; cycle++)
            {
                if (clip.isLooping && cycle > 0)
                {
                    // Let the clip wrap on its own, as the Animator does with a looping state.
                    var wrapEnd = Time.time + length;
                    while (Time.time < wrapEnd - 1e-4f)
                    {
                        root.position += root.forward * (speed * Time.deltaTime);
                        yield return null;
                    }

                    continue;
                }

                playable.SetTime(0);
                playable.SetTime(0);
                var end = Time.time + length;
                while (Time.time < end - 1e-4f)
                {
                    root.position += root.forward * (speed * Time.deltaTime);
                    yield return null;
                }
            }

            graph.Destroy();
        }

        // ---------------------------------------------------------------- 3. Estado por estado

        private static IEnumerator Test03()
        {
            var metrics = new AnimQaMetrics(_thresholds, 3, "03_estado_por_estado");
            using var csv = OpenCsv("03_estado_por_estado");
            var runs = StateRuns(0);
            yield return Batch(runs, metrics, csv);
            yield return Close("03_estado_por_estado", "Prueba 3 — Estado por estado",
                "Cada estado del inventario alcanzado con los parámetros y triggers reales (emulación de PlayerMovement y CamperAnimationCues) y mantenido o repetido 3 ciclos, con CamperIK activo, en suelo plano.",
                metrics, runs);
        }

        private static List<QaRun> StateRuns(int laneBase)
        {
            var runs = new List<QaRun>();
            void Add(string name, string steps, Func<QaCtx, IEnumerator> script, int capacity = 2400)
            {
                runs.Add(new QaRun { Name = name, Steps = steps, Start = Lane(laneBase + runs.Count), Script = script, Capacity = capacity, Seed = runs.Count + 1 });
            }

            Add("Reposo", "Quieto 27 s (incluye las impaciencias que dispara el reposo)", ctx => Idle(ctx, 27f));
            Add("Caminar_suave", "Palanca al 40 % (Movement 0.2, clip Caminar) 3 ciclos", ctx => Hold(ctx, 0.4f, false, 3f));
            Add("Caminar", "Caminar (Movement 0.5, clip Trote) 3 ciclos", ctx => Hold(ctx, 1f, false, 3f * WalkCycle(false) + 1f));
            Add("Correr", "Correr (Movement 1, clip Correr) 3 ciclos", ctx => Hold(ctx, 1f, true, 3f * WalkCycle(true) + 1f));
            Add("Saltar_quieto", "3 saltos desde el reposo", ctx => Repeat(ctx, 3, c => JumpOnce(c, false, false)));
            Add("Saltar_caminando", "3 saltos caminando", ctx => Repeat(ctx, 3, c => JumpOnce(c, true, false)));
            Add("Saltar_corriendo", "3 saltos corriendo", ctx => Repeat(ctx, 3, c => JumpOnce(c, true, true)));
            Add("Arranque_y_derrape", "3 veces: reposo 1 s, correr 1.5 s, soltar (arranque y derrape)", ctx => Repeat(ctx, 3, DashSkid));
            Add("Tropezon", "3 veces: correr, soltar y tropezón forzado", ctx => Repeat(ctx, 3, TripOnce));
            Add("Patada_quieto", "3 patadas desde el reposo", ctx => Repeat(ctx, 3, c => KickOnce(c, false)));
            Add("Patada_caminando", "3 patadas caminando", ctx => Repeat(ctx, 3, c => KickOnce(c, true)));
            Add("AlzarGnomo", "3 veces: quieto, alzar (Carry) 3 s, soltar", ctx => Repeat(ctx, 3, c => LiftOnce(c, false)));
            Add("Cargar_caminando", "3 veces: alzar quieto, caminar cargando 3 s, parar y soltar", ctx => Repeat(ctx, 3, c => LiftOnce(c, true)));
            Add("Interactuar_quieto", "3 interacciones desde el reposo", ctx => Repeat(ctx, 3, c => InteractOnce(c, false)));
            Add("Interactuar_caminando", "3 interacciones caminando", ctx => Repeat(ctx, 3, c => InteractOnce(c, true)));
            Add("Foto_quieto", "Apuntar, 3 fotos, bajar la cámara", ctx => PhotoSeries(ctx, false));
            Add("Foto_caminando", "Apuntar caminando, 3 fotos, bajar", ctx => PhotoSeries(ctx, true));
            Add("LevantarseEspalda", "3 veces Animator.Play(LevantarseEspalda) como CamperRagdoll", ctx => Repeat(ctx, 3, c => GetUp(c, true)));
            Add("LevantarseBarriga", "3 veces Animator.Play(LevantarseBarriga) como CamperRagdoll", ctx => Repeat(ctx, 3, c => GetUp(c, false)));
            return runs;
        }

        private static IEnumerator Repeat(QaCtx ctx, int times, Func<QaCtx, IEnumerator> once)
        {
            yield return ctx.Wait(0.5f);
            for (var i = 0; i < times; i++)
            {
                ctx.Mark(i + 1);
                yield return once(ctx);
            }

            ctx.Stop();
            yield return ctx.Wait(1f);
        }

        private static IEnumerator Idle(QaCtx ctx, float seconds)
        {
            ctx.Stop();
            yield return ctx.Wait(seconds);
        }

        private static IEnumerator Hold(QaCtx ctx, float stick, bool sprint, float seconds)
        {
            yield return ctx.Wait(0.5f);
            ctx.Walk(sprint, stick);
            yield return ctx.Wait(seconds);
            ctx.Stop();
            yield return ctx.Wait(1f);
        }

        private static IEnumerator JumpOnce(QaCtx ctx, bool moving, bool sprint)
        {
            if (moving)
                ctx.Walk(sprint);
            yield return ctx.Wait(moving ? 1f : 0.3f);
            ctx.D.PressJump();
            yield return ctx.Expect(0, "Salto|Caida", 0.25f, "despegue");
            yield return ctx.WaitUntil(() => ctx.D.Grounded && !ctx.D.AnimationJump, 2f, "aterrizar");
            yield return ctx.Expect(0, "Aterrizaje|Locomocion", 0.2f, "aterrizaje");
            yield return ctx.Wait(0.8f);
            yield return ctx.Expect(0, "Locomocion", 1f, "volver a locomoción tras aterrizar");
            ctx.Stop();
            yield return ctx.Wait(0.4f);
        }

        private static IEnumerator DashSkid(QaCtx ctx)
        {
            ctx.Stop();
            yield return ctx.Wait(1f);
            ctx.Walk(true);
            yield return ctx.Expect(0, "Arranque", 0.3f, "arranque desde el reposo");
            yield return ctx.Wait(1.5f);
            ctx.Stop();
            yield return ctx.Expect(0, "Derrape|Tropezon", 0.3f, "derrape al soltar corriendo");
            yield return ctx.Wait(1.2f);
        }

        private static IEnumerator TripOnce(QaCtx ctx)
        {
            ctx.Walk(true);
            yield return ctx.Wait(1.5f);
            ctx.Stop();
            ctx.D.ForceTrip();
            yield return ctx.Expect(0, "Tropezon", 0.4f, "tropezón");
            yield return ctx.WaitUntil(() => ctx.InState(0, "Locomocion") && !ctx.A.IsInTransition(0), 6f, "terminar el tropezón");
            yield return ctx.Wait(0.5f);
        }

        private static IEnumerator KickOnce(QaCtx ctx, bool moving)
        {
            if (moving)
                ctx.Walk();
            yield return ctx.Wait(moving ? 1f : 0.3f);
            ctx.D.PressKick();
            yield return ctx.Expect(0, "Patada", 0.2f, "patada");
            // Leaving the kick is what is judged: the idle fidget (Impaciencia) may legitimately take over from it.
            yield return ctx.WaitUntil(() => !ctx.InState(0, "Patada") && !ctx.A.IsInTransition(0), 3f, "salir de la patada");
            if (ctx.InState(0, "Impaciencia"))
                ctx.Note("la patada terminó en Impaciencia (el reposo no se reinicia con la patada)");
            yield return ctx.Wait(0.4f);
        }

        private static IEnumerator LiftOnce(QaCtx ctx, bool walkCarrying)
        {
            ctx.Stop();
            yield return ctx.Wait(0.6f);
            ctx.D.Carrying = true;
            yield return ctx.Expect(0, "AlzarGnomo", 0.3f, "alzar quieto (cuerpo)");
            yield return ctx.Expect(1, "AlzarBrazos|Cargando", 0.3f, "alzar (brazos)");
            if (walkCarrying)
            {
                yield return ctx.Wait(0.8f);
                ctx.Walk();
                yield return ctx.Wait(3f);
                ctx.Stop();
                yield return ctx.Wait(0.5f);
            }
            else
            {
                yield return ctx.Wait(3f);
            }

            ctx.D.Carrying = false;
            yield return ctx.Expect(1, "Libre", 0.5f, "soltar (brazos)");
            yield return ctx.Wait(1f);
        }

        private static IEnumerator InteractOnce(QaCtx ctx, bool moving)
        {
            if (moving)
                ctx.Walk();
            yield return ctx.Wait(moving ? 1f : 0.4f);
            ctx.D.PressInteract();
            yield return ctx.Expect(1, "Interactuar", 0.2f, "interactuar");
            yield return ctx.WaitUntil(() => ctx.InState(1, "Libre") && !ctx.A.IsInTransition(1), 3f, "terminar de interactuar");
            yield return ctx.Wait(0.4f);
        }

        private static IEnumerator PhotoSeries(QaCtx ctx, bool moving)
        {
            yield return ctx.Wait(0.5f);
            if (moving)
                ctx.Walk();
            ctx.D.Aiming = true;
            yield return ctx.Expect(1, "Apuntando", 0.3f, "apuntar");
            yield return ctx.Wait(0.5f);
            for (var i = 0; i < 3; i++)
            {
                ctx.Mark(i + 1);
                ctx.D.TakePhoto();
                yield return ctx.Expect(1, "Foto", 0.2f, "foto");
                yield return ctx.Wait(1f);
            }

            ctx.D.Aiming = false;
            yield return ctx.Expect(1, "Libre", 0.6f, "bajar la cámara");
            ctx.Stop();
            yield return ctx.Wait(1f);
        }

        private static IEnumerator GetUp(QaCtx ctx, bool onBack)
        {
            ctx.Stop();
            yield return ctx.Wait(0.5f);
            ctx.D.PlayGetUp(onBack);
            yield return ctx.Expect(0, onBack ? "LevantarseEspalda" : "LevantarseBarriga", 0.1f, "levantarse");
            yield return ctx.WaitUntil(() => ctx.InState(0, "Locomocion") && !ctx.A.IsInTransition(0), 6f, "terminar de levantarse");
            yield return ctx.Wait(0.5f);
        }

        // ---------------------------------------------------------------- 4. Matriz de transiciones

        private struct TransitionCase
        {
            public string Name, Steps;
            public bool Sprint;
            public Func<QaCtx, float, IEnumerator> Script;
        }

        private static List<TransitionCase> TransitionCases()
        {
            return new List<TransitionCase>
            {
                new TransitionCase { Name = "Caminar->Interactuar", Steps = "Caminar; interactuar al instante t del ciclo; seguir caminando", Script = (c, t) => WalkThen(c, t, false, x => Act(x, () => x.D.PressInteract(), 1.5f)) },
                new TransitionCase { Name = "Correr->Interactuar", Sprint = true, Steps = "Correr; interactuar en t; seguir corriendo", Script = (c, t) => WalkThen(c, t, true, x => Act(x, () => x.D.PressInteract(), 1.5f)) },
                new TransitionCase { Name = "Interactuar->Caminar", Steps = "Quieto; interactuar; empezar a caminar t s después", Script = InteractThenWalk },
                new TransitionCase { Name = "Caminar->Saltar->Caminar", Steps = "Caminar; saltar en t; seguir caminando al aterrizar", Script = (c, t) => WalkThen(c, t, false, x => Act(x, () => x.D.PressJump(), 2f)) },
                new TransitionCase { Name = "Correr->Saltar->Correr", Sprint = true, Steps = "Correr; saltar en t; seguir corriendo", Script = (c, t) => WalkThen(c, t, true, x => Act(x, () => x.D.PressJump(), 2f)) },
                new TransitionCase { Name = "Saltar->Reposo", Steps = "Caminar; saltar en t; soltar la palanca en el aire y aterrizar quieto", Script = (c, t) => WalkThen(c, t, false, JumpToIdle) },
                new TransitionCase { Name = "Caminar->Patada", Steps = "Caminar; patear en t; mantener la palanca", Script = (c, t) => WalkThen(c, t, false, x => Act(x, () => x.D.PressKick(), 2f)) },
                new TransitionCase { Name = "Caminar->Alzar->Soltar(brazos)", Steps = "Caminar; alzar (Carry) en t; caminar 2 s; soltar", Script = (c, t) => WalkThen(c, t, false, CarryWhileWalking) },
                new TransitionCase { Name = "Caminar->Parar->Alzar->Soltar(cuerpo)", Steps = "Caminar; parar en t; alzar 0.15 s después; soltar a los 2.5 s", Script = (c, t) => WalkThen(c, t, false, StopAndLift) },
                new TransitionCase { Name = "Caminar->Foto", Steps = "Caminar; apuntar en t; foto 0.3 s después; bajar a 1 s", Script = (c, t) => WalkThen(c, t, false, AimShoot) },
                new TransitionCase { Name = "Reposo->Foto", Steps = "Quieto t s; apuntar; foto; bajar", Script = (c, t) => IdleThen(c, t, AimShoot) },
                new TransitionCase { Name = "Reposo->Caminar", Steps = "Quieto 1+t s; caminar", Script = (c, t) => IdleThen(c, t, x => { x.Walk(); return x.Wait(2f); }) },
                new TransitionCase { Name = "Caminar->Correr", Steps = "Caminar; correr en t", Script = (c, t) => WalkThen(c, t, false, x => { x.Walk(true); return x.Wait(2f); }) },
                new TransitionCase { Name = "Correr->Caminar", Sprint = true, Steps = "Correr; caminar en t", Script = (c, t) => WalkThen(c, t, true, x => { x.Walk(false); return x.Wait(2f); }) },
                new TransitionCase { Name = "Correr->Parar(derrape)", Sprint = true, Steps = "Correr; soltar en t (derrape, tropezón según la tirada)", Script = (c, t) => WalkThen(c, t, true, x => { x.Stop(); return x.Wait(2.5f); }) },
                new TransitionCase { Name = "Reposo->Correr(arranque)", Steps = "Quieto 1+t s; correr (arranque)", Script = (c, t) => IdleThen(c, t, x => { x.Walk(true); return x.Wait(2f); }) },
                new TransitionCase { Name = "Reentrada(Patada)", Steps = "Caminar; desde t, patear cada frame durante 0.4 s", Script = (c, t) => WalkThen(c, t, false, KickSpam) },
            };
        }

        private static IEnumerator WalkThen(QaCtx ctx, float t, bool sprint, Func<QaCtx, IEnumerator> action)
        {
            yield return ctx.Wait(0.3f);
            ctx.Walk(sprint);
            yield return ctx.Wait(2f + t);
            ctx.Mark(1);
            yield return action(ctx);
            ctx.Stop();
            yield return ctx.Wait(1f);
        }

        private static IEnumerator IdleThen(QaCtx ctx, float t, Func<QaCtx, IEnumerator> action)
        {
            yield return ctx.Wait(1f + t);
            ctx.Mark(1);
            yield return action(ctx);
            ctx.Stop();
            yield return ctx.Wait(1f);
        }

        private static IEnumerator Act(QaCtx ctx, Action act, float after)
        {
            act();
            yield return ctx.Wait(after);
        }

        private static IEnumerator InteractThenWalk(QaCtx ctx, float t)
        {
            yield return ctx.Wait(0.8f);
            ctx.D.PressInteract();
            yield return ctx.Expect(1, "Interactuar", 0.2f, "interactuar");
            yield return ctx.Wait(t);
            ctx.Mark(1);
            ctx.Walk();
            yield return ctx.Wait(2f);
            ctx.Stop();
            yield return ctx.Wait(1f);
        }

        private static IEnumerator JumpToIdle(QaCtx ctx)
        {
            ctx.D.PressJump();
            yield return ctx.Wait(0.2f);
            ctx.Stop();
            yield return ctx.WaitUntil(() => ctx.D.Grounded && !ctx.D.AnimationJump, 2f, "aterrizar");
            yield return ctx.Wait(1.5f);
            yield return ctx.Expect(0, "Locomocion", 0.5f, "reposo tras aterrizar");
        }

        private static IEnumerator CarryWhileWalking(QaCtx ctx)
        {
            ctx.D.Carrying = true;
            yield return ctx.Expect(1, "AlzarBrazos|Cargando", 0.3f, "alzar (brazos) caminando");
            yield return ctx.Wait(2f);
            ctx.D.Carrying = false;
            yield return ctx.Expect(1, "Libre", 0.5f, "soltar");
            yield return ctx.Wait(1f);
        }

        private static IEnumerator StopAndLift(QaCtx ctx)
        {
            ctx.Stop();
            yield return ctx.Wait(0.15f);
            ctx.D.Carrying = true;
            yield return ctx.Expect(1, "AlzarBrazos|Cargando", 0.3f, "alzar (brazos)");
            yield return ctx.Wait(2.5f);
            ctx.D.Carrying = false;
            yield return ctx.Wait(1.5f);
        }

        private static IEnumerator AimShoot(QaCtx ctx)
        {
            ctx.D.Aiming = true;
            yield return ctx.Wait(0.3f);
            ctx.D.TakePhoto();
            yield return ctx.Expect(1, "Foto", 0.2f, "foto");
            yield return ctx.Wait(0.7f);
            ctx.D.Aiming = false;
            yield return ctx.Wait(1f);
        }

        // Re-entry: the kick has canTransitionToSelf off; a held trigger must not restart it every frame.
        private static IEnumerator KickSpam(QaCtx ctx)
        {
            var kick = Animator.StringToHash("Patada");
            var restarts = 0;
            var last = -1f;
            var end = Time.time + 0.4f;
            while (Time.time < end)
            {
                ctx.D.PressKick();
                var s = ctx.A.GetCurrentAnimatorStateInfo(0);
                if (s.shortNameHash == kick)
                {
                    if (last >= 0f && s.normalizedTime + 0.05f < last)
                        restarts++;
                    last = s.normalizedTime;
                }

                yield return null;
            }

            if (restarts > 0)
                ctx.Fail(QaMetric.Stuck, $"la patada se reinició {restarts} veces con el trigger sostenido", restarts, "Patada (reentrada)");
            yield return ctx.Wait(1.5f);
        }

        private static IEnumerator Test04()
        {
            var metrics = new AnimQaMetrics(_thresholds, 4, "04_matriz_transiciones");
            using var csv = OpenCsv("04_matriz_transiciones");
            var all = new List<QaRun>();
            var walk = WalkCycle(false);
            var run = WalkCycle(true);
            var c = CultureInfo.InvariantCulture;
            foreach (var tc in TransitionCases())
            {
                var cycle = tc.Sprint ? run : walk;
                var runs = new List<QaRun>();
                for (var i = 0; i < Offsets(cycle); i++)
                {
                    var t = i * TransitionStep;
                    var tcc = tc;
                    runs.Add(new QaRun
                    {
                        Name = tc.Name + "@" + t.ToString("0.00", c), Start = Lane(i), Seed = i + 1,
                        Steps = tc.Steps.Replace(" t ", $" t={t:0.00} s ").Replace(" t;", $" t={t:0.00} s;").Replace("+t", "+" + t.ToString("0.00", c)),
                        Script = ctx => tcc.Script(ctx, t),
                    });
                }

                yield return Batch(runs, metrics, csv);
                all.AddRange(runs);
            }

            yield return Close("04_matriz_transiciones", "Prueba 4 — Matriz de transiciones",
                $"Cada transición de la tabla 2.1 (y las no documentadas: arranque, derrape, tropezón) iniciada cada {TransitionStep:0.00} s a lo largo de un ciclo de paso: caminar = {walk:0.000} s ({Offsets(walk)} inicios), correr = {run:0.000} s ({Offsets(run)} inicios). Así se cubren pie izquierdo apoyado, pie derecho apoyado y ambos en el aire.",
                metrics, all);
        }

        // ---------------------------------------------------------------- 5. Interrupciones

        private struct InterruptCase
        {
            public string Name, Steps;
            public Func<QaCtx, IEnumerator> Setup;   // ends right when the first transition has been asked for
            public int Layer;
            public Action<QaCtx> Second;
        }

        private static List<InterruptCase> InterruptCases()
        {
            IEnumerator WalkFor(QaCtx c, float s, bool sprint = false) { c.Walk(sprint); return c.Wait(s); }
            IEnumerator Seq(params IEnumerator[] steps) { foreach (var s in steps) yield return s; }
            IEnumerator Do(Action a) { a(); yield break; }
            return new List<InterruptCase>
            {
                new InterruptCase { Name = "Locomocion->Salto + Interactuar", Layer = 0, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.PressJump())), Second = c => c.D.PressInteract() },
                new InterruptCase { Name = "Locomocion->Salto + Patada", Layer = 0, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.PressJump())), Second = c => c.D.PressKick() },
                new InterruptCase { Name = "Aterrizaje->Locomocion + Salto", Layer = 0, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.PressJump()), c.WaitUntil(() => c.InState(0, "Aterrizaje"), 2f, "aterrizar"), c.WaitUntil(() => c.InTransition(0, 0f) && c.InState(0, "Locomocion"), 1.5f, "salir del aterrizaje", false)), Second = c => c.D.PressJump() },
                new InterruptCase { Name = "Any->Patada + Salto", Layer = 0, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.PressKick())), Second = c => c.D.PressJump() },
                new InterruptCase { Name = "Patada->Locomocion + Patada", Layer = 0, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.PressKick()), c.WaitUntil(() => c.InState(0, "Patada") && c.InTransition(0, 0f) && c.InState(0, "Locomocion"), 2f, "salir de la patada", false)), Second = c => c.D.PressKick() },
                new InterruptCase { Name = "Any->AlzarGnomo + Salto", Layer = 0, Setup = c => Seq(c.Wait(1f), Do(() => c.D.Carrying = true)), Second = c => c.D.PressJump() },
                new InterruptCase { Name = "AlzarGnomo->Locomocion + Patada", Layer = 0, Setup = c => Seq(c.Wait(1f), Do(() => c.D.Carrying = true), c.Wait(0.5f), Do(() => c.Walk())), Second = c => c.D.PressKick() },
                new InterruptCase { Name = "Libre->Apuntando + Foto", Layer = 1, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.Aiming = true)), Second = c => c.D.TakePhoto() },
                new InterruptCase { Name = "Libre->Apuntando + Interactuar", Layer = 1, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.Aiming = true)), Second = c => c.D.PressInteract() },
                new InterruptCase { Name = "Libre->AlzarBrazos + Soltar", Layer = 1, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.Carrying = true)), Second = c => c.D.Carrying = false },
                new InterruptCase { Name = "Locomocion->Derrape + Salto", Layer = 0, Setup = c => Seq(WalkFor(c, 2f, true), Do(() => c.Stop())), Second = c => c.D.PressJump() },
                new InterruptCase { Name = "Derrape->Locomocion + Patada", Layer = 0, Setup = c => Seq(WalkFor(c, 2f, true), Do(() => c.Stop()), c.WaitUntil(() => c.InState(0, "Derrape"), 0.5f, "derrapar"), c.Wait(0.3f), Do(() => c.Walk(true))), Second = c => c.D.PressKick() },
                new InterruptCase { Name = "Locomocion->Tropezon + Salto", Layer = 0, Setup = c => Seq(WalkFor(c, 2f, true), Do(() => { c.Stop(); c.D.ForceTrip(); })), Second = c => c.D.PressJump() },
                new InterruptCase { Name = "Locomocion->Impaciencia + Caminar", Layer = 0, Setup = c => c.Wait(0.1f), Second = c => c.Walk() },
                new InterruptCase { Name = "Libre->Interactuar + Alzar", Layer = 1, Setup = c => Seq(WalkFor(c, 2f), Do(() => c.D.PressInteract())), Second = c => c.D.Carrying = true },
            };
        }

        private static IEnumerator Interrupt(QaCtx ctx, InterruptCase ic, float phase)
        {
            yield return ctx.Wait(0.3f + phase);
            yield return ic.Setup(ctx);
            // Mid-transition: the first frame the transition is at least 30 % through (fidget: waits for the idle to fire it).
            var timeout = ic.Name.Contains("Impaciencia") ? 12f : 1.5f;
            var end = Time.time + timeout;
            while (Time.time < end && !ctx.InTransition(ic.Layer, 0.3f))
                yield return null;
            if (!ctx.InTransition(ic.Layer, 0.3f))
            {
                ctx.Fail(QaMetric.Stuck, "no se vio la primera transición a mitad (capa " + ic.Layer + ")", 1f, "esperada transición: " + ic.Name);
            }
            else
            {
                ctx.Mark(2);
                ic.Second(ctx);
            }

            yield return ctx.Wait(2.5f);
            ctx.Stop();
            ctx.D.Carrying = ctx.D.Aiming = false;
            yield return ctx.Wait(1.5f);
        }

        private static IEnumerator Test05()
        {
            var metrics = new AnimQaMetrics(_thresholds, 5, "05_interrupciones");
            using var csv = OpenCsv("05_interrupciones");
            var runs = new List<QaRun>();
            var walk = WalkCycle(false);
            foreach (var ic in InterruptCases())
            {
                for (var p = 0; p < 3; p++)
                {
                    var icc = ic;
                    var phase = walk * p / 3f;
                    runs.Add(new QaRun
                    {
                        Name = ic.Name + "@" + p, Start = Lane(runs.Count), Seed = runs.Count + 1, Capacity = 1500,
                        Steps = ic.Name.Replace(" + ", ": a mitad de la transición (≥30 %), ") + $" (inicio desfasado {phase:0.00} s en el ciclo)",
                        Script = ctx => Interrupt(ctx, icc, phase),
                    });
                }
            }

            yield return Batch(runs, metrics, csv);
            yield return Close("05_interrupciones", "Prueba 5 — Interrupciones",
                "Una segunda acción disparada en medio de cada transición (primer frame con la transición ≥30 % avanzada), en 3 fases del paso. Revisa que no se congele la pose ni baje el modelo (pop, estado atascado).",
                metrics, runs);
        }

        // ---------------------------------------------------------------- 6. Botones en ráfaga

        private static IEnumerator Burst(QaCtx ctx, int seed)
        {
            var rng = new System.Random(seed);
            yield return ctx.Wait(0.5f);
            var end = Time.time + 60f;
            var marker = 0;
            while (Time.time < end)
            {
                var roll = rng.Next(100);
                ctx.Mark(++marker);
                if (roll < 25)
                {
                    // Movement: walk / run / stop, in a random direction (the model turns to face it).
                    var stop = rng.Next(4) == 0;
                    var angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                    ctx.D.Move = stop ? Vector2.zero : new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    ctx.D.Sprint = !stop && rng.Next(2) == 0;
                }
                else if (roll < 42) ctx.D.PressJump();
                else if (roll < 57) ctx.D.PressInteract();
                else if (roll < 70) ctx.D.PressKick();
                else if (roll < 80) ctx.D.Carrying = !ctx.D.Carrying;
                else if (roll < 85) ctx.D.Carrying = false;
                else if (roll < 93) ctx.D.Aiming = !ctx.D.Aiming;
                else ctx.D.TakePhoto();

                yield return ctx.Wait(0.15f + 0.45f * (float)rng.NextDouble());
            }

            ctx.Stop();
            ctx.D.Carrying = ctx.D.Aiming = false;
            yield return ctx.Wait(2f);
            yield return ctx.Expect(0, "Locomocion", 3f, "volver a locomoción al terminar la ráfaga");
        }

        private static IEnumerator Test06()
        {
            var metrics = new AnimQaMetrics(_thresholds, 6, "06_rafaga");
            using var csv = OpenCsv("06_rafaga");
            var runs = new List<QaRun>();
            foreach (var seed in new[] { 1234, 5678, 9012 })
            {
                var s = seed;
                runs.Add(new QaRun
                {
                    Name = "Rafaga_semilla" + seed, Start = new Vector3(-60f + 60f * runs.Count, 0.001f, 0f), Seed = seed, Capacity = 4000,
                    Steps = $"60 s de acciones al azar (semilla {seed}) cada 0.15–0.6 s: moverse/correr/parar en cualquier dirección, saltar, interactuar, patear, alzar/soltar, apuntar, foto",
                    Script = ctx => Burst(ctx, s),
                });
            }

            yield return Batch(runs, metrics, csv, 90f);
            yield return Close("06_rafaga", "Prueba 6 — Botones en ráfaga",
                "60 s de entradas al azar con semilla fija (3 semillas), emuladas en el driver en lugar de InputTestFixture (no hay PlayerMovement ni Input System en el rig; las entradas llegan a los mismos parámetros y triggers).",
                metrics, runs);
        }

        // ---------------------------------------------------------------- 7. Terreno

        private static IEnumerator Course(QaCtx ctx, bool sprint)
        {
            yield return ctx.Wait(0.5f);
            ctx.Walk(sprint);
            var end = Time.time + 20f;
            while (Time.time < end && ctx.Rig.Root.transform.position.z < AnimQaArena.CourseLength - 3f)
                yield return null;
            ctx.Stop();
            yield return ctx.Wait(1.5f);
        }

        private static IEnumerator Test07()
        {
            var metrics = new AnimQaMetrics(_thresholds, 7, "07_terreno");
            using var csv = OpenCsv("07_terreno");
            var runs = new List<QaRun>();
            foreach (AnimQaArena.Lane lane in Enum.GetValues(typeof(AnimQaArena.Lane)))
            {
                foreach (var sprint in new[] { false, true })
                {
                    var s = sprint;
                    var start = AnimQaArena.LaneStart(lane) + Vector3.up * 0.05f + Vector3.right * (sprint ? 1f : -1f);
                    runs.Add(new QaRun
                    {
                        Name = lane + (sprint ? "_correr" : "_caminar"), Start = start, Seed = runs.Count + 1, Capacity = 1800,
                        Steps = (sprint ? "Correr" : "Caminar") + " a lo largo del carril " + lane + LaneText(lane) + " y parar al final",
                        Script = ctx => Course(ctx, s),
                    });
                }
            }

            yield return Batch(runs, metrics, csv);
            yield return Close("07_terreno", "Prueba 7 — Terreno",
                "Caminar y correr por carriles: plano, rampa de 15° (subida 4 m, meseta, bajada), rampa de 30°, escalón de 0,2 m (subir y bajar), borde de 1 m (caer) y suelo irregular (Perlin, ±0,11 m), todo en la capa Environment.",
                metrics, runs);
        }

        private static string LaneText(AnimQaArena.Lane lane) => lane switch
        {
            AnimQaArena.Lane.Ramp15 => " (rampa 15° arriba y abajo)",
            AnimQaArena.Lane.Ramp30 => " (rampa 30° arriba y abajo)",
            AnimQaArena.Lane.Step => " (escalón 0,2 m arriba y abajo)",
            AnimQaArena.Lane.Ledge => " (borde de 1 m)",
            AnimQaArena.Lane.Irregular => " (suelo irregular)",
            _ => " (plano)",
        };

        // ---------------------------------------------------------------- 8. Peso del IK

        private static readonly int LocomotionHash = Animator.StringToHash("Locomocion");
        private static readonly int KickHash = Animator.StringToHash("Patada");
        private static readonly int LiftHash = Animator.StringToHash("AlzarGnomo");
        private static readonly int InteractHash = Animator.StringToHash("Interactuar");
        private static readonly int PhotoHash = Animator.StringToHash("Foto");

        // Rules of table 2.1 on the recorded weights.
        private static void WeightRules(QaRun run, List<ProbeFrame> frames)
        {
            var contact = _thresholds.ContactHeight;
            var settled = 0;
            int swingFrames = 0, swingWeighted = 0, swingAt = -1;
            for (var i = 1; i < frames.Count; i++)
            {
                var f = frames[i];
                var p = frames[i - 1];
                var standing = f.State0 == LocomotionHash && !f.InTransition0 && f.Movement < 0.02f && !f.Jump;
                settled = standing ? settled + 1 : 0;
                if (settled > 30 && f.FeetWeight < 0.99f)
                    run.Events.Add(new QaEvent { Metric = QaMetric.Rule, Frame = i, Value = f.FeetWeight, Context = "Reposo: pies a 1", Detail = $"peso {f.FeetWeight:0.00} en reposo" });

                // Walk / run: the manual wants a per-foot curve (0 while that foot swings); CamperIK has one shared weight.
                if (f.State0 == LocomotionHash && !f.InTransition0 && f.Movement > 0.1f && !f.Jump)
                {
                    foreach (var foot in new[] { f.Left, f.Right })
                    {
                        if (foot.SoleHeight > contact && foot.ContactSpeed > _thresholds.SlideSpeed)
                        {
                            swingFrames++;
                            if (f.FeetWeight > 0.5f)
                            {
                                swingWeighted++;
                                if (swingAt < 0) swingAt = i;
                            }
                        }
                    }
                }

                // Take-off: weight down to 0 within 3 frames of IsJump.
                if (f.Jump && !p.Jump)
                {
                    var n = 0;
                    while (i + n < frames.Count && frames[i + n].FeetWeight > QaThresholds.AirWeight && frames[i + n].Jump)
                        n++;
                    if (n > 3)
                        run.Events.Add(new QaEvent { Metric = QaMetric.Rule, Frame = i, Value = n, Context = "Saltar (despegue): peso a 0 en 2-3 frames", Detail = $"tardó {n} frames en soltar" });
                }

                // Landing: back to 1 in 3 to 6 frames after touching down.
                if (!f.Jump && p.Jump)
                {
                    var n = 0;
                    while (i + n < frames.Count && frames[i + n].FeetWeight < 0.99f && !frames[i + n].Jump)
                        n++;
                    if (i + n < frames.Count && !frames[i + n].Jump && (n < 3 || n > 6))
                        run.Events.Add(new QaEvent { Metric = QaMetric.Rule, Frame = i, Value = n, Context = "Saltar (aterrizaje): peso sube en 3-6 frames", Detail = $"volvió a 1 en {n} frames" });
                }

                // Interact, photo, lift: both feet at 1.
                var planted = (f.State1 == InteractHash || f.State1 == PhotoHash || f.State0 == LiftHash) && !f.Jump && !f.InTransition0;
                if (planted && f.FeetWeight < 0.99f)
                    run.Events.Add(new QaEvent { Metric = QaMetric.Rule, Frame = i, Value = f.FeetWeight, Context = "Interactuar/Foto/Alzar: pies a 1", Detail = $"peso {f.FeetWeight:0.00}" });
            }

            if (swingFrames > 0 && swingWeighted > 0)
                run.Events.Add(new QaEvent
                {
                    Metric = QaMetric.Rule, Frame = swingAt, Value = swingWeighted / (float)swingFrames, Context = "Caminar/Correr: curva por pie (0 en el balanceo)",
                    Detail = $"peso > 0,5 en {100f * swingWeighted / swingFrames:0}% de los frames de balanceo (CamperIK no tiene curva por pie)",
                });

            // Kick: the kicking leg (the foot that rises highest in the state) must have weight 0.
            int start = -1;
            for (var i = 0; i <= frames.Count; i++)
            {
                var inKick = i < frames.Count && frames[i].State0 == KickHash && !frames[i].InTransition0;
                if (inKick && start < 0) start = i;
                if (!inKick && start >= 0)
                {
                    float maxL = 0f, maxR = 0f;
                    for (var j = start; j < i; j++)
                    {
                        maxL = Mathf.Max(maxL, Fin(frames[j].Left.SoleHeight));
                        maxR = Mathf.Max(maxR, Fin(frames[j].Right.SoleHeight));
                    }

                    var left = maxL > maxR;
                    var bad = 0;
                    var at = -1;
                    for (var j = start; j < i; j++)
                    {
                        var h = left ? frames[j].Left.SoleHeight : frames[j].Right.SoleHeight;
                        if (h > contact && frames[j].FeetWeight > QaThresholds.AirWeight)
                        {
                            bad++;
                            if (at < 0) at = j;
                        }
                    }

                    if (bad > 0)
                        run.Events.Add(new QaEvent { Metric = QaMetric.Rule, Frame = at, Value = bad, Context = "Patada: pierna que patea a 0", Detail = $"pierna que patea ({(left ? "izq" : "der")}) con peso > 0 durante {bad} frames" });
                    start = -1;
                }
            }
        }

        private static float Fin(float v) => float.IsInfinity(v) ? 0f : v;

        private static IEnumerator Test08()
        {
            var metrics = new AnimQaMetrics(_thresholds, 8, "08_peso_ik");
            using var csv = OpenCsv("08_peso_ik");
            var runs = new List<QaRun>();
            void Add(string name, string steps, Func<QaCtx, IEnumerator> script) =>
                runs.Add(new QaRun { Name = name, Steps = steps, Start = Lane(runs.Count), Seed = runs.Count + 1, Script = script, PostCheck = WeightRules });
            Add("Reposo", "Quieto 4 s", ctx => Idle(ctx, 4f));
            Add("Caminar", "Caminar 3 s", ctx => Hold(ctx, 1f, false, 3f));
            Add("Correr", "Correr 3 s", ctx => Hold(ctx, 1f, true, 3f));
            Add("Saltar_quieto", "3 saltos quieto", ctx => Repeat(ctx, 3, c => JumpOnce(c, false, false)));
            Add("Saltar_caminando", "3 saltos caminando", ctx => Repeat(ctx, 3, c => JumpOnce(c, true, false)));
            Add("Saltar_corriendo", "3 saltos corriendo", ctx => Repeat(ctx, 3, c => JumpOnce(c, true, true)));
            Add("Patada", "3 patadas quieto", ctx => Repeat(ctx, 3, c => KickOnce(c, false)));
            Add("AlzarGnomo", "Alzar quieto y soltar", ctx => Repeat(ctx, 1, c => LiftOnce(c, false)));
            Add("Interactuar", "3 interacciones", ctx => Repeat(ctx, 3, c => InteractOnce(c, false)));
            Add("Foto", "Apuntar y 3 fotos", ctx => PhotoSeries(ctx, false));
            yield return Batch(runs, metrics, csv);
            yield return Close("08_peso_ik", "Prueba 8 — Peso del IK",
                "Peso de los pies registrado por frame (peso maestro de Mecanim de CamperIK y corrección de su LateUpdate) contra las reglas de la tabla 2.1: reposo 1; caminar/correr con curva por pie; despegue a 0 en 2-3 frames; aire 0; aterrizaje de vuelta en 3-6 frames; patada con la pierna que patea a 0; interactuar, foto y alzar con los pies a 1. Manos: no medibles en el rig (no hay gnomo ni objeto que agarrar; CamperIK solo sube el peso de manos con una carga real).",
                metrics, runs);
        }

        // ---------------------------------------------------------------- 9. Desactivar y activar

        private static IEnumerator Toggle(QaCtx ctx, string what, Func<QaCtx, IEnumerator> before, bool animatorOnly, bool walkAfter)
        {
            yield return ctx.Wait(0.5f);
            yield return before(ctx);
            ctx.Mark(1);
            if (animatorOnly)
                ctx.A.enabled = false;
            else
                ctx.Rig.Root.SetActive(false);
            // The rig is off: its probe and driver do not run. The scheduler keeps time.
            var end = Time.time + 0.5f;
            while (Time.time < end)
                yield return null;
            if (animatorOnly)
                ctx.A.enabled = true;
            else
                ctx.Rig.Root.SetActive(true);
            ctx.Mark(2);
            if (walkAfter)
                ctx.Walk();
            yield return ctx.Wait(1.5f);
            ctx.Stop();
            yield return ctx.Wait(1f);
            yield return ctx.Expect(0, "Locomocion", 1.5f, "locomoción tras reactivar (" + what + ")");
        }

        private static IEnumerator Test09()
        {
            var metrics = new AnimQaMetrics(_thresholds, 9, "09_desactivar_activar");
            using var csv = OpenCsv("09_desactivar_activar");
            var runs = new List<QaRun>();
            void Add(string name, string steps, Func<QaCtx, IEnumerator> script) =>
                runs.Add(new QaRun { Name = name, Steps = steps, Start = Lane(runs.Count), Seed = runs.Count + 1, Script = script });
            IEnumerator MidJump(QaCtx c) { c.Walk(); yield return c.Wait(1.5f); c.D.PressJump(); yield return c.Wait(0.25f); }
            IEnumerator MidInteract(QaCtx c) { c.Walk(); yield return c.Wait(1.5f); c.D.PressInteract(); yield return c.Wait(0.15f); }
            IEnumerator MidKick(QaCtx c) { yield return c.Wait(0.5f); c.D.PressKick(); yield return c.Wait(0.2f); }
            IEnumerator MidWalk(QaCtx c) { c.Walk(); yield return c.Wait(1.7f); }
            IEnumerator MidLift(QaCtx c) { yield return c.Wait(0.5f); c.D.Carrying = true; yield return c.Wait(0.3f); }
            Add("Objeto_en_salto", "Caminar, saltar, desactivar el campista en el aire 0,5 s, reactivar caminando", c => Toggle(c, "salto", MidJump, false, true));
            Add("Objeto_en_interactuar", "Caminar, interactuar, desactivar 0,5 s a mitad, reactivar caminando", c => Toggle(c, "interactuar", MidInteract, false, true));
            Add("Objeto_en_patada", "Patear quieto, desactivar a mitad 0,5 s, reactivar", c => Toggle(c, "patada", MidKick, false, false));
            Add("Objeto_caminando", "Caminar, desactivar 0,5 s, reactivar caminando", c => Toggle(c, "caminar", MidWalk, false, true));
            Add("Objeto_alzando", "Alzar quieto, desactivar a mitad 0,5 s, reactivar", c => Toggle(c, "alzar", MidLift, false, false));
            Add("Animator_en_salto", "Caminar, saltar, apagar el Animator 0,5 s en el aire, encenderlo", c => Toggle(c, "salto", MidJump, true, true));
            Add("Animator_en_patada", "Patear, apagar el Animator 0,5 s, encenderlo", c => Toggle(c, "patada", MidKick, true, false));
            Add("Animator_caminando", "Caminar, apagar el Animator 0,5 s, encenderlo caminando", c => Toggle(c, "caminar", MidWalk, true, true));
            yield return Batch(runs, metrics, csv);
            yield return Close("09_desactivar_activar", "Prueba 9 — Desactivar y activar",
                "Apagar y prender el campista (GameObject) o solo su Animator en medio de una acción. Animator.keepAnimatorStateOnDisable del prefab: ver pierna.txt. El pop del primer frame tras reactivar cuenta como salto de pose.",
                metrics, runs);
        }

        // ---------------------------------------------------------------- 12. Poses de referencia

        private static readonly HumanBodyBones[] PoseBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        private const float PoseTolerance = 3f;

        private static IEnumerator Test12()
        {
            var metrics = new AnimQaMetrics(_thresholds, 12, "12_poses_referencia");
            var path = Path.Combine(ProjectRoot, "Docs", "animacion-ik", "qa", "poses-referencia.json");
            var baseline = File.Exists(path) ? File.ReadAllText(path) : null;
            var rig = CamperQaRig.Create("QA_Poses", Lane(0), 0f, true, false, 1, 64);
            yield return null;
            yield return null;
            var animator = rig.Animator;
            animator.speed = 0f;
            var states = new (string state, int layer)[]
            {
                ("Locomocion", 0), ("Salto", 0), ("Caida", 0), ("Aterrizaje", 0), ("Arranque", 0), ("Derrape", 0), ("Impaciencia", 0),
                ("Tropezon", 0), ("Patada", 0), ("AlzarGnomo", 0), ("LevantarseEspalda", 0), ("LevantarseBarriga", 0),
                ("AlzarBrazos", 1), ("Cargando", 1), ("Apuntando", 1), ("Foto", 1), ("Interactuar", 1),
            };
            var c = CultureInfo.InvariantCulture;
            var json = new StringBuilder();
            json.AppendLine("{");
            json.AppendLine("  \"note\": \"Camper reference poses: local rotations (quaternion x,y,z,w) of humanoid bones at normalized times 0, 0.25, 0.5, 0.75 of each state, with CamperIK active, Animator.speed 0, Movement 0, on flat ground. Generated by AnimQaSuite test 12.\",");
            json.AppendLine("  \"poses\": {");
            var compared = 0;
            var worst = 0f;
            var worstWhere = "";
            var first = true;
            foreach (var (state, layer) in states)
            {
                foreach (var t in new[] { 0f, 0.25f, 0.5f, 0.75f })
                {
                    animator.Play(Animator.StringToHash(layer == 0 ? state : "Locomocion"), 0, layer == 0 ? t : 0f);
                    animator.Play(Animator.StringToHash(layer == 1 ? state : "Libre"), 1, layer == 1 ? t : 0f);
                    for (var i = 0; i < 4; i++)
                        yield return null;
                    var key = state + "@" + t.ToString("0.00", c);
                    json.Append(first ? "" : ",\n").Append("    \"").Append(key).Append("\": [");
                    first = false;
                    for (var b = 0; b < PoseBones.Length; b++)
                    {
                        var bone = animator.GetBoneTransform(PoseBones[b]);
                        var q = bone != null ? bone.localRotation : Quaternion.identity;
                        json.Append(b == 0 ? "" : ", ").Append('[').Append(q.x.ToString("0.00000", c)).Append(',').Append(q.y.ToString("0.00000", c))
                            .Append(',').Append(q.z.ToString("0.00000", c)).Append(',').Append(q.w.ToString("0.00000", c)).Append(']');
                        if (baseline != null && TryBaseline(baseline, key, b, out var reference))
                        {
                            compared++;
                            var angle = Quaternion.Angle(q, reference);
                            if (angle > worst)
                            {
                                worst = angle;
                                worstWhere = key + " " + PoseBones[b];
                            }
                        }
                    }

                    json.Append(']');
                }
            }

            json.AppendLine();
            json.AppendLine("  }");
            json.AppendLine("}");
            rig.Destroy();
            var extra = new StringBuilder();
            if (baseline == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, json.ToString(), new UTF8Encoding(false));
                extra.AppendLine($"No había línea base: se grabó la actual en `Docs/animacion-ik/qa/poses-referencia.json` ({states.Length} estados × 4 tiempos × {PoseBones.Length} huesos). Las próximas corridas comparan contra ella con tolerancia {PoseTolerance}°. Para aprobar una pose nueva, borrar o reemplazar ese archivo.");
            }
            else
            {
                File.WriteAllText(Path.Combine(OutDir, "poses-actuales.json"), json.ToString(), new UTF8Encoding(false));
                extra.AppendLine($"Comparadas {compared} rotaciones contra la línea base; peor diferencia {worst:0.00}° ({worstWhere}); tolerancia {PoseTolerance}°.");
                if (worst > PoseTolerance)
                {
                    var f = default(ProbeFrame);
                    metrics.Evaluate(new List<ProbeFrame> { f }, "Poses", "Comparar contra poses-referencia.json",
                        new List<QaEvent> { new QaEvent { Metric = QaMetric.Rule, Value = worst, Context = "Pose de referencia: " + worstWhere, Detail = $"{worst:0.00}° > {PoseTolerance}°" } }, false);
                }
            }

            Finish("12_poses_referencia", "Prueba 12 — Poses de referencia", "Pose final (Animator + CamperIK) de cada estado a 0, 25, 50 y 75 % del clip, hueso por hueso.", metrics, null, extra.ToString());
        }

        private static bool TryBaseline(string json, string key, int bone, out Quaternion q)
        {
            q = Quaternion.identity;
            var at = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (at < 0)
                return false;
            var open = json.IndexOf('[', at);
            var index = open + 1;
            for (var b = 0; b <= bone; b++)
            {
                index = json.IndexOf('[', index);
                if (index < 0)
                    return false;
                if (b < bone)
                    index = json.IndexOf(']', index) + 1;
            }

            var close = json.IndexOf(']', index);
            var parts = json.Substring(index + 1, close - index - 1).Split(',');
            if (parts.Length != 4)
                return false;
            var c = CultureInfo.InvariantCulture;
            q = new Quaternion(float.Parse(parts[0], c), float.Parse(parts[1], c), float.Parse(parts[2], c), float.Parse(parts[3], c));
            return true;
        }

        // ---------------------------------------------------------------- 13. Costo del IK

        private static IEnumerator Test13()
        {
            var metrics = new AnimQaMetrics(_thresholds, 13, "13_costo_ik") { JudgeCost = true };
            using var csv = OpenCsv("13_costo_ik");
            var runs = new List<QaRun>
            {
                new QaRun
                {
                    Name = "Costo_irregular", Start = AnimQaArena.LaneStart(AnimQaArena.Lane.Irregular) + Vector3.up * 0.05f, Capacity = 1500,
                    Steps = "Un solo campista: caminar y correr por el suelo irregular midiendo el tiempo de CamperIK por frame",
                    Script = ctx => Course(ctx, false),
                },
            };
            yield return Batch(runs, metrics, csv);
            var ms = new List<float>();
            foreach (var f in runs[0].Frames)
            {
                if (f.IKTicks > 0)
                    ms.Add((float)(f.IKTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency));
            }

            ms.Sort();
            var c = CultureInfo.InvariantCulture;
            var extra = ms.Count == 0 ? "Sin muestras de tiempo." :
                $"Tiempo de CamperIK por frame (solo su código: OnAnimatorIK + LateUpdate; el solver interno de Mecanim no se puede medir desde script): media {Average(ms).ToString("0.0000", c)} ms, p50 {ms[ms.Count / 2].ToString("0.0000", c)} ms, p95 {ms[(int)(ms.Count * 0.95f)].ToString("0.0000", c)} ms, máx {ms[ms.Count - 1].ToString("0.0000", c)} ms, sobre {ms.Count} frames. Medido en el editor en batchmode ({SystemInfo.processorType}); confirmar en la máquina objetivo.";
            Finish("13_costo_ik", "Prueba 13 — Costo del IK", "Cronómetro (Stopwatch) dentro de CamperIK, un campista caminando por suelo irregular.", metrics, runs, extra);
        }

        private static float Average(List<float> values)
        {
            var sum = 0f;
            foreach (var v in values)
                sum += v;
            return values.Count > 0 ? sum / values.Count : 0f;
        }
    }
}
#endif
