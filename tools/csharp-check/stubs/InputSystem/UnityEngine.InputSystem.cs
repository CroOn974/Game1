// STUBS du package com.unity.inputsystem (1.x) — uniquement ce que les scripts utilisent.
using System;

namespace UnityEngine.InputSystem
{
    public abstract class InputControl
    {
        public string name => "";
        public string path => "";
    }

    public abstract class InputControl<TValue> : InputControl where TValue : struct
    {
        public TValue ReadValue() => default;
        public TValue value => default;
    }

    public class InputDevice : InputControl
    {
        public bool added => false;
        public int deviceId => 0;
    }

    public class Keyboard : InputDevice
    {
        public static Keyboard current => null;
        public Controls.KeyControl spaceKey => null;
        public Controls.KeyControl enterKey => null;
        public Controls.KeyControl numpadEnterKey => null;
        public Controls.KeyControl escapeKey => null;
        public Controls.KeyControl tabKey => null;
        public Controls.KeyControl leftShiftKey => null;
        public Controls.KeyControl upArrowKey => null;
        public Controls.KeyControl downArrowKey => null;
        public Controls.KeyControl leftArrowKey => null;
        public Controls.KeyControl rightArrowKey => null;
        public Controls.KeyControl aKey => null;
        public Controls.KeyControl dKey => null;
        public Controls.KeyControl mKey => null;
        public Controls.KeyControl pKey => null;
        public Controls.KeyControl qKey => null;
        public Controls.KeyControl rKey => null;
        public Controls.KeyControl sKey => null;
        public Controls.KeyControl wKey => null;
        public Controls.KeyControl zKey => null;
        public Controls.KeyControl this[Key key] => null;
    }

    public enum Key { None = 0, Space = 1, Enter = 2, Tab = 3, Escape = 60, A = 15, D = 18, P = 30, R = 32, S = 33, W = 37, Z = 40 }

    public class Pointer : InputDevice
    {
        public Controls.Vector2Control position => null;
        public Controls.Vector2Control delta => null;
    }

    public class Mouse : Pointer
    {
        public static Mouse current => null;
        public Controls.ButtonControl leftButton => null;
        public Controls.ButtonControl rightButton => null;
        public Controls.ButtonControl middleButton => null;
        public Controls.Vector2Control scroll => null;
    }

    public class Gamepad : InputDevice
    {
        public static Gamepad current => null;
        public Controls.StickControl leftStick => null;
        public Controls.StickControl rightStick => null;
        public Controls.ButtonControl leftTrigger => null;
        public Controls.ButtonControl rightTrigger => null;
        public Controls.ButtonControl leftShoulder => null;
        public Controls.ButtonControl rightShoulder => null;
        public Controls.ButtonControl buttonSouth => null;
        public Controls.ButtonControl buttonNorth => null;
        public Controls.ButtonControl buttonEast => null;
        public Controls.ButtonControl buttonWest => null;
        public Controls.ButtonControl startButton => null;
        public Controls.ButtonControl selectButton => null;
        public Controls.DpadControl dpad => null;
    }
}

namespace UnityEngine.InputSystem.Controls
{
    public class AxisControl : InputControl<float> { }

    public class ButtonControl : AxisControl
    {
        public bool isPressed => false;
        public bool wasPressedThisFrame => false;
        public bool wasReleasedThisFrame => false;
    }

    public class KeyControl : ButtonControl
    {
        public Key keyCode => Key.None;
    }

    public class Vector2Control : InputControl<Vector2>
    {
        public AxisControl x => null;
        public AxisControl y => null;
    }

    public class StickControl : Vector2Control
    {
        public ButtonControl up => null;
        public ButtonControl down => null;
        public ButtonControl left => null;
        public ButtonControl right => null;
    }

    public class DpadControl : Vector2Control
    {
        public ButtonControl up => null;
        public ButtonControl down => null;
        public ButtonControl left => null;
        public ButtonControl right => null;
    }
}
