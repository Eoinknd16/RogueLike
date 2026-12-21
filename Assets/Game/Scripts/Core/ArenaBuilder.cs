using UnityEngine;
using UnityEngine.Rendering;

namespace Roguelike
{
    /// <summary>Builds the stage 1 arena: a flat floor with walls, a low sun and fog.</summary>
    public static class ArenaBuilder
    {
        /// <summary>
        /// Builds the arena. With a VisualConfig, the checker floor is left out and the walls keep
        /// only their colliders, because LookBuilder dresses the arena instead.
        /// </summary>
        /// <param name="map">When set, the map is the ground: no floor, walls or arena scenery, and its lighting overrides apply.</param>
        public static void Build(ArenaConfig cfg, MaterialFactory mats, Transform root, VisualConfig look = null, MapConfig map = null)
        {
            var arena = new GameObject("Arena").transform;
            arena.SetParent(root, false);

            bool dressed = look != null;
            var sun = BuildLighting(cfg, root);
            if (map != null && map.sunDirection.sqrMagnitude > 1e-6f)
                sun.transform.rotation = Quaternion.LookRotation(map.sunDirection.normalized);
            if (dressed) LookBuilder.Build(look, cfg, mats, root, sun, withArena: map == null);
            if (map != null)
            {
                if (map.fogDensity >= 0f) { RenderSettings.fogDensity = map.fogDensity; RenderSettings.fog = map.fogDensity > 0f; }
                if (map.overrideColours) LookBuilder.ApplyMapColours(map, mats, sun);
                return;
            }

            // Checker tiles. Each tile is a thin cube whose top sits at y = 0.
            int tiles = dressed ? 0 : Mathf.Max(1, Mathf.RoundToInt(cfg.size / cfg.tileSize));
            float half = cfg.size * 0.5f;
            if (!dressed) BuildTiles(cfg, mats, arena, tiles, half);

            // Walls on the four edges, outside the playable square.
            float w = cfg.wallThickness;
            float span = cfg.size + w * 2f;
            float y = cfg.wallHeight * 0.5f;
            float o = half + w * 0.5f;
            Wall(new Vector3(0, y, o), new Vector3(span, cfg.wallHeight, w));
            Wall(new Vector3(0, y, -o), new Vector3(span, cfg.wallHeight, w));
            Wall(new Vector3(o, y, 0), new Vector3(w, cfg.wallHeight, span));
            Wall(new Vector3(-o, y, 0), new Vector3(w, cfg.wallHeight, span));

            void Wall(Vector3 pos, Vector3 scale)
            {
                var t = mats.Primitive(PrimitiveType.Cube, cfg.wallColor, arena, "Wall").transform;
                t.localPosition = pos;
                t.localScale = scale;
                t.gameObject.isStatic = true;
                if (dressed) t.GetComponent<Renderer>().enabled = false;
            }
        }

        static void BuildTiles(ArenaConfig cfg, MaterialFactory mats, Transform arena, int tiles, float half)
        {
            float tile = cfg.size / tiles;
            for (int x = 0; x < tiles; x++)
            for (int z = 0; z < tiles; z++)
            {
                Color c = ((x + z) & 1) == 0 ? cfg.groundColorA : cfg.groundColorB;
                var t = mats.Primitive(PrimitiveType.Cube, c, arena, $"Tile {x},{z}").transform;
                t.localScale = new Vector3(tile, 1f, tile);
                t.localPosition = new Vector3(-half + tile * (x + 0.5f), -0.5f, -half + tile * (z + 0.5f));
                t.gameObject.isStatic = true;
            }
        }

        static Light BuildLighting(ArenaConfig cfg, Transform root)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(cfg.sunEuler);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = cfg.sunColor;
            sun.intensity = cfg.sunIntensity;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = cfg.ambientSky;
            RenderSettings.ambientEquatorColor = cfg.ambientEquator;
            RenderSettings.ambientGroundColor = cfg.ambientGround;

            RenderSettings.fog = cfg.fog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = cfg.fogColor;
            RenderSettings.fogDensity = cfg.fogDensity;
            return sun;
        }
    }
}
