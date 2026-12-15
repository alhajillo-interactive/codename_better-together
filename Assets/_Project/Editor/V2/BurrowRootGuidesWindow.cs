// V2 editor tool: the window and scene handles that move the burrow's mother roots (see BurrowRootGuides).
using UnityEditor;
using UnityEngine;

namespace BetterTogether.EditorTools.V2
{
    /// <summary>The window and the scene handles that move the guides; "Regenerar" rebuilds the root bays from them.</summary>
    public sealed class BurrowRootGuidesWindow : EditorWindow
    {
        private BurrowRootGuides _guides;
        private int _selected;
        private int _point = -1;
        private Vector2 _scroll;

        [MenuItem("GnoMore/V2/Raíces de la madriguera")]
        private static void Open() => GetWindow<BurrowRootGuidesWindow>("Raíces madriguera");

        private void OnEnable()
        {
            _guides = BurrowRootGuides.Load();
            SceneView.duringSceneGui += OnScene;
        }

        private void OnDisable() => SceneView.duringSceneGui -= OnScene;

        private int _bay;
        private static float S0(int bay) => BurrowRock.SFrom(BurrowRoots.Bays[bay].from);
        private static float S1(int bay) => BurrowRock.STo(BurrowRoots.Bays[bay].to);

        private void OnGUI()
        {
            if (_guides == null)
                _guides = BurrowRootGuides.Load();
            EditorGUILayout.HelpBox("Arrastra los puntos en la vista Scene (abre Alturas y mira la pared de raíces). Cada línea es una raíz madre; " +
                                    "sus ramas salen solas. La primera de la lista queda detrás. Pulsa Regenerar para ver el resultado (~1 min).", MessageType.Info);
            var names = new string[BurrowRoots.Bays.Length];
            for (var b = 0; b < names.Length; b++)
                names[b] = $"Tramo {b + 1} ({BurrowRoots.Bays[b].from:0}°–{BurrowRoots.Bays[b].to:0}°)";
            var bayPick = EditorGUILayout.Popup("Pared", _bay, names);
            if (bayPick != _bay)
            {
                _bay = bayPick;
                _selected = _guides.Guides.FindIndex(x => x.Bay == _bay);
                _point = -1;
                SceneView.RepaintAll();
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            for (var i = 0; i < _guides.Guides.Count; i++)
            {
                var g = _guides.Guides[i];
                if (g.Bay != _bay)
                    continue;
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Toggle(_selected == i, $"Raíz {i + 1}", "Button", GUILayout.Width(70)))
                    _selected = i;
                EditorGUI.BeginChangeCheck();
                var radius = EditorGUILayout.Slider(g.Radius, 0.05f, 0.2f);
                var vault = EditorGUILayout.ToggleLeft("del techo", g.FromVault, GUILayout.Width(75));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(_guides, "Raíz");
                    g.Radius = radius;
                    g.FromVault = vault;
                    Save();
                }

                GUI.enabled = i > 0;
                if (GUILayout.Button("▲", GUILayout.Width(24)))
                    Swap(i, i - 1);
                GUI.enabled = i < _guides.Guides.Count - 1;
                if (GUILayout.Button("▼", GUILayout.Width(24)))
                    Swap(i, i + 1);
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Añadir raíz"))
            {
                Undo.RecordObject(_guides, "Añadir raíz");
                _guides.Guides.Add(new BurrowRootGuides.Guide { Bay = _bay, Radius = 0.14f, Points = { new Vector2(0.4f, 1.6f), new Vector2(0.6f, 1.0f) } });
                _selected = _guides.Guides.Count - 1;
                Save();
            }

            if (GUILayout.Button("Quitar raíz") && _selected < _guides.Guides.Count)
            {
                Undo.RecordObject(_guides, "Quitar raíz");
                _guides.Guides.RemoveAt(_selected);
                _selected = Mathf.Max(0, _selected - 1);
                Save();
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Añadir punto") && _selected < _guides.Guides.Count)
            {
                var points = _guides.Guides[_selected].Points;
                Undo.RecordObject(_guides, "Añadir punto");
                var at = _point >= 0 && _point < points.Count - 1 ? _point : points.Count - 2;
                points.Insert(at + 1, (points[at] + points[at + 1]) / 2f);
                _point = at + 1;
                Save();
            }

            if (GUILayout.Button("Quitar punto") && _selected < _guides.Guides.Count && _point >= 0 && _guides.Guides[_selected].Points.Count > 2)
            {
                Undo.RecordObject(_guides, "Quitar punto");
                _guides.Guides[_selected].Points.RemoveAt(_point);
                _point = -1;
                Save();
            }

            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Restaurar la distribución inicial") && EditorUtility.DisplayDialog("Raíces", "¿Volver a la distribución inicial?", "Sí", "No"))
            {
                Undo.RecordObject(_guides, "Restaurar raíces");
                _guides.ResetToDefault();
                Save();
            }

            GUILayout.Space(6);
            if (GUILayout.Button("Regenerar raíces", GUILayout.Height(32)))
                Debug.Log("Raíces: " + BurrowRootTools.Rebuild());
        }

        private void Swap(int a, int b)
        {
            Undo.RecordObject(_guides, "Orden de raíces");
            (_guides.Guides[a], _guides.Guides[b]) = (_guides.Guides[b], _guides.Guides[a]);
            _selected = b;
            Save();
        }

        private void Save()
        {
            EditorUtility.SetDirty(_guides);
            AssetDatabase.SaveAssetIfDirty(_guides);
            SceneView.RepaintAll();
            Repaint();
        }

        private void OnScene(SceneView view)
        {
            if (_guides == null || !BurrowRoots.Enabled)
                return;
            for (var i = 0; i < _guides.Guides.Count; i++)
            {
                var g = _guides.Guides[i];
                if (g.Bay < 0 || g.Bay >= BurrowRoots.Bays.Length)
                    continue;
                var s0 = S0(g.Bay);
                var s1 = S1(g.Bay);
                var selected = i == _selected;
                var world = new Vector3[g.Points.Count];
                for (var k = 0; k < world.Length; k++)
                    world[k] = AlturasDressing.GuideWorld(Mathf.Lerp(s0, s1, g.Points[k].x), g.Points[k].y);
                Handles.color = selected ? new Color(1f, 0.75f, 0.2f) : new Color(0.9f, 0.5f, 0.3f, 0.6f);
                Handles.DrawAAPolyLine(selected ? 3f + g.Radius * 60f : 2f + g.Radius * 30f, world);
                Handles.Label(world[0] + Vector3.up * 0.08f, $"Raíz {i + 1}");
                for (var k = 0; k < world.Length; k++)
                {
                    var size = HandleUtility.GetHandleSize(world[k]) * (selected ? 0.09f : 0.06f);
                    if (!selected)
                    {
                        if (Handles.Button(world[k], Quaternion.identity, size, size, Handles.SphereHandleCap))
                        {
                            _selected = i;
                            _bay = g.Bay;
                            _point = k;
                            Repaint();
                        }

                        continue;
                    }

                    Handles.color = k == _point ? Color.white : new Color(1f, 0.75f, 0.2f);
                    EditorGUI.BeginChangeCheck();
                    var moved = Handles.FreeMoveHandle(world[k], size, Vector3.zero, Handles.SphereHandleCap);
                    if (EditorGUI.EndChangeCheck())
                    {
                        Undo.RecordObject(_guides, "Mover raíz");
                        var c = BurrowLayout.Centre;
                        var angle = Mathf.Atan2(moved.z - c.z, moved.x - c.x) * Mathf.Rad2Deg;
                        var u = Mathf.Clamp01((BurrowLayout.RockS(angle) - s0) / (s1 - s0));
                        g.Points[k] = new Vector2(u, Mathf.Clamp(moved.y, 0f, BurrowLayout.WallTop));
                        _point = k;
                        EditorUtility.SetDirty(_guides);
                        Repaint();
                    }

                    if (GUIUtility.hotControl == 0 && EditorUtility.IsDirty(_guides))
                        AssetDatabase.SaveAssetIfDirty(_guides);
                }
            }
        }
    }
}
