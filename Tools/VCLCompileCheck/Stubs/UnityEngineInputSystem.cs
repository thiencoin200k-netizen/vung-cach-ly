using System;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace UnityEngine.InputSystem
{
    public enum Key
    {
        None,
        Space,
        Enter,
        Tab,
        Backquote,
        Escape,
        Backspace,
        LeftShift,
        RightShift,
        LeftAlt,
        RightAlt,
        LeftCtrl,
        RightCtrl,
        A, B, C, D, E, F, G, H, I, J, K, L, M,
        N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        Digit1, Digit2, Digit3, Digit4, Digit5,
        Digit6, Digit7, Digit8, Digit9, Digit0,
        LeftArrow, RightArrow, UpArrow, DownArrow
    }

    public abstract class InputControl
    {
        public string name { get; set; }
    }

    public class InputDevice : InputControl
    {
        public void MakeCurrent() { }
    }

    public sealed class Keyboard : InputDevice
    {
        public static Keyboard current { get; set; }
        public ButtonControl this[Key key] => new ButtonControl();
        public ButtonControl aKey { get; } = new ButtonControl();
        public ButtonControl bKey { get; } = new ButtonControl();
        public ButtonControl cKey { get; } = new ButtonControl();
        public ButtonControl dKey { get; } = new ButtonControl();
        public ButtonControl eKey { get; } = new ButtonControl();
        public ButtonControl fKey { get; } = new ButtonControl();
        public ButtonControl gKey { get; } = new ButtonControl();
        public ButtonControl hKey { get; } = new ButtonControl();
        public ButtonControl iKey { get; } = new ButtonControl();
        public ButtonControl jKey { get; } = new ButtonControl();
        public ButtonControl kKey { get; } = new ButtonControl();
        public ButtonControl lKey { get; } = new ButtonControl();
        public ButtonControl mKey { get; } = new ButtonControl();
        public ButtonControl nKey { get; } = new ButtonControl();
        public ButtonControl oKey { get; } = new ButtonControl();
        public ButtonControl pKey { get; } = new ButtonControl();
        public ButtonControl qKey { get; } = new ButtonControl();
        public ButtonControl rKey { get; } = new ButtonControl();
        public ButtonControl sKey { get; } = new ButtonControl();
        public ButtonControl tKey { get; } = new ButtonControl();
        public ButtonControl uKey { get; } = new ButtonControl();
        public ButtonControl vKey { get; } = new ButtonControl();
        public ButtonControl wKey { get; } = new ButtonControl();
        public ButtonControl xKey { get; } = new ButtonControl();
        public ButtonControl yKey { get; } = new ButtonControl();
        public ButtonControl zKey { get; } = new ButtonControl();
        public ButtonControl digit0Key { get; } = new ButtonControl();
        public ButtonControl digit1Key { get; } = new ButtonControl();
        public ButtonControl digit2Key { get; } = new ButtonControl();
        public ButtonControl digit3Key { get; } = new ButtonControl();
        public ButtonControl digit4Key { get; } = new ButtonControl();
        public ButtonControl digit5Key { get; } = new ButtonControl();
        public ButtonControl digit6Key { get; } = new ButtonControl();
        public ButtonControl digit7Key { get; } = new ButtonControl();
        public ButtonControl digit8Key { get; } = new ButtonControl();
        public ButtonControl digit9Key { get; } = new ButtonControl();
        public ButtonControl escapeKey { get; } = new ButtonControl();
        public ButtonControl tabKey { get; } = new ButtonControl();
        public ButtonControl spaceKey { get; } = new ButtonControl();
        public ButtonControl enterKey { get; } = new ButtonControl();
        public ButtonControl leftCtrlKey { get; } = new ButtonControl();
        public ButtonControl rightCtrlKey { get; } = new ButtonControl();
        public ButtonControl leftShiftKey { get; } = new ButtonControl();
        public ButtonControl rightShiftKey { get; } = new ButtonControl();
        public ButtonControl leftAltKey { get; } = new ButtonControl();
        public ButtonControl rightAltKey { get; } = new ButtonControl();
        public ButtonControl upArrowKey { get; } = new ButtonControl();
        public ButtonControl downArrowKey { get; } = new ButtonControl();
        public ButtonControl leftArrowKey { get; } = new ButtonControl();
        public ButtonControl rightArrowKey { get; } = new ButtonControl();
    }

    public sealed class Mouse : InputDevice
    {
        public static Mouse current { get; set; }
        public Vector2Control delta { get; } = new Vector2Control();
        public Vector2Control position { get; } = new Vector2Control();
        public ButtonControl leftButton { get; } = new ButtonControl();
        public ButtonControl rightButton { get; } = new ButtonControl();
        public ButtonControl middleButton { get; } = new ButtonControl();
    }

    public static class InputSystem
    {
        public static event Action onBeforeUpdate;
        public static TDevice AddDevice<TDevice>(string name = null) where TDevice : InputDevice, new() => new TDevice();
        public static void RemoveDevice(InputDevice device) { }
        public static void QueueStateEvent<TState>(InputDevice device, TState state, double time = -1) where TState : struct { }
    }
}

namespace UnityEngine.InputSystem.Controls
{
    public class ButtonControl : InputControl
    {
        public bool isPressed { get; set; }
        public bool wasPressedThisFrame { get; set; }
        public bool wasReleasedThisFrame { get; set; }
    }

    public class Vector2Control : InputControl
    {
        public Vector2 ReadValue() => Vector2.zero;
    }
}

namespace UnityEngine.InputSystem.LowLevel
{
    public enum InputUpdateType
    {
        None = 0,
        Dynamic = 1,
        Fixed = 2,
        BeforeRender = 4,
        Editor = 8
    }

    public static class InputState
    {
        public static InputUpdateType currentUpdateType => InputUpdateType.Dynamic;
    }

    public struct KeyboardState
    {
        public KeyboardState(params Key[] pressedKeys) { }
    }

    public struct MouseState
    {
        public Vector2 delta;
        public Vector2 position;
        public ushort buttons;
    }
}
