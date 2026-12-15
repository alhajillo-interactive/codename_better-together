// Animation QA of the camper, test 1 of the quality manual (Docs/animacion-ik/manual-calidad.md, 2.4): import settings.
// Reads (never changes) the camper model, the Mixamo sources the cartoon clips are built from, the generated clips and the
// Animator Controller, and checks what the manual lists: one avatar from the T-pose model, root motion settings, Loop Pose,
// compression, Optimize Game Objects, Write Defaults coherent, Foot IK per state and the LeftFootIK / RightFootIK curves.
// Writes 01_importacion.csv / .md / .bugs.tsv next to the Play mode reports (Logs/anim-qa/<date>/ or $ANIM_QA_OUT) and fails
// if any check fails. Run with Tools/anim-qa.ps1.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BetterTogether.Tests
{
    public class CamperAnimImportTests
    {
        private const string ModelPath = "Assets/_Project/Models/V2/CampistaFinal/CampistaFinal.fbx";
        private const string MixamoFolder = "Assets/_Project/Models/CampistaAnimations/Mixamo";
        private const string ControllerPath = "Assets/_Project/Models/V2/CampistaFinal/Animaciones/CampistaFinal.controller";
        private static readonly string[] LocomotionClips = { "Campista_Idle", "Campista_Caminar", "Campista_Trote", "Campista_Correr" };

        private sealed class Check
        {
            public string Asset, Name, Value, Expected, Severity, Note;
            public int Owner;
            public bool Pass;
        }

        private readonly List<Check> _checks = new List<Check>();

        private void Add(string asset, string name, object value, object expected, bool pass, string severity, int owner, string note = "")
        {
            _checks.Add(new Check
            {
                Asset = asset, Name = name, Value = Convert.ToString(value, CultureInfo.InvariantCulture), Expected = Convert.ToString(expected, CultureInfo.InvariantCulture),
                Pass = pass, Severity = severity, Owner = owner, Note = note,
            });
        }

        private static string OutDir()
        {
            var env = Environment.GetEnvironmentVariable("ANIM_QA_OUT");
            var project = Directory.GetParent(Application.dataPath).FullName;
            var dir = !string.IsNullOrEmpty(env) ? env : Path.Combine(project, "Logs", "anim-qa", DateTime.Now.ToString("yyyy-MM-dd"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        [Test]
        public void T01_Importacion()
        {
            _checks.Clear();
            var model = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            Assert.IsNotNull(model, "No se encontró " + ModelPath);
            var modelAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath);
            Add(ModelPath, "Rig", model.animationType, ModelImporterAnimationType.Human, model.animationType == ModelImporterAnimationType.Human, "P0", 3);
            Add(ModelPath, "Avatar Definition", model.avatarSetup, ModelImporterAvatarSetup.CreateFromThisModel, model.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel, "P1", 3);
            Add(ModelPath, "Avatar válido y humanoide", modelAvatar != null && modelAvatar.isValid && modelAvatar.isHuman, true, modelAvatar != null && modelAvatar.isValid && modelAvatar.isHuman, "P0", 3);
            Add(ModelPath, "Optimize Game Objects", model.optimizeGameObjects, false, !model.optimizeGameObjects, "P1", 3, "Activado retrasa un frame los objetivos del IK");
            if (modelAvatar != null && modelAvatar.isHuman)
            {
                var hd = model.humanDescription;
                Add(ModelPath, "Translation DoF", hd.hasTranslationDoF, false, !hd.hasTranslationDoF, "P2", 3);
                Add(ModelPath, "Leg Stretch (avatar)", hd.legStretch.ToString("0.00", CultureInfo.InvariantCulture), "informativo", true, "P3", 3, "Mecanim estira la pierna hasta este valor para que la rodilla no salte");
                Add(ModelPath, "Feet Spacing (avatar)", hd.feetSpacing.ToString("0.00", CultureInfo.InvariantCulture), "informativo", true, "P3", 3);
            }

            // Mixamo sources (the cartoon clips are resampled from their muscle curves, so their avatar and import matter).
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { MixamoFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer == null)
                    continue;
                var name = Path.GetFileName(path);
                Add(name, "Rig", importer.animationType, ModelImporterAnimationType.Human, importer.animationType == ModelImporterAnimationType.Human, "P1", 3);
                var copies = importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && importer.sourceAvatar == modelAvatar;
                Add(name, "Avatar Definition", importer.avatarSetup + (importer.sourceAvatar != null ? " (" + importer.sourceAvatar.name + ")" : ""),
                    "CopyFromOther (avatar del modelo en T-pose)", copies, "P2", 3, "Un avatar por FBX de Mixamo: el retarget puede mover pies");
                Add(name, "Compresión", importer.animationCompression, ModelImporterAnimationCompression.Off,
                    importer.animationCompression == ModelImporterAnimationCompression.Off, "P2", 3, "La compresión deja deslizamiento residual");
                foreach (var clip in importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations)
                {
                    var label = name + ":" + clip.name;
                    Add(label, "Root rotación horneada (Bake Into Pose)", clip.lockRootRotation, "informativo", true, "P3", 3);
                    Add(label, "Root Y horneada", clip.lockRootHeightY, "informativo", true, "P3", 3);
                    Add(label, "Root XZ horneada", clip.lockRootPositionXZ, "informativo", true, "P3", 3);
                }
            }

            // Generated clips and the controller.
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.IsNotNull(controller, "No se encontró " + ControllerPath);
            var seen = new HashSet<AnimationClip>();
            foreach (var clip in controller.animationClips)
            {
                if (!seen.Add(clip))
                    continue;
                var s = AnimationUtility.GetAnimationClipSettings(clip);
                var loco = Array.IndexOf(LocomotionClips, clip.name) >= 0;
                if (s.loopTime)
                {
                    Add(clip.name, "Loop Pose", s.loopBlend, true, s.loopBlend, "P2", 4, "El builder cierra la costura a mano (CloseSeam); Loop Pose apagado");
                    Add(clip.name, "Root rotación horneada en el ciclo", s.loopBlendOrientation, true, s.loopBlendOrientation, "P2", 3);
                    Add(clip.name, "Root Y horneada en el ciclo", s.loopBlendPositionY, true, s.loopBlendPositionY, "P2", 3);
                }

                if (loco)
                    Add(clip.name, "Root XZ (descartada por applyRootMotion=false)", s.loopBlendPositionXZ ? "horneada" : "root motion", "informativo", true, "P3", 3);
                var hasLeft = false;
                var hasRight = false;
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    hasLeft |= binding.propertyName == "LeftFootIK";
                    hasRight |= binding.propertyName == "RightFootIK";
                }

                Add(clip.name, "Curvas LeftFootIK / RightFootIK", hasLeft && hasRight ? "sí" : "no", "sí", hasLeft && hasRight, "P2", 4, "Peso del IK por pie = estado × curva × contacto (manual 2.1)");
            }

            for (var layer = 0; layer < controller.layers.Length; layer++)
            {
                var l = controller.layers[layer];
                Add("Capa " + l.name, "IK Pass", l.iKPass, "informativo", true, "P3", 5);
                bool? writeDefaults = null;
                var mixed = false;
                foreach (var child in l.stateMachine.states)
                {
                    var st = child.state;
                    if (writeDefaults.HasValue && writeDefaults.Value != st.writeDefaultValues)
                        mixed = true;
                    writeDefaults ??= st.writeDefaultValues;
                    Add("Estado " + st.name, "Foot IK del estado", st.iKOnFeet, "decidido por estado", true, "P3", 5);
                    foreach (var t in st.transitions)
                    {
                        var duration = t.hasFixedDuration ? t.duration : t.duration * ((st.motion as AnimationClip)?.length ?? 1f);
                        Add("Transición " + st.name + "->" + (t.destinationState != null ? t.destinationState.name : "Exit"), "Duración (s)",
                            duration.ToString("0.000", CultureInfo.InvariantCulture), "0,10–0,25 (puerta etapa 5, informativo)", true, "P3", 5,
                            duration < 0.1f || duration > 0.25f ? "fuera del rango del manual" : "");
                    }
                }

                Add("Capa " + l.name, "Write Defaults coherente", mixed ? "mezclado" : (writeDefaults == true ? "todo activado" : "todo desactivado"), "sin mezclar", !mixed, "P1", 5);
                foreach (var t in l.stateMachine.anyStateTransitions)
                    Add("Any State->" + t.destinationState.name, "Can Transition To Self", t.canTransitionToSelf, false, !t.canTransitionToSelf, "P1", 5, "Con un bool sostenido reinicia el estado cada frame");
            }

            var model2 = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var animator = model2 != null ? model2.GetComponent<Animator>() : null;
            if (animator != null)
                Add(ModelPath, "Animator.keepAnimatorStateOnDisable", animator.keepAnimatorStateOnDisable, "informativo (ver prueba 9)", true, "P3", 5);

            Write();
            var failures = new StringBuilder();
            foreach (var c in _checks)
            {
                if (!c.Pass)
                    failures.Append(c.Asset).Append(" — ").Append(c.Name).Append(": ").Append(c.Value).Append(" (esperado ").Append(c.Expected).Append("); ");
            }

            if (failures.Length > 0)
                Assert.Fail("Prueba 1 — Importación: " + failures);
        }

        private void Write()
        {
            var dir = OutDir();
            var csv = new StringBuilder("asset,check,value,expected,pass,severity,owner_stage,note\n");
            foreach (var c in _checks)
                csv.Append(Q(c.Asset)).Append(',').Append(Q(c.Name)).Append(',').Append(Q(c.Value)).Append(',').Append(Q(c.Expected)).Append(',')
                    .Append(c.Pass ? 1 : 0).Append(',').Append(c.Severity).Append(',').Append(c.Owner).Append(',').Append(Q(c.Note)).Append('\n');
            File.WriteAllText(Path.Combine(dir, "01_importacion.csv"), csv.ToString(), new UTF8Encoding(false));

            // Failures grouped by check (one bug per kind of problem).
            var groups = new Dictionary<string, List<Check>>();
            foreach (var c in _checks)
            {
                if (c.Pass)
                    continue;
                if (!groups.TryGetValue(c.Name, out var list))
                    groups[c.Name] = list = new List<Check>();
                list.Add(c);
            }

            var total = _checks.Count;
            var failed = 0;
            foreach (var c in _checks)
                failed += c.Pass ? 0 : 1;
            var md = new StringBuilder();
            md.AppendLine("## Prueba 1 — Importación");
            md.AppendLine();
            md.AppendLine("Script de editor (EditMode) que lee los ajustes de importación del modelo, de los FBX de Mixamo de los que salen los clips, de los clips generados y del Animator Controller. No cambia nada.");
            md.AppendLine();
            md.AppendLine($"Comprobaciones: {total}. Fallan: {failed}. Resultado: **{(failed == 0 ? "aprueba" : "falla")}**. CSV: `01_importacion.csv` (incluye las informativas: horneado de root, Foot IK por estado, duración de cada transición).");
            md.AppendLine();
            md.AppendLine("| Comprobación | Resultado | Activos que fallan | Ejemplo | Esperado | Gravedad | Etapa |");
            md.AppendLine("|---|---|---|---|---|---|---|");
            var tsv = new StringBuilder();
            foreach (var pair in groups)
            {
                var first = pair.Value[0];
                md.Append("| ").Append(pair.Key).Append(" | **falla** | ").Append(pair.Value.Count).Append(" | ").Append(first.Asset).Append(": ").Append(first.Value)
                    .Append(" | ").Append(first.Expected).Append(" | ").Append(first.Severity).Append(" | ").Append(first.Owner).AppendLine(" |");
                var assets = new StringBuilder();
                foreach (var c in pair.Value)
                    assets.Append(c.Asset).Append(' ');
                tsv.Append("01_importacion\t").Append(first.Severity).Append("\tImportación: ").Append(pair.Key).Append('\t').Append("(importación)")
                    .Append('\t').Append(first.Owner).Append('\t').Append(pair.Value.Count).Append('\t').Append(CountChecks(pair.Key)).Append("\t0\t")
                    .Append(first.Value).Append("\t\t").Append(first.Asset).Append("\t-1\t\t").Append(("Revisar en el Inspector: " + assets + first.Note).Replace('\t', ' '))
                    .Append('\t').Append(first.Expected).Append('\n');
            }

            if (groups.Count == 0)
                md.AppendLine("| (todas) | aprueba | 0 | | | | |");
            File.WriteAllText(Path.Combine(dir, "01_importacion.md"), md.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(dir, "01_importacion.bugs.tsv"), tsv.ToString(), new UTF8Encoding(false));
        }

        private int CountChecks(string name)
        {
            var n = 0;
            foreach (var c in _checks)
                n += c.Name == name ? 1 : 0;
            return n;
        }

        private static string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
    }
}
