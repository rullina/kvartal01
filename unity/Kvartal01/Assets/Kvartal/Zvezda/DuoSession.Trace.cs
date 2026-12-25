#if !I13_PORTABLE
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.I13
{
    public sealed partial class DuoSession
    {
        bool traceInput;

        void TraceHit(BulletHitInfo hit)
        {
            var collider = (hit.Collider as UnityBulletCollider)?.Collider;
            Debug.Log($"DUO HIT tick={tick} target={hit.IsTarget} zone={hit.Zone ?? "-"} collider={collider?.name} at={hit.Position}");
        }

        // Read-only diagnostics. ViewReady is the one place where D1 receives its frame.
        void TraceInput(bool ready)
        {
            if (!traceInput) return;
            string modern = "-", legacy = "-";
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            var k = Keyboard.current;
            modern = Buttons(m?.leftButton.wasPressedThisFrame == true, m?.rightButton.isPressed == true,
                k?.rKey.wasPressedThisFrame == true, k?.fKey.wasPressedThisFrame == true,
                k?.eKey.wasPressedThisFrame == true, k?.wKey.isPressed == true);
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            legacy = Buttons(Input.GetMouseButtonDown(0), Input.GetMouseButton(1), Input.GetKeyDown(KeyCode.R),
                Input.GetKeyDown(KeyCode.F), Input.GetKeyDown(KeyCode.E), Input.GetKey(KeyCode.W));
#endif
            Debug.Log($"DUO INPUT frame={Time.frameCount} tick={tick} focus={Application.isFocused} lock={Cursor.lockState} " +
                $"new={modern} legacy={legacy} ready={ready} paused={pilot.MenuPaused} drawn={gun.BenchDrawn} aim={gun.IsAiming} reload={gun.IsReloading} " +
                $"shots={gun.Shots} ammo={gun.Magazine}/{gun.Reserve} hits={gun.HitLandedCount} panel={panel.IsOpen} " +
                $"drive={pilot.IsDriving} recording={drive.Recording} saved={drive.Ready} replay={drawReplay}");
        }

        static string Buttons(bool fire, bool aim, bool reload, bool punch, bool enter, bool forward) =>
            (fire ? "L" : "-") + (aim ? "A" : "-") + (reload ? "R" : "-") + (punch ? "F" : "-") +
            (enter ? "E" : "-") + (forward ? "W" : "-");
    }
}
#endif
