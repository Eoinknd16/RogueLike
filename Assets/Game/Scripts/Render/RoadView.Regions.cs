using System.Collections.Generic;
using UnityEngine;

namespace Roguelike
{
    // What there is on the roads outside the Basin.
    public sealed partial class RoadView
    {
        // ---------- three caravans ----------

        void Caravans(CaravanRoad road)
        {
            var family = cfg.caravanBeast;
            var real = new RigDrawer(family.rig, family.anim, hopper: false, mats, 1);
            var shown = new RigDrawer(family.rig, family.anim, hopper: false, mats, Mathf.Max(1, road.Caravans.Count), shadows: false);
            int light = run.FxColor(new Color(0.75f, 0.97f, 1f));
            var loads = new List<Transform>();
            foreach (var c in road.Caravans)
            {
                var load = Model(cfg.caravanLoad, c.at, Quaternion.identity, cfg.caravanScale);
                loads.Add(load);
                // They'd be found out by the shadow of the awning, so what isn't there hasn't one.
                foreach (var r in load.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            const int Tracks = 90;
            var tracks = new List<Transform>();
            var age = new float[Tracks];
            for (int i = 0; i < Tracks; i++)
            {
                tracks.Add(Model(cfg.caravanTrack, transform.position, Quaternion.identity));
                tracks[i].gameObject.SetActive(false);
            }
            int next = 0;
            float creak = 0f;
            Vector3 last = Vector3.zero;
            road.Popped += c =>
            {
                Spray(c.at + Vector3.up * 1.5f, 40, 7f, light, 0.16f);
                run.Fx.Spawn(c.at + Vector3.up * 1.5f, 1f, 6f, 0.4f, light, 0.6f);
            };
            void Drop(Vector3 at, Vector3 facing)
            {
                var t = tracks[next];
                age[next] = 0f;
                next = (next + 1) % Tracks;
                float Floor(Vector3 p) => run.Horde.Ground != null ? run.Horde.Ground.Height(p) : 0f;
                Vector3 n = Vector3.Cross(new Vector3(0f, Floor(at + Vector3.forward) - Floor(at + Vector3.back), 2f), new Vector3(2f, Floor(at + Vector3.right) - Floor(at + Vector3.left), 0f)).normalized;
                t.SetPositionAndRotation(at + n * 0.04f, Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, n), n));
                t.gameObject.SetActive(true);
            }
            draw = () =>
            {
                float t = Time.time, dt = Time.deltaTime;
                real.Clear();
                shown.Clear();
                var model = family.model;
                float size = cfg.caravanScale * model.scale;
                for (int i = 0; i < road.Caravans.Count; i++)
                {
                    var c = road.Caravans[i];
                    bool there = i == road.Real, gone = c.popped || road.Done && !(there && road.Stopped);
                    if (loads[i].gameObject.activeSelf == gone) loads[i].gameObject.SetActive(!gone);
                    if (gone) continue;
                    float gait = c.walked / Mathf.Max(0.05f, real.Stride * size) * Mathf.PI, bob = 0.06f * Mathf.Sin(gait * 2f);
                    // The heat gets at one that's only light. It's hard to see from far off, and plain close to.
                    float near = Mathf.Clamp01(1.3f - (c.at - run.Player.transform.position).magnitude / 45f), shimmer = there ? 0f : 0.05f + 0.05f * near;
                    var ripple = new Vector3(1f + shimmer * Mathf.Sin(t * 5.1f + i), 1f + shimmer * 0.6f * Mathf.Sin(t * 6.7f + i * 2f), 1f);
                    var turn = Quaternion.LookRotation(c.facing.sqrMagnitude > 0.01f ? c.facing : Vector3.forward);
                    var pose = new RigPose { time = t, seed = i * 1.9f, hop = -1f, gait = gait, run = road.Stopped || c.turnedFor > 0f ? 0f : 0.6f, awake = false };
                    (there ? real : shown).Add(Matrix4x4.TRS(c.at, turn, Vector3.Scale(Vector3.one * size, ripple)) * Matrix4x4.TRS(model.offset / Mathf.Max(0.01f, model.scale), Quaternion.Euler(model.rotation), Vector3.one), pose);
                    loads[i].SetPositionAndRotation(c.at + Vector3.up * bob, turn * Quaternion.Euler(0f, 0f, 2.5f * Mathf.Sin(gait)));
                    loads[i].localScale = Vector3.Scale(Vector3.one * cfg.caravanScale, ripple);
                    if (!there || road.Stopped) continue;
                    if ((c.at - last).sqrMagnitude > 1.1f * 1.1f)
                    {
                        last = c.at;
                        Drop(c.at - c.facing * 1.2f, c.facing);
                        if (Every(0.1f)) run.Fx.SpawnShard(c.at - c.facing * 1.5f + Vector3.up * 0.2f, Vector3.up * 0.7f - c.facing, 0f, 0.8f, 0.9f, dust);
                    }
                    if ((creak -= dt) <= 0f)
                    {
                        creak = 2.6f;
                        if ((c.at - run.Player.transform.position).sqrMagnitude < 40f * 40f) Heard?.Invoke(cfg.caravanCreaks, c.at + Vector3.up);
                    }
                }
                for (int i = 0; i < Tracks; i++)
                {
                    if (!tracks[i].gameObject.activeSelf) continue;
                    age[i] += dt;
                    float left = 1f - Mathf.Clamp01((age[i] - 34f) / 6f);
                    if (left <= 0f || road.Done) { tracks[i].gameObject.SetActive(false); continue; }
                    tracks[i].localScale = new Vector3(cfg.caravanScale * left, 1f, 1f);
                }
                real.Draw();
                shown.Draw();
            };
        }

