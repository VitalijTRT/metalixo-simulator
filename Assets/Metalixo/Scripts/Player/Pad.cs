using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Metalixo
{
    /// <summary>Is a headset really running?</summary>
    public static class Headset
    {
        static readonly List<XRDisplaySubsystem> list = new List<XRDisplaySubsystem>();
        static XRDisplaySubsystem Find() { SubsystemManager.GetSubsystems(list); foreach (var d in list) if (d.running) return d; return null; }
        public static bool On => Find() != null;
        public static void Resolution(float k) { var d = Find(); if (d != null) d.scaleOfAllRenderTargets = k; }
    }

    /// <summary>One Touch controller.</summary>
    public class Pad
    {
        readonly XRNode node; UnityEngine.XR.InputDevice d; public Vector3 pos; public Quaternion rot = Quaternion.identity, aim = Quaternion.identity; public Vector3 aimPos, vel; public Vector2 stick; public float trigger, grip; public bool a, b, menu, click, valid;
        bool a0, b0, m0, c0, t0, g0; public bool ADown, BDown, MenuDown, ClickDown, TriggerDown, TriggerUp, GripDown, GripUp; public bool TriggerHeld => t0; public bool GripHeld => g0;
        public Pad(XRNode n) { node = n; }

        public void Pose()
        {
            if (!d.isValid) d = InputDevices.GetDeviceAtXRNode(node); valid = d.isValid; if (!valid) return;
            if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out var p)) pos = p; if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out var r)) rot = r; if (d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceVelocity, out var v)) vel = v;
            aimPos = pos; aim = rot * Quaternion.Euler(45, 0, 0);
            if (d.TryGetFeatureValue(new InputFeatureUsage<Quaternion>("PointerRotation"), out var ar)) { aim = ar; if (d.TryGetFeatureValue(new InputFeatureUsage<Vector3>("PointerPosition"), out var ap)) aimPos = ap; }
#if ENABLE_INPUT_SYSTEM
            else
            {
                var c = node == XRNode.LeftHand ? UnityEngine.InputSystem.XR.XRController.leftHand : UnityEngine.InputSystem.XR.XRController.rightHand;
                if (c != null) { var qr = c.TryGetChildControl<QuaternionControl>("pointerRotation"); var qp = c.TryGetChildControl<Vector3Control>("pointerPosition"); if (qr != null && qr.ReadValue() != default) { aim = qr.ReadValue(); if (qp != null) aimPos = qp.ReadValue(); } }
            }
#endif
        }

        public void Poll()
        {
            Pose(); if (!valid) return;
            d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out stick); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out trigger); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out grip);
            d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out a); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out b); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out menu); d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out click);
            bool t = trigger > (t0 ? .35f : .6f), g = grip > (g0 ? .35f : .6f);
            ADown = a && !a0; BDown = b && !b0; MenuDown = menu && !m0; ClickDown = click && !c0; TriggerDown = t && !t0; TriggerUp = !t && t0; GripDown = g && !g0; GripUp = !g && g0; a0 = a; b0 = b; m0 = menu; c0 = click; t0 = t; g0 = g;
        }

        public void Buzz(float amp, float sec) { if (d.isValid) d.SendHapticImpulse(0, amp, sec); }
    }

    /// <summary>Keyboard and mouse, for playing without the headset.</summary>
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
