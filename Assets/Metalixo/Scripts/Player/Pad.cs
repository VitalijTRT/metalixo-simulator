using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Metalixo
{
    /// <summary>One Touch controller.</summary>
    public class Pad
    {
        readonly XRNode node; UnityEngine.XR.InputDevice d; public Vector3 pos; public Quaternion rot = Quaternion.identity, aim = Quaternion.identity; public Vector3 aimPos, vel; public Vector2 stick; public float trigger, grip; public bool a, b, menu, click, valid;
        bool a0, b0, m0, c0, t0, g0; public bool ADown, BDown, MenuDown, ClickDown, TriggerDown, TriggerUp, GripDown, GripUp; public bool TriggerHeld => t0; public bool GripHeld => g0;
        public Pad(XRNode n) { node = n; }

#if ENABLE_INPUT_SYSTEM
        UnityEngine.InputSystem.XR.XRController C => node == XRNode.LeftHand ? UnityEngine.InputSystem.XR.XRController.leftHand : UnityEngine.InputSystem.XR.XRController.rightHand;
        static bool V3(UnityEngine.InputSystem.InputControl c, string n, out Vector3 v) { v = default; var q = c?.TryGetChildControl<Vector3Control>(n); if (q == null) return false; v = q.ReadValue(); return true; }
        static bool Rot(UnityEngine.InputSystem.InputControl c, string n, out Quaternion v) { v = Quaternion.identity; var q = c?.TryGetChildControl<QuaternionControl>(n); if (q == null) return false; v = q.ReadValue(); return v.x != 0 || v.y != 0 || v.z != 0 || v.w != 0; }
        static float Ax(UnityEngine.InputSystem.InputControl c, string n) => c?.TryGetChildControl<AxisControl>(n)?.ReadValue() ?? 0;
#endif

        /// <summary>Where the hand is. Both of Unity's ways to read a controller are tried: which one answers depends on the runtime.</summary>
        public void Pose()
        {
            if (!d.isValid) d = InputDevices.GetDeviceAtXRNode(node); valid = false;
            if (d.isValid)
            {
                if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out var p)) { pos = p; valid = true; } if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out var r)) rot = r; if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceVelocity, out var v)) vel = v;
                if (valid) { aimPos = pos; aim = rot * Quaternion.Euler(45, 0, 0); if (d.TryGetFeatureValue(new InputFeatureUsage<Quaternion>("PointerRotation"), out var ar)) { aim = ar; if (d.TryGetFeatureValue(new InputFeatureUsage<Vector3>("PointerPosition"), out var ap)) aimPos = ap; return; } }
            }
#if ENABLE_INPUT_SYSTEM
            var c = C; if (c == null) return;
            if (!valid) { if (!V3(c, "devicePosition", out var p) || !Rot(c, "deviceRotation", out var r)) return; pos = p; rot = r; if (V3(c, "deviceVelocity", out var v)) vel = v; valid = true; aimPos = pos; aim = rot * Quaternion.Euler(45, 0, 0); }
            if (Rot(c, "pointerRotation", out var qr)) { aim = qr; if (V3(c, "pointerPosition", out var qp)) aimPos = qp; }
#endif
        }

        public void Poll()
        {
            Pose(); if (!valid) { stick = Vector2.zero; trigger = grip = 0; a = b = menu = click = false; }
            else if (d.isValid && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out trigger))
            {
                d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out stick); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out grip);
                d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out a); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out b); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out menu); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out click);
            }
#if ENABLE_INPUT_SYSTEM
            else
            {
                var c = C; var st = c?.TryGetChildControl<Vector2Control>("thumbstick") ?? c?.TryGetChildControl<Vector2Control>("joystick"); stick = st != null ? st.ReadValue() : Vector2.zero; trigger = Ax(c, "trigger"); grip = Ax(c, "grip");
                a = Ax(c, "primaryButton") > .5f; b = Ax(c, "secondaryButton") > .5f; menu = Ax(c, "menu") > .5f; click = Ax(c, "thumbstickClicked") > .5f;
            }