        /// <summary>Something only the view knows to make a noise about.</summary>
        public event System.Action<SoundSet, Vector3> Heard;

        // ---------- the lamp and the mirrors ----------

        void Beam(BeamRoad road)
        {
            var glasses = new List<(BeamRoad.Mirror mirror, Transform turns)>();
            Transform stop = null, lamp = null;
            for (int i = 0; i < road.Sight.spots.Count; i++)
            {
                var spot = road.Sight.spots[i];
                var turn = Quaternion.Euler(0f, spot.yaw, 0f);
                if (spot.kind == 0) lamp = Solid(Model(cfg.beamTower, road.Spot(i), turn), 0.55f, 2.4f);
                else if (spot.kind == 2) stop = Solid(Model(cfg.beamStop, road.Spot(i), turn), 0.4f, 2.6f);
                else if (spot.kind == 1)
                {
                    Solid(Model(cfg.beamMirror, road.Spot(i), turn), 0.45f, 2.2f);
                    glasses.Add((road.Mirrors.Find(m => m.spot == i), Model(cfg.beamGlass, road.Glass(i), Quaternion.identity)));
                }
            }
            var core = mats.Glow(cfg.beamColor);
            var haze = mats.GetTransparent(new Color(cfg.beamColor.r, cfg.beamColor.g * 0.8f, cfg.beamColor.b * 0.5f, 0.45f));
            var beams = new List<(Transform core, Transform haze)>();
            Transform Shaft(Material m)
            {
                var t = mats.Primitive(PrimitiveType.Cylinder, cfg.beamColor, transform, "Light", keepCollider: false).transform;
                var look = t.GetComponent<Renderer>();
                (look.sharedMaterial, look.shadowCastingMode) = (m, UnityEngine.Rendering.ShadowCastingMode.Off);
                return t;
            }
            int spark = run.FxColor(cfg.beamColor);
            var red = mats.Primitive(PrimitiveType.Sphere, Color.red, transform, "Signal", keepCollider: false).transform;
            red.GetComponent<Renderer>().sharedMaterial = mats.Glow(new Color(1f, 0.25f, 0.2f));
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(red, false);
            (glow.type, glow.color, glow.range, glow.intensity) = (LightType.Point, new Color(1f, 0.3f, 0.25f), 14f, 5f);
            var shine = new GameObject("Lamp").AddComponent<Light>();
            shine.transform.SetParent(transform, false);
            (shine.type, shine.color, shine.range, shine.intensity) = (LightType.Point, cfg.beamColor, 12f, 4f);
            if (lamp != null) shine.transform.position = road.Glass(0);
            foreach (var (m, turns) in glasses) turns.rotation = Quaternion.LookRotation(road.Facing(m));
            draw = () =>
            {
                float t = Time.time, dt = Time.deltaTime;
                foreach (var (m, turns) in glasses)
                {
                    // It swings past where it's going, and settles.
                    float shake = Mathf.Exp(-m.turned * 5f) * Mathf.Sin(m.turned * 22f) * 10f;
                    turns.rotation = Quaternion.Slerp(turns.rotation, Quaternion.LookRotation(road.Facing(m)) * Quaternion.Euler(0f, shake, 0f), 1f - Mathf.Exp(-14f * dt));
                }
                int n = road.Light.Count - 1;
                while (beams.Count < n) beams.Add((Shaft(core), Shaft(haze)));
                for (int i = 0; i < beams.Count; i++)
                {
                    bool on = i < n;
                    if (beams[i].core.gameObject.activeSelf != on) { beams[i].core.gameObject.SetActive(on); beams[i].haze.gameObject.SetActive(on); }
                    if (!on) continue;
                    Vector3 a = road.Light[i], b = road.Light[i + 1], way = b - a;
                    var turn = Quaternion.FromToRotation(Vector3.up, way.normalized);
                    float half = way.magnitude * 0.5f, wide = cfg.beamWide * (1f + 0.12f * Mathf.Sin(t * 31f + i));
                    beams[i].core.SetPositionAndRotation((a + b) * 0.5f, turn);
                    beams[i].core.localScale = new Vector3(wide * 0.6f, half, wide * 0.6f);
                    beams[i].haze.SetPositionAndRotation((a + b) * 0.5f, turn);
                    beams[i].haze.localScale = new Vector3(wide * 1.9f, half, wide * 1.9f);
                }
                if (n > 0 && Every(0.05f)) run.Fx.SpawnShard(road.Light[n], Random.onUnitSphere * 3f + Vector3.up * 1.5f, 12f, 0.09f, 0.5f, spark);
                bool lit = road.Lit || road.Done;
                red.gameObject.SetActive(lit && stop != null);
                if (stop == null || !lit) return;
                red.position = stop.position + Vector3.up * 3.05f;
                red.localScale = Vector3.one * (0.55f * road.Held01 * (1f + 0.12f * Mathf.Sin(t * 6f)));
                glow.intensity = 5f * road.Held01;
            };
        }

