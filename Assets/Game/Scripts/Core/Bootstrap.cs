using Roguelike.Campaign;
using UnityEngine;

namespace Roguelike
{
    /// <summary>
    /// Entry point for the stage 1 scene. Builds the whole world from GameConfig at runtime,
    /// and restarts by tearing that world down and rebuilding it, so restarting doesn't
    /// depend on the scene list in Build Settings.
    /// </summary>
    public class Bootstrap : MonoBehaviour
    {
        [SerializeField] GameConfig config;

        GameInput input;
        GameMenu menu;
        GameAudio sound;
        MaterialFactory materials;
        Transform world;
        PlayerHealth playerHealth;
        PlayerController playerController;
        /// <summary>The map's own look when it has one, else the game's.</summary>
        VisualConfig Look => ActiveMap != null && ActiveMap.look != null ? ActiveMap.look : config.visual;
        /// <summary>The campaign plays on its own copy of the map; survival on the original.</summary>
        MapConfig ActiveMap => GameSession.Mode == GameMode.Campaign && config.campaign != null && config.campaign.map != null ? config.campaign.map : config.map;

        // The map is slow to build, so it outlives the world and is reused on restart.
        MapInstance map;

        void Awake()
        {
            if (!ConfigIsComplete())
            {
                enabled = false;
                return;
            }

            input = new GameInput();
            materials = new MaterialFactory(config.arena.surfaceSmoothness, Look);
            if (config.menu != null)
            {
                menu = gameObject.AddComponent<GameMenu>();
                menu.Init(config.menu, input, Restart, config.campaign != null && config.campaign.map != null);
                menu.SetCampaign(config.campaign);
            }
            if (config.sound != null)
            {
                sound = gameObject.AddComponent<GameAudio>();
                sound.Init(config.sound);
            }
            BuildWorld();
            if (menu == null) SetCursorCaptured(true);
        }

        bool ConfigIsComplete()
        {
            if (config != null && config.player != null && config.camera != null && config.arena != null
                && config.gun != null && config.horde != null && config.spawner != null
                && config.families.Count > 0 && !config.families.Contains(null)
                && config.tongue != null && config.bombSacs != null && config.crabPlates != null) return true;
            Debug.LogError("Bootstrap needs a GameConfig with every config and at least one enemy family assigned.", this);
            return false;
        }