#endif
            bool t = trigger > (t0 ? .35f : .6f), g = grip > (g0 ? .35f : .6f);
            ADown = a && !a0; BDown = b && !b0; MenuDown = menu && !m0; ClickDown = click && !c0; TriggerDown = t && !t0; TriggerUp = !t && t0; GripDown = g && !g0; GripUp = !g && g0; a0 = a; b0 = b; m0 = menu; c0 = click; t0 = t; g0 = g;
        }

        public void Buzz(float amp, float sec) { if (d.isValid) d.SendHapticImpulse(0, amp, sec); }
    }

    /// <summary>Keyboard and mouse: only for checking the game without a headset (Metalixo menu).</summary>
    public static class Desk
    {
#if ENABLE_INPUT_SYSTEM
        static readonly Dictionary<string, Key> Map = new Dictionary<string, Key> { { "KeyE", Key.E }, { "KeyF", Key.F }, { "KeyJ", Key.J }, { "KeyQ", Key.Q }, { "KeyR", Key.R }, { "KeyT", Key.T }, { "KeyZ", Key.Z }, { "KeyL", Key.L }, { "KeyH", Key.H }, { "KeyW", Key.W }, { "KeyA", Key.A }, { "KeyS", Key.S }, { "KeyD", Key.D }, { "Tab", Key.Tab }, { "Escape", Key.Escape }, { "Space", Key.Space }, { "Enter", Key.Enter }, { "ArrowUp", Key.UpArrow }, { "ArrowDown", Key.DownArrow }, { "ArrowLeft", Key.LeftArrow }, { "ArrowRight", Key.RightArrow }, { "Digit1", Key.Digit1 }, { "Digit2", Key.Digit2 }, { "Digit3", Key.Digit3 }, { "Digit4", Key.Digit4 }, { "Digit5", Key.Digit5 }, { "Digit6", Key.Digit6 }, { "Digit7", Key.Digit7 }, { "Digit8", Key.Digit8 }, { "Digit9", Key.Digit9 } };
        public static IEnumerable<string> Keys => Map.Keys;
        public static bool Down(string k) => Keyboard.current != null && Keyboard.current[Map[k]].wasPressedThisFrame;
        public static bool Up(string k) => Keyboard.current != null && Keyboard.current[Map[k]].wasReleasedThisFrame;
        public static bool Held(string k) => Keyboard.current != null && Keyboard.current[Map[k]].isPressed;
        public static bool Run => Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
        public static Vector2 Look => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
        public static Vector2 Cursor => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public static float Wheel => Mouse.current != null ? Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1, 1) : 0;
        public static bool Click => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool ClickUp => Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;
        public static bool Any => Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || Click;
#else
        static readonly Dictionary<string, KeyCode> Map = new Dictionary<string, KeyCode> { { "KeyE", KeyCode.E }, { "KeyF", KeyCode.F }, { "KeyJ", KeyCode.J }, { "KeyQ", KeyCode.Q }, { "KeyR", KeyCode.R }, { "KeyT", KeyCode.T }, { "KeyZ", KeyCode.Z }, { "KeyL", KeyCode.L }, { "KeyH", KeyCode.H }, { "KeyW", KeyCode.W }, { "KeyA", KeyCode.A }, { "KeyS", KeyCode.S }, { "KeyD", KeyCode.D }, { "Tab", KeyCode.Tab }, { "Escape", KeyCode.Escape }, { "Space", KeyCode.Space }, { "Enter", KeyCode.Return }, { "ArrowUp", KeyCode.UpArrow }, { "ArrowDown", KeyCode.DownArrow }, { "ArrowLeft", KeyCode.LeftArrow }, { "ArrowRight", KeyCode.RightArrow }, { "Digit1", KeyCode.Alpha1 }, { "Digit2", KeyCode.Alpha2 }, { "Digit3", KeyCode.Alpha3 }, { "Digit4", KeyCode.Alpha4 }, { "Digit5", KeyCode.Alpha5 }, { "Digit6", KeyCode.Alpha6 }, { "Digit7", KeyCode.Alpha7 }, { "Digit8", KeyCode.Alpha8 }, { "Digit9", KeyCode.Alpha9 } };
        public static IEnumerable<string> Keys => Map.Keys;
        public static bool Down(string k) => Input.GetKeyDown(Map[k]);
        public static bool Up(string k) => Input.GetKeyUp(Map[k]);
        public static bool Held(string k) => Input.GetKey(Map[k]);
        public static bool Run => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        public static Vector2 Look => new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 20;
        public static Vector2 Cursor => Input.mousePosition;
        public static float Wheel => Mathf.Clamp(Input.mouseScrollDelta.y, -1, 1);
        public static bool Click => Input.GetMouseButtonDown(0);
        public static bool ClickUp => Input.GetMouseButtonUp(0);
        public static bool Any => Input.anyKeyDown;
#endif
    }
}
