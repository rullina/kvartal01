using UnityEngine;

namespace Kvartal.Game.PredatorArt
{
    // The imported skeleton is presentation only. The encounter retains its own combat anchors.
    public sealed class ShepherdPresentation
    {
        public const string Key = "LocalShepherd/Shepherd";
        public enum Motion { Idle, Walk, Run, Bark, Bite, Hit, Death }

        readonly Animator animator;
        readonly Transform root;
        readonly Transform[] bones;
        readonly Quaternion[] reference;
        readonly bool trace;
        static readonly int[] States = StateIds();
        Motion motion;
        float bark, bite, flinch, previousHit;
        int reported;
        Vector3 start;

        static int[] StateIds()
        {
            var ids = new int[(int)Motion.Death + 1];
            for (int i = 0; i < ids.Length; i++)
                ids[i] = Animator.StringToHash("Base Layer." + (Motion)i);
            return ids;
        }

        internal static ShepherdPresentation Attach(Transform parent)
        {
            var prefab = Resources.Load<GameObject>(Key);
            if (!prefab) return null;
            var model = Object.Instantiate(prefab, parent, false);
            var animator = model.GetComponentInChildren<Animator>();
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!animator || !animator.avatar || !animator.avatar.isValid ||
                !animator.runtimeAnimatorController || !skin || !skin.sharedMesh)
                throw new System.InvalidOperationException("Invalid local Shepherd. Rebuild staged art.");
            return new ShepherdPresentation(parent, animator, skin);
        }

        ShepherdPresentation(Transform parent, Animator animator, SkinnedMeshRenderer skin)
        {
            root = parent;
            this.animator = animator;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.keepAnimatorStateOnDisable = true;
            trace = System.Environment.GetEnvironmentVariable("KV_SHEPHERD_TRACE") == "1";
            if (trace)
            {
                bones = skin.bones;
                reference = new Quaternion[bones.Length];
            }
            Debug.Log($"KV-SHEPHERD LIVE mesh={skin.sharedMesh.name} vertices={skin.sharedMesh.vertexCount} " +
                $"avatar={animator.avatar.name} controller={animator.runtimeAnimatorController.name}");
        }

        internal void Reset()
        {
            bark = bite = flinch = previousHit = 0;
            motion = Motion.Idle;
            reported = 0;
            animator.speed = 0;
            pendingReset = !animator.isActiveAndEnabled;
            if (!pendingReset)
            {
                animator.Rebind();
                animator.Play(States[0], 0, 0);
                animator.Update(0);
            }
        }

        bool pendingReset;
        internal void Bark()
        {
            bark = .65f;
            if (!trace) return;
            var voice = root.parent.GetComponent<AudioSource>();
            if (voice && voice.clip)
                Debug.Log($"KV-SHEPHERD BARK clip={voice.clip.name} playing={voice.isPlaying}");
        }
        internal void Suspend()
        {
            if (animator) animator.speed = 0;
        }

        public static Motion Choose(float speed, bool bark, bool bite, bool hit, bool down)
        {
            if (down) return Motion.Death;
            if (bite) return Motion.Bite;
            if (hit) return Motion.Hit;
            if (speed > 2.2f) return Motion.Run;
            if (speed > .08f) return Motion.Walk;
            return bark ? Motion.Bark : Motion.Idle;
        }

        internal void Pose(float speed, bool warning, bool lunge, float hit, bool down, float dt)
        {
            if (!animator.isActiveAndEnabled) return;
            if (pendingReset) { pendingReset = false; Reset(); }
            if (hit > previousHit + .05f) flinch = .27f;
            previousHit = hit;
            if (lunge && motion != Motion.Bite) bite = .38f;
            var next = Choose(speed, warning || bark > 0, lunge || bite > 0, flinch > 0, down);
            bark -= dt;
            bite -= dt;
            flinch -= dt;

            if (next != motion)
            {
                motion = next;
                animator.CrossFadeInFixedTime(States[(int)next], next == Motion.Bite ? .035f : .075f, 0, 0);
                if (trace)
                {
                    start = root.position;
                    for (int i = 0; i < bones.Length; ++i)
                        if (bones[i]) reference[i] = bones[i].localRotation;
                }
            }
            animator.speed = motion == Motion.Run ? Mathf.Clamp(speed / 4.6f, .65f, 1.5f) :
                motion == Motion.Walk ? Mathf.Clamp(speed / 1.45f, .55f, 1.5f) : 1;
            if (trace) Probe();
        }

        // Log the evaluated state and local bone motion, independently of root travel.
        void Probe()
        {
            int bit = 1 << (int)motion;
            if ((reported & bit) != 0 || motion == Motion.Idle) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != States[(int)motion] || state.normalizedTime <= .035f) return;
            float degrees = 0;
            for (int i = 0; i < bones.Length; ++i)
                if (bones[i]) degrees = Mathf.Max(degrees, Quaternion.Angle(reference[i], bones[i].localRotation));
            float distance = Vector3.Distance(start, root.position);
            if (degrees < 1 || ((motion == Motion.Walk || motion == Motion.Run) && distance < .15f)) return;
            reported |= bit;
            Debug.Log($"KV-SHEPHERD POSE state={motion} normalized={state.normalizedTime:F3} " +
                $"boneDegrees={degrees:F2} travel={distance:F3}");
        }
    }
}
