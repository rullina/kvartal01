using System;
using System.IO;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    // Serialized only in the standalone scene. No district catalogue or streaming window.
    [DefaultExecutionOrder(-400)]
    public sealed class SchoolSite : MonoBehaviour
    {
        internal const string IndexSha = "5503f6ca5ccbcd52ce3613b93153e63dc73919442b0f4e468a66887ea632f699";
        TavdaPayload data;
        TavdaPayload.Batch batch;
        MeshCollider floor;
        NivaPilot pilot;
        public bool Ready { get; private set; }
        public Vector3 Spawn { get; private set; }
        public Vector3 Ground(float x, float z)
        {
            if (!floor.Raycast(new Ray(new Vector3(x, 60, z), Vector3.down), out var hit, 50) || hit.normal.y < .7f)
                throw new InvalidDataException("School floor missing");
            return hit.point;
        }

        void Awake()
        {
            try
            {
                var timer = System.Diagnostics.Stopwatch.StartNew();
                pilot = GetComponent<NivaPilot>();
                data = new TavdaPayload(Path.Combine(Application.dataPath, "..", "School"), true);
                batch = data.Load(transform, "Q01 School", data.Read(data.Index.terrain));
                floor = data.InstallFloor(batch);
                var surface = floor.gameObject.AddComponent<CourtyardAudioSurface>();
                surface.BeginWalkFloor(floor);
                foreach (var part in batch.Ground)
                    surface.AddGround(part.origin - floor.transform.localPosition, part.points, part.indices, part.key);
                Physics.SyncTransforms();
                TavdaLandmarks.CheckSchool();
                Spawn = Ground(1229.36f, -317.85f) + Vector3.up * .035f;
                var walker = pilot.WalkingController;
                if (Physics.CheckCapsule(Spawn + Vector3.up * .31f, Spawn + Vector3.up * 1.43f,
                        .285f, NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore))
                    throw new InvalidDataException("Occupied school spawn");
                walker.enabled = false;
                walker.transform.SetPositionAndRotation(Spawn, Quaternion.Euler(0, TavdaWorld.GateYaw, 0));
                walker.enabled = true;
                var car = pilot.Car.GetComponent<Rigidbody>();
                var bay = Ground(1200, -317) + Vector3.up * .05f;
                car.transform.SetPositionAndRotation(bay, Quaternion.Euler(0, 72, 0));
                car.position = bay;
                car.rotation = car.transform.rotation;
                // Keep the original gate clear in the model. Stop walkers and vehicles at the edge of the parcel.
                Vector3[] ring = {
                    new(1291.17f,35,-424.74f), new(1172.70f,35,-390.14f), new(1167.79f,35,-382.26f),
                    new(1190.81f,35,-305.46f), new(1229.50f,35,-316.46f), new(1314.95f,35,-341.58f)
                };
                for (int i=0; i<ring.Length; i++)
                {
                    var a = ring[i];
                    var b = ring[(i+1)%ring.Length];
                    var edge = TavdaPayload.Child(batch.Root.transform, "Parcel limit");
                    edge.transform.SetPositionAndRotation((a+b)*.5f, Quaternion.LookRotation(b-a));
                    edge.AddComponent<BoxCollider>().size = new Vector3(.08f, 10, (a-b).magnitude+.08f);
                }
                pilot.InTavda = true;
                pilot.View.farClipPlane = 185;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(.69f,.775f,.815f);
                RenderSettings.fogStartDistance = 110;
                RenderSettings.fogEndDistance = 168;
                Physics.SyncTransforms();
                Ready = true;
                Debug.Log(FormattableString.Invariant($"KV-SCHOOL OPEN map={TavdaPayload.MapPin} index={IndexSha} modules={batch.Objects} triangles={batch.Triangles} floor={floor.sharedMesh.triangles.Length/3} landmarks=16 spawn={Spawn:F4} load_ms={timer.Elapsed.TotalMilliseconds:F1}"));
            }
            catch (Exception error)
            {
                Debug.LogError("KV-SCHOOL FAIL " + error);
                enabled = false;
                Application.Quit(2);
            }
        }

        void OnDestroy()
        {
            batch?.Dispose();
            data?.Dispose();
        }
    }
}