        Transform Solid(Transform piece, float radius, float high)
        {
            var solid = piece.gameObject.AddComponent<CapsuleCollider>();
            (solid.radius, solid.height, solid.center) = (radius, high, Vector3.up * high * 0.5f);
            return piece;
        }

        // ---------- the singers ----------

        static readonly Color[] Pitches = { new(0.25f, 0.5f, 1f), new(0.45f, 0.95f, 0.3f), new(1f, 0.3f, 0.65f) };

        void Song(SongRoad road)
        {
            Solid(Model(cfg.songPost, road.Bird, Quaternion.Euler(0f, road.Sight.yaw, 0f)), 0.2f, 1.9f);
            var heads = new List<Transform>();
            var sung = new float[road.Singers.Count];
            foreach (var x in road.Singers)
            {
                Vector3 to = road.At - x.at;
                to.y = 0f;
                heads.Add(Solid(Model(cfg.songFlower, x.at, to.sqrMagnitude > 0.1f ? Quaternion.LookRotation(to) : Quaternion.identity), 0.6f, 1.5f));
            }
            const float big = 1.55f;
            var pitch = new int[3];
            for (int i = 0; i < 3; i++) pitch[i] = run.FxColor(Pitches[i]);
            int petal = run.FxColor(new Color(1f, 0.5f, 0.7f));
            // What each has sung hangs over it, left to right, high notes higher, till the bird starts again. The first
            // three are the bird's.
            var ink = new Material[3];
            for (int i = 0; i < 3; i++) ink[i] = mats.Get(Pitches[i]);
            var notes = new List<(Transform root, Renderer[] parts)>();
            var age = new float[(road.Singers.Count + 1) * SongRoad.Notes];
            var high = new int[age.Length];
            for (int i = 0; i < age.Length; i++)
            {
                age[i] = -1f;
                var note = new GameObject("Note").transform;
                note.SetParent(transform, false);
                Renderer Bit(PrimitiveType shape, Vector3 at, Vector3 size)
                {
                    var t = mats.Primitive(shape, Color.white, note, "Bit", keepCollider: false).transform;
                    (t.localPosition, t.localScale) = (at, size);
                    var look = t.GetComponent<Renderer>();
                    look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    return look;
                }
                notes.Add((note, new[] { Bit(PrimitiveType.Sphere, Vector3.zero, new Vector3(0.44f, 0.34f, 0.34f)), Bit(PrimitiveType.Cube, new Vector3(0.19f, 0.42f, 0f), new Vector3(0.07f, 0.84f, 0.07f)), Bit(PrimitiveType.Cube, new Vector3(0.31f, 0.74f, 0f), new Vector3(0.28f, 0.12f, 0.07f)) }));
                note.gameObject.SetActive(false);
            }
            int nth = 0, whose = -9;
            road.Sang += (who, note) =>
            {
                if (who < 0 && whose >= 0) for (int i = 0; i < age.Length; i++) age[i] = -1f;
                if (who != whose) (whose, nth) = (who, 0);
                if (nth < SongRoad.Notes)
                {
                    int i = (who + 1) * SongRoad.Notes + nth++;
                    (age[i], high[i]) = (0f, note);
                    foreach (var part in notes[i].parts) part.sharedMaterial = ink[note];
                }
                Vector3 at = who < 0 ? road.Bird : road.Singers[who].at;
                if (who >= 0) sung[who] = 1f;
                for (int k = 0; k < 7; k++)
                {
                    float a = k * Mathf.PI * 2f / 7f;
                    run.Fx.SpawnShard(at + Vector3.up * 2.2f, new Vector3(Mathf.Cos(a), 0.6f + 0.5f * note, Mathf.Sin(a)) * 1.7f, 0f, 0.16f, 0.9f, pitch[note]);
                }
            };
            road.Snapped += x => Spray(x.at + Vector3.up, 26, 6f, petal, 0.18f);
            road.WasDone += () => { if (road.Real < road.Singers.Count) Spray(road.Singers[road.Real].at + Vector3.up, 40, 6f, pitch[1], 0.16f); };
            draw = () =>
            {
                float t = Time.time, dt = Time.deltaTime;
                var cam = Camera.main;
                Vector3 across = cam != null ? cam.transform.right : Vector3.right;
                across.y = 0f;
                across.Normalize();
                for (int i = 0; i < notes.Count; i++)
                {
                    int who = i / SongRoad.Notes - 1;
                    bool on = age[i] >= 0f && !road.Done && !(who >= 0 && road.Singers[who].shut);
                    if (notes[i].root.gameObject.activeSelf != on) notes[i].root.gameObject.SetActive(on);
                    if (!on) continue;
                    age[i] += dt;
                    float pop = 1f - Mathf.Exp(-9f * age[i]) * Mathf.Cos(age[i] * 16f);
                    Vector3 over = (who < 0 ? road.Bird + Vector3.up * 2.4f : road.Singers[who].at + Vector3.up * 3f) + across * ((i % SongRoad.Notes - 1) * 0.9f) + Vector3.up * (0.5f * high[i] + 0.06f * Mathf.Sin(t * 2.4f + i));
                    notes[i].root.SetPositionAndRotation(over, Quaternion.LookRotation(Vector3.Cross(across, Vector3.up), Vector3.up) * Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(t * 1.8f + i)));
                    notes[i].root.localScale = Vector3.one * (Mathf.Max(0.01f, pop) * (who < 0 ? 1.1f : 1.3f));
                }
                for (int i = 0; i < heads.Count; i++)
                {
                    var x = road.Singers[i];
                    sung[i] = Mathf.MoveTowards(sung[i], 0f, dt * 3.2f);
                    float bite = Mathf.Exp(-x.bit * 7f), shut = x.shut || road.Done ? 0.45f : 1f, sway = 4f * Mathf.Sin(t * 1.2f + i * 1.7f);
                    heads[i].localScale = Vector3.Lerp(heads[i].localScale, big * new Vector3(1f + 0.16f * sung[i] + 0.7f * bite, shut * (1f + 0.22f * sung[i] + 0.5f * bite), 1f + 0.16f * sung[i] + 0.7f * bite), 1f - Mathf.Exp(-22f * dt));
                    Vector3 to = road.At - x.at;
                    to.y = 0f;
                    // The one with somebody in it knocks about a bit, for anybody who's stood still long enough to see.
                    float knock = i == road.Real && !road.Done && Mathf.Repeat(t, 7f) < 0.35f ? 5f * Mathf.Sin(t * 45f) : 0f;
                    heads[i].rotation = (to.sqrMagnitude > 0.1f ? Quaternion.LookRotation(to) : Quaternion.identity) * Quaternion.Euler(sway * 0.6f - 10f * sung[i], 0f, sway + knock);
                }
            };
        }

