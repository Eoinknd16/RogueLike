using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// The campaign movement exit test: runs the scavenger back and forth between two points (the
    /// Trailhead and the Sun Gate by default), sprinting along the shortest walkable path, and records
    /// every snag and camera jump. A snag is wanting to move but barely moving; the bot tries a jump
    /// first, and only a snag a jump doesn't clear counts as hard. A camera jump is the camera moving
    /// much further in one frame than the scavenger did.
    /// </summary>
    public class RouteLapper : MonoBehaviour
    {
        public struct Snag
        {
            public Vector3 at;
            public bool hard;
            public int leg;
        }

        RunController run;
        PlayerController player;
        Transform cam;
        FlowField toA, toB;
        Vector3 a, b;
        int legs, legsWanted;
        float legTime, stuckFor, jumpCooldown;
        bool jumpedThisSnag;
        Vector3 lastPos, lastCam;
        bool wasInvincible;

        public readonly List<Snag> Snags = new();
        public readonly List<Vector3> CameraJumps = new();
        public readonly List<string> CameraJumpNotes = new();
        float lastPulled = 1f;
        float startTime;
        public readonly List<float> LegSeconds = new();
        public bool Done { get; private set; }
        public int LegsDone => legs;
        public int LegsWanted => legsWanted;
        public float WorstCameraStep { get; private set; }

        const float ArriveRadius = 4f, StuckSpeed = 1.2f, StuckTime = 0.35f, HardStuckTime = 1.2f, CameraJump = 0.75f;

        /// <summary>Starts lapping. A lap is there and back, so <paramref name="laps"/> laps are twice as many legs.</summary>
        public static RouteLapper Begin(RunController run, int laps = 10)
        {
            var map = run.Map;
            if (map == null || !map.HasFace || map.Ground == null)
            {
                Debug.LogWarning("Route laps need a map with a spawn and a face marker.");
                return null;
            }
            var lapper = run.gameObject.AddComponent<RouteLapper>();
            lapper.Setup(run, map.Spawn, map.Face, laps);
            return lapper;
        }

        void Setup(RunController runController, Vector3 from, Vector3 to, int laps)
        {
            run = runController;
            player = run.Player;
            cam = Camera.main != null ? Camera.main.transform : null;
            a = from;
            b = to;
            float reach = Vector3.Distance(a, b) + 60f;
            toA = new FlowField(run.Map.Ground, reach);
            toB = new FlowField(run.Map.Ground, reach);
            toA.Build(a);
            toB.Build(b);
            legsWanted = laps * 2;
            startTime = Time.time;
            lastPos = player.transform.position;
            lastCam = cam != null ? cam.position : Vector3.zero;
            wasInvincible = run.PlayerHealth.Invincible;
            run.PlayerHealth.Invincible = true;
            player.InputOverride = Steer;
        }

        Vector3 Target => legs % 2 == 0 ? b : a;
        FlowField Field => legs % 2 == 0 ? toB : toA;

        MotorInput Steer()
        {
            Vector3 p = player.transform.position;
            Vector3 dir = Field.Direction(p);
            if (dir.sqrMagnitude < 0.01f) { dir = Target - p; dir.y = 0f; }
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            bool jump = false;
            if (stuckFor > StuckTime && !jumpedThisSnag && jumpCooldown <= 0f)
            {
                jump = true;
                jumpedThisSnag = true;
                jumpCooldown = 0.6f;
            }
            return new MotorInput { wishDir = dir, sprintHeld = true, jumpPressed = jump };
        }

        void LateUpdate()
        {
            if (Done || player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            legTime += dt;
            jumpCooldown -= dt;

            Vector3 p = player.transform.position;
            Vector3 moved = p - lastPos;
            float speed = new Vector2(moved.x, moved.z).magnitude / dt;
            if (speed < StuckSpeed)
            {
                stuckFor += dt;
                if (stuckFor >= HardStuckTime) Record(p, hard: true);
            }
            else
            {
                if (jumpedThisSnag && stuckFor > 0f) Record(p, hard: false);
                stuckFor = 0f;
                jumpedThisSnag = false;
            }

            if (cam != null)
            {
                // How much further the camera moved than the scavenger did this frame.
                float step = ((cam.position - lastCam) - moved).magnitude;
                WorstCameraStep = Mathf.Max(WorstCameraStep, step);
                var follow = cam.GetComponent<ThirdPersonCamera>();
                if (step > CameraJump && Time.time - startTime > 1f)
                {
                    CameraJumps.Add(p);
                    if (follow != null) CameraJumpNotes.Add($"pulled {lastPulled:0.00}->{follow.PulledIn:0.00} blocker {follow.LastBlocker} player dy {moved.y:0.00} yaw {follow.Yaw:0}");
                }
                if (follow != null) lastPulled = follow.PulledIn;
                lastCam = cam.position;
            }
            lastPos = p;

            Vector3 to = Target - p;
            to.y = 0f;
            if (to.magnitude <= ArriveRadius)
            {
                LegSeconds.Add(legTime);
                legTime = 0f;
                legs++;
                if (legs >= legsWanted) Finish();
            }
            else if (legTime > 240f)
            {
                Record(p, hard: true);
                Debug.LogWarning($"Route laps: leg {legs + 1} gave up after 4 minutes at {p}.");
                Finish();
            }
        }

        void Record(Vector3 p, bool hard)
        {
            // One record per snag spot.
            foreach (var s in Snags)
                if ((s.at - p).sqrMagnitude < 4f) { stuckFor = hard ? -10f : stuckFor; return; }
            Snags.Add(new Snag { at = p, hard = hard, leg = legs + 1 });
            if (hard)
            {
                stuckFor = -10f;   // don't record it again; carry on
                player.Motor.Planar = Vector3.zero;
            }
        }

        void Finish()
        {
            Done = true;
            player.InputOverride = null;
            run.PlayerHealth.Invincible = wasInvincible;
            Debug.Log(Report());
        }

        public string Report()
        {
            var sb = new StringBuilder();
            int hard = 0;
            foreach (var s in Snags) if (s.hard) hard++;
            sb.Append($"Route laps: {LegSeconds.Count / 2} of {legsWanted / 2} laps, {hard} hard snags, {Snags.Count - hard} jumped snags, ");
            sb.Append($"{CameraJumps.Count} camera jumps (worst step {WorstCameraStep:0.00} m).");
            if (LegSeconds.Count > 0)
            {
                float total = 0f, worst = 0f;
                foreach (var t in LegSeconds) { total += t; worst = Mathf.Max(worst, t); }
                sb.Append($" Legs average {total / LegSeconds.Count:0.0} s, slowest {worst:0.0} s.");
            }
            foreach (var s in Snags) sb.Append($"\n  {(s.hard ? "HARD" : "jump")} snag on leg {s.leg} at ({s.at.x:0.0}, {s.at.y:0.0}, {s.at.z:0.0})");
            for (int i = 0; i < CameraJumps.Count && i < 10; i++) sb.Append($"\n  camera jump at ({CameraJumps[i].x:0.0}, {CameraJumps[i].y:0.0}, {CameraJumps[i].z:0.0}) {(i < CameraJumpNotes.Count ? CameraJumpNotes[i] : "")}");
            return sb.ToString();
        }
    }
}