        void BuildWorld()
        {
            world = new GameObject("World").transform;

            // The practice range is the flat arena: the map waits, hidden, for the player to come back.
            bool practice = GameSession.InPractice;
            var mapConfig = practice ? null : ActiveMap;
            if (map != null) map.Root.SetActive(!practice);
            if (map != null && !practice && map.Config != mapConfig)
            {
                // Switched mode: the other mode has its own map. Off first: Destroy waits for the end of the
                // frame, and the old cliffs would still be in the way while the new ground is sampled.
                map.Root.SetActive(false);
                Destroy(map.Root);
                map = null;
            }
            ArenaBuilder.Build(config.arena, materials, world, Look, mapConfig);
            if (mapConfig != null && map == null)
            {
                map = MapBuilder.Build(mapConfig, materials);
                Debug.Log($"Map {mapConfig.name}: spawned in {map.SpawnSeconds:F2}s, ground sampled in {map.GroundSeconds:F2}s, " +
                          $"{map.Ground.WalkableCount} walkable cells of {map.Ground.Width * map.Ground.Depth}.");
            }

            var here = practice ? null : map;

            // Player: a CharacterController with a capsule body and a nose block that shows facing.
            bool campaign = GameSession.Mode == GameMode.Campaign && config.campaign != null;
            // The campaign has its own movement and camera; survival keeps its own.
            var pc = campaign && config.campaign.player != null ? config.campaign.player : config.player;
            var camCfg = campaign && config.campaign.camera != null ? config.campaign.camera : config.camera;
            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(world, false);
            if (here != null) playerGo.transform.SetPositionAndRotation(here.Spawn, Quaternion.Euler(0f, here.SpawnYaw, 0f));
            var resume = campaign && !practice ? GameSession.Resume : null;
            GameSession.Resume = null;
            if (resume != null) playerGo.transform.SetPositionAndRotation(resume.position, Quaternion.Euler(0f, resume.yaw, 0f));
            var controller = playerGo.AddComponent<CharacterController>();
            controller.skinWidth = pc.capsuleRadius * 0.1f;

            var bodyModel = pc.model.Spawn(playerGo.transform, "Body Model");
            materials.Convert(bodyModel);
            Animator bodyAnimator = null;
            if (bodyModel != null && pc.animatorController != null)
            {
                bodyAnimator = bodyModel.GetComponentInChildren<Animator>();
                if (bodyAnimator == null) bodyAnimator = bodyModel.AddComponent<Animator>();
                bodyAnimator.runtimeAnimatorController = pc.animatorController;
                bodyAnimator.applyRootMotion = false;
                bodyAnimator.enabled = true;
            }
            if (bodyModel == null)
            {
                var body = materials.Primitive(PrimitiveType.Capsule, pc.color, playerGo.transform, "Body", keepCollider: false).transform;
                body.localScale = new Vector3(pc.capsuleRadius * 2f, pc.capsuleHeight * 0.5f, pc.capsuleRadius * 2f);
                body.localPosition = Vector3.up * (pc.capsuleHeight * 0.5f);

                var nose = materials.Primitive(PrimitiveType.Cube, Color.Lerp(pc.color, Color.black, 0.5f), playerGo.transform, "Facing", keepCollider: false).transform;
                nose.localScale = Vector3.one * (pc.capsuleRadius * 0.6f);
                nose.localPosition = new Vector3(0f, pc.capsuleHeight * 0.7f, pc.capsuleRadius);
            }

            playerHealth = new PlayerHealth();
            playerHealth.Init(pc.maxHealth);
            if (resume != null) playerHealth.Restore(resume.health);
            playerController = playerGo.AddComponent<PlayerController>();
            playerController.Animator = bodyAnimator;
            playerHealth.Died += () => playerController.ControlEnabled = false;

            // Camera.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(world, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = config.arena.skyColor;
            if (Look != null) { LookBuilder.SetupCamera(Look, cam); LookBuilder.AddMotes(Look, camGo.transform); }
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<ThirdPersonCamera>();

            playerController.Init(pc, input, follow, campaign);
            follow.Init(camCfg, input, playerGo.transform);

            // The run: enemies, spawner, gun, bullets, eating.
            var runGo = new GameObject("Run");
            runGo.transform.SetParent(world, false);
            var run = runGo.AddComponent<RunController>();
            run.Init(config, playerController, playerHealth, cam, materials, here?.Ground, territories: !practice);
            run.Map = here;
            CampaignSite site = null;
            if (GameSession.Mode == GameMode.Campaign && config.campaign != null)
            {
                run.Sim.Waves = config.campaign.waves;
                var motor = playerController.Motor;
                run.Sim.PlayerEvading = () => motor.Invulnerable;
                GameSession.Campaign ??= CampaignSession.LoadOrCreate(SaveStore.Default(config.campaign.saveFolder), config.campaign);
                // The range pays nothing: no research, no loot.
                if (!practice) GameSession.Campaign.Bind(run.Sim, config.families);
                run.Sim.UseCampaignRules(config.campaign.survivalHunger);
                CampaignSite.PrepareTerritory(config.campaign, run.Sim, here);
                run.ApplyBuild(practice ? GameSession.Practice.draft : GameSession.Campaign.Character.build, config.campaign);
                site = new GameObject("Campaign Site").AddComponent<CampaignSite>();
                site.transform.SetParent(world, false);
                site.Init(config.campaign, run, input, GameSession.Campaign, materials, () => { if (menu != null) menu.OpenSurgery(); }, practice);
            }

            var hud = new GameObject("HUD").AddComponent<Hud>();
            hud.transform.SetParent(world, false);
            hud.Init(playerHealth, playerController, run, site, config.campaign);

            CharacterAnimator animator = null;
            if (pc.animation != null && bodyModel != null)
            {
                animator = playerGo.AddComponent<CharacterAnimator>();
                animator.Init(pc.animation, playerController, pc, bodyModel.transform, run.Gun);
            }
            if (sound != null) sound.Bind(run, animator, camGo.transform);

            var debug = new GameObject("Debug Overlay").AddComponent<DebugOverlay>();
            debug.transform.SetParent(world, false);
            debug.Init(input, run);

            MenuStage stage = null;
            if (menu != null && config.menuStage != null)
                stage = MenuStage.Build(config.menuStage, materials, world, playerGo.transform.position, playerGo.transform.eulerAngles.y);

            if (menu != null) menu.Bind(run, playerHealth, follow, playerGo.transform, stage);
        }

        void Restart()
        {
            GameSession.Campaign?.Save();
            // Destroy is deferred to end of frame, so detach first to keep this frame's lookups clean.
            world.gameObject.SetActive(false);
            Destroy(world.gameObject);
            BuildWorld();
        }

        void Update()
        {
            if (GameSession.Mode == GameMode.Campaign && !GameMenu.Frozen) GameSession.Campaign?.Tick(Time.deltaTime);
            // Without a menu config: R restarts, Esc frees the mouse and a click takes it back.
            if (menu != null) return;
            if (input.RestartPressed) Restart();
            if (input.PausePressed) SetCursorCaptured(false);
            else if (input.ClickPressed && Cursor.lockState != CursorLockMode.Locked) SetCursorCaptured(true);
        }

        void OnApplicationQuit() => GameSession.Campaign?.Save();

        static void SetCursorCaptured(bool captured)
        {
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        void OnDestroy()
        {
            input?.Dispose();
            if (map != null) Destroy(map.Root);
            materials?.Dispose();
            LookBuilder.ClearGlobals();
            SetCursorCaptured(false);
        }
    }
}
