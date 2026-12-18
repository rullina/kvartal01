using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.VisualDemo
{
    // Временная физика только в режиме прогулки: существующие рендереры и настройки сцены не меняются.
    internal sealed class CourtyardWalk
    {
        const float EyeHeight = 1.62f;
        const float WalkSpeed = 3.2f;
        static readonly Vector3 Spawn = new Vector3(-4f, .03f, -3.25f);

        readonly Transform view;
        readonly GameObject root;
        readonly CharacterController player;
        readonly CourtyardFootsteps footsteps;
        float yaw, pitch, fallSpeed;

        internal Vector3 Feet => player.transform.position;
        internal bool Grounded => player.isGrounded;
        internal bool FootstepsReady => footsteps?.Ready ?? false;
        internal bool FootstepsPlaying => footsteps?.Playing ?? false;
        internal int FootstepCount => footsteps?.Count ?? 0;
        internal string FootstepClip => footsteps?.LastClip;

        internal CourtyardWalk(Transform view, Scene scene, bool playFootsteps = true)
        {
            this.view = view;
            root = new GameObject("Courtyard Walk");
            SceneManager.MoveGameObjectToScene(root, scene);
            var body = new GameObject("Walker");
            body.transform.SetParent(root.transform, false);
            player = body.AddComponent<CharacterController>();
            player.height = 1.8f;
            player.radius = .30f;
            player.center = new Vector3(0f, .90f, 0f);
            player.stepOffset = .27f;
            player.skinWidth = .035f;
            player.minMoveDistance = 0f;
            if (playFootsteps) footsteps = new CourtyardFootsteps(body);

            // Paving: ±14 м по X, −7..1 по Z, верх пола Y=0.
            Box("Paving floor", new Vector3(0f, -.10f, -3f), new Vector3(28f, .20f, 8f));
            // Base начинается на Z=.745; простая плоскость фасада без пропуска в оконные ниши.
            Box("Facade", new Vector3(0f, 1.50f, .945f), new Vector3(10f, 3f, .40f));
            Box("Bench L", new Vector3(-.60f, .445f, 0f), new Vector3(1.165f, .89f, .50f));
            Box("Bench R", new Vector3(.60f, .445f, 0f), new Vector3(1.165f, .89f, .50f));
            // Границы короткого демомаршрута внутри покрытия; это не новые стены для A/B.
            Box("Walk limit – left", new Vector3(-4.60f, 1.50f, -2.80f), new Vector3(.20f, 3f, 7.20f));
            Box("Walk limit – right", new Vector3(4.60f, 1.50f, -2.80f), new Vector3(.20f, 3f, 7.20f));
            Box("Walk limit – back", new Vector3(0f, 1.50f, -6.30f), new Vector3(9.40f, 3f, .20f));
        }

        void Box(string name, Vector3 center, Vector3 size)
        {
            var block = new GameObject(name);
            block.transform.SetParent(root.transform, false);
            var shape = block.AddComponent<BoxCollider>();
            shape.center = center;
            shape.size = size;
        }

        internal void AddProp(MeshFilter source)
        {
            if (!source || !source.sharedMesh) return;
            var block = new GameObject(source.name + " collider");
            block.transform.SetParent(root.transform, false);
            block.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            block.transform.localScale = source.transform.lossyScale;
            block.AddComponent<MeshCollider>().sharedMesh = source.sharedMesh;
        }

        internal void Begin()
        {
            root.SetActive(true);
            Reset();
            Physics.SyncTransforms();
            footsteps?.Begin();
        }

        internal void End()
        {
            footsteps?.End();
            if (root) root.SetActive(false);
        }

        internal void Dispose()
        {
            if (!root) return;
            End();
            Object.Destroy(root);
        }

        internal void Reset()
        {
            footsteps?.Reset();
            player.enabled = false;
            player.transform.position = Spawn;
            player.enabled = true;
            yaw = fallSpeed = 0f;
            pitch = 8f;
            UpdateView();
        }

        internal void Step(Vector2 move, Vector2 look, float dt)
        {
            yaw = Mathf.Repeat(yaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            dt = Mathf.Clamp(dt, 0f, .05f);
            Vector2 step = Vector2.ClampMagnitude(move, 1f);
            Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * new Vector3(step.x, 0f, step.y);
            bool wasGrounded = player.isGrounded;
            Vector3 start = Feet;
            fallSpeed = wasGrounded ? -2f : Mathf.Max(fallSpeed + Physics.gravity.y * dt, -20f);
            player.Move((direction * WalkSpeed + Vector3.up * fallSpeed) * dt);
            if (footsteps != null)
                footsteps.Advance(Feet - start, wasGrounded && player.isGrounded, move.sqrMagnitude > 0f);
            UpdateView();
        }

        void UpdateView() => view.SetPositionAndRotation(Feet + Vector3.up * EyeHeight,
            Quaternion.Euler(pitch, yaw, 0f));
    }
}
