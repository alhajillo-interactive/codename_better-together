using UnityEngine;

namespace BetterTogether.Audio
{
    /// <summary>What a foot lands on, for the step sounds.</summary>
    public enum Surface : byte
    {
        /// <summary>Dirt, sand paths, rocks, wood: anything that is not grass.</summary>
        General,
        /// <summary>Short grass (the grass and meadow layers of the terrain).</summary>
        Grass,
        /// <summary>Tall grass (the cespedLargo detail painted on the terrain).</summary>
        TallGrass,
    }

    /// <summary>
    /// Reads the Unity terrain under a point: the painted layer (dirt and sand are General, grass and meadow are Grass) and the
    /// tall grass detail. The splat and detail maps are copied once per terrain (a few MB, at the first query), so a query
    /// allocates nothing. Off the terrain (on a rock, a log, a mushroom) the surface is General. Local presentation only.
    /// </summary>
    public static class GroundSurface
    {
        private const string TallGrassDetail = "cespedLargo";
        private const float OffTerrainHeight = 0.25f;
        private const int TallGrassDensity = 1;

        private static Terrain _terrain;
        private static float[,,] _alpha;
        private static int[,] _tall;
        private static bool[] _grassLayer;
        private static Vector3 _origin;
        private static Vector3 _size;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _terrain = null;
            _alpha = null;
            _tall = null;
            _grassLayer = null;
        }

        public static Surface At(Vector3 point)
        {
            var terrain = Terrain.activeTerrain;
            if (terrain == null)
                return Surface.General;
            if (terrain != _terrain)
                Cache(terrain);
            if (_alpha == null)
                return Surface.General;

            var u = (point.x - _origin.x) / _size.x;
            var v = (point.z - _origin.z) / _size.z;
            if (u < 0f || u > 1f || v < 0f || v > 1f)
                return Surface.General;
            if (point.y - terrain.SampleHeight(point) - _origin.y > OffTerrainHeight)
                return Surface.General;

            if (_tall != null)
            {
                var dx = Mathf.Min((int)(u * _tall.GetLength(1)), _tall.GetLength(1) - 1);
                var dy = Mathf.Min((int)(v * _tall.GetLength(0)), _tall.GetLength(0) - 1);
                if (_tall[dy, dx] >= TallGrassDensity)
                    return Surface.TallGrass;
            }

            // Alphamaps are [y, x, layer].
            var ax = Mathf.Min((int)(u * _alpha.GetLength(1)), _alpha.GetLength(1) - 1);
            var ay = Mathf.Min((int)(v * _alpha.GetLength(0)), _alpha.GetLength(0) - 1);
            float grass = 0f, other = 0f;
            for (var l = 0; l < _grassLayer.Length; l++)
            {
                if (_grassLayer[l])
                    grass += _alpha[ay, ax, l];
                else
                    other += _alpha[ay, ax, l];
            }

            return grass >= other ? Surface.Grass : Surface.General;
        }

        private static void Cache(Terrain terrain)
        {
            _terrain = terrain;
            var data = terrain.terrainData;
            _origin = terrain.transform.position;
            _size = data.size;
            var layers = data.terrainLayers;
            _grassLayer = new bool[layers.Length];
            for (var i = 0; i < layers.Length; i++)
            {
                var name = layers[i] != null ? layers[i].name.ToLowerInvariant() : string.Empty;
                _grassLayer[i] = !(name.Contains("dirt") || name.Contains("sand") || name.Contains("arena") || name.Contains("tierra"));
            }

            _alpha = layers.Length > 0 ? data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight) : null;
            _tall = null;
            var prototypes = data.detailPrototypes;
            for (var i = 0; i < prototypes.Length; i++)
            {
                var prototype = prototypes[i].prototype;
                if (prototype != null && prototype.name == TallGrassDetail)
                {
                    _tall = data.GetDetailLayer(0, 0, data.detailWidth, data.detailHeight, i);
                    break;
                }
            }
        }
    }
}
