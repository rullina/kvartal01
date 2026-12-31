using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Kvartal.Tavda;
using UnityEngine;
using UnityEngine.SceneManagement;
using Stopwatch = System.Diagnostics.Stopwatch;
using Batch = Kvartal.Vehicles.Pilot.TavdaPayload.Batch;

namespace Kvartal.Vehicles.Pilot
{
    // Keep the game scene, suspension, input, camera, audio, weapons and pause lifecycle.
    // Only the outdoor layer is replaced. The opt-in is evaluated again on scene restart.
    [DisallowMultipleComponent]
    public sealed partial class TavdaWorld : MonoBehaviour
    {
        internal static readonly Vector2 Gate = TavdaSpace.XZ(-1229.36f, -317.85f);
        internal static readonly Vector2 Crossing = TavdaSpace.XZ(-1220.9826f, -206f);
        internal static readonly Vector2 Parking = TavdaSpace.XZ(-1217.52f, -226f);
        internal const float CarYaw = 13.00264f;
        internal const float GateYaw = -162.8f;
        internal const float Seam = -206f;

        readonly Dictionary<string, Batch> loaded = new Dictionary<string, Batch>(StringComparer.Ordinal);
        readonly Dictionary<string, Task<byte[]>> preparing = new Dictionary<string, Task<byte[]>>();
        readonly Dictionary<string, float> started = new Dictionary<string, float>();
        readonly HashSet<string> wanted = new HashSet<string>(StringComparer.Ordinal);
        readonly List<string> stale = new List<string>();
        readonly List<TavdaWindow.Cell> catalog = new List<TavdaWindow.Cell>();
        readonly HashSet<string> occupied = new HashSet<string>(StringComparer.Ordinal);
        TavdaWindow window;
        TavdaPayload data;
        Batch terrain;
        NivaPilot pilot;
        MeshCollider floor;
        CourtyardAudioSurface surfaces;
        float lastQuery;
        Vector3 lastFoot, lastCar;
        Quaternion lastHeading;
        bool ready, pairOnly;
        internal int Recoveries { get; private set; }
        internal int Loads { get; private set; }
        internal int Unloads { get; private set; }
        internal int Count => loaded.Count;
        internal bool PairOnly => pairOnly;
        internal bool Loaded(string id) => loaded.ContainsKey(id);
        internal bool Stable => !focusDirty && preparing.Count == 0 &&
            loaded.Count == wanted.Count && wanted.IsSubsetOf(loaded.Keys);
        Vector3? testFocus;
        bool focusDirty;

        // Residency stress only. Never move the camera, walking controller or chassis.
        internal void TestWindow(Vector3? focus)
        {
            if (!TavdaReplay.Requested) throw new InvalidOperationException("QA only");
            testFocus = focus;
            focusDirty = true;
            lastQuery = 0;
        }
        internal MeshCollider Floor => floor;
        internal TavdaPayload.Manifest Release => data.Index;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            failed = false;
            reloading = null;
            SceneManager.sceneLoaded -= OnLoad;
#if !KVARTAL_ONE_MAP
            if (Requested) SceneManager.sceneLoaded += OnLoad;
#endif
        }

        internal static bool Requested => Array.IndexOf(Environment.GetCommandLineArgs(), "-kvTavda") >= 0
#if UNITY_EDITOR
            || Environment.GetEnvironmentVariable("K01_TAVDA_EDITOR") == "1"
#endif
            ;

        static bool failed;
        static int? reloading;
        float noticeUntil;

