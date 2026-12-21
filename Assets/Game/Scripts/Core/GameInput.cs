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
        readonly InputAction move, lookMouse, lookStick, fire, jump, dash, slide, restart, debugToggle, releaseCursor, captureCursor;
        readonly InputAction debugSpawn, debugTongue, debugBombSacs, debugCrabPlates, debugInvincible;
        readonly InputAction debugPuffer, debugShock, debugSpores, debugVenom;
        readonly InputAction debugAutopilot;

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

            restart = map.AddAction("Restart", InputActionType.Button);
            restart.AddBinding("<Keyboard>/r");
            restart.AddBinding("<Gamepad>/start");

            debugToggle = map.AddAction("DebugToggle", InputActionType.Button);
            debugToggle.AddBinding("<Keyboard>/f1");
            debugToggle.AddBinding("<Gamepad>/select");

            releaseCursor = map.AddAction("ReleaseCursor", InputActionType.Button, "<Keyboard>/escape");
            captureCursor = map.AddAction("CaptureCursor", InputActionType.Button, "<Mouse>/leftButton");

            // Debug keys (stage 1 testing only).
            debugSpawn = map.AddAction("DebugSpawn100", InputActionType.Button, "<Keyboard>/f2");
            debugTongue = map.AddAction("DebugGrantTongue", InputActionType.Button, "<Keyboard>/f3");
            debugBombSacs = map.AddAction("DebugGrantBombSacs", InputActionType.Button, "<Keyboard>/f4");
            debugCrabPlates = map.AddAction("DebugGrantCrabPlates", InputActionType.Button, "<Keyboard>/f5");
            debugInvincible = map.AddAction("DebugInvincible", InputActionType.Button, "<Keyboard>/f6");
            debugPuffer = map.AddAction("DebugGrantPufferSpikes", InputActionType.Button, "<Keyboard>/f7");
            debugShock = map.AddAction("DebugGrantShockTentacle", InputActionType.Button, "<Keyboard>/f8");
            debugSpores = map.AddAction("DebugGrantSporeCap", InputActionType.Button, "<Keyboard>/f9");
            debugVenom = map.AddAction("DebugGrantVenomSacs", InputActionType.Button, "<Keyboard>/f10");
            debugAutopilot = map.AddAction("DebugAutopilot", InputActionType.Button, "<Keyboard>/f11");

            map.Enable();
        }

        public Vector2 Move => Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
        /// <summary>Mouse movement this frame, in pixels.</summary>
        public Vector2 LookMouse => lookMouse.ReadValue<Vector2>();
        /// <summary>Right stick tilt, -1..1.</summary>
        public Vector2 LookStick => lookStick.ReadValue<Vector2>();
        /// <summary>Fire button held (left mouse, right trigger).</summary>
        public bool FireHeld => fire.IsPressed();
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool DashPressed => dash.WasPressedThisFrame();
        public bool SlidePressed => slide.WasPressedThisFrame();
        public bool RestartPressed => restart.WasPressedThisFrame();
        public bool DebugTogglePressed => debugToggle.WasPressedThisFrame();
        public bool ReleaseCursorPressed => releaseCursor.WasPressedThisFrame();
        public bool CaptureCursorPressed => captureCursor.WasPressedThisFrame();
        public bool DebugSpawnPressed => debugSpawn.WasPressedThisFrame();
        public bool DebugTonguePressed => debugTongue.WasPressedThisFrame();
        public bool DebugBombSacsPressed => debugBombSacs.WasPressedThisFrame();
        public bool DebugCrabPlatesPressed => debugCrabPlates.WasPressedThisFrame();
        public bool DebugInvinciblePressed => debugInvincible.WasPressedThisFrame();
        public bool DebugPufferPressed => debugPuffer.WasPressedThisFrame();
        public bool DebugShockPressed => debugShock.WasPressedThisFrame();
        public bool DebugSporesPressed => debugSpores.WasPressedThisFrame();
        public bool DebugVenomPressed => debugVenom.WasPressedThisFrame();
        public bool DebugAutopilotPressed => debugAutopilot.WasPressedThisFrame();

        public void Dispose()
        {
            map.Disable();
            map.Dispose();
        }
    }
}
