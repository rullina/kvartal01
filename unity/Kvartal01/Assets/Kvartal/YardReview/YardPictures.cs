using System;
using System.Collections;
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoYard.Review
{
    // Only for the paired -nivaCheck runs. Never starts in normal play.
    [DefaultExecutionOrder(1000)]
    public sealed class YardPictures : MonoBehaviour
    {
        CharacterController walker;
        NivaPilotCar vehicle;
        int ticks, contacts = 4;

        // Seating happens in Update. Read the chassis only after NivaPilotCar.FixedUpdate.
        void FixedUpdate()
        {
            if (!vehicle || walker.enabled) return;
            ticks++;
            contacts = Mathf.Min(contacts, vehicle.Contacts);
            if (ticks == 1 || vehicle.Contacts != 4)
                Debug.Log($"KV-YARD tick={ticks} contacts={vehicle.Contacts} speed={vehicle.Speed:F3}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (SceneManager.GetActiveScene().name == "CourtyardNiva" &&
                Array.IndexOf(Environment.GetCommandLineArgs(), "-nivaCheck") >= 0)
                Camera.main.gameObject.AddComponent<YardPictures>();
        }

        IEnumerator Start()
        {
            var cam = GetComponent<Camera>();
            walker = GameObject.Find("Игрок").GetComponent<CharacterController>();
            Transform car = GameObject.Find("Нива").transform;
            vehicle = car.GetComponent<NivaPilotCar>();
            var wheels = new[] { car.Find("WheelFL"), car.Find("WheelFR"), car.Find("WheelRL"), car.Find("WheelRR") };
            var road = GameObject.Find("Дневной двор/Двор").GetComponent<Collider>();
            var body = car.GetComponent<BoxCollider>();
            int samples = 0, unsupported = 0, overlaps = 0;
            bool approach = false, outside = false, cabin = false, left = false;
            int walkFrames = 0;
            var frameEnd = new WaitForEndOfFrame();
            yield return frameEnd;
            Capture("start", cam);
            while (true)
            {
                yield return frameEnd;
                if (!walker.enabled)
                {
                    samples++;
                    if (samples == 1)
                        Debug.Log($"KV-YARD boarding ticks={ticks} contacts={vehicle.Contacts} speed={vehicle.Speed:F3}");
                    foreach (var wheel in wheels)
                        if (!Physics.Raycast(wheel.position, Vector3.down, out var hit, .55f,
                                NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) || hit.collider != road)
                            unsupported++;
                    if (Physics.CheckBox(car.TransformPoint(body.center), body.size * .5f, car.rotation,
                        NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore)) overlaps++;
                }
                if (!approach && walker.enabled && walker.transform.position.x > -3.4f)
                {
                    approach = true;
                    Capture("door", cam);
                }
                if (!outside && !walker.enabled && car.position.z > -6.8f)
                {
                    outside = true;
                    Capture("drive", cam);
                }
                if (!cabin && !walker.enabled && Vector3.Distance(car.position, transform.position) < 1.5f)
                {
                    cabin = true;
                    Capture("cabin", cam);
                }
                if (!cabin || !walker.enabled) continue;
                if (!left)
                {
                    left = true;
                    Debug.Log($"KV-YARD stop={car.position:F3} angles={car.eulerAngles:F2} feet={walker.transform.position:F3}");
                    Capture("exit", cam);
                }
                walkFrames++;
                if (walkFrames == 35)
                {
                    Capture("back", cam);
                    View("overview", cam, new Vector3(-8, 10, -12), new Vector3(.2f, .25f, 2.2f));
                    View("line", cam, new Vector3(-2, 1.62f, 8.3f), new Vector3(3.4f, 1.32f, 10.6f));
                    View("detail", cam, new Vector3(2.1f, 1.62f, 9.1f), new Vector3(3.4f, 1.5f, 11.2f));
                    var yard = GameObject.Find("Дневной двор/DemoYard");
                    if (!yard) { Debug.LogError("KV-YARD FAIL: no module"); Application.Quit(3); yield break; }
                    var root = yard.transform;
                    Vector3 eye = root.Find("FiringLine").position + Vector3.up * 1.62f;
                    Vector3 end = eye + root.Find("FiringLine").forward * 6 - Vector3.up * .38f;
                    Vector3 open = root.Find("Pane").position + Vector3.up * .9f;
                    View("window", cam, new Vector3(4.35f,1.62f,5.12f), open);
                    View("encounter", cam, eye, end);
                    Debug.Log($"KV-YARD driveSamples={samples} minWheelContacts={contacts} bodyOverlaps={overlaps} fixedTicks={ticks} wheelRays={samples*4} unsupported={unsupported}");
                    CheckRoute(root, walker.transform.position, car, samples > 0 && ticks > 0 && contacts == 4 && overlaps == 0 && unsupported == 0);
                    ScaleFigures(root);
                    View("scale", cam, eye, end);
                    yield break;
                }
            }
        }

        static void CheckRoute(Transform root, Vector3 feet, Transform car, bool route)
        {
            int mask = CollisionLayers.ToUnityMask(LayerMasks.PlayerMove);
            var stop = root.Find("Stop");
            Vector3 line = root.Find("FiringLine").position;
            Vector3 left = car.TransformPoint(-1.48f,0,0), right = car.TransformPoint(1.48f,0,0);
            bool Walk(Vector3 a, Vector3 b)
            {
                a.y = b.y = 0;
                var lo = Vector3.up * .335f;
                var hi = Vector3.up * 1.535f;
                return !Physics.CheckCapsule(a + lo, a + hi, .3f, mask)
                    && !Physics.CheckCapsule(b + lo, b + hi, .3f, mask)
                    && !Physics.CapsuleCast(a + lo, a + hi, .3f, b-a, Vector3.Distance(a,b), mask);
            }
            var turn = new Vector3(3.1f, 0, 9.1f);
            bool driver = Walk(left,line), passenger = Walk(right,turn) && Walk(turn,line);
            bool walk = Walk(feet,line);
            bool actor = Walk(root.Find("SwatStart").position, root.Find("Cover").position);
            bool visible = true;
            foreach (string point in new[] { "Target", "SwatStart", "Cover", "Pane" })
            {
                Vector3 focus = root.Find(point).position + Vector3.up * (point == "Pane" ? .9f : 1.55f);
                bool clear = !Physics.Linecast(line + Vector3.up * 1.62f, focus, out var hit, mask);
                Debug.Log($"KV-YARD line→{point} clear={clear} blocker={hit.collider}");
                visible &= clear;
            }
            var boxes = root.parent.GetComponentsInChildren<BoxCollider>();
            int missing = 0;
            foreach (var box in boxes)
                if (!box.TryGetComponent<Kvartal.Core.Ballistics.BulletSurface>(out var tag) ||
                    string.IsNullOrEmpty(tag.surface)) missing++;
            string outcome = route && Vector3.Distance(stop.position, car.position) < .1f && driver && passenger && walk && actor && visible && missing == 0 ? "PASS" : "FAIL";
            Debug.Log($"KV-YARD {outcome} boxes={boxes.Length} missingTags={missing} left={driver} right={passenger} afterStep={walk} actor={actor} sight={visible} delta={Vector3.Distance(stop.position,car.position):F3}");
            if (outcome == "FAIL") Application.Quit(3);
        }

        // Scale study only, created after all checks and normal shots. No colliders or game behaviour.
        static void ScaleFigures(Transform root)
        {
            Material Base(string name) => root.parent.Find(name).GetComponent<Renderer>().sharedMaterial;
            Material dark = new Material(Base("Двор"));
            dark.SetColor("_BaseColor", new Color(.31f, .34f, .38f));
            Material light = Base("Линия парковки");
            void Shape(Transform at, float x, float y, float z, float w, float h, float depth, Material paint)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.GetComponent<Collider>().enabled = false;
                part.GetComponent<MeshRenderer>().sharedMaterial = paint;
                part.transform.SetParent(at, false);
                part.transform.localScale = new Vector3(w, h, depth);
                part.transform.localPosition = new Vector3(x, y, z);
            }
            var stand = root.Find("Target");
            Shape(stand,0,1.25f,0,1.70f,2.4f,.20f,light);
            Shape(stand,0,1.45f,.11f,.45f,.52f,.015f,dark);
            Shape(stand,0,1.45f,.13f,.28f,.34f,.015f,light);
            var actor = root.Find("SwatStart");
            Shape(actor,0,1.66f,0,.23f,.29f,.18f,dark);
            Shape(actor,0,1.18f,0,.50f,.77f,.29f,dark);
            var window = root.Find("Pane");
            for (int s = -1; s <= 1; s+=2)
            {
                Shape(actor,s*.16f,.43f,0,.19f,.86f,.22f,dark);
                Shape(actor,s*.30f,1.2f,0,.11f,.58f,.15f,dark);
                Shape(window,s*.78f,.9f,0,.06f,1.92f,.12f,light);
                Shape(window,0,.9f+s*.93f,0,1.5f,.06f,.12f,light);
            }
        }

        static void Capture(string id, Camera cam)
        {
            Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
            try { Save(id, frame, cam); }
            finally { Destroy(frame); }
        }

        // Reuse the same camera and exposure. Restore it before the next Update.
        static void View(string id, Camera cam, Vector3 origin, Vector3 subject)
        {
            RenderTexture rt = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            var frame = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            cam.transform.GetPositionAndRotation(out var position, out var rotation);
            try
            {
                cam.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(subject - origin));
                RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                frame.Apply();
                Save(id, frame, cam);
            }
            finally
            {
                cam.transform.SetPositionAndRotation(position, rotation);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Destroy(frame);
            }
        }

        // The route workflow keeps the player on the runner. Emit only the requested screenshots.
        static void Save(string id, Texture2D image, Camera cam)
        {
            string jpeg = Convert.ToBase64String(image.EncodeToJPG(88));
            Debug.Log($"KV-YARD photo={id} eye={cam.transform.position:F3} angles={cam.transform.eulerAngles:F2} fov={cam.fieldOfView} size={jpeg.Length}");
            const int line = 3000;
            for (int i = 0; i < jpeg.Length; i += line)
                Debug.Log($"KV-YARD-JPG {id} {i} {jpeg.Substring(i, Math.Min(line, jpeg.Length - i))}");
        }
    }
}
