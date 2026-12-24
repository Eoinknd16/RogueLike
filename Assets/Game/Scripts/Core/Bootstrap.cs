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

        LookSwitcher looks;
        Coop coop;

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
                menu.SetCampaign(config.campaign, PreviewHero);
                menu.SetParty(config.party);
            }
            if (config.sound != null)
            {
                sound = gameObject.AddComponent<GameAudio>();
                sound.Init(config.sound);
            }
            if (menu != null) coop = Coop.Create(gameObject, config, materials, sound, menu.EnterFriends, menu.ThrownOut);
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

            looks ??= LookSwitcher.Create(gameObject, config, materials, input);
            if (Look != null) looks.Dress(Look, mapConfig, world.GetComponentInChildren<Light>());

            var here = practice ? null : map;

            // Player: a CharacterController with a capsule body and a nose block that shows facing.
            bool campaign = GameSession.Mode == GameMode.Campaign && config.campaign != null;
            var party = GameSession.Mode == GameMode.Party && config.party != null && config.campaign != null ? GameSession.Party : null;
            // The campaign has its own movement and camera, and party games are played with them; survival keeps its own.
            bool modern = campaign || party != null;
            var pc = modern && config.campaign.player != null ? config.campaign.player : config.player;
            var camCfg = modern && config.campaign.camera != null ? config.campaign.camera : config.camera;
            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(world, false);
            if (here != null) playerGo.transform.SetPositionAndRotation(here.Spawn, Quaternion.Euler(0f, here.SpawnYaw, 0f));
            var resume = campaign && !practice ? GameSession.Resume : null;
            GameSession.Resume = null;
            if (campaign) GameSession.Campaign ??= CampaignSession.LoadOrCreate(SaveStore.Default(config.campaign.saveFolder), config.campaign);
            // The campaign has a time of day. Survival has whichever look the player chose.
            looks.Follow(campaign ? GameSession.Campaign.Sky : null);
            // Back to the last table they rested at.
            if (campaign && !practice && resume == null && CampaignSite.Bed(config.campaign, here, GameSession.Campaign.Character) is { } bed)
                playerGo.transform.SetPositionAndRotation(bed.at, Quaternion.Euler(0f, bed.yaw, 0f));
            if (resume != null) playerGo.transform.SetPositionAndRotation(resume.position, Quaternion.Euler(0f, resume.yaw, 0f));
            // Beside the friend whose world it is.
            if (campaign && !practice && GameSession.Arrive is { } beside) playerGo.transform.SetPositionAndRotation(beside.at, Quaternion.Euler(0f, beside.yaw, 0f));
            GameSession.Arrive = null;
            var controller = playerGo.AddComponent<CharacterController>();
            controller.skinWidth = pc.capsuleRadius * 0.1f;

            var hero = config.campaign == null ? null : !string.IsNullOrEmpty(previewHero) ? config.campaign.Hero(previewHero)
                     : campaign ? config.campaign.Hero(GameSession.Campaign.Character.heroId) : party != null ? config.campaign.Hero(party.hero) : null;
            bodyConfig = pc;
            var bodyModel = SpawnBody(hero, playerGo.transform, out var bodyAnimator);
            var worn = modern ? WornParts.On(bodyModel, ModelOf(hero), materials, config.gore, config.gun.pipBody) : null;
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
            void Drop() => playerController.ControlEnabled = !(playerController.Fallen = true);
            playerHealth.Died += Drop;
            playerHealth.WentDown += Drop;
            playerHealth.GotUp += () => playerController.ControlEnabled = !(playerController.Fallen = false);

            // Camera.
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(world, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = config.arena.skyColor;
            if (Look != null) { LookBuilder.SetupCamera(Look, cam); LookBuilder.AddMotes(Look, camGo.transform); }
            camGo.AddComponent<AudioListener>();
            var follow = camGo.AddComponent<ThirdPersonCamera>();

            playerController.Init(pc, input, follow, modern);
            follow.Init(camCfg, input, playerGo.transform);
            playerHealth.Died += () => follow.Mourning = true;
            eye = follow;

            // The run: enemies, spawner, gun, bullets, eating.
            var runGo = new GameObject("Run");
            runGo.transform.SetParent(world, false);
            var run = runGo.AddComponent<RunController>();
            // A party game's host has no dens. Its guests have only what the host's got.
            run.Init(config, playerController, playerHealth, cam, materials, here?.Ground, territories: !practice && party is not { hosting: true },
                visiting: party is { hosting: false } || campaign && !practice && GameSession.Campaign.Visiting);
            run.Map = here;
            run.Worn = worn;
            CampaignSite site = null;
            if (GameSession.Mode == GameMode.Campaign && config.campaign != null)
            {
                run.Sim.Waves = config.campaign.waves;
                var motor = playerController.Motor;
                // With friends about nothing stops for an operation, so nothing bites during one either.
                run.Sim.PlayerEvading = () => motor.Invulnerable || Coop.JustUp || GameMenu.Current is GameMenu.Screen.Surgery or GameMenu.Screen.Intro;
                // The range pays nothing: no research, no loot.
                if (!practice) GameSession.Campaign.Bind(run.Sim, config.families);
                run.Sim.UseCampaignRules(config.campaign.survivalHunger, config.campaign.threat, here != null ? here.Spawn : Vector3.zero);
                CampaignSite.PrepareTerritory(config.campaign, run.Sim, here);
                run.ApplyBuild(practice ? GameSession.Practice.draft : GameSession.Campaign.Character.build, config.campaign);
                site = new GameObject("Campaign Site").AddComponent<CampaignSite>();
                site.transform.SetParent(world, false);
                site.HeroModel = ModelOf(hero);
                site.Init(config.campaign, run, input, GameSession.Campaign, materials, () => { if (menu != null) menu.OpenSurgery(); }, practice);
                if (resume != null) playerHealth.Restore(resume.health);   // now that the character's own health counts
            }

            PartySite arena = null;
            if (party != null)
            {
                run.Sim.Waves = false;
                var motor = playerController.Motor;
                run.Sim.UseCampaignRules(false, config.campaign.threat, here != null && here.TryMarker(config.party.marker, out var ring) ? ring : Vector3.zero, ownParts: false);
                arena = PartySite.Build(config.party, run, input, materials, world, party, sound);
                run.Sim.PlayerEvading = () => motor.Invulnerable || Coop.JustUp || arena.Untouchable;
            }

            var hud = new GameObject("HUD").AddComponent<Hud>();
            hud.transform.SetParent(world, false);
            hud.Init(playerHealth, playerController, run, site, config.campaign, arena);

            bodyRun = run;
            var animator = Animate(bodyModel);
            if (site != null) (site.BodyMotion, site.View) = (animator, eye);
            BodyHider.On(bodyModel, run.Gun.transform, camCfg, pc, camGo.transform);
            if (sound != null) sound.Bind(run, animator, camGo.transform);
            if (sound != null && site != null) site.PlaySound += (set, at, pitch) => sound.Play(set, at, 1f, pitch);
            if (sound != null && site != null) site.Hushed += sound.Hush;

            var debug = new GameObject("Debug Overlay").AddComponent<DebugOverlay>();
            debug.transform.SetParent(world, false);
            debug.Init(input, run);

            stage = null;
            bodySite = site;
            if (menu != null && config.menuStage != null)
                stage = MenuStage.Build(config.menuStage, materials, world, playerGo.transform.position, playerGo.transform.eulerAngles.y);

            if (menu != null)
                menu.MakeSurgery = campaign && config.campaign.surgery != null
                    ? () => SurgeryStage.Build(config.campaign, run, materials, hero, world) : null;
            if (menu != null) menu.Site = site;
            if (coop != null) coop.Bind(campaign && !practice || party != null ? run : null, world);
            if (menu != null) menu.Bind(run, playerHealth, follow, playerGo.transform, stage);
        }

        // ---- the player's body ----

        bool woken;   // the last world ended with them dying in it
        CampaignSite bodySite;
        ThirdPersonCamera eye;
        MenuStage stage;
        PlayerConfig bodyConfig;
        RunController bodyRun;
        GameObject body;
        CharacterAnimator bodyMotion;
        /// <summary>The character being looked at on the menu, or null.</summary>
        [System.NonSerialized] string previewHero;

        PrefabModel ModelOf(HeroDef hero) => hero != null && hero.model.IsSet ? hero.model : bodyConfig.model;

        GameObject SpawnBody(HeroDef hero, Transform player, out Animator animator)
        {
            body = ModelOf(hero).Spawn(player, "Body Model");
            materials.Convert(body);
            animator = null;
            if (body == null || bodyConfig.animatorController == null) return body;
            animator = body.GetComponentInChildren<Animator>();
            if (animator == null) animator = body.AddComponent<Animator>();
            animator.runtimeAnimatorController = bodyConfig.animatorController;
            animator.applyRootMotion = false;
            animator.enabled = true;
            return body;
        }

        CharacterAnimator Animate(GameObject model)
        {
            if (bodyConfig.animation == null || model == null) return null;
            bodyMotion = playerController.gameObject.AddComponent<CharacterAnimator>();
            bodyMotion.Init(bodyConfig.animation, playerController, bodyConfig, model.transform, bodyRun.Gun);
            bodyMotion.Flask = FlaskProp.Build(materials, playerController.transform);
            bodyRun.BodyMotion = bodyMotion;
            if (woken) bodyMotion.Wake();
            woken = false;
            return bodyMotion;
        }

        /// <summary>Menu: shows a character in place of the current body. Empty puts the world's own back. Null only forgets, for a world that's about to be rebuilt.</summary>
        void PreviewHero(string id)
        {
            previewHero = string.IsNullOrEmpty(id) ? null : id;
            if (id == null || body == null || config.campaign == null) return;
            body.SetActive(false);
            Destroy(body);
            if (bodyMotion != null) Destroy(bodyMotion);
            playerController.Animator = null;
            // Nobody in particular: whoever this world was built with.
            var hero = id.Length > 0 ? config.campaign.Hero(id) : GameSession.Mode == GameMode.Campaign && GameSession.Campaign != null ? config.campaign.Hero(GameSession.Campaign.Character.heroId) : null;
            var model = SpawnBody(hero, playerController.transform, out var animator);
            playerController.Animator = animator;
            Animate(model);
        }

        void Restart()
        {
            GameSession.Campaign?.Save();
            // It's their friends' world as well. They wake up in it as it is.
            if (Coop.Together && bodySite != null && playerHealth.IsDead && GameSession.Mode == GameMode.Campaign && !GameSession.InPractice) { Wake(); return; }
            woken = playerHealth.IsDead && GameSession.Mode == GameMode.Campaign && !GameSession.InPractice;
            // Destroy is deferred to end of frame, so detach first to keep this frame's lookups clean.
            world.gameObject.SetActive(false);
            Destroy(world.gameObject);
            BuildWorld();
        }

        void Wake()
        {
            var (at, yaw) = CampaignSite.Bed(config.campaign, map, GameSession.Campaign.Character) ?? (map.Spawn, map.SpawnYaw);
            playerController.Warp(at, yaw);
            playerHealth.Wake();
            playerController.ControlEnabled = !(playerController.Fallen = false);
            bodySite.WakeUp();
            if (bodyMotion != null) bodyMotion.Wake();
            if (menu != null) menu.Bind(bodyRun, playerHealth, eye, playerController.transform, stage);
        }

        void Update()
        {
            GameDisplay.Tick();
            Buttons.Tick();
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
