// V2 trailer, optimizacion-1: the intro's rendering cost, without changing the picture.
//  1. Every cut's camera is sampled (many instants per cut) against every renderer of the sets and the cast. Frustum only, no
//     occlusion test: conservative on purpose (whatever could be in frame stays).
//  2. Renderers no camera sees (and that cannot throw a shadow into a frame) are removed, with the empty objects they leave.
//  3. Whole decor blocks switch on only in the cuts that see them (ActivationTrack on the block, with a small time pad).
//  4. The cloned LivingPlants stop looking for a PlantToucher; shadow casting is off where it can never reach a frame.
// It runs after the scene is saved: it samples the pristine scene (sampling scrubs the Timeline and so changes scene state), keeps
// only the decisions (hierarchy index paths), reopens the saved scene and applies them, so nothing else in the scene is touched.
using System.Collections.Generic;
using System.Text;
using BetterTogether.Cinematics.Intro;
using BetterTogether.Environment;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace BetterTogether.EditorTools.V2
{
    public static partial class IntroSceneBuilder
    {
        /// <summary>Set to true (before <see cref="Build"/>) to get the scene without the optimization pass, to compare against.</summary>
        public static bool SkipOptimize;
        /// <summary>Report of the last optimization pass (counts per set, units and the cost before and after).</summary>
        public static string LastOptimizeReport = "";

        // Balance of the pass (all in metres, seconds or fractions).
        private const float OptSampleStep = 0.15f;
        private const float OptFovMargin = 1.03f;
        private const float OptFovExtraDegrees = 1f;
        private const float OptAspect = 1.85f; // 16:9 (1.78) plus a little; the trailer is rendered at 16:9.
        private const float OptShadowDistance = 55f; // URP shadow distance (50) plus a margin.
        private const float OptTinyShadowSize = 0.3f;
        private const float OptActivationPad = 0.1f;
        private const float OptMergeGap = 0.25f;
        private const int OptMinUnitRenderers = 30;
        private const int OptMinUnitTriangles = 20000;
        private const int OptSplitRenderers = 250;
        private const int OptSplitTriangles = 300000;

        private sealed class OptUnit
        {
            public int[] Path;
            public string Name;
            public readonly List<(double from, double to)> Spans = new();
            public int Renderers;
            public int ActiveCuts;
            public string CutList = "";
        }

        private static readonly HashSet<System.Type> OptPure = new()
        {
            typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(LivingPlant), typeof(IntroAmbientMotion),
        };

        private static int[] OptPathOf(Transform t)
        {
            var list = new List<int>();
            for (; t != null; t = t.parent)
                list.Add(t.GetSiblingIndex());
            list.Reverse();
            return list.ToArray();
        }

        private static GameObject OptResolve(Scene scene, int[] path)
        {
            var roots = scene.GetRootGameObjects();
            var t = roots[path[0]].transform;
            for (var i = 1; i < path.Length; i++)
                t = t.GetChild(path[i]);
            return t.gameObject;
        }

        private static readonly Dictionary<Mesh, int> OptMeshTriangles = new();

        private static int OptTriangles(Renderer r)
        {
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr)
                mesh = smr.sharedMesh;
            else if (r.TryGetComponent<MeshFilter>(out var mf))
                mesh = mf.sharedMesh;
            if (mesh == null)
                return 0;
            if (!OptMeshTriangles.TryGetValue(mesh, out var count))
            {
                for (var i = 0; i < mesh.subMeshCount; i++)
                    count += (int)(mesh.GetIndexCount(i) / 3);
                OptMeshTriangles[mesh] = count;
            }

            return count;
        }

        /// <summary>Renderers, triangles, distinct materials, transforms and living plants under the intro root.</summary>
        private static string OptCount(Transform root)
        {
            var mats = new HashSet<Material>();
            long tris = 0;
            var renderers = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                renderers++;
                tris += OptTriangles(r);
                foreach (var m in r.sharedMaterials)
                    if (m != null)
                        mats.Add(m);
            }

            return $"renderers={renderers} triangles={tris} materials={mats.Count} transforms={root.GetComponentsInChildren<Transform>(true).Length} " +
                   $"plants={root.GetComponentsInChildren<LivingPlant>(true).Length} ambient={root.GetComponentsInChildren<IntroAmbientMotion>(true).Length}";
        }

        private static Bounds OptWorldBounds(Renderer r)
        {
            if (r is SkinnedMeshRenderer || r is ParticleSystemRenderer)
            {
                var wb = r.bounds;
                wb.Expand(1f);
                return wb;
            }

            var lb = r.localBounds;
            var m = r.transform.localToWorldMatrix;
            var c = lb.center;
            var e = lb.extents;
            var first = true;
            var b = new Bounds();
            for (var i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                if (first)
                {
                    b = new Bounds(p, Vector3.zero);
                    first = false;
                }
                else
                    b.Encapsulate(p);
            }

            return b;
        }

        private static bool OptUnder(Transform t, HashSet<Transform> roots)
        {
            for (; t != null; t = t.parent)
                if (roots.Contains(t))
                    return true;
            return false;
        }

        private static void OptimizeSavedScene()
        {
            if (SkipOptimize)
                return;
            var director = Object.FindFirstObjectByType<PlayableDirector>();
            var camera = Camera.main;
            var brain = camera != null ? camera.GetComponent<CinemachineBrain>() : null;
            if (director == null || brain == null || _cuts.Count == 0 || _sun == null)
            {
                Debug.LogError($"{LogPrefix} Optimize: scene not ready.");
                return;
            }

            var report = new StringBuilder();
            var timeline = (TimelineAsset)director.playableAsset;
            report.AppendLine("Before: " + OptCount(_root));
            var rootsBefore = _root.GetComponentsInChildren<Transform>(true).Length;

            // ---------- Scope: the sets and the cast ----------
            var scopeRoots = new List<Transform>();
            foreach (Transform child in _root)
                if (child.name.StartsWith("Set_") || child.name == "Actores")
                    scopeRoots.Add(child);
            var rends = new List<Renderer>();
            var ownerOf = new List<int>();
            for (var s = 0; s < scopeRoots.Count; s++)
                foreach (var r in scopeRoots[s].GetComponentsInChildren<Renderer>(true))
                {
                    rends.Add(r);
                    ownerOf.Add(s);
                }

            var count = rends.Count;
            var inactiveAtStart = new HashSet<Transform>();
            foreach (var root in scopeRoots)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (!t.gameObject.activeSelf)
                        inactiveAtStart.Add(t);

            // Objects the Timeline moves or shows (bound) or that other components point at (referenced) are never removed.
            var bound = new HashSet<Transform>();
            var activationTargets = new HashSet<Transform>();
            foreach (var output in timeline.outputs)
            {
                var target = director.GetGenericBinding(output.sourceObject);
                var tr = target is GameObject g ? g.transform : target is Component c ? c.transform : null;
                if (tr == null)
                    continue;
                bound.Add(tr);
                if (output.sourceObject is ActivationTrack)
                    activationTargets.Add(tr);
            }

            var protectedRoots = new HashSet<Transform>(bound);
            foreach (var comp in Object.FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (comp is Transform || comp is Renderer || comp is MeshFilter || comp is LivingPlant || comp is IntroAmbientMotion || comp is ParticleSystem
                    || comp is Collider || comp is CanvasRenderer || comp is UnityEngine.UI.Graphic)
                    continue;
                var so = new SerializedObject(comp);
                var it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference)
                        continue;
                    var v = it.objectReferenceValue;
                    if (v is GameObject rg)
                        protectedRoots.Add(rg.transform);
                    else if (v is Component rc)
                        protectedRoots.Add(rc.transform);
                }
            }

            // Padding per renderer: sway, ambient motion (orbits, drifts) and dynamic objects move the bounds a little.
            var pad = new float[count];
            var dynamic = new bool[count];
            var isProtected = new bool[count];
            var particle = new bool[count];
            var casts = new bool[count];
            var bounds = new Bounds[count];
            var ambient = new Dictionary<Transform, (bool moves, float amount)>();
            foreach (var motion in Object.FindObjectsByType<IntroAmbientMotion>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(motion);
                var kind = so.FindProperty("_kind").enumValueIndex;
                var amount = so.FindProperty("_amount").floatValue;
                var bounce = so.FindProperty("_bounce").floatValue;
                // Orbit (2) and Drift (3) travel; Bob (0) and Flap (1) only rotate.
                ambient[motion.transform] = kind >= 2 ? (true, 2f * (amount + bounce)) : (false, 0f);
            }

            for (var i = 0; i < count; i++)
            {
                var r = rends[i];
                particle[i] = r is ParticleSystemRenderer;
                dynamic[i] = r is SkinnedMeshRenderer || particle[i] || OptUnder(r.transform, bound);
                isProtected[i] = particle[i] || r is SkinnedMeshRenderer || OptUnder(r.transform, protectedRoots);
                casts[i] = r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                bounds[i] = OptWorldBounds(r);
                var size = bounds[i].size.magnitude;
                var p = 0.5f + 0.04f * size + (dynamic[i] ? 1f : 0f);
                for (var t = r.transform; t != null; t = t.parent)
                    if (ambient.TryGetValue(t, out var a))
                        p += a.moves ? a.amount : 0.5f * size;
                if (particle[i])
                    p += 5f;
                pad[i] = p;
            }

            // ---------- Sampling ----------
            var cuts = _cuts.Count;
            var relevant = new bool[count, cuts];
            var shadowAny = new bool[count];
            var visibleAny = new bool[count];
            var planes = new Plane[6];
            var shadowPlanes = new Plane[6];
            var visible = new bool[count];
            var previousUpdate = brain.UpdateMethod;
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            var samples = 0;
            for (var cut = 0; cut < cuts; cut++)
            {
                var start = _cuts[cut].Start;
                var end = cut == cuts - 1 ? System.Math.Max(_cuts[cut].End, director.duration) : _cuts[cut].End;
                var n = Mathf.Max(5, Mathf.CeilToInt((float)(end - start) / OptSampleStep));
                for (var k = 0; k <= n; k++)
                {
                    // Start and end are included; the exact end already belongs to the next cut's camera.
                    var time = k == n ? end - 0.001 : start + (end - start) * k / n;
                    director.time = time;
                    director.Evaluate();
                    brain.ManualUpdate();
                    samples++;
                    var camPos = camera.transform.position;
                    var fov = Mathf.Min(170f, camera.fieldOfView * OptFovMargin + OptFovExtraDegrees);
                    var view = camera.worldToCameraMatrix;
                    GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(fov, OptAspect, camera.nearClipPlane, camera.farClipPlane) * view, planes);
                    GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(fov, OptAspect, camera.nearClipPlane, OptShadowDistance) * view, shadowPlanes);
                    var light = _sun.transform.forward;
                    var ground = camPos.y - 100f;
                    var anyGround = false;
                    for (var i = 0; i < count; i++)
                    {
                        if (dynamic[i])
                            bounds[i] = OptWorldBounds(rends[i]);
                        var b = bounds[i];
                        b.Expand(pad[i] * 2f);
                        visible[i] = GeometryUtility.TestPlanesAABB(planes, b);
                        if (visible[i] && bounds[i].SqrDistance(camPos) < OptShadowDistance * OptShadowDistance && (!anyGround || bounds[i].min.y < ground))
                        {
                            ground = bounds[i].min.y;
                            anyGround = true;
                        }
                    }

                    for (var i = 0; i < count; i++)
                    {
                        var shadowHit = false;
                        if (casts[i])
                        {
                            var b = bounds[i];
                            b.Expand(pad[i] * 2f);
                            var drop = b.max.y - ground;
                            var length = drop <= 0f ? 0f : light.y < -0.05f ? Mathf.Min(300f, drop / -light.y) : 300f;
                            // The shadow volume is the box dragged along the light: tested in steps (one box for the whole
                            // sweep is far too generous for a diagonal sun).
                            const int steps = 8;
                            for (var step = 0; step <= steps && !shadowHit; step++)
                            {
                                var moved = new Bounds(b.center + light * (length * step / steps), b.size);
                                if (step > 0)
                                    moved.Expand(length / steps);
                                shadowHit = GeometryUtility.TestPlanesAABB(shadowPlanes, moved);
                            }

                            if (shadowHit)
                                shadowAny[i] = true;
                        }

                        if (visible[i])
                            visibleAny[i] = true;
                        if (visible[i] || shadowHit)
                            relevant[i, cut] = true;
                    }
                }
            }

            brain.UpdateMethod = previousUpdate;
            var nProtected = 0;
            var nRelevant = 0;
            var nBound = 0;
            var nVisible = 0;
            var nShadowOnly = 0;
            for (var i = 0; i < count; i++)
            {
                if (isProtected[i])
                    nProtected++;
                if (OptUnder(rends[i].transform, bound))
                    nBound++;
                if (visibleAny[i])
                    nVisible++;
                else if (shadowAny[i])
                    nShadowOnly++;
                for (var cut = 0; cut < cuts; cut++)
                    if (relevant[i, cut])
                    {
                        nRelevant++;
                        break;
                    }
            }

            report.AppendLine($"Protected {nProtected} (under timeline-bound {nBound}), relevant in some cut {nRelevant} (seen {nVisible}, shadow only {nShadowOnly}), inactive at start {inactiveAtStart.Count}.");
            report.AppendLine($"Sampled {samples} instants in {cuts} cuts, {count} renderers in scope.");

            // ---------- Removal ----------
            var removeCandidates = new List<int>();
            for (var i = 0; i < count; i++)
            {
                var any = false;
                for (var cut = 0; cut < cuts && !any; cut++)
                    any = relevant[i, cut];
                if (!any && !isProtected[i] && !inactiveAtStart.Contains(rends[i].transform))
                    removeCandidates.Add(i);
            }

            removeCandidates.Sort((a, b) => OptDepth(rends[b].transform).CompareTo(OptDepth(rends[a].transform)));
            var doomed = new HashSet<GameObject>();
            var componentsOnly = new List<int>();
            foreach (var i in removeCandidates)
            {
                var go = rends[i].gameObject;
                if (OptCanRemove(go, doomed, protectedRoots, scopeRoots))
                {
                    doomed.Add(go);
                    // Climb: an object left with nothing but removed children goes too.
                    for (var parent = go.transform.parent; parent != null && !scopeRoots.Contains(parent); parent = parent.parent)
                    {
                        if (!OptCanRemoveEmpty(parent.gameObject, doomed, protectedRoots))
                            break;
                        doomed.Add(parent.gameObject);
                    }
                }
                else
                    componentsOnly.Add(i);
            }

            var removedPerSet = new int[scopeRoots.Count];
            var keptPerSet = new int[scopeRoots.Count];
            var alive = new bool[count];
            for (var i = 0; i < count; i++)
            {
                var gone = OptIsDoomed(rends[i].transform, doomed) || componentsOnly.Contains(i);
                alive[i] = !gone;
                if (gone)
                    removedPerSet[ownerOf[i]]++;
                else
                    keptPerSet[ownerOf[i]]++;
            }

            // ---------- Shadows ----------
            var shadowsOff = new List<int[]>();
            var offReach = 0;
            var offTiny = 0;
            for (var i = 0; i < count; i++)
            {
                if (!alive[i] || !casts[i] || particle[i])
                    continue;
                var tiny = bounds[i].size.x < OptTinyShadowSize && bounds[i].size.y < OptTinyShadowSize && bounds[i].size.z < OptTinyShadowSize;
                if (shadowAny[i] && !tiny)
                    continue;
                if (tiny)
                    offTiny++;
                else
                    offReach++;
                shadowsOff.Add(OptPathOf(rends[i].transform));
            }

            // ---------- Activation units ----------
            var rendererIndex = new Dictionary<Renderer, int>();
            for (var i = 0; i < count; i++)
                rendererIndex[rends[i]] = i;
            var pureCache = new Dictionary<Transform, bool>();
            var units = new List<OptUnit>();
            foreach (var root in scopeRoots)
                CollectUnits(root, true);

            void CollectUnits(Transform node, bool isScopeRoot)
            {
                if (!node.gameObject.activeSelf || inactiveAtStart.Contains(node))
                    return;
                var (rc, tc) = AliveCount(node);
                if (rc == 0)
                    return;
                if (!activationTargets.Contains(node) && Pure(node))
                {
                    var big = rc > OptSplitRenderers || tc > OptSplitTriangles;
                    var candidates = 0;
                    if (big)
                        foreach (Transform child in node)
                        {
                            var (crc, ctc) = AliveCount(child);
                            if (crc >= OptMinUnitRenderers || ctc >= OptMinUnitTriangles)
                                candidates++;
                        }

                    if (!big || candidates < 2)
                    {
                        if (rc >= OptMinUnitRenderers || tc >= OptMinUnitTriangles)
                            AddUnit(node);
                        return;
                    }
                }

                foreach (Transform child in node)
                    CollectUnits(child, false);
            }

            (int renderers, long tris) AliveCount(Transform node)
            {
                var rc = 0;
                long tc = 0;
                foreach (var r in node.GetComponentsInChildren<Renderer>(true))
                    if (rendererIndex.TryGetValue(r, out var idx) && alive[idx])
                    {
                        rc++;
                        tc += OptTriangles(r);
                    }

                return (rc, tc);
            }

            bool Pure(Transform node)
            {
                if (pureCache.TryGetValue(node, out var known))
                    return known;
                var pure = true;
                foreach (var c in node.GetComponents<Component>())
                    if (c != null && !OptPure.Contains(c.GetType()))
                    {
                        pure = false;
                        break;
                    }

                if (pure)
                    foreach (Transform child in node)
                        if (!Pure(child))
                        {
                            pure = false;
                            break;
                        }

                pureCache[node] = pure;
                return pure;
            }

            void AddUnit(Transform node)
            {
                var unit = new OptUnit { Path = OptPathOf(node), Name = node.name };
                var rel = new bool[cuts];
                foreach (var r in node.GetComponentsInChildren<Renderer>(true))
                    if (rendererIndex.TryGetValue(r, out var idx) && alive[idx])
                    {
                        unit.Renderers++;
                        for (var cut = 0; cut < cuts; cut++)
                            rel[cut] |= relevant[idx, cut];
                    }

                for (var cut = 0; cut < cuts; cut++)
                    if (rel[cut])
                    {
                        unit.ActiveCuts++;
                        unit.CutList += cut + ",";
                    }
                if (unit.ActiveCuts == cuts)
                    return; // always on: no track.
                var duration = director.duration;
                for (var cut = 0; cut < cuts; cut++)
                {
                    if (!rel[cut])
                        continue;
                    var from = System.Math.Max(0.0, _cuts[cut].Start - OptActivationPad);
                    var to = cut == cuts - 1 ? duration : System.Math.Min(duration, _cuts[cut].End + OptActivationPad);
                    var last = unit.Spans.Count - 1;
                    if (last >= 0 && from - unit.Spans[last].to <= OptMergeGap)
                        unit.Spans[last] = (unit.Spans[last].from, to);
                    else
                        unit.Spans.Add((from, to));
                }

                units.Add(unit);
            }

            // ---------- Reopen the saved scene and apply ----------
            var removeGo = new List<int[]>();
            foreach (var g in doomed)
                removeGo.Add(OptPathOf(g.transform));
            var removeComps = new List<int[]>();
            foreach (var i in componentsOnly)
                removeComps.Add(OptPathOf(rends[i].transform));
            var scopeNames = new List<string>();
            foreach (var root in scopeRoots)
                scopeNames.Add(root.name);

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var introRoot = GameObject.Find("Intro").transform;
            if (introRoot.GetComponentsInChildren<Transform>(true).Length != rootsBefore)
            {
                Debug.LogError($"{LogPrefix} Optimize: the reopened scene differs from the sampled one ({introRoot.GetComponentsInChildren<Transform>(true).Length} vs {rootsBefore} transforms); nothing applied.");
                return;
            }

            // Resolve everything first (deleting shifts sibling indexes), then delete.
            var goList = new List<GameObject>();
            foreach (var p in removeGo)
                goList.Add(OptResolve(scene, p));
            var compList = new List<GameObject>();
            foreach (var p in removeComps)
                compList.Add(OptResolve(scene, p));
            var offList = new List<Renderer>();
            foreach (var p in shadowsOff)
                offList.Add(OptResolve(scene, p).GetComponent<Renderer>());
            var unitObjects = new List<GameObject>();
            foreach (var u in units)
                unitObjects.Add(OptResolve(scene, u.Path));

            foreach (var g in compList)
            {
                if (g.TryGetComponent<Renderer>(out var rr))
                    Object.DestroyImmediate(rr);
                if (g.TryGetComponent<MeshFilter>(out var mf))
                    Object.DestroyImmediate(mf);
            }

            foreach (var r in offList)
                if (r != null)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var g in goList)
                if (g != null)
                    Object.DestroyImmediate(g);

            // Plants of the intro never react to anyone: no PlantToucher search per frame.
            var plants = 0;
            foreach (var plant in introRoot.GetComponentsInChildren<LivingPlant>(true))
            {
                var so = new SerializedObject(plant);
                plant.ConfigureReaction(0f, so.FindProperty("_squash").floatValue, so.FindProperty("_lean").floatValue,
                    so.FindProperty("_burst").objectReferenceValue as ParticleSystem, so.FindProperty("_burstCount").intValue);
                EditorUtility.SetDirty(plant);
                plants++;
            }

            // Activation tracks, in the cast group.
            director = Object.FindFirstObjectByType<PlayableDirector>();
            timeline = (TimelineAsset)director.playableAsset;
            GroupTrack castGroup = null;
            foreach (var track in timeline.GetRootTracks())
                if (track is GroupTrack group && group.name == "Actores y atrezo")
                    castGroup = group;
            for (var u = 0; u < units.Count; u++)
            {
                var go = unitObjects[u];
                var track = timeline.CreateTrack<ActivationTrack>(castGroup, go.name + " (decorado)");
                director.SetGenericBinding(track, go);
                foreach (var (from, to) in units[u].Spans)
                {
                    var clip = track.CreateDefaultClip();
                    clip.start = from;
                    clip.duration = System.Math.Max(1.0 / 60.0, to - from);
                    clip.displayName = "visible";
                }
            }

            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            report.AppendLine("After: " + OptCount(introRoot));
            report.AppendLine($"Removed renderers: {removedPerSet.Length} scopes; living plants without reaction: {plants}; shadows off: {offReach} unreachable + {offTiny} tiny.");
            for (var s = 0; s < scopeNames.Count; s++)
                report.AppendLine($"  {scopeNames[s]}: removed {removedPerSet[s]}, kept {keptPerSet[s]}");
            report.AppendLine($"Activation units: {units.Count}");
            foreach (var u in units)
                report.AppendLine($"  {u.Name}: {u.Renderers} renderers, on in {u.ActiveCuts}/{cuts} cuts [{u.CutList}]");
            LastOptimizeReport = report.ToString();
            Debug.Log($"{LogPrefix} Optimize done.\n{LastOptimizeReport}");
        }

        private static bool OptHasAncestor(Transform t, string name)
        {
            for (; t != null; t = t.parent)
                if (t.name == name)
                    return true;
            return false;
        }

        private static int OptDepth(Transform t)
        {
            var d = 0;
            for (; t.parent != null; t = t.parent)
                d++;
            return d;
        }

        private static bool OptIsDoomed(Transform t, HashSet<GameObject> doomed)
        {
            for (; t != null; t = t.parent)
                if (doomed.Contains(t.gameObject))
                    return true;
            return false;
        }

        /// <summary>An object with a renderer goes only if it has nothing else but the pure render components and every child goes too.</summary>
        private static bool OptCanRemove(GameObject go, HashSet<GameObject> doomed, HashSet<Transform> protectedRoots, List<Transform> scopeRoots)
        {
            if (OptUnder(go.transform, protectedRoots) || scopeRoots.Contains(go.transform))
                return false;
            foreach (var c in go.GetComponents<Component>())
                if (c != null && !OptPure.Contains(c.GetType()))
                    return false;
            foreach (Transform child in go.transform)
                if (!doomed.Contains(child.gameObject) && !OptIsEmptyLeaf(child, protectedRoots))
                    return false;
            return true;
        }

        /// <summary>A plain container (only a Transform) whose children are all removed.</summary>
        private static bool OptCanRemoveEmpty(GameObject go, HashSet<GameObject> doomed, HashSet<Transform> protectedRoots)
        {
            if (OptUnder(go.transform, protectedRoots) || go.GetComponents<Component>().Length != 1)
                return false;
            foreach (Transform child in go.transform)
                if (!doomed.Contains(child.gameObject) && !OptIsEmptyLeaf(child, protectedRoots))
                    return false;
            return true;
        }

        private static bool OptIsEmptyLeaf(Transform t, HashSet<Transform> protectedRoots) =>
            t.childCount == 0 && t.GetComponents<Component>().Length == 1 && !OptUnder(t, protectedRoots);
    }
}
