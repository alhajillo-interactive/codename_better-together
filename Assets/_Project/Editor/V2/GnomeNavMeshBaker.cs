// V2 editor tool: GnoMore/V2/Bots/Hornear NavMesh del gnomo. Bakes a NavMesh sized for the 0.5 m gnome (agent type "Gnomo") into
// the open scene and logs its walkable islands. Bots (B1) query it with a NavMeshQueryFilter carrying GnomeAgentName's id.
// Nothing here runs at play time. The scene is marked dirty, never saved: the user saves it.
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.EditorTools.V2
{
    public static class GnomeNavMeshBaker
    {
        public const string GnomeAgentName = "Gnomo";
        private const string LogPrefix = "[GnomeNavMeshBaker]";
        private const string RootName = "BotNavMesh";
        private const string SettingsDir = "Assets/_Project/Settings/V2";
        private const string NavMeshAreasPath = "ProjectSettings/NavMeshAreas.asset";

        // Gnome agent (m / degrees). The gnome is 0.5 m tall; steps above 0.15 m are not walkable for it.
        private const float AgentRadius = 0.18f;
        private const float AgentHeight = 0.5f;
        private const float AgentClimb = 0.15f;
        private const float AgentSlope = 40f;
        // Small elevated surfaces (cooler lid, table) must survive as islands, so the default 2 m2 minimum is lowered.
        private const float MinRegionArea = 0.05f;
        // Triangle vertices closer than this are welded when grouping islands (tile borders repeat vertices).
        private const float WeldSize = 0.01f;

        /// <summary>
        /// Returns the agentTypeID of the "Gnomo" agent type, creating it if missing. Chosen approach: SerializedObject on
        /// ProjectSettings/NavMeshAreas.asset (m_Settings + m_SettingNames) appending one entry, so existing agents keep
        /// their ids and indices. NavMesh.CreateSettings() was not used: it does not name the type nor guarantee persistence.
        /// </summary>
        public static int EnsureGnomeAgentType()
        {
            if (TryFindGnomeAgent(out var existing))
                return existing;

            var assets = AssetDatabase.LoadAllAssetsAtPath(NavMeshAreasPath);
            if (assets == null || assets.Length == 0)
            {
                Debug.LogError($"{LogPrefix} Could not load {NavMeshAreasPath}.");
                return -1;
            }

            var so = new SerializedObject(assets[0]);
            var settings = so.FindProperty("m_Settings");
            var names = so.FindProperty("m_SettingNames");
            if (settings == null || names == null || settings.arraySize == 0)
            {
                Debug.LogError($"{LogPrefix} NavMeshAreas has no m_Settings / m_SettingNames.");
                return -1;
            }

            var id = NewAgentTypeId(settings);
            var index = settings.arraySize;
            settings.InsertArrayElementAtIndex(index - 1); // duplicates the last entry at the end; earlier entries are untouched
            var entry = settings.GetArrayElementAtIndex(index);
            var idProperty = entry.FindPropertyRelative("agentTypeID");
            if (idProperty != null && idProperty.propertyType == SerializedPropertyType.Integer)
                idProperty.intValue = id; // int, not float: the hashed id does not fit a float exactly
            else
            {
                Debug.LogError($"{LogPrefix} NavMeshAreas entries have no agentTypeID; nothing was written.");
                return -1;
            }

            SetValue(entry, "agentRadius", AgentRadius);
            SetValue(entry, "agentHeight", AgentHeight);
            SetValue(entry, "agentSlope", AgentSlope);
            SetValue(entry, "agentClimb", AgentClimb);
            SetValue(entry, "ledgeDropHeight", 0f);
            SetValue(entry, "maxJumpAcrossDistance", 0f);
            SetValue(entry, "minRegionArea", MinRegionArea);
            SetValue(entry, "manualCellSize", 0f);
            SetValue(entry, "manualTileSize", 0f);
            // Renamed across Unity versions (accuratePlacement -> buildHeightMesh); whichever exists is cleared.
            SetValue(entry, "accuratePlacement", 0f);
            SetValue(entry, "buildHeightMesh", 0f);

            while (names.arraySize <= index)
                names.InsertArrayElementAtIndex(names.arraySize);
            names.GetArrayElementAtIndex(index).stringValue = GnomeAgentName;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(assets[0]);
            AssetDatabase.SaveAssets();
            Debug.Log($"{LogPrefix} Created agent type '{GnomeAgentName}' (id {id}) in {NavMeshAreasPath}.");
            if (TryFindGnomeAgent(out var created))
                return created;

            // Unity has not reloaded the NavMesh settings yet: baking now would produce an empty mesh without a clear error.
            Debug.LogError($"{LogPrefix} Agent type '{GnomeAgentName}' was written but is not loaded yet. Run the menu again.");
            return -1;
        }

        [MenuItem("GnoMore/V2/Bots/Hornear NavMesh del gnomo")]
        public static void Bake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError($"{LogPrefix} Exit Play Mode first: the NavMesh is baked into the scene in Edit Mode.");
                return;
            }

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.name))
            {
                Debug.LogError($"{LogPrefix} Open a scene first.");
                return;
            }

            var agentId = EnsureGnomeAgentType();
            if (agentId == -1)
                return;

            var environment = LayerMask.NameToLayer("Environment");
            if (environment < 0)
            {
                Debug.LogError($"{LogPrefix} Layer 'Environment' not found.");
                return;
            }

            GameObject root = null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == RootName) { root = go; break; }
            if (root == null)
            {
                root = new GameObject(RootName);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            }

            var surface = root.GetComponent<NavMeshSurface>();
            if (surface == null)
                surface = root.AddComponent<NavMeshSurface>();

            Physics.SyncTransforms();
            surface.RemoveData();
            surface.agentTypeID = agentId;
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = 1 << environment; // same ground/environment layer as AbrazoLevelBuilder._groundMask; no players or Carryables
            surface.minRegionArea = MinRegionArea;
            surface.BuildNavMesh();

            var path = $"{SettingsDir}/{scene.name}_GnomeNavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);

            LogIslands(path, agentId);
        }

        // Writes a field of a NavMesh agent entry whatever its serialized type; false when this Unity version has no such field.
        private static bool SetValue(SerializedProperty entry, string name, float value)
        {
            var property = entry.FindPropertyRelative(name);
            if (property == null)
                return false;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Float: property.floatValue = value; return true;
                case SerializedPropertyType.Integer: property.intValue = Mathf.RoundToInt(value); return true;
                case SerializedPropertyType.Boolean: property.boolValue = value != 0f; return true;
                default: return false;
            }
        }

        private static bool TryFindGnomeAgent(out int id)
        {
            for (var i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                var s = NavMesh.GetSettingsByIndex(i);
                if (NavMesh.GetSettingsNameFromID(s.agentTypeID) == GnomeAgentName)
                {
                    id = s.agentTypeID;
                    return true;
                }
            }

            id = -1;
            return false;
        }

        private static int NewAgentTypeId(SerializedProperty settings)
        {
            var id = GnomeAgentName.GetHashCode() & 0x7fffffff;
            if (id == 0) id = 1;
            for (var again = true; again;)
            {
                again = false;
                for (var i = 0; i < settings.arraySize; i++)
                    if (settings.GetArrayElementAtIndex(i).FindPropertyRelative("agentTypeID").intValue == id)
                    {
                        id++;
                        again = true;
                    }
            }

            return id;
        }

        private static void LogIslands(string assetPath, int agentId)
        {
            var tri = NavMesh.CalculateTriangulation();
            // CalculateTriangulation mixes every loaded NavMesh: keep only triangles on the gnome agent's mesh.
            var filter = new NavMeshQueryFilter { agentTypeID = agentId, areaMask = NavMesh.AllAreas };
            var kept = new List<int>(tri.indices.Length);
            for (var t = 0; t + 2 < tri.indices.Length; t += 3)
            {
                var c = (tri.vertices[tri.indices[t]] + tri.vertices[tri.indices[t + 1]] + tri.vertices[tri.indices[t + 2]]) / 3f;
                if (NavMesh.SamplePosition(c, out _, 0.05f, filter))
                    kept.AddRange(new[] { tri.indices[t], tri.indices[t + 1], tri.indices[t + 2] });
            }

            tri.indices = kept.ToArray();
            var triCount = tri.indices.Length / 3;
            if (triCount == 0)
            {
                Debug.LogWarning($"{LogPrefix} Baked {assetPath}: 0 triangles.");
                return;
            }

            // Weld vertices, then union triangles that share a welded vertex.
            var weld = new Dictionary<Vector3Int, int>();
            var vertexGroup = new int[tri.vertices.Length];
            for (var i = 0; i < tri.vertices.Length; i++)
            {
                var v = tri.vertices[i];
                var key = new Vector3Int(Mathf.RoundToInt(v.x / WeldSize), Mathf.RoundToInt(v.y / WeldSize), Mathf.RoundToInt(v.z / WeldSize));
                if (!weld.TryGetValue(key, out var w)) { w = weld.Count; weld[key] = w; }
                vertexGroup[i] = w;
            }

            var parent = new int[weld.Count];
            for (var i = 0; i < parent.Length; i++) parent[i] = i;
            for (var t = 0; t < triCount; t++)
            {
                var a = vertexGroup[tri.indices[t * 3]];
                Union(parent, a, vertexGroup[tri.indices[t * 3 + 1]]);
                Union(parent, a, vertexGroup[tri.indices[t * 3 + 2]]);
            }

            var area = new Dictionary<int, float>();
            var heightArea = new Dictionary<int, float>();
            var totalArea = 0f;
            for (var t = 0; t < triCount; t++)
            {
                var p0 = tri.vertices[tri.indices[t * 3]];
                var p1 = tri.vertices[tri.indices[t * 3 + 1]];
                var p2 = tri.vertices[tri.indices[t * 3 + 2]];
                var a = Vector3.Cross(p1 - p0, p2 - p0).magnitude * 0.5f;
                var h = (p0.y + p1.y + p2.y) / 3f;
                var root = Find(parent, vertexGroup[tri.indices[t * 3]]);
                area.TryGetValue(root, out var sum);
                heightArea.TryGetValue(root, out var hsum);
                area[root] = sum + a;
                heightArea[root] = hsum + a * h;
                totalArea += a;
            }

            var islands = new List<KeyValuePair<int, float>>(area);
            islands.Sort((x, y) => y.Value.CompareTo(x.Value));
            Debug.Log($"{LogPrefix} Baked {assetPath}: {triCount} triangles, {islands.Count} islands, {totalArea:F1} m2 total (gnome agent only).");
            for (var n = 0; n < islands.Count; n++)
            {
                var r = islands[n].Key;
                Debug.Log($"{LogPrefix} Isla {n + 1}: altura media {heightArea[r] / area[r]:F2} m, área {area[r]:F2} m²");
            }
        }

        private static int Find(int[] parent, int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        private static void Union(int[] parent, int a, int b)
        {
            a = Find(parent, a);
            b = Find(parent, b);
            if (a != b) parent[b] = a;
        }
    }
}
