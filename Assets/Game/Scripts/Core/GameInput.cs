using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Roguelike
{
    /// <summary>
    /// All player input in one place. Keyboard/mouse and gamepad are bound side by side,
    /// so whichever device the player touches just works.
    /// </summary>
    public sealed class GameInput : IDisposable
    {
        readonly InputActionMap map;
        readonly InputAction move, lookMouse, lookStick, fire, jump, dash, slide, restart, debugToggle, nextLook, click;
        readonly InputAction pause, navigate, submit, back;
        readonly InputAction sprint, sprintToggle, dodge, shoulderSwap, interact, character, flask, grapple, map_;
        readonly InputAction debugLaps;
        readonly InputAction debugSpawn, debugTongue, debugBombSacs, debugCrabPlates, debugInvincible;
        readonly InputAction debugPuffer, debugShock, debugSpores, debugVenom, debugHunger;
        readonly InputAction debugAutopilot;
        readonly InputAction debugShell, debugWings, debugThorns, debugJaws, debugPlates;

        public GameInput()
        {
            map = new InputActionMap("Player");

            move = map.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            move.AddBinding("<Gamepad>/leftStick");

            lookMouse = map.AddAction("LookMouse", InputActionType.Value, "<Mouse>/delta");
            lookStick = map.AddAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");

            fire = map.AddAction("Fire", InputActionType.Button);
            fire.AddBinding("<Mouse>/leftButton");
            fire.AddBinding("<Gamepad>/rightTrigger");

            jump = map.AddAction("Jump", InputActionType.Button);
            jump.AddBinding("<Keyboard>/space");
            jump.AddBinding("<Gamepad>/buttonSouth");

            dash = map.AddAction("Dash", InputActionType.Button);
            dash.AddBinding("<Keyboard>/leftShift");
            dash.AddBinding("<Mouse>/rightButton");
            dash.AddBinding("<Gamepad>/buttonEast");
            dash.AddBinding("<Gamepad>/rightShoulder");

            slide = map.AddAction("Slide", InputActionType.Button);
            slide.AddBinding("<Keyboard>/leftCtrl");
            slide.AddBinding("<Keyboard>/c");
            slide.AddBinding("<Gamepad>/buttonWest");

            // Campaign controls: hold to sprint (click the left stick on a pad), a separate dodge, and a shoulder swap.
            sprint = map.AddAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            sprintToggle = map.AddAction("SprintToggle", InputActionType.Button, "<Gamepad>/leftStickPress");
            dodge = map.AddAction("Dodge", InputActionType.Button);
            dodge.AddBinding("<Mouse>/rightButton");
            dodge.AddBinding("<Keyboard>/leftAlt");
            dodge.AddBinding("<Gamepad>/buttonEast");
            dodge.AddBinding("<Gamepad>/rightShoulder");
            shoulderSwap = map.AddAction("ShoulderSwap", InputActionType.Button);
            shoulderSwap.AddBinding("<Keyboard>/q");
            shoulderSwap.AddBinding("<Gamepad>/rightStickPress");

            interact = map.AddAction("Interact", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonNorth");

            character = map.AddAction("Character", InputActionType.Button);
            character.AddBinding("<Keyboard>/tab");
            character.AddBinding("<Gamepad>/dpad/up");

            map_ = map.AddAction("Map", InputActionType.Button);
            map_.AddBinding("<Keyboard>/m");
            map_.AddBinding("<Gamepad>/dpad/left");

            notes = map.AddAction("Notes", InputActionType.Button);
            notes.AddBinding("<Keyboard>/j");
            notes.AddBinding("<Gamepad>/dpad/right");

            flask = map.AddAction("Flask", InputActionType.Button);
            flask.AddBinding("<Keyboard>/f");
            flask.AddBinding("<Gamepad>/dpad/down");

            grapple = map.AddAction("Grapple", InputActionType.Button);
            grapple.AddBinding("<Keyboard>/g");
            grapple.AddBinding("<Gamepad>/leftShoulder");

            tool = map.AddAction("Tool", InputActionType.Button);
            tool.AddBinding("<Keyboard>/v");
            tool.AddBinding("<Gamepad>/leftTrigger");
            nextTool = map.AddAction("NextTool", InputActionType.Button);
            nextTool.AddBinding("<Keyboard>/t");
            nextTool.AddBinding("<Gamepad>/select");

            // Quick retry on the run-over screen.
            restart = map.AddAction("Restart", InputActionType.Button, "<Keyboard>/r");

            debugToggle = map.AddAction("DebugToggle", InputActionType.Button);
            debugToggle.AddBinding("<Keyboard>/f1");


            nextLook = map.AddAction("NextLook", InputActionType.Button, "<Keyboard>/f2");

            click = map.AddAction("Click", InputActionType.Button, "<Mouse>/leftButton");

            // Menus.
            pause = map.AddAction("Pause", InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape");
            pause.AddBinding("<Gamepad>/start");
            navigate = map.AddAction("Navigate", InputActionType.Value);
            navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            navigate.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            navigate.AddBinding("<Gamepad>/leftStick");
            navigate.AddBinding("<Gamepad>/dpad");
            submit = map.AddAction("Submit", InputActionType.Button);
            submit.AddBinding("<Keyboard>/enter");
            submit.AddBinding("<Keyboard>/numpadEnter");
            submit.AddBinding("<Keyboard>/space");
            submit.AddBinding("<Gamepad>/buttonSouth");
            back = map.AddAction("Back", InputActionType.Button);
            back.AddBinding("<Keyboard>/backspace");
            back.AddBinding("<Gamepad>/buttonEast");

            // Debug keys (stage 1 testing). Only live in the editor and development builds.
            debugSpawn = map.AddAction("DebugSpawn100", InputActionType.Button, "<Keyboard>/insert");   // F2 is the looks
            debugNextStop = map.AddAction("DebugNextStop", InputActionType.Button, "<Keyboard>/pageDown");
            debugLastStop = map.AddAction("DebugLastStop", InputActionType.Button, "<Keyboard>/pageUp");
            debugTester = map.AddAction("DebugTester", InputActionType.Button, "<Keyboard>/home");
            debugLater = map.AddAction("DebugLater", InputActionType.Button, "<Keyboard>/end");
            debugWeather = map.AddAction("DebugWeather", InputActionType.Button, "<Keyboard>/delete");
            debugRobot = map.AddAction("DebugRobot", InputActionType.Button, "<Keyboard>/b");
            debugTongue = map.AddAction("DebugGrantTongue", InputActionType.Button, "<Keyboard>/f3");
            debugBombSacs = map.AddAction("DebugGrantBombSacs", InputActionType.Button, "<Keyboard>/f4");
            debugCrabPlates = map.AddAction("DebugGrantCrabPlates", InputActionType.Button, "<Keyboard>/f5");
            debugInvincible = map.AddAction("DebugInvincible", InputActionType.Button, "<Keyboard>/f6");
            debugPuffer = map.AddAction("DebugGrantPufferSpikes", InputActionType.Button, "<Keyboard>/f7");
            debugShock = map.AddAction("DebugGrantShockTentacle", InputActionType.Button, "<Keyboard>/f8");
            debugSpores = map.AddAction("DebugGrantSporeCap", InputActionType.Button, "<Keyboard>/f9");
            debugVenom = map.AddAction("DebugGrantVenomSacs", InputActionType.Button, "<Keyboard>/f10");
            debugHunger = map.AddAction("DebugHungerStage", InputActionType.Button, "<Keyboard>/f12");
            debugAutopilot = map.AddAction("DebugAutopilot", InputActionType.Button, "<Keyboard>/f11");
            debugShell = map.AddAction("DebugGrantSnailShell", InputActionType.Button, "<Keyboard>/1");
            debugWings = map.AddAction("DebugGrantRazorWings", InputActionType.Button, "<Keyboard>/2");
            debugThorns = map.AddAction("DebugGrantCactusThorns", InputActionType.Button, "<Keyboard>/3");
            debugJaws = map.AddAction("DebugGrantSandwormJaws", InputActionType.Button, "<Keyboard>/4");
            debugPlates = map.AddAction("DebugGrantStonePlates", InputActionType.Button, "<Keyboard>/5");
            debugLaps = map.AddAction("DebugRouteLaps", InputActionType.Button, "<Keyboard>/l");

            map.Enable();
        }

        /// <summary>
        /// True while a menu is up: every gameplay input reads as idle, so nothing leaks into the run
        /// (a click on a menu button doesn't fire the gun). Menu input is never blocked.
        /// </summary>
        public bool Blocked { get; set; }

        /// <summary>Debug keys work in the editor and development builds only, never in a release.</summary>
        public static bool DebugAllowed => Application.isEditor || UnityEngine.Debug.isDebugBuild;

        public Vector2 Move => Blocked ? Vector2.zero : Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        /// <summary>Mouse movement this frame, in pixels.</summary>
        public Vector2 LookMouse => Blocked ? Vector2.zero : lookMouse.ReadValue<Vector2>();
        /// <summary>Right stick tilt, -1..1.</summary>
        public Vector2 LookStick => Blocked ? Vector2.zero : lookStick.ReadValue<Vector2>();
        /// <summary>Fire button held (left mouse, right trigger).</summary>
        public bool FireHeld => !Blocked && fire.IsPressed();
        public bool FirePressed => !Blocked && fire.WasPressedThisFrame();
        /// <summary>Which of three things to take (party games): 1, 2, 3, or left, up and right on the d-pad. -1: none.</summary>
        public int CardPressed
        {
            get
            {
                if (Blocked) return -1;
                if (Keyboard.current is { } k)
                {
                    if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return 0;
                    if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return 1;
                    if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return 2;
                }
                if (Gamepad.current is not { } g) return -1;
                return g.dpad.left.wasPressedThisFrame ? 0 : g.dpad.up.wasPressedThisFrame ? 1 : g.dpad.right.wasPressedThisFrame ? 2 : -1;
            }
        }
        /// <summary>Start the match (party games): Enter, or d-pad down.</summary>
        public bool BeginPressed => !Blocked && (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            || Gamepad.current != null && Gamepad.current.dpad.down.wasPressedThisFrame);
        public bool JumpPressed => !Blocked && jump.WasPressedThisFrame();
        public bool JumpHeld => !Blocked && jump.IsPressed();
        public bool DashPressed => !Blocked && dash.WasPressedThisFrame();
        public bool SlidePressed => !Blocked && slide.WasPressedThisFrame();
        public bool SprintHeld => !Blocked && sprint.IsPressed();
        public bool SprintTogglePressed => !Blocked && sprintToggle.WasPressedThisFrame();
        public bool DodgePressed => !Blocked && dodge.WasPressedThisFrame();
        public bool ShoulderSwapPressed => !Blocked && shoulderSwap.WasPressedThisFrame();
        public bool InteractPressed => !Blocked && interact.WasPressedThisFrame();
        public bool InteractHeld => !Blocked && interact.IsPressed();
        /// <summary>A swig from the healing flask (campaign).</summary>
        public bool FlaskPressed => !Blocked && flask.WasPressedThisFrame();
        /// <summary>Take hold of a ring (campaign, once there's something to do it with).</summary>
        public bool GrapplePressed => !Blocked && grapple.WasPressedThisFrame();

        readonly InputAction tool, nextTool;
        /// <summary>Use whatever they won from a warden (campaign), and swap to the next one.</summary>
        public bool ToolPressed => !Blocked && tool.WasPressedThisFrame();
        public bool NextToolPressed => !Blocked && nextTool.WasPressedThisFrame();

        /// <summary>Opens and closes the character screen. Never blocked: it has to close what it opened.</summary>
        public bool CharacterPressed => character.WasPressedThisFrame();
        /// <summary>The same on the keyboard only, since a pad's up also moves through a menu.</summary>
        public bool CharacterKeyPressed => Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame;

        /// <summary>Opens the map (campaign). On the keyboard it closes it again too.</summary>
        public bool MapPressed => map_.WasPressedThisFrame();
        public bool MapKeyPressed => Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
        readonly InputAction notes;
        /// <summary>Open the field notes (campaign).</summary>
        public bool NotesPressed => !Blocked && notes.WasPressedThisFrame();
        /// <summary>The same key while they're up. Only the key: the d-pad is walking down the list then.</summary>
        public bool NotesKeyPressed => Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame;

        // Menus and the cursor.
        public bool RestartPressed => restart.WasPressedThisFrame();
        public bool ClickPressed => click.WasPressedThisFrame();
        public bool PausePressed => pause.WasPressedThisFrame();
        public Vector2 Navigate => navigate.ReadValue<Vector2>();
        public bool SubmitPressed => submit.WasPressedThisFrame();
        /// <summary>On with it. Not the jump button, which is likely to be going up and down already.</summary>
        public bool SkipPressed => Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            || Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
        public bool BackPressed => back.WasPressedThisFrame();
        /// <summary>Turn to the tab on the left (-1) or the right (1). Only menus ask: Q and E do other things in the game.</summary>
        public int TabStep
        {
            get
            {
                var (k, g) = (Keyboard.current, Gamepad.current);
                if (k != null && k.qKey.wasPressedThisFrame || g != null && g.leftShoulder.wasPressedThisFrame) return -1;
                return k != null && k.eKey.wasPressedThisFrame || g != null && g.rightShoulder.wasPressedThisFrame ? 1 : 0;
            }
        }

        bool DebugKey(InputAction a) => DebugAllowed && !Blocked && a.WasPressedThisFrame();
        public bool DebugTogglePressed => DebugKey(debugToggle);
        /// <summary>Flips to the next look style.</summary>
        public bool NextLookPressed => nextLook.WasPressedThisFrame();
        public bool DebugSpawnPressed => DebugKey(debugSpawn);
        readonly InputAction debugNextStop, debugLastStop, debugTester, debugLater, debugWeather, debugRobot;
        /// <summary>A robot to play co-op with.</summary>
        public bool DebugRobotPressed => DebugKey(debugRobot);
        /// <summary>An hour later (campaign), or the next kind of weather.</summary>
        public bool DebugLaterPressed => DebugKey(debugLater);
        public bool DebugWeatherPressed => DebugKey(debugWeather);
        /// <summary>Jump to the next thing worth testing (campaign), or the one before.</summary>
        public bool DebugNextStopPressed => DebugKey(debugNextStop);
        public bool DebugLastStopPressed => DebugKey(debugLastStop);
        /// <summary>Swap between the real save and a test character with everything.</summary>
        public bool DebugTesterPressed => DebugKey(debugTester);
        public bool DebugTonguePressed => DebugKey(debugTongue);
        public bool DebugBombSacsPressed => DebugKey(debugBombSacs);
        public bool DebugCrabPlatesPressed => DebugKey(debugCrabPlates);
        public bool DebugInvinciblePressed => DebugKey(debugInvincible);
        public bool DebugPufferPressed => DebugKey(debugPuffer);
        public bool DebugShockPressed => DebugKey(debugShock);
        public bool DebugSporesPressed => DebugKey(debugSpores);
        public bool DebugVenomPressed => DebugKey(debugVenom);
        public bool DebugShellPressed => DebugKey(debugShell);
        public bool DebugWingsPressed => DebugKey(debugWings);
        public bool DebugThornsPressed => DebugKey(debugThorns);
        public bool DebugJawsPressed => DebugKey(debugJaws);
        public bool DebugPlatesPressed => DebugKey(debugPlates);
        public bool DebugLapsPressed => DebugKey(debugLaps);
        public bool DebugHungerPressed => DebugKey(debugHunger);
        public bool DebugAutopilotPressed => DebugKey(debugAutopilot);

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }
    }
}
