using Kvartal.Vehicles.Pilot;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    internal sealed class ParkingTrial : MonoBehaviour
    {
        const float HalfWidth = 1.45f, HalfLength = 2.55f;
        const float HoldSeconds = 1f;
        NivaPilot pilot;
        BoxCollider shell;
        Transform bay;
        Mesh outline;
        Material paint;
        bool started, finished, holding, suspended;
        float elapsed, held, nextHint;
        Vector3 stopPoint;
        Quaternion stopRotation;

        public string Hint { get; private set; } = "";

        public void Begin(NivaPilot pilot)
        {
            this.pilot = pilot;
            // NivaPilotBuild puts the sole car and its chassis collider on a scene root.
            foreach (var root in pilot.gameObject.scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent<NivaPilotCar>(out _)) continue;
                shell = root.GetComponent<BoxCollider>();
                break;
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shell || !shader)
            {
                Hint = "Parking unavailable. Missing Niva or courtyard shader.";
                enabled = false;
                return;
            }

            MakeBay(shader);
            Restart();
            Tick(0f);
        }

        void Restart()
        {
            // Choose the farther end of the clear lane so a parked retry needs a new drive.
            float z = shell.bounds.center.z < -2f ? 5f : -9f;
            bay.position = new Vector3(0f, .025f, z);
            paint.color = Color.yellow;
            started = finished = holding = false;
            elapsed = held = nextHint = 0f;
        }

        void OnApplicationPause(bool paused) => suspended = paused;

        void LateUpdate()
        {
            if (!pilot || !shell || !pilot.isActiveAndEnabled || pilot.MenuPaused ||
                suspended || pilot.ComparisonOpen || !Application.isFocused || Time.timeScale <= 0f) return;

#if ENABLE_INPUT_SYSTEM
            bool restart = Keyboard.current?.f8Key.wasPressedThisFrame == true;
#else
            bool restart = Input.GetKeyDown(KeyCode.F8);
#endif
            if (restart) Restart();
            if (!finished) Tick(restart ? 0f : Time.deltaTime);
        }

        void Tick(float dt)
        {
            bool driving = pilot.IsDriving;
            if (started) elapsed += dt;
            if (driving) started = true;

            Bounds body = shell.bounds;
            Vector3 offset = bay.position - body.center;
            offset.y = 0f;
            bool inside = Mathf.Abs(offset.x) + body.extents.x <= HalfWidth &&
                          Mathf.Abs(offset.z) + body.extents.z <= HalfLength &&
                          Mathf.Abs(body.center.y - NivaPilotCar.ColliderCenter.y) < .45f && shell.transform.up.y > .9f;

            if (!driving || !inside || pilot.VehicleSpeed > .1f)
            {
                holding = false;
                held = 0f;
            }
            else if (!holding || (body.center - stopPoint).sqrMagnitude > .04f * .04f ||
                     Quaternion.Angle(shell.transform.rotation, stopRotation) > 2f)
            {
                stopPoint = body.center;
                stopRotation = shell.transform.rotation;
                holding = true;
                held = 0f;
            }
            else if ((held += dt) >= HoldSeconds)
            {
                finished = true;
                paint.color = Color.green;
                Hint = $"Parked in {elapsed:F2} s | F8 restart";
                return;
            }

            if (elapsed < nextHint) return;
            nextHint = elapsed + .15f;
            string action = !driving ? "E at driver's door" :
                holding ? "Stay still for 1 s" :
                inside ? "Space to stop" :
                offset.sqrMagnitude < 1f ? "Align in yellow bay" :
                Vector3.Dot(offset, shell.transform.forward) < 0f ? "Reverse to yellow bay" : "Drive into yellow bay";
            Hint = $"{action} | Center {offset.magnitude:F1} m | {elapsed:F1} s | F8 restart";
        }

        void MakeBay(Shader shader)
        {
            bay = new GameObject("Parking bay").transform;
            bay.SetParent(transform, false);
            const float x = HalfWidth, z = HalfLength, a = x + .13f, b = z + .13f;
            outline = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(-a, 0, -b), new Vector3(-a, 0, b), new Vector3(a, 0, b), new Vector3(a, 0, -b),
                    new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z)
                },
                triangles = new[] { 0,1,5, 0,5,4, 1,2,6, 1,6,5, 2,3,7, 2,7,6, 3,0,4, 3,4,7 }
            };
            outline.RecalculateNormals();
            bay.gameObject.AddComponent<MeshFilter>().sharedMesh = outline;
            paint = new Material(shader);
            var renderer = bay.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            if (outline) Destroy(outline);
            if (paint) Destroy(paint);
        }
    }
}
