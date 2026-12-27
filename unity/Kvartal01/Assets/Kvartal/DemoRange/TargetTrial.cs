using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    internal sealed class TargetTrial : MonoBehaviour
    {
        const int Goal = 4;
        const string StartHint = "0/4 | Shoot the TOP half of the orange plate | F8 reset";
        NivaPilot pilot;
        D1Session session;
        int score;
        double firstHit, drainUntil;

        public string Hint { get; private set; } = "Plate drill unavailable";

        public void Begin(NivaPilot pilot)
        {
            this.pilot = pilot;
            if (!pilot || !pilot.TryGetComponent(out session)) return;
            session.HitLanded += OnImpact;
            Restart();
        }

        void OnDestroy()
        {
            if (session) session.HitLanded -= OnImpact;
        }

        bool Paused => !pilot || pilot.MenuPaused || pilot.ComparisonOpen || Time.timeScale <= 0f;

        void Restart()
        {
            score = 0;
            // No projectile IDs on HitLanded. Let old shots expire without clearing the shared world.
            drainUntil = session.ActiveBullets > 0 ? Time.fixedTimeAsDouble + BulletSimulator.MaxAge : 0;
            Hint = drainUntil > 0 ? "0/4 | Hold fire until the range clears" :
                StartHint;
        }

        void Update()
        {
            if (!session || Paused) return;
            if (Application.isFocused && ResetPressed())
            {
                Restart();
                return;
            }
            if (drainUntil > 0 && (session.ActiveBullets == 0 || Time.fixedTimeAsDouble > drainUntil))
            {
                drainUntil = 0;
                Hint = StartHint;
            }
        }

        static bool ResetPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.f8Key.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.F8);
#endif
        }

        void OnImpact(BulletHitInfo hit)
        {
            if (!isActiveAndEnabled || Paused || drainUntil > 0 || score == Goal) return;
            // Both courtyard firearms use "rifle". The same session also handles knives and NPCs.
            if (hit.Source != "rifle" || hit.Damage <= 0 ||
                !(hit.Collider?.Target is D1Target plate) || !plate.isActiveAndEnabled ||
                plate.gameObject.scene != pilot.gameObject.scene ||
                !plate.TryGetComponent<D1Surface>(out var surface) || surface.kind != "metal") return;

            bool top = plate.transform.InverseTransformPoint(UnityAxes.ToUnity(hit.Position)).y >= 0f;
            if (top != (score % 2 == 0)) return;

            double now = Time.fixedTimeAsDouble;
            if (score == 0) firstHit = now;
            score++;
            if (score == Goal)
                Hint = $"4/4 | Plate cleared in {now - firstHit:F2} s | F8 retry";
            else
                Hint = $"{score}/4 | Shoot the {(top ? "BOTTOM" : "TOP")} half of the orange plate | F8 reset";
        }
    }
}