        static void OnLoad(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "CourtyardNiva" || !scene.isLoaded) return;
            reloading = null;
            NivaPilot pilot = null;
            GameObject yard = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.TryGetComponent<NivaPilot>(out var player)) pilot = player;
                if (root.name == "Daytime courtyard") yard = root;
            }
            if (pilot && (pilot.GetComponent<SchoolSite>() || pilot.GetComponent<TavdaWorld>())) return;
            if (failed)
            {
                if (pilot) pilot.gameObject.AddComponent<TavdaWorld>().ShowFallback();
                return;
            }
            if (!pilot || !pilot.Courtyard || !yard || !pilot.Car || !pilot.Car.GetComponent<Rigidbody>() ||
                !pilot.View || !pilot.WalkingController)
            {
                Debug.LogError("KV-TAVDA FAIL original game references missing");
                if (TavdaReplay.Requested) Application.Quit(2);
                return;
            }
            var world = pilot.gameObject.AddComponent<TavdaWorld>();
            try { world.Open(pilot, yard); }
            catch (Exception e)
            {
                bool swapped = !yard.activeSelf;
                world.Drop();
                Debug.LogError("KV-TAVDA FAIL " + e);
                failed = true;
                if (TavdaReplay.Requested) Application.Quit(2);
                else if (swapped) FallBack(scene);
                else { world.ShowFallback(); return; }
                Destroy(world);
            }
        }

        void LoadTerrain()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tavda"));
            data = new TavdaPayload(path, campus: Joined);
            foreach (var cell in data.Index.cells)
            {
                if (pairOnly && cell.id != "Q01" && cell.id != "Q02") continue;
                float[] b = cell.bounds;
                catalog.Add(new TavdaWindow.Cell(cell.id, b[0], b[1], b[2], b[3]));
            }
            window = new TavdaWindow(catalog, 220, 251, 36);
            var ids = new HashSet<long>();
            foreach (var lot in data.Index.lots)
                if (!ids.Add(lot.feature)) throw new InvalidDataException("Duplicate Tavda lot");
            terrain = data.Load(Joined ? district : transform, "District terrain", data.Read(data.Index.terrain));
            floor = data.InstallFloor(terrain);
            surfaces = floor.gameObject.AddComponent<CourtyardAudioSurface>();
        }

        void Open(NivaPilot player, GameObject yard)
        {
            var timer = Stopwatch.StartNew();
            pilot = player;
            pairOnly = Array.IndexOf(Environment.GetCommandLineArgs(), "-kvTavdaPair") >= 0;
            LoadTerrain();
            if (!Ground(Gate, out Vector3 foot) || !Ground(Parking, out Vector3 car))
                throw new InvalidDataException("Spawn is outside the welded floor");
            lastFoot = foot + Vector3.up * .035f;
            lastCar = car + Vector3.up * .05f;
            lastHeading = Quaternion.Euler(0, CarYaw, 0);
            // Prepare both route cells before touching the courtyard. Never apply a partial selection.
            foreach (var cell in data.Index.cells)
                if (cell.id == "Q01" || cell.id == "Q02") Install(cell.id, data.Read(cell.data));
            if (!Loaded("Q01") || !Loaded("Q02")) throw new InvalidDataException("Missing route cell");
            // This route approaches every dense parcel. Cook them before handing
            // control to the walker, then release them when leaving Kirova.
            foreach (var lot in data.Index.lots)
                Install("K" + lot.feature, data.Read(lot.data));
            Physics.SyncTransforms();
            var walker = pilot.WalkingController;
            int mask = NivaPilotCar.RoadMask;
            if (Physics.CheckCapsule(lastFoot + Vector3.up * .31f, lastFoot + Vector3.up * 1.43f,
                    .285f, mask, QueryTriggerInteraction.Ignore))
                throw new InvalidDataException("Occupied school spawn " + lastFoot);
            if (Physics.CheckBox(lastCar + lastHeading * NivaPilotCar.ColliderCenter,
                    NivaPilotCar.ColliderSize * .5f, lastHeading, mask, QueryTriggerInteraction.Ignore))
                throw new InvalidDataException("Occupied Niva spawn " + lastCar);

            var sun = RenderSettings.sun;
            if (!sun || !sun.transform.IsChildOf(yard.transform)) throw new InvalidDataException("Missing game sun");
            sun.transform.SetParent(null, true);
            yard.SetActive(false);
            walker.enabled = false;
            walker.transform.SetPositionAndRotation(lastFoot, Quaternion.Euler(0, GateYaw, 0));
            walker.enabled = true;
            var body = pilot.Car.GetComponent<Rigidbody>();
            body.position = lastCar;
            body.rotation = lastHeading;
            body.transform.SetPositionAndRotation(lastCar, lastHeading);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            pilot.View.farClipPlane = 232;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.69f, .775f, .815f);
            RenderSettings.fogStartDistance = 110;
            RenderSettings.fogEndDistance = 168;
            Physics.SyncTransforms();
            ready = true;
            pilot.Car.TerrainWorld = this;
            pilot.InTavda = true;
            gameObject.AddComponent<TavdaGuide>().Bind(this, pilot);
            Debug.Log(FormattableString.Invariant($"KV-TAVDA OPEN map={TavdaPayload.MapPin} game={pilot.SourceRevision} cells={catalog.Count} lots={data.Index.lots.Length} load_ms={timer.Elapsed.TotalMilliseconds:F1} floor={floor.sharedMesh.triangles.Length / 3} player={lastFoot:F3} car={lastCar:F3}"));
            if (TavdaReplay.Requested) gameObject.AddComponent<TavdaReplay>().Bind(this, pilot);
        }

        public bool Ground(Vector2 position, out Vector3 ground)
        {
            var ray = new Ray(new Vector3(position.x, 120, position.y), Vector3.down);
            bool hit = floor.Raycast(ray, out RaycastHit result, 180);
            ground = result.point;
            return hit && result.normal.y >= .65f;
        }

        static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        void Install(string id, byte[] blob)
        {
            if (loaded.ContainsKey(id)) throw new InvalidDataException("Duplicate activation " + id);
            var watch = Stopwatch.StartNew();
            Batch group = data.Load(Joined ? district : transform, id, blob);
            loaded.Add(id, group);
            if (id == "Q01") RefreshSurfaces();
            Loads++;
            Debug.Log(FormattableString.Invariant($"KV-TAVDA LOAD id={id} objects={group.Objects} triangles={group.Triangles} solids={group.Solids} ms={watch.Elapsed.TotalMilliseconds:F2}"));
        }

        void RefreshSurfaces()
        {
            surfaces.BeginWalkFloor(floor);
            Add(terrain);
            if (loaded.TryGetValue("Q01", out var school)) Add(school);
            void Add(Batch batch)
            {
                foreach (var part in batch.Ground)
                    surfaces.AddGround(part.origin - floor.transform.localPosition, part.points, part.indices, part.key);
            }
        }

        // Use with a welded floor contact. A miss never implies hard surface or a season.
        public bool TryGetTerrainSurface(Vector3 worldPoint, out string key, out Vector3 point, out Vector3 normal)
        {
            key = null;
            point = normal = default;
            return ready && surfaces && surfaces.TryTerrain(worldPoint, out key, out point, out normal, out _);
        }

        void Want(string id, TavdaPayload.Entry info)
        {
            wanted.Add(id);
            if (loaded.ContainsKey(id) || preparing.ContainsKey(id) || preparing.Count >= 3) return;
            TavdaPayload pack = data;
            Task<byte[]> read = Task.Run(() => pack.Read(info));
            // Reads only use immutable metadata and private file handles. A detached read
            // cannot allocate Unity objects or publish its result after a scene change.
            read.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            preparing[id] = read;
            started[id] = Time.realtimeSinceStartup;
        }

        void Evaluate(Vector3 actor, Vector3 vehicle)
        {
            // All spatial queries against the release use its original half-open bounds.
            actor = TavdaSpace.ToMap(actor);
            vehicle = TavdaSpace.ToMap(vehicle);
            occupied.Clear();
            foreach (var c in data.Index.cells)
                if ((!pairOnly || c.id == "Q01" || c.id == "Q02") && c.Distance(vehicle) <= 36f * 36f)
                    occupied.Add(c.id);
            if (Joined)
            {
                // The training rig is persistent. Preserve building contacts for both parked cars.
                occupied.Add("Q01");
                occupied.Add("Q02");
                foreach (var car in cars)
                {
                    var p = TavdaSpace.ToMap(car.vehicle.transform.position);
                    foreach (var c in data.Index.cells)
                        if (c.Distance(p) < 36f * 36f) occupied.Add(c.id);
                }
            }
            var focus = new[] { new TavdaWindow.Focus(actor.x, actor.z, pilot.IsDriving) };
            var previous = new List<string>();
            foreach (var id in loaded.Keys) if (id[0] == 'Q') previous.Add(id);
            var selected = window.Select(focus, previous, occupied);
            wanted.Clear();
            foreach (var cell in data.Index.cells)
                if (Array.IndexOf(selected, cell.id) >= 0) Want(cell.id, cell.data);

            if (wanted.Contains("Q02"))
            {
                foreach (var lot in data.Index.lots)
                {
                    string id = "K" + lot.feature;
                    if (Joined || FlatDistance(actor, lot.Point) < (loaded.ContainsKey(id) ? 315f : 218f) ||
                        FlatDistance(vehicle, lot.Point) < 46f) Want(id, lot.data);
                }
            }
            // Keep the previous window until its replacement has fully loaded.
            if (preparing.Count != 0 || !wanted.IsSubsetOf(loaded.Keys)) return;
            stale.Clear();
            foreach (var id in loaded.Keys) if (!wanted.Contains(id)) stale.Add(id);
            foreach (var id in stale)
            {
                loaded[id].Dispose();
                loaded.Remove(id);
                if (id == "Q01") RefreshSurfaces();
                Unloads++;
                Debug.Log("KV-TAVDA UNLOAD id=" + id);
            }
        }

        void Update()
        {
            if (!ready || Time.timeScale <= 0 || reloading == gameObject.scene.handle) return;
            try
            {
                if (Time.time >= lastQuery)
                {
                    lastQuery = Time.time + .20f;
                    if (Joined) GuardJoinedWorld();
                    else RecoverIfNeeded();
                    Evaluate(testFocus ?? pilot.PlayerPosition, testFocus ?? pilot.Car.transform.position);
                    focusDirty = false;
                }
                string done = null;
                foreach (var entry in preparing)
                {
                    if (entry.Value.IsCompleted || !wanted.Contains(entry.Key)) { done = entry.Key; break; }
                    if (Time.realtimeSinceStartup - started[entry.Key] > 30)
                        throw new IOException("Tavda read timed out " + entry.Key);
                }
                if (done == null) return;
                var task = preparing[done];
                preparing.Remove(done);
                started.Remove(done);
                if (wanted.Contains(done)) Install(done, task.GetAwaiter().GetResult());
            }
            catch (Exception e)
            {
                ready = false;
                Debug.LogError("KV-TAVDA STREAM FAIL " + e);
                if (Joined) { StreamingFailure(); return; }
                if (TavdaReplay.Requested) Application.Quit(3);
                else FallBack(gameObject.scene);
            }
        }

        internal string At(Vector3 p)
        {
            p = TavdaSpace.ToMap(p);
            foreach (var c in data.Index.cells)
                if ((!pairOnly || c.id == "Q01" || c.id == "Q02") && c.Contains(p)) return c.id;
            return null;
        }

        void RecoverIfNeeded()
        {
            Vector3 car = pilot.Car.transform.position;
            bool floorPresent = Ground(new Vector2(car.x, car.z), out Vector3 surface);
            if (!floorPresent || At(car) == null || car.y < surface.y - 2)
            {
                var vehicle = pilot.Car.GetComponent<Rigidbody>();
                vehicle.position = lastCar;
                vehicle.rotation = lastHeading;
                pilot.Car.transform.SetPositionAndRotation(lastCar, lastHeading);
                pilot.Car.ReturnToRoad();
                Recoveries++;
                Debug.LogWarning($"KV-TAVDA RECOVER car at={car:F3} to={lastCar:F3}");
            }
            else if (pilot.Car.Contacts == 4 && FlatDistance(car, lastCar) > 7f && pilot.Car.transform.up.y > .93f)
            {
                lastCar = surface + Vector3.up * .06f;
                lastHeading = pilot.Car.transform.rotation;
            }
            if (pilot.IsDriving) return;
            Vector3 feet = pilot.WalkerFeet;
            if (At(feet) == null || !Ground(new Vector2(feet.x, feet.z), out surface) || feet.y < surface.y - 2)
            {
                var walker = pilot.WalkingController;
                walker.enabled = false;
                walker.transform.position = lastFoot;
                walker.enabled = true;
                pilot.ResetWalkingMotion();
                Physics.SyncTransforms();
                Recoveries++;
                Debug.LogWarning($"KV-TAVDA RECOVER foot at={feet:F3} to={lastFoot:F3}");
            }
            else if (pilot.OnGround && FlatDistance(feet, lastFoot) > 4f && Mathf.Abs(feet.y - surface.y) < .3f)
                lastFoot = feet + Vector3.up * .035f;
        }

        // All three paths (B, menu, automatic rollback) use one pending replacement.
        public static bool Restart(Scene scene)
        {
            if ((scene.name != "CourtyardNiva" && scene.name != "Tavda") || !scene.isLoaded) return false;
            if (reloading == scene.handle) return true;
            reloading = scene.handle;
            try
            {
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(scene.path) &&
                    UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scene.path,
                        new LoadSceneParameters(LoadSceneMode.Single)) != null) return true;
