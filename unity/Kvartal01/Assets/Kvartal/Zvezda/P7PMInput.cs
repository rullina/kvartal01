using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.I13
{
    public partial class Bench
    {
        readonly bool pistolTrace = Arg("-p7PmInput");
        bool pistolWaitForAimRelease;

        partial void PistolInput(ref Vector2 motion, ref bool fire, ref bool hold)
        {
            if (replay) return;

            bool rawHold = hold;
            if (!rawHold) pistolWaitForAimRelease = false;
            // D1 ignores a button held through draw activation. Use the same
            // accepted aim state for movement and view scaling before recording.
            hold = rawHold && !pistolWaitForAimRelease && frame > 0;
            if (!pistolTrace) return;

            var mouse = Mouse.current;
            var current = mouse == null ? Vector2.zero : mouse.delta.ReadValue();
            var legacy = Vector2.zero;
#if ENABLE_LEGACY_INPUT_MANAGER
            legacy = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
#endif
            Debug.Log($"I13 PM INPUT render={Time.frameCount} tick={frame} current={current:F4} legacy={legacy:F4} " +
                $"motion={motion:F4} fire={fire} raw_hold={rawHold} hold={hold} accepted={frame > 1}");
        }

        void TracePistolTick(Cmd cmd, string result, float pitchBeforeShot, float yawBeforeShot)
        {
            Debug.Log($"I13 PM TICK render={Time.frameCount} tick={frame} pos={player.position:F4} " +
                $"cam={view.transform.position:F4} forward={view.transform.forward:F4} " +
                $"yaw={yawBeforeShot:F4} pitch={pitchBeforeShot:F4} move={cmd.move:F4} look={cmd.look:F4} " +
                $"kick=({yaw - yawBeforeShot:F4}, {pitch - pitchBeforeShot:F4}) hold={cmd.hold} aim={gun.IsAiming} " +
                $"fire={cmd.fire} reload={cmd.reload} result={result} drawn={gun.BenchDrawn} " +
                $"mag={gun.Magazine} reserve={gun.Reserve} shots={gun.Shots} bullets={gun.ActiveBullets} hits={hits}");
        }
    }
}
