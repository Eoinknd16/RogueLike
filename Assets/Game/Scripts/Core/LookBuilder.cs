using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Roguelike
{
    /// <summary>
    /// Dresses the arena from VisualConfig: gradient sky, fog, sand ground, stone boundary,
    /// scenery placed from a fixed seed, and a post-processing volume. Pure decoration: the
    /// arena's colliders come from ArenaBuilder and nothing here changes gameplay.
    /// </summary>
    public static class LookBuilder
    {
        static readonly int TopId = Shader.PropertyToID("_TopColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int BottomId = Shader.PropertyToID("_BottomColor");
        static readonly int SharpnessId = Shader.PropertyToID("_HorizonSharpness");
        static readonly int SunDirId = Shader.PropertyToID("_SunDirection");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int SunSizeId = Shader.PropertyToID("_SunSize");
        static readonly int SunGlowId = Shader.PropertyToID("_SunGlow");
        static readonly int SunGlowStrengthId = Shader.PropertyToID("_SunGlowStrength");
        static readonly int OutlineStrengthId = Shader.PropertyToID("_OutlineStrength");
        static readonly int OutlineThicknessId = Shader.PropertyToID("_OutlineThickness");
        static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        static readonly int OutlineDepthId = Shader.PropertyToID("_OutlineDepthThreshold");
        static readonly int OutlineNormalId = Shader.PropertyToID("_OutlineNormalThreshold");
        static readonly int OutlineFadeStartId = Shader.PropertyToID("_OutlineFadeStart");
        static readonly int OutlineFadeEndId = Shader.PropertyToID("_OutlineFadeEnd");

        /// <param name="withArena">False on a map: only the sky, lighting and post-processing, no ground, boundary or scenery.</param>
        public static void Build(VisualConfig look, ArenaConfig arena, MaterialFactory mats, Transform root, Light sun, bool withArena = true)
        {
            var dress = new GameObject("Look").transform;
            dress.SetParent(root, false);

            if (sun != null) { sun.intensity = look.sunIntensity; sun.color = look.sunColor; }
            BuildSky(look, mats, sun);
            if (withArena)
            {
                BuildGround(look, arena, mats, dress);
                var rng = new System.Random(look.scenerySeed);
                BuildBoundary(look, arena, mats, dress, rng);
                BuildScenery(look, arena, mats, dress, rng);
            }

            BuildVolume(look, dress);
            SetOutlines(look);
        }

        /// <summary>Feeds the outline pass (Roguelike/Outline on PC_Renderer). Off without toon shading.</summary>
        static void SetOutlines(VisualConfig look)
        {
            Shader.SetGlobalFloat(OutlineStrengthId, look.useToon ? look.outlineStrength : 0f);
            Shader.SetGlobalFloat(OutlineThicknessId, look.outlineThickness);
            Shader.SetGlobalColor(OutlineColorId, look.outlineColor);
            Shader.SetGlobalFloat(OutlineDepthId, look.outlineDepthThreshold);
            Shader.SetGlobalFloat(OutlineNormalId, look.outlineNormalThreshold);
            Shader.SetGlobalFloat(OutlineFadeStartId, look.outlineFade.x);
            Shader.SetGlobalFloat(OutlineFadeEndId, look.outlineFade.y);
        }

        /// <summary>Turns the outlines off again, so they don't linger in the editor after play.</summary>
        public static void ClearGlobals() => Shader.SetGlobalFloat(OutlineStrengthId, 0f);

        /// <summary>Turns on post-processing and anti-aliasing and shows the sky behind everything.</summary>
        public static void SetupCamera(VisualConfig look, Camera cam)
        {
            if (RenderSettings.skybox != null) cam.clearFlags = CameraClearFlags.Skybox;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = look.antialiasing ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            data.antialiasingQuality = AntialiasingQuality.High;
        }

        static void BuildSky(VisualConfig look, MaterialFactory mats, Light sun)
        {
            var sky = mats.Sky();
            if (sky != null)
            {
                sky.SetColor(TopId, look.skyTop);
                sky.SetColor(HorizonId, look.skyHorizon);
                sky.SetColor(BottomId, look.skyBelowHorizon);
                sky.SetFloat(SharpnessId, look.horizonSharpness);
                sky.SetVector(SunDirId, sun != null ? -sun.transform.forward : Vector3.up);
                sky.SetColor(SunColorId, look.sunDiscColor);
                sky.SetFloat(SunSizeId, look.sunDiscSize);
                sky.SetFloat(SunGlowId, look.sunGlowSize);
                sky.SetFloat(SunGlowStrengthId, look.sunGlowStrength);
                RenderSettings.skybox = sky;
            }

            // Ambient and fog come from the sky, so distant things melt into the horizon.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.skyTop;
            RenderSettings.ambientEquatorColor = look.skyHorizon;
            RenderSettings.ambientGroundColor = look.groundColor * 0.6f;
            RenderSettings.fog = look.fogDensity > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = look.skyHorizon;
            RenderSettings.fogDensity = look.fogDensity;
        }

        /// <summary>A map's own sky, sun, ambient and fog colours, over the look's.</summary>
        public static void ApplyMapColours(MapConfig map, MaterialFactory mats, Light sun)
        {
            if (sun != null) sun.color = map.sunColor;
            var sky = mats.Sky();
            if (sky != null)
            {
                sky.SetColor(TopId, map.skyTop);
                sky.SetColor(HorizonId, map.skyHorizon);
                sky.SetColor(BottomId, map.skyBelowHorizon);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = map.ambientSky;
            RenderSettings.ambientEquatorColor = map.ambientEquator;
            RenderSettings.ambientGroundColor = map.ambientGround;
            RenderSettings.fogColor = map.fogColor;
        }

        static void BuildGround(VisualConfig look, ArenaConfig arena, MaterialFactory mats, Transform parent)
        {
            // One slab out to the horizon. Its top sits at y = 0, matching the arena tiles it replaces.
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(parent, false);
            float span = arena.size + look.groundExtent * 2f;
            ground.transform.localScale = new Vector3(span, 1f, span);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            ground.GetComponent<Renderer>().sharedMaterial = mats.Ground();
            ground.isStatic = true;
        }

        static void BuildBoundary(VisualConfig look, ArenaConfig arena, MaterialFactory mats, Transform parent, System.Random rng)
        {
            var pieces = look.boundaryPieces.FindAll(p => p != null);
            if (pieces.Count == 0) return;

            var edge = new GameObject("Boundary").transform;
            edge.SetParent(parent, false);

            float half = arena.size * 0.5f;
            float line = half + arena.wallThickness * 0.5f;
            float pieceLength = Mathf.Max(0.5f, LengthAlongX(pieces[0]) * look.boundaryScale);
            int perSide = Mathf.Max(1, Mathf.CeilToInt((arena.size + arena.wallThickness * 2f) / pieceLength));
            float step = (arena.size + arena.wallThickness * 2f) / perSide;

            // Four sides; each runs along local x, rotated to face into the arena.
            for (int side = 0; side < 4; side++)
            {
                var rot = Quaternion.Euler(0f, side * 90f, 0f);
                for (int i = 0; i < perSide; i++)
                {
                    float along = -half - arena.wallThickness + step * (i + 0.5f);
                    var pos = rot * new Vector3(along, 0f, line);
                    var prefab = pieces[rng.Next(pieces.Count)];
                    float flip = rng.NextDouble() < 0.5 ? 0f : 180f;
                    Place(prefab, edge, mats, pos, rot * Quaternion.Euler(0f, flip, 0f), look.boundaryScale, 0f, removeColliders: true);

                    if (look.boundaryPillar != null && look.boundaryPillarEvery > 0 && i % look.boundaryPillarEvery == 0)
                    {
                        var pillarPos = rot * new Vector3(along - step * 0.5f, 0f, line);
                        Place(look.boundaryPillar, edge, mats, pillarPos, rot, look.boundaryScale, 0f, removeColliders: true);
                    }
                }
            }
        }

        static void BuildScenery(VisualConfig look, ArenaConfig arena, MaterialFactory mats, Transform parent, System.Random rng)
        {
            var group = new GameObject("Scenery").transform;
            group.SetParent(parent, false);
            float half = arena.size * 0.5f;
            float wallOuter = half + arena.wallThickness;

            foreach (var entry in look.scenery)
            {
                if (entry.prefab == null) continue;
                for (int n = 0; n < entry.count; n++)
                {
                    Vector3 pos;
                    if (entry.zone == SceneryZone.Inside)
                    {
                        // Somewhere on the arena floor, away from the centre and a little off the walls.
                        float margin = 2f;
                        int tries = 0;
                        do
                        {
                            pos = new Vector3(Range(rng, -half + margin, half - margin), 0f, Range(rng, -half + margin, half - margin));
                        } while (pos.magnitude < look.insideClearRadius && ++tries < 16);
                    }
                    else
                    {
                        Vector2 band = entry.zone == SceneryZone.Near ? look.nearBand
                            : entry.zone == SceneryZone.Far ? look.farBand
                            : look.backdropBand;
                        pos = OnSquareRing(rng, wallOuter + Range(rng, band.x, band.y));
                    }

                    float scale = Range(rng, Mathf.Max(0.01f, entry.scale.x), Mathf.Max(0.01f, Mathf.Max(entry.scale.x, entry.scale.y)));
                    var rot = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f);
                    Place(entry.prefab, group, mats, pos, rot, scale, entry.sink, removeColliders: true);
                }
            }
        }

        static void BuildVolume(VisualConfig look, Transform parent)
        {
            var go = new GameObject("Post Volume");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f; // Above the scene's template volume.
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Look (runtime)";
            volume.sharedProfile = profile;
            go.AddComponent<DestroyWith>().target = profile;

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.Override(look.tonemapping switch
            {
                TonemapStyle.ACES => TonemappingMode.ACES,
                TonemapStyle.Neutral => TonemappingMode.Neutral,
                _ => TonemappingMode.None,
            });

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(look.bloomIntensity);
            bloom.threshold.Override(look.bloomThreshold);
            bloom.scatter.Override(look.bloomScatter);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(look.postExposure);
            color.contrast.Override(look.contrast);
            color.saturation.Override(look.saturation);
            color.colorFilter.Override(look.colorFilter);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(look.vignetteIntensity);
            vignette.smoothness.Override(0.45f);

            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(look.splitShadows);
            split.highlights.Override(look.splitHighlights);
            split.balance.Override(look.splitBalance);

            var white = profile.Add<WhiteBalance>(true);
            white.temperature.Override(look.whiteBalanceTemperature);
            white.tint.Override(look.whiteBalanceTint);

            var blur = profile.Add<MotionBlur>(true);
            blur.active = false;
        }

        static void Place(GameObject prefab, Transform parent, MaterialFactory mats, Vector3 pos, Quaternion yaw, float scale, float sink, bool removeColliders)
        {
            var go = Object.Instantiate(prefab, parent);
            go.name = prefab.name;
            var t = go.transform;
            t.localRotation = yaw * prefab.transform.localRotation;
            t.localScale = prefab.transform.localScale * scale;
            t.localPosition = pos;
            if (sink > 0f)
            {
                var bounds = WorldBounds(go);
                t.localPosition -= new Vector3(0f, bounds.size.y * sink, 0f);
            }
            if (removeColliders)
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.gameObject.isStatic = true;
            mats.Convert(go, scenery: true);
        }

        static float LengthAlongX(GameObject prefab)
        {
            float length = 0f;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null) length = Mathf.Max(length, f.sharedMesh.bounds.size.x * Mathf.Abs(f.transform.lossyScale.x));
            return length > 0f ? length : 2f;
        }

        static Bounds WorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        /// <summary>A random point on the square of the given half-size, centred on the origin.</summary>
        static Vector3 OnSquareRing(System.Random rng, float halfSize)
        {
            float along = Range(rng, -halfSize, halfSize);
            return rng.Next(4) switch
            {
                0 => new Vector3(along, 0f, halfSize),
                1 => new Vector3(along, 0f, -halfSize),
                2 => new Vector3(halfSize, 0f, along),
                _ => new Vector3(-halfSize, 0f, along),
            };
        }

        static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
