using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kvartal.DemoRange
{
    // Generated on the local build machine. Only transform samples travel to the Player.
    internal sealed class LocalBowArt : ScriptableObject
    {
        internal const string Key = "Kvartal/LocalBow";
        internal const string Socket = "Root/BowBase/Arrow";
        public GameObject model;
        public Mesh arrow;
        public Material wood, arms, shaft;
        public string[] paths;
        public Motion[] takes;
        public float arrowY;
        internal static readonly Quaternion ArrowRotation = new(-.47820395f,-.52079076f,-.5223361f,.47672117f);
        internal const float ArrowScale = .75f;

        [Serializable]
        internal struct Joint
        {
            public Vector3 position, scale;
            public Quaternion rotation;

            internal Joint(Transform t)
            {
                position = t.localPosition;
                rotation = t.localRotation;
                scale = t.localScale;
            }

            internal static Joint Mix(Joint a, Joint b, float weight) => new Joint
            {
                position = Vector3.Lerp(a.position, b.position, weight),
                scale = Vector3.Lerp(a.scale, b.scale, weight),
                rotation = Quaternion.Slerp(a.rotation, b.rotation, weight)
            };

            internal void Apply(Transform t)
            {
                t.SetLocalPositionAndRotation(position, rotation);
                t.localScale = scale;
            }
        }

        [Serializable]
        internal struct Motion
        {
            public int frames;
            public Joint[] values;
        }

        internal bool Valid()
        {
            if (!model || !wood || !arms || !shaft || !arrow ||
                arrow.vertexCount == 0 || !(arrowY > .2f && arrowY < .4f) ||
                paths == null || paths.Length == 0 || takes == null ||
                takes.Length != (int)BowPlayback.Take.NoArrow + 1 || !model.transform.Find(Socket)) return false;
            foreach (var clip in takes)
                if (clip.frames < 2 || clip.values == null || clip.values.Length != paths.Length * clip.frames)
                    return false;
            foreach (var path in paths)
                if (string.IsNullOrEmpty(path) || !model.transform.Find(path)) return false;
            return SafeModel();
        }

        internal bool SafeModel()
        {
            if (!model || !model.transform.Find(Socket)) return false;
            int parts = 0;
            foreach (var component in model.GetComponentsInChildren<Component>(true))
            {
                if (component is Transform || component is Animator animator && !animator.runtimeAnimatorController)
                    continue;
                if (!(component is SkinnedMeshRenderer skin) || !skin.sharedMesh) return false;
                int bit = skin.name switch
                {
                    "ArrowProxy" => 1, "WoodenBow" => 2, "LeftArm" => 4, "RightArm" => 8, _ => 0
                };
                if (bit == 0 || (parts & bit) != 0) return false;
                parts |= bit;
            }
            return parts == 15;
        }
    }

    internal sealed class LocalBowView
    {
        readonly LocalBowArt art;
        readonly BowPlayback state = new();
        readonly Transform frame, pivot;
        readonly Transform[] joints;
        readonly LocalBowArt.Joint[] from;
        readonly Renderer arrow;

        internal LocalBowView(Transform frame, LocalBowArt art)
        {
            this.art = art;
            this.frame = frame;
            pivot = new GameObject("Survival bow").transform;
            pivot.SetParent(frame, false);
            pivot.gameObject.SetActive(false);
            var model = Object.Instantiate(art.model, pivot, false);
            foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.enabled = skin.name != "ArrowProxy";
                if (!skin.enabled) continue;
                skin.updateWhenOffscreen = true;
                Finish(skin, skin.name == "WoodenBow" ? art.wood : art.arms);
            }

            joints = new Transform[art.paths.Length];
            from = new LocalBowArt.Joint[joints.Length];
            for (int i = 0; i < joints.Length; i++) joints[i] = model.transform.Find(art.paths[i]);
            var held = new GameObject("Held wooden arrow");
            held.transform.SetParent(model.transform.Find(LocalBowArt.Socket), false);
            held.transform.SetLocalPositionAndRotation(Vector3.up * art.arrowY, LocalBowArt.ArrowRotation);
            held.transform.localScale = Vector3.one * LocalBowArt.ArrowScale;
            held.AddComponent<MeshFilter>().sharedMesh = art.arrow;
            arrow = held.AddComponent<MeshRenderer>();
            Finish(arrow, art.shaft);
            model.SetActive(true);
        }

        static void Finish(Renderer renderer, Material surface)
        {
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Present(float fov, bool aiming, float draw, bool loaded, bool fired, float dt)
        {
            state.Step(aiming, draw, loaded, fired, dt);
            var motion = art.takes[(int)state.Pose];
            float sample = state.Phase * (motion.frames - 1);
            int first = (int)sample, last = Math.Min(first + 1, motion.frames - 1);
            for (int i = 0; i < joints.Length; i++)
            {
                var bone = joints[i];
                if (state.Capture) from[i] = new LocalBowArt.Joint(bone);
                var pose = LocalBowArt.Joint.Mix(motion.values[first * joints.Length + i],
                    motion.values[last * joints.Length + i], sample - first);
                if (state.Blend < 1) pose = LocalBowArt.Joint.Mix(from[i], pose, state.Blend);
                pose.Apply(bone);
            }
            arrow.enabled = state.Shaft;
            // The FBX is in metres. Apply the camera offset before the single-camera FOV correction.
            float xy = .5f * Mathf.Tan(fov * Mathf.Deg2Rad * .5f) / Mathf.Tan(26.5f * Mathf.Deg2Rad);
            frame.localScale = new Vector3(xy, xy, .5f);
            pivot.localPosition = new Vector3(0, -1.6000476f + .026f * state.Aim, .35008422f);
            if (!pivot.gameObject.activeSelf) pivot.gameObject.SetActive(true);
        }

        internal void Hide()
        {
            state.Reset();
            if (pivot && pivot.gameObject.activeSelf) pivot.gameObject.SetActive(false);
        }
    }
}
