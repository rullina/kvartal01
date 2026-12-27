using Kvartal.Contracts;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    [DefaultExecutionOrder(100)] // Sample after NivaPilot places the on-foot camera.
    internal sealed class SightTrial : MonoBehaviour
    {
        const float Expose = .5f, Hide = 2f, MinMove = .15f;
        static readonly int Scenery = 1 | CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle);
        readonly RaycastHit[] hits = new RaycastHit[16];
        NivaPilot pilot;
        SwatActor officer;
        D2HealthReceiver player;
        Camera view;
        PhysicsScene physics;
        Vector3 exposedEye;
        bool sampled, armed, won, hidden;
        float elapsed, nextHint;

        public string Hint { get; private set; }

        public void Begin(NivaPilot pilot)
        {
            this.pilot = pilot;
            var scene = pilot.gameObject.scene;
            physics = scene.GetPhysicsScene();
            view = Camera.main;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!officer && root.GetComponentInChildren<D2Encounter>() is D2Encounter encounter)
                    officer = encounter.Officer; // Inactive until the first Niva exit.
                if (!player) player = root.GetComponentInChildren<D2HealthReceiver>();
            }
            ResetDrill("Visibility drill | F8 reset");
        }

        void ResetDrill(string hint)
        {
            sampled = armed = won = hidden = false;
            elapsed = nextHint = 0f;
            Hint = hint;
        }

        void LateUpdate()
        {
            if (!pilot || !pilot.isActiveAndEnabled || pilot.MenuPaused || pilot.ComparisonOpen ||
                Time.timeScale <= 0f || !Application.isFocused) return;
#if ENABLE_INPUT_SYSTEM
            bool reset = Keyboard.current?.f8Key.wasPressedThisFrame == true;
#else
            bool reset = Input.GetKeyDown(KeyCode.F8);
#endif
            if (reset) ResetDrill("Visibility drill | F8 reset");
            if (won) return;
            if (!officer || !player || !view || view.gameObject.scene != pilot.gameObject.scene)
            {
                ResetDrill("Visibility drill | Missing officer or player | B restart");
                return;
            }
            if (pilot.IsDriving || !officer.isActiveAndEnabled)
            {
                ResetDrill(pilot.IsDriving
                    ? "Visibility drill | Stop the Niva and press E to exit | F8 reset"
                    : "Visibility drill | Press E at the Niva driver's door, then exit");
                return;
            }
            if (!officer.IsAlive || officer.Body == null || officer.Body.Down || officer.Body.Rising ||
                player.Health == null || player.Health.IsDowned)
            {
                ResetDrill("Visibility drill | Officer or player down | B restart");
                return;
            }
            if (!pilot.CanUseWeapon || !view.isActiveAndEnabled) return;

            Vector3 eye = officer.transform.position + Vector3.up * (1.62f - .51f * officer.Crouch);
            Vector3 playerEye = view.transform.position;
            Vector3 ray = playerEye - eye;
            float distance = ray.magnitude;
            bool blocked = Blocked(eye, ray, distance);
            if (!sampled || hidden != blocked)
            {
                sampled = true;
                hidden = blocked;
                elapsed = nextHint = 0f;
            }
            else elapsed += Time.deltaTime;

            if (!hidden && !armed && elapsed >= Expose)
            {
                armed = true;
                exposedEye = playerEye;
                nextHint = 0f;
            }
            // Moving cover alone cannot win. Crouching behind the Niva counts.
            bool moveNeeded = armed && hidden && (playerEye - exposedEye).sqrMagnitude < MinMove * MinMove;
            if (moveNeeded) elapsed = 0f;
            won = armed && hidden && elapsed >= Hide;
            if (!won && Time.time < nextHint) return;
            nextHint = Time.time + .1f;
            float metres = Mathf.Min(distance, 9999f);
            float seconds = Mathf.Floor(Mathf.Min(elapsed, 99f) * 10f) * .1f;
            if (won) Hint = $"Visibility drill won | {metres:F1} m | Hidden 2.0 s | F8 reset";
            else if (hidden && !armed) Hint = $"Visibility | {metres:F1} m | Hidden | Step into view for 0.5 s | F8 reset";
            else if (moveNeeded) Hint = $"Visibility | {metres:F1} m | Hidden | Move farther into cover | F8 reset";
            else if (hidden) Hint = $"Visibility | {metres:F1} m | Hidden {seconds:F1}/2.0 s | Stay put | F8 reset";
            else if (armed) Hint = $"Visibility | {metres:F1} m | Visible {seconds:F1} s | Hide behind Niva for 2 s | F8";
            else Hint = $"Visibility | {metres:F1} m | Visible {seconds:F1}/0.5 s | F8 reset";
        }

        bool Blocked(Vector3 origin, Vector3 ray, float distance)
        {
            if (distance < .001f) return false;
            int count = physics.Raycast(origin, ray / distance, hits, distance, Scenery,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform hit = hits[i].collider.transform;
                if (!hit.IsChildOf(officer.transform) && !hit.IsChildOf(player.transform.parent))
                    return true;
            }
            return false;
        }
    }
}
