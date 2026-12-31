using UnityEngine;

namespace Kvartal.Game.PredatorArt
{
    // D27 owns the clock, world-space root and encounter lifetime.
#if UNITY_EDITOR
    // EditMode previews also own a generated skin and a reference to the shared coat.
    [ExecuteAlways]
#endif
    [DisallowMultipleComponent]
    public sealed class PredatorVisual : MonoBehaviour
    {
        public Transform Body => bones[0];
        public Transform Chest => bones[1];
        public Transform Hips => bones[2];
        public Transform Head => bones[3];
        public Transform Jaw { get; private set; }

        static Material coat;
        static int users;
        ShepherdPresentation shepherd;
        public bool UsesShepherd => shepherd != null;
        internal void Bark() => shepherd?.Bark();
        internal void Suspend() => shepherd?.Suspend();
        Mesh skin;
        CanineRig rig;
        Transform[] bones;
        float phase, breath, threat, attack, collapse, stride, walk;

        public static PredatorVisual Create(Transform root, bool wolf) => Create(root, wolf, true);

        public static PredatorVisual Create(Transform root, bool wolf, bool localArt)
        {
            var holder = new GameObject(wolf ? "Adult wolf" : "Adult dog");
            holder.transform.SetParent(root, false);
            var art = holder.AddComponent<PredatorVisual>();
            art.Build(wolf, localArt);
            return art;
        }

        void Build(bool wolf, bool localArt)
        {
            rig = new CanineRig(wolf);
            bones = new Transform[rig.Joints.Length];
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var joint = rig.Joints[i];
                Transform t = bones[i] = new GameObject(joint.Name).transform;
                t.SetParent(i == 0 ? transform : bones[joint.Parent], false);
                t.localPosition = rig.Offset(i);
                bind[i] = Matrix4x4.Translate(-joint.BindPoint);
            }
            Jaw = new GameObject("Bite").transform;
            Jaw.SetParent(bones[4], false);
            Jaw.localPosition = rig.Point(0,.72f,.78f) - rig.Joints[4].BindPoint;
            if (!wolf && localArt) shepherd = ShepherdPresentation.Attach(transform);
            if (shepherd != null)
            {
                ResetPose();
                return;
            }
            if (!coat)
            {
                Shader shader = Resources.Load<Shader>("K01CanineCoat");
                if (!shader || (!shader.isSupported && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null))
                    throw new System.InvalidOperationException("Missing or unsupported K01CanineCoat shader");
                coat = new Material(shader) { name = "Canine coat" };
            }
            users++;
            skin = new CanineSkin(rig).Build(bind);
            var renderer = gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.bones = bones;
            renderer.rootBone = transform;
            renderer.sharedMesh = skin;
            renderer.sharedMaterial = coat;
            renderer.quality = SkinQuality.Bone2;
            renderer.localBounds = new Bounds(new Vector3(0,.54f,0), new Vector3(1.9f,1.55f,2.6f));
            ResetPose();
        }

        public void ResetPose()
        {
            phase = breath = threat = attack = collapse = stride = walk = 0;
            Apply(0,0);
            shepherd?.Reset();
        }

        public void Pose(float speed, bool warning, bool lunge, float hit, bool down, float dt)
        {
            if (!(dt > 0)) return;
            dt = Mathf.Min(.1f,dt);
            shepherd?.Pose(speed, warning, lunge, hit, down, dt);
            if (down && collapse >= 1) return;
            float pace = Mathf.Clamp(speed / rig.Length,0,9);
            float run = Mathf.InverseLerp(1.6f,5,pace);
            walk = Mathf.MoveTowards(walk, Mathf.InverseLerp(1.65f,.68f,pace),dt*4);
            stride = Mathf.MoveTowards(stride, Mathf.Clamp01(pace / .56f),dt * 9);
            if (stride > 0) phase = Mathf.Repeat(phase + dt * Mathf.Min(4.6f,Mathf.Max(.67f,pace / Mathf.Lerp(.84f,1.92f,run))),1);
            breath = Mathf.Repeat(breath + dt * (warning ? 6 : 3), 2*Mathf.PI);
            threat = Mathf.MoveTowards(threat, warning ? 1 : 0,dt*7);
            attack = Mathf.MoveTowards(attack, lunge ? 1 : 0,dt*(lunge ? 12 : 8));
            collapse = Mathf.MoveTowards(collapse, down ? 1 : 0,dt*2.4f);
            Apply(run, Mathf.Clamp01(hit));
        }

        void Apply(float run, float hit)
        {
            float fall = Mathf.SmoothStep(0,1,collapse);
            float live = 1 - fall;
            float move = stride * live, bite = attack * live, warn = threat * (1-attack) * live;
            float pant = Mathf.Sin(breath) * live;
            float bob = Mathf.Sin(phase*4*Mathf.PI) * move;
            float dy = .006f*pant + .017f*bob - .06f*warn + .04f*bite - .064f*hit*live;
            float dz = .072f*bite - .045f*hit*live;
            float roll = 89*fall;
            float y = (.59f+dy)*rig.Height*Mathf.Cos(roll*Mathf.Deg2Rad)
                      + .169f*Mathf.Sin(roll*Mathf.Deg2Rad);
            Body.localPosition = new Vector3(-.12f*fall,y,dz*rig.Length);
            Body.localRotation = Quaternion.Euler(0,0,roll + 5*hit*live);
            Chest.localRotation = Quaternion.Euler(5*warn-4*bite,0,2*bob);
            Hips.localRotation = Quaternion.Euler(0,Mathf.Sin(phase*2*Mathf.PI)*move*4,0);
            Head.localPosition = rig.Offset(3) + new Vector3(-.021f*fall,
                rig.Height*(-.092f*warn-.036f*bite-.105f*fall+.009f*pant),
                rig.Length*(.048f*bite+.025f*warn-.045f*hit*live));
            Head.localRotation = Quaternion.Euler(8*warn-9*bite-19*hit*live+14*fall-2*bob,
                4*pant*(1-move)-17*hit*live, -11*fall+6*hit*live);
            float snarl = rig.Wolf ? 15 : 19+8*pant;
            bones[4].localRotation = Quaternion.Euler(2+snarl*warn+31*bite+5*fall,0,0);
            for (int i=0;i<2;i++)
                bones[5+i].localRotation = Quaternion.Euler(-27*warn-40*bite-43*fall,
                    (i==0 ? -1 : 1)*pant*9, (i==0 ? 1 : -1)*(8*warn+23*fall));
            float wag = Mathf.Sin(2*breath) * live * (rig.Wolf ? 6 : 23);
            bones[7].localRotation = Quaternion.Euler(22*warn+14*bite+6*bob-12*fall,wag,0);
            bones[8].localRotation = Quaternion.Euler(7*pant-10*fall,wag*.65f,0);
            for (int i=0;i<4;i++)
                rig.Leg(bones, i, phase, move, run, dy, dz, bite, fall, 5*hit*live, walk);
        }

        void OnDestroy()
        {
            if (!skin) return;
            Release(skin);
            if (--users == 0)
            {
                Release(coat);
                coat = null;
            }
        }

        static void Release(Object asset)
        {
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }
    }
}
