using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace Roguelike
{
    /// <summary>Something they can press.</summary>
    public enum Act
    {
        Interact, Fire, Dodge, Sprint, Flask, Grapple, Character, Map, Notes, Pause,
        /// <summary>Use a warden's prize, and swap to the next one.</summary>
        Tool, NextTool,
        /// <summary>Start a party game's match.</summary>
        Begin,
        /// <summary>The first, second and third of three things to take.</summary>
        First, Second, Third,
        Submit, Back,
        /// <summary>The page before and the page after, in anything with tabs.</summary>
        TabLeft, TabRight,
    }

    /// <summary>What each button's called on whatever they last touched: the keyboard, or whichever sort of pad it is.</summary>
    public static class Buttons
    {
        /// <summary>It's a pad they're playing with now.</summary>
        public static bool Pad { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Begin() => Pad = false;

        /// <summary>Call every frame.</summary>
        public static void Tick()
        {
            // The pad first: a mouse on a desk that's being thumped twitches.
            if (Gamepad.current is { } g && Touched(g)) Pad = true;
            else if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) Pad = false;
            else if (Mouse.current is { } m && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 36f)) Pad = false;
        }

        static bool Touched(Gamepad g) =>
            g.leftStick.ReadValue().sqrMagnitude > 0.16f || g.rightStick.ReadValue().sqrMagnitude > 0.16f || g.leftTrigger.ReadValue() > 0.4f || g.rightTrigger.ReadValue() > 0.4f
            || g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame
            || g.leftShoulder.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame || g.startButton.wasPressedThisFrame
            || g.dpad.up.wasPressedThisFrame || g.dpad.down.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame;

        public static string Name(Act press) => Name(press, Pad, Gamepad.current is DualShockGamepad);

        /// <param name="sony">It's a PlayStation's.</param>
        public static string Name(Act press, bool pad, bool sony) => !pad ? press switch
        {
            Act.Interact => "E", Act.Fire => "Click", Act.Dodge => "Right click", Act.Sprint => "Shift", Act.Flask => "F", Act.Grapple => "G", Act.Tool => "V", Act.NextTool => "T",
            Act.Character => "Tab", Act.Map => "M", Act.Notes => "J", Act.Pause => "Esc", Act.Begin => "Enter",
            Act.First => "1", Act.Second => "2", Act.Third => "3", Act.Submit => "Enter", Act.TabLeft => "Q", Act.TabRight => "E", _ => "Esc",
        }
        : press switch
        {
            Act.Interact => sony ? "Triangle" : "Y", Act.Fire => sony ? "R2" : "RT", Act.Dodge or Act.Back => sony ? "Circle" : "B", Act.Sprint => sony ? "L3" : "LS",
            Act.Tool => sony ? "L2" : "LT", Act.NextTool => sony ? "Create" : "View",
            Act.Submit => sony ? "Cross" : "A", Act.Grapple or Act.TabLeft => sony ? "L1" : "LB", Act.TabRight => sony ? "R1" : "RB",
            Act.Character => "D-pad up", Act.Map => "D-pad left", Act.Notes => "D-pad right", Act.Flask or Act.Begin => "D-pad down",
            Act.First => "Left", Act.Second => "Up", Act.Third => "Right",
            _ => sony ? "Options" : "Menu",
        };

        /// <summary>The Controls page is written for an Xbox pad. This is the same button on the one that's plugged in.</summary>
        public static string Theirs(string xbox) => Gamepad.current is DualShockGamepad ? ForSony(xbox) : xbox;

        public static string ForSony(string xbox) => xbox switch
        {
            "A" => "Cross", "B" => "Circle", "X" => "Square", "Y" => "Triangle", "LB" => "L1", "RB" => "R1", "B or RB" => "Circle or R1",
            "Right trigger" => "R2", "Left trigger" => "L2", "Start" => "Options", "View" => "Create", "Click left stick" => "L3", "Click right stick" => "R3", _ => xbox,
        };

        /// <summary>Words with {take}, {fire} and the rest in them, filled in.</summary>
        public static string Fill(string words)
        {
            if (string.IsNullOrEmpty(words) || words.IndexOf('{') < 0) return words;
            return words.Replace("{take}", Name(Act.Interact)).Replace("{fire}", Name(Act.Fire)).Replace("{flask}", Name(Act.Flask)).Replace("{notes}", Name(Act.Notes)).Replace("{map}", Name(Act.Map)).Replace("{grapple}", Name(Act.Grapple)).Replace("{tool}", Name(Act.Tool)).Replace("{swap}", Name(Act.NextTool));
        }
    }
}
