using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace Metalixo
{
    /// <summary>
    /// The headset: is it running, where is the head. The picture in a headset starts a moment after the game does
    /// (OpenXR first waits for the headset to say it is ready), so nobody may ask only once at the start.
    /// </summary>
    public static class Headset
    {
        static readonly List<XRDisplaySubsystem> list = new List<XRDisplaySubsystem>(); static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>(); static InputDevice head; static float next, wait; static bool mine;

        static XRDisplaySubsystem Find() { SubsystemManager.GetSubsystems(list); foreach (var d in list) if (d.running) return d; return null; }
        public static bool On => Find() != null;
        public static void Resolution(float k) { var d = Find(); if (d != null) d.scaleOfAllRenderTargets = k; }
        public static void Floor() { SubsystemManager.GetSubsystems(inputs); foreach (var s in inputs) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor); }

        static XRManagerSettings Manager => XRGeneralSettings.Instance ? XRGeneralSettings.Instance.Manager : null;

        /// <summary>What to tell the player while there is no picture in the headset yet.</summary>
        public static string Status { get { var m = Manager; return !m ? "В проекте не включён OpenXR. Открой меню Metalixo → 1. Собрать всё." : !m.activeLoader ? "Шлем пока не виден. Проверь, что Quest Link запущен, а в Meta Horizon Link среда OpenXR назначена активной." : "Шлем найден, жду от него сигнала. Надень его."; } }

        public static void Reset() { next = Time.realtimeSinceStartup + 3; wait = 5; mine = false; head = default; }

        /// <summary>If the headset was not connected when the game started, try again from time to time.</summary>
        public static void Retry()
        {
            var m = Manager; if (!m || m.activeLoader || Time.realtimeSinceStartup < next) return;
            m.InitializeLoaderSync(); if (m.activeLoader) { mine = true; m.StartSubsystems(); } wait = Mathf.Min(20, wait * 1.5f); next = Time.realtimeSinceStartup + wait;
        }

        public static void Quit() { if (!mine) return; mine = false; var m = Manager; if (m && m.activeLoader) m.DeinitializeLoader(); }

        /// <summary>Head position and rotation in the player's real room.</summary>
        public static bool Head(out Vector3 p, out Quaternion r)
        {
            if (!head.isValid) head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye); if (!head.isValid) head = InputDevices.GetDeviceAtXRNode(XRNode.Head); p = default; r = Quaternion.identity;
            if (head.isValid)
            {
                if (head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out r) && head.TryGetFeatureValue(CommonUsages.centerEyePosition, out p)) return true;
                if (head.TryGetFeatureValue(CommonUsages.deviceRotation, out r) && head.TryGetFeatureValue(CommonUsages.devicePosition, out p)) return true;
            }
#if ENABLE_INPUT_SYSTEM
            var h = UnityEngine.InputSystem.InputSystem.GetDevice<UnityEngine.InputSystem.XR.XRHMD>(); if (h != null) { r = h.centerEyeRotation.ReadValue(); p = h.centerEyePosition.ReadValue(); return r.x != 0 || r.y != 0 || r.z != 0 || r.w != 0; }
#endif
            return false;
        }
    }
}
