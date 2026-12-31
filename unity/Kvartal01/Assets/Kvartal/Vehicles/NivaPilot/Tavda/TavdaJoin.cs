using System;
using System.IO;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    public sealed partial class TavdaWorld
    {
        // Absolute Unity coordinates in metres from the locked map, including its elevation.
        public const float EdgeZ = 94;
        Transform district;
        RoadReturn[] cars;
        sealed class RoadReturn
        {
            public readonly NivaPilotCar vehicle;
            public Vector3 safe;
            public Quaternion angle;
            public RoadReturn(NivaPilotCar car)
            {
                vehicle = car;
                safe = car.transform.position;
                angle = car.transform.rotation;
            }
        }

        public bool Joined => district;
        public Material Concrete => data.Concrete;
        public bool Online => ready && Joined;
        public MeshCollider WalkingSurface => floor;
        public bool Settled => Stable;
        public int Repairs => Recoveries;
        public int ActiveGroups => Count;
        public int LoadedGroups => Loads;
        public int ReleasedGroups => Unloads;
        public string CellAt(Vector3 p) => At(p);
        public bool HasCell(string id) => Loaded(id);
        public string Credits => data.Index.attribution;
        public string ViewedAddress()
        {
            var view = pilot.View.transform;
            if (!Physics.Raycast(view.position, view.forward, out var hit, 35f,
                NivaPilotCar.RoadMask, QueryTriggerInteraction.Ignore) ||
                !hit.collider.TryGetComponent<TavdaAddress>(out var address)) return null;
            foreach (var lot in data.Index.lots)
                if (lot.feature == address.Feature)
                    return lot.label switch
                    {
                        "Open plot" => "Кирова   ·   Свободный участок",
                        "Site 274469331" => "Кирова   ·   Участок без номера",
                        "57 west?" => "Кирова   ·   57? Западная сторона",
                        "57 east?" => "Кирова   ·   57? Восточная сторона",
                        _ => "Кирова, " + lot.label
                    };
            return null;
        }

        public Vector3 Street(float x, float z)
        {
            if (!Ground(new Vector2(x, z), out var point))
                throw new InvalidDataException($"Missing floor near {x}, {z}");
            return point;
        }

        internal static TavdaWorld OpenGame(NivaPilot player)
        {
            if (player.InTavda || player.GetComponent<TavdaWorld>() || player.GetComponent<SchoolSite>())
                throw new InvalidOperationException("Two world roots");
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var world = player.gameObject.AddComponent<TavdaWorld>();
            try
            {
                world.pilot = player;
                world.district = TavdaPayload.Child(world.transform, "Тавда").transform;
                world.LoadTerrain();
                Physics.SyncTransforms();
                foreach (var cell in world.data.Index.cells)
                    if (cell.id == "Q01" || cell.id == "Q02")
                        world.Install(cell.id, world.data.Read(cell.data));
                if (!world.Loaded("Q01") || !world.Loaded("Q02")) throw new InvalidDataException("Missing core district");
                // The compact road module contains four nearby lots. Cook once, before input,
                // keeping anchors for arrows, the player and both cars through every visit.
                foreach (var lot in world.data.Index.lots)
                    world.Install("K" + lot.feature, world.data.Read(lot.data));
                Physics.SyncTransforms();
                player.View.farClipPlane = 235f;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = new Color(.69f, .775f, .815f);
                RenderSettings.fogStartDistance = 115;
                RenderSettings.fogEndDistance = 180;
                var foot = world.Street(1263,-384.8f) + Vector3.up*.035f;
                var parking = world.Street(1217.52f,-221f) + Vector3.up*.05f;
                var direction = Quaternion.Euler(0,CarYaw,0);
                int mask = NivaPilotCar.RoadMask;
                if (Physics.CheckCapsule(foot+Vector3.up*.31f,foot+Vector3.up*1.43f,.285f,mask,QueryTriggerInteraction.Ignore) ||
                    Physics.CheckBox(parking+direction*NivaPilotCar.ColliderCenter,NivaPilotCar.ColliderSize*.5f,
                        direction,mask,QueryTriggerInteraction.Ignore))
                    throw new InvalidDataException("Occupied Tavda spawn");
                var walker=player.WalkingController;
                walker.enabled=false;
                walker.transform.SetPositionAndRotation(foot, Quaternion.Euler(0, 180, 0));
                walker.enabled=true;
                var niva=player.Car;
                var chassis=niva.GetComponent<Rigidbody>();
                chassis.position=parking;
                chassis.rotation=direction;
                chassis.transform.SetPositionAndRotation(parking,direction);
                chassis.linearVelocity=chassis.angularVelocity=Vector3.zero;
                Physics.SyncTransforms();
                world.lastFoot=foot;
                world.cars=new[] { new RoadReturn(niva) };
                player.InTavda=true;
                player.District = world;
                niva.TerrainWorld = world;
                world.ready = true;
                world.Evaluate(player.PlayerPosition, niva.transform.position);
                Debug.Log(FormattableString.Invariant($"KV-ONE DISTRICT map={TavdaPayload.MapPin} cells={world.catalog.Count} lots={world.data.Index.lots.Length} root={world.district.position:F4} car={parking:F3} gate={world.Street(Gate.x, Gate.y):F3} lane={world.Street(1263,-390):F3} load_ms={timer.Elapsed.TotalMilliseconds:F1}"));
                return world;
            }
            catch
            {
                world.Drop();
                if (world.district) Destroy(world.district.gameObject);
                player.District = null;
                player.InTavda = false;
                Destroy(world);
                throw;
            }
        }

        public void BindPatrol(NivaPilotCar second)
        {
            if (!Online || !second || cars.Length != 1 || cars[0].vehicle == second)
                throw new InvalidOperationException("Missing second vehicle");
            cars = new[] { cars[0], new RoadReturn(second) };
            second.TerrainWorld = this;
        }

        // Only a deliberate fast visit may jump ahead of the streaming window.
        // Cook nearby colliders before the capsule test, including individual lots.
        public void PrepareVisit(Vector3 destination)
        {
            if (!Online) throw new InvalidOperationException("District offline");
            var p = TavdaSpace.ToMap(destination);
            void Ensure(string id, TavdaPayload.Entry info)
            {
                if (Loaded(id)) return;
                var blob = preparing.TryGetValue(id, out var read) ? read.GetAwaiter().GetResult() : data.Read(info);
                preparing.Remove(id);
                started.Remove(id);
                Install(id, blob);
            }
            foreach (var c in data.Index.cells)
                if (c.Distance(p) < 48f * 48f) Ensure(c.id, c.data);
            foreach (var lot in data.Index.lots)
                if (FlatDistance(p, lot.Point) < 65f) Ensure("K" + lot.feature, lot.data);
            Physics.SyncTransforms();
            lastQuery = 0;
            focusDirty = true;
        }

        bool OnMap(Vector3 p, out Vector3 ground)
        {
            ground = new Vector3(p.x, 0, p.z);
            return At(p) != null && Ground(new Vector2(p.x, p.z), out ground) && p.y >= ground.y - 2;
        }

        void GuardJoinedWorld()
        {
            foreach (var car in cars)
            {
                var v = car.vehicle;
                if (!v.isActiveAndEnabled) continue;
                Vector3 pos = v.transform.position;
                if (!OnMap(pos, out Vector3 surface))
                {
                    var rb = v.GetComponent<Rigidbody>();
                    rb.position = car.safe;
                    rb.rotation = car.angle;
                    v.transform.SetPositionAndRotation(car.safe, car.angle);
                    v.ReturnToRoad();
                    Recoveries++;
                    Debug.LogWarning($"KV-ONE RECOVER {v.name} at={pos:F2} to={car.safe:F2}");
                }
                else if (v.Contacts == 4 && FlatDistance(pos, car.safe) > 6f && v.transform.up.y > .93f)
                {
                    car.safe = pos + Vector3.up * .05f;
                    car.angle = v.transform.rotation;
                }
            }
            if (pilot.IsDriving || !pilot.WalkingController.enabled) return;
            var feet = pilot.WalkerFeet;
            if (!OnMap(feet, out var floorPoint))
            {
                var walker = pilot.WalkingController;
                walker.enabled = false;
                walker.transform.position = lastFoot;
                walker.enabled = true;
                pilot.ResetWalkingMotion();
                Physics.SyncTransforms();
                Recoveries++;
                Debug.LogWarning($"KV-ONE RECOVER foot at={feet:F2} to={lastFoot:F2}");
            }
            else if (pilot.OnGround && FlatDistance(feet, lastFoot) > 4f && Mathf.Abs(feet.y - floorPoint.y) < .3f)
                lastFoot = feet + Vector3.up * .035f;
        }

        void StreamingFailure()
        {
            Debug.LogError("KV-ONE stream unavailable. Stop traversal until restart.");
            pilot.enabled=false;
            Time.timeScale=0;
            gameObject.AddComponent<TavdaOffline>();
            noticeUntil = float.PositiveInfinity;
        }
    }
}