        // ---------- the pollen beetle ----------

        void Escort(EscortRoad road)
        {
            var family = cfg.escortBeast;
            var rig = new RigDrawer(cfg.escortRig != null ? cfg.escortRig : family.rig, family.anim, hopper: false, mats, 1);
            int pollen = run.FxColor(new Color(1f, 0.87f, 0.35f));
            var solid = new GameObject("Beetle").AddComponent<SphereCollider>();
            solid.transform.SetParent(transform, false);
            solid.radius = family.radius * cfg.escortScale * 0.85f;
            float scared = 0f, glad = 0f;
            road.Began += mood => { if (mood == EscortRoad.Mood.There) for (int i = 0; i < 5; i++) Spray(road.Beetle + Vector3.up * (1f + 0.5f * i), 20, 8f, pollen, 0.2f); };
            draw = () =>
            {
                float t = Time.time, dt = Time.deltaTime, size = cfg.escortScale * family.model.scale;
                var mood = road.Now;
                scared = Mathf.MoveTowards(scared, mood == EscortRoad.Mood.Scared ? 1f : 0f, dt * 4f);
                glad = Mathf.MoveTowards(glad, mood == EscortRoad.Mood.There ? 1f : 0f, dt * 2f);
                float hop = glad * Mathf.Abs(Mathf.Sin(t * 5f)) * 0.5f, shiver = scared * Mathf.Sin(t * 47f);
                Vector3 at = road.Beetle + Vector3.up * hop + new Vector3(shiver * 0.04f, 0f, 0f);
                solid.transform.position = road.Beetle + Vector3.up * solid.radius * 0.8f;
                var pose = new RigPose
                {
                    time = t, seed = 0.7f, hop = -1f, awake = false, gait = road.Walked / Mathf.Max(0.05f, rig.Stride * size) * Mathf.PI,
                    run = mood == EscortRoad.Mood.Walking ? 0.7f : 0f, asleep = mood == EscortRoad.Mood.Dozing ? 0.7f : 0f, startle = scared,
                };
                // Frightened, it makes itself as small as it can. It isn't very small.
                var scale = new Vector3(1f + 0.14f * scared, 1f - 0.34f * scared + 0.03f * Mathf.Sin(t * 2f), 1f + 0.1f * scared) * size;
                rig.Clear();
                rig.Add(Matrix4x4.TRS(at, Quaternion.LookRotation(road.Facing.sqrMagnitude > 0.01f ? road.Facing : Vector3.forward), scale) * Matrix4x4.TRS(family.model.offset / Mathf.Max(0.01f, family.model.scale), Quaternion.Euler(family.model.rotation), Vector3.one), pose);
                rig.Draw();
                if (Every(mood == EscortRoad.Mood.Walking ? 0.09f : 0.25f))
                    run.Fx.SpawnShard(at + Vector3.up * solid.radius * 1.4f + Random.insideUnitSphere * solid.radius, Vector3.up * 0.4f + Random.insideUnitSphere * 0.5f, 0.3f, 0.045f + 0.035f * Random.value, 1.6f, pollen);
            };
        }


