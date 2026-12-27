using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using UnityEngine;
using UnityEngine.Rendering;
using Mathf = UnityEngine.Mathf;

namespace Kvartal.School.Site
{
    /// <summary>
    /// Courtyard and school destruction in the game. Builds every marked <see cref="SiteWall"/>,
    /// <see cref="SiteWindow"/>, <see cref="SiteProp"/> and <see cref="SiteFuel"/> in its scene.
    /// Explosions go through <see cref="Explode"/>.
    /// </summary>
    [DefaultExecutionOrder(-200)] // Walls must have colliders before the school navmesh bake.
    public sealed class DestructionSite : MonoBehaviour
    {
        /// <summary>Most loose wall and wood pieces at once.</summary>
        public const int DebrisLimit = 90;

        public Material flame, smoke, chip, brickDebris, woodDebris;

        public UnityDebrisManager Debris { get; private set; }
        public SiteEffects Effects { get; private set; }
        public SiteFire Fire { get; private set; }
        public int Explosions { get; private set; }

        readonly List<SiteWall> walls = new List<SiteWall>();
        readonly List<SiteWindow> windows = new List<SiteWindow>();
        readonly List<SiteProp> props = new List<SiteProp>();
        UnitySchoolDestructionCoordinator coordinator;
        Mesh cube;
        D2HealthReceiver player;

        public IReadOnlyList<SiteWall> Walls => walls;
        public IReadOnlyList<SiteWindow> Windows => windows;
        public IReadOnlyList<SiteProp> Props => props;

        void Awake() => Build();

        public void Build()
        {
            if (Effects) return;
            Effects = gameObject.AddComponent<SiteEffects>();
            Effects.Build(flame, smoke, chip);
            Debris = gameObject.AddComponent<UnityDebrisManager>();
            Debris.Limit = DebrisLimit;
            Debris.Effects = Effects;
            Debris.Spawned += Dress;
            coordinator = gameObject.AddComponent<UnitySchoolDestructionCoordinator>();
            coordinator.DebrisManager = Debris;
            coordinator.Effects = Effects;
            Fire = gameObject.AddComponent<SiteFire>();

            foreach (var wall in InScene<SiteWall>())
            {
                wall.Build(this);
                walls.Add(wall);
                coordinator.RegisterWall(wall.Body);
            }
            foreach (var window in InScene<SiteWindow>())
            {
                window.Build(this);
                windows.Add(window);
                coordinator.RegisterWindow(window.Glass);
            }
            foreach (var prop in InScene<SiteProp>())
            {
                prop.Build(this);
                props.Add(prop);
                coordinator.RegisterProp(new UnitySchoolPropBinding(new PropRef(), prop.Body));
            }
            Fire.Build(this, InScene<SiteFuel>());
            Debug.Log($"KV-SITE BUILD walls={walls.Count} windows={windows.Count} props={props.Count} fuel={Fire.CellCount}");
        }

        List<T> InScene<T>() where T : Component
        {
            var found = new List<T>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                found.AddRange(root.GetComponentsInChildren<T>());
            return found;
        }

        /// <summary>Blast at a Unity point: walls, glass, props, fire, nearby cylinders and the player.</summary>
        public void Explode(Vector3 at, float power)
        {
            Explosions++;
            // Crates and cans can be splintered already. Kicks only reach bodies that still exist.
            coordinator.ApplyBlast(at, power);
            Effects.Explosion(at, power);
            Fire.Blast(at, power);
            foreach (var prop in props) prop.Shocked(at, power);
            var health = PlayerHealthNear(out var feet);
            if (health != null && feet != null && !Physics.Linecast(at, feet.position + Vector3.up,
                    1 << DestructionAxes.WorldLayer, QueryTriggerInteraction.Ignore))
                health.ApplyBlast(UnityAxes.ToCore(at), power);
            GameEvents.Publish(new ShotFired(UnityAxes.ToCore(at)));
        }

        /// <summary>The player's shared health and feet, or null while driving or before the game binds them.</summary>
        internal PlayerHealth PlayerHealthNear(out Transform feet)
        {
            feet = null;
            if (!Application.isPlaying) return null;
            if (!player) player = FindFirstObjectByType<D2HealthReceiver>();
            if (!player || !player.TryGetComponent<Collider>(out var body) || !body.enabled) return null;
            feet = player.transform.parent ? player.transform.parent : player.transform;
            return player.Health;
        }

        internal void Scorch(Vector3 point, float loss)
        {
            foreach (var wall in walls) wall.Scorch(point, loss);
        }

        void Dress(GameObject piece)
        {
            if (!cube)
            {
                var source = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = source.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Destroy(source); else DestroyImmediate(source);
            }
            var material = piece.name.StartsWith("School") ? brickDebris : woodDebris;
            foreach (var box in piece.GetComponents<BoxCollider>())
            {
                var visual = new GameObject("Piece mesh");
                visual.transform.SetParent(piece.transform, false);
                visual.transform.localPosition = box.center;
                visual.transform.localScale = box.size;
                visual.AddComponent<MeshFilter>().sharedMesh = cube;
                var renderer = visual.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
