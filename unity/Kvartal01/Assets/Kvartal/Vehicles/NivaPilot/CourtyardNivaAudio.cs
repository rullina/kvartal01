using Kvartal.DemoAudio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Vehicles.Pilot
{
    // Scene-local observer: no input, drive state writes, new listener, or global sound-service replacement.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class CourtyardNivaAudio : MonoBehaviour
    {
        internal const string SceneName = "CourtyardNiva";
        NivaPilot pilot;
        DemoAudioRig rig;
        PhysicsScene physics;
        AudioListener listener;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            // Handles entering Play Mode twice with domain reload disabled.
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FirstScene()
        {
            // Also handles a scene already open on entering Play Mode.
            for (int i = 0; i < SceneManager.sceneCount; ++i) Bind(SceneManager.GetSceneAt(i));
        }

        static void SceneLoaded(Scene scene, LoadSceneMode _) => Bind(scene);

        internal static CourtyardNivaAudio Bind(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || (scene.name != SceneName && scene.name != "Tavda")) return null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var p in root.GetComponentsInChildren<NivaPilot>(false))
            {
                if (!p.Courtyard || !p.AudioWalker || !p.Car || !p.View ||
                    !p.View.TryGetComponent<AudioListener>(out var ear)) continue;
                if (p.TryGetComponent<CourtyardNivaAudio>(out var old)) return old;

                var profile = DemoAudioProfile.LoadCourtyard();
                if (!profile)
                {
                    Debug.LogWarning("05-E: CourtyardPreview profile missing. Courtyard audio disabled.", p);
                    return null;
                }

                var bridge = p.gameObject.AddComponent<CourtyardNivaAudio>();
                bridge.pilot = p; bridge.physics = scene.GetPhysicsScene(); bridge.listener = ear;
                bridge.rig = DemoAudioRig.Install(p.gameObject, profile);
                return bridge;
            }
            return null;
        }


        void OnDisable() { if (rig) rig.enabled = false; }

        void LateUpdate()
        {
            if (!rig) return;
            bool canObserve = pilot && pilot.isActiveAndEnabled && listener && listener.isActiveAndEnabled;
            if (!canObserve) { rig.enabled = false; return; }
            if (!rig.enabled) rig.enabled = true;
            Sample(pilot.AudioWalker, pilot.Car, pilot.Seated, pilot.CabinView);
        }

        void Sample(CharacterController walker, NivaPilotCar car, bool seated, bool cabin)
        {
            if (walker)
            {
                bool grounded = !seated && walker.enabled && (walker.isGrounded || pilot && pilot.OnGround);
                var feet = walker.transform.position;
                var footing = grounded ? Below(feet + .12f * Vector3.up, .46f, footstep: true) : Footing.Hard;
                rig.SampleWalker(feet, grounded, seated, footing);
            }
            else rig.SampleWalker(default, false, seated, Footing.Hard);

            bool driver = seated && car && car.AudioDriveReady;
            if (!driver)
            {
                rig.SampleVehicle(default, false, 0f, 0, 0f, false, false, RoadBed.Paved);
                return;
            }

            Vector3 axle = car.transform.position;
            bool contact = car.Contacts > 0;
            bool loose = contact && Below(axle + .7f * Vector3.up, 1.8f) != Footing.Hard;
            // The procedural patrol shares this pilot but keeps its own speed/gear mix.
            float? engineRpm = car.DriveSettings == null ? car.AudioRpm : (float?)null;
            rig.SampleVehicle(axle, true, car.Speed, car.Gear, car.AudioBrake,
                contact, cabin, loose ? RoadBed.Loose : RoadBed.Paved, engineRpm);
        }

        Footing Below(Vector3 origin, float reach, bool footstep = false)
        {
            if (!physics.Raycast(origin, Vector3.down, out var hit, reach, NivaPilotCar.RoadMask,
                    QueryTriggerInteraction.Ignore)) return Footing.Hard;
            // Optional material hint for neutral replacement ground; stock CourtyardNiva's walkable ground is asphalt.
            var surface = hit.collider.GetComponent<CourtyardAudioSurface>();
            if (!surface) return Footing.Hard;
            return footstep ? surface.ResolveFootstep(hit.collider, hit.point) : surface.footing;
        }
    }
}