        // ---------- the horns ----------

        void Horns(HornsRoad road)
        {
            var bells = new List<Transform>();
            var plugs = new List<Transform>();
            var glows = new List<Light>();
            for (int i = 0; i < road.Horns.Count; i++)
            {
                var h = road.Horns[i];
                Vector3 to = road.At - h.at;
                to.y = 0f;
                var turn = to.sqrMagnitude > 0.1f ? Quaternion.LookRotation(to) : Quaternion.identity;
                var stand = Solid(Model(cfg.hornStand, h.at, turn), 0.5f, 2f);
                var bell = Model(cfg.hornBell, h.at + Vector3.up * cfg.hornHigh, turn);
                bell.SetParent(stand, true);
                bells.Add(bell);
                var plug = Model(cfg.hornPlug, h.at + Vector3.up * cfg.hornHigh, turn);
                plug.SetParent(stand, true);
                plugs.Add(plug);
                var glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(bell, false);
                glow.transform.localPosition = Vector3.forward * 0.8f;
                var c = i < cfg.hornColors.Count ? cfg.hornColors[i] : Color.white;
                (glow.type, glow.color, glow.range, glow.intensity) = (LightType.Point, c, 8f, 3f);
                glows.Add(glow);
            }
            var colors = new List<int>();
            for (int i = 0; i < road.Horns.Count; i++) colors.Add(run.FxColor(i < cfg.hornColors.Count ? cfg.hornColors[i] : Color.white));
            draw = () =>
            {
                float t = Time.time;
                for (int i = 0; i < bells.Count; i++)
                {
                    var h = road.Horns[i];
                    float blow = h.shut ? 0f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.6f + i * 2.1f)), 3f), knock = Mathf.Exp(-h.turned * 6f) * Mathf.Sin(h.turned * 30f);
                    bells[i].localScale = new Vector3(1f + 0.12f * blow + 0.1f * knock, 1f + 0.12f * blow - 0.1f * knock, 1f + 0.18f * blow);
                    if (plugs[i].gameObject.activeSelf != h.shut) plugs[i].gameObject.SetActive(h.shut);
                    glows[i].intensity = h.shut ? 0f : 2f + 4f * blow;
                    if (h.shut || blow < 0.6f || Random.value > Time.deltaTime * 9f) continue;
                    run.Fx.SpawnShard(bells[i].position + bells[i].forward * 0.9f, bells[i].forward * 3f + Random.insideUnitSphere, 0f, 0.13f, 1.1f, colors[i]);
                }
            };
        }
    }
}