#else
                if (scene.buildIndex >= 0 && SceneManager.LoadSceneAsync(scene.buildIndex, LoadSceneMode.Single) != null) return true;
#endif
            }
            catch (Exception e) { Debug.LogWarning("KV-TAVDA RELOAD " + e.Message); }
            reloading = null;
            return false;
        }

        void ShowFallback()
        {
            noticeUntil = Time.unscaledTime + 12f;
            Debug.LogWarning("KV-TAVDA FALLBACK courtyard until relaunch");
        }

        void OnGUI()
        {
            if (!Joined && noticeUntil > Time.unscaledTime && Event.current.type == EventType.Repaint)
                GUI.Box(new Rect((Screen.width - 430) * .5f, 24, 430, 45),
                    "Tavda data unavailable. Playing the courtyard.\nRestore the district files and relaunch.");
        }

        static void FallBack(Scene scene)
        {
            failed = true;
            if (Restart(scene)) return;
            Debug.LogError("KV-TAVDA Cannot restore the scene. Relaunch without -kvTavda.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(4);
#endif
        }

        void Drop()
        {
            ready = false;
            if (cars != null)
            {
                foreach (var car in cars)
                    if (car.vehicle && car.vehicle.TerrainWorld == this) car.vehicle.TerrainWorld = null;
            }
            else if (pilot && pilot.Car && pilot.Car.TerrainWorld == this) pilot.Car.TerrainWorld = null;
            if (surfaces) surfaces.BeginWalkFloor(null);
            foreach (var group in loaded.Values) group.Dispose();
            loaded.Clear();
            preparing.Clear();
            started.Clear();
            terrain?.Dispose();
            terrain = null;
            data?.Dispose();
            data = null;
        }

        void OnDestroy() => Drop();
    }
}
