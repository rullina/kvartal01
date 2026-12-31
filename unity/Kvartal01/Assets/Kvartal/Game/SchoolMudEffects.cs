#if KVARTAL_ONE_MAP
using System.Collections.Generic;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kvartal.Game
{
    // Contact inputs come from the vehicle solver and the grounded footstep sampler.
    // One dynamic mesh for all particles. No colliders, global RNG or wall clock.
    internal sealed class SchoolMudEffects
    {
        const int Limit = 192, MaxWalkers = 12;
        const uint Seed = 0xe41cb127u;
        struct Drop
        {
            public Vector3 p, v;
            public float floor, radius;
        }
        sealed class Dirt
        {
            internal Transform owner, left, right;
            internal Vector4 tyre=Vector4.zero, body=Vector4.zero;
            internal readonly float[] credit = new float[4];
            internal readonly List<Film> films = new();
        }

        readonly Transform root;
        readonly NivaPilotCar[] cars;
        readonly Dirt[] vehicles;
        readonly List<Dirt> boots = new();
        readonly Drop[] drops = new Drop[Limit];
        readonly Vector3[] points = new Vector3[Limit * 6];
        readonly Vector3[] normals = new Vector3[Limit * 6];
        readonly int[] indices = new int[Limit * 24];
        readonly Material mud, film;
        readonly Mesh mesh;
        readonly MeshRenderer spray;
        uint state = Seed;
        int oldest;
        internal int ActiveClods { get; private set; }
        internal int Sprays { get; private set; }
        internal float PeakDirt { get; private set; }

        internal SchoolMudEffects(Transform root, NivaPilotCar[] cars)
        {
            this.root = root;
            this.cars = cars;
            vehicles = new Dirt[cars.Length];
            var shader = Resources.Load<Shader>("K01Deposits");
            if (shader && shader.isSupported) film = new Material(shader);
            else Debug.LogWarning("KV-MUD missing or unsupported K01Deposits shader");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit || !lit.isSupported) return;
            mud = new Material(lit);
            mud.SetColor("_BaseColor", new Color(.295f,.205f,.125f));
            mud.SetFloat("_Smoothness", .62f);
            mesh = new Mesh { name = "Soil droplets" };
            mesh.MarkDynamic();
            int[] octa = { 0,2,4, 0,4,3, 0,3,5, 0,5,2, 1,4,2, 1,3,4, 1,5,3, 1,2,5 };
            for (int i=0; i<indices.Length; i++) indices[i] = (i/24)*6 + octa[i%24];
            var go = new GameObject("Wet soil spray");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            spray = go.AddComponent<MeshRenderer>();
            spray.shadowCastingMode = ShadowCastingMode.Off;
            spray.sharedMaterial = mud;
            spray.enabled = false;
        }

        internal void Wheel(int car, int index, Vector3 point, Vector3 forward,
            float speed, float slip, float wet, float dt)
        {
            float move = Mathf.Abs(speed), spin = Mathf.Abs(slip);
            if (dt<=0 || wet<=0 || Mathf.Max(move,spin)<.075f || !cars[car]) return;
            var dirt = vehicles[car] ??= ForCar(cars[car]);
            float distance = Mathf.Clamp01(wet) * dt * Mathf.Min(18f, move + 1.55f*spin);
            dirt.tyre[index] = Deposit(dirt.tyre[index], .245f*distance);
            dirt.body[index] = Deposit(dirt.body[index], .093f*distance);
            dirt.credit[index] += Mathf.Min(56f*dt, 4.2f*distance);
            if (dirt.credit[index]<1) return;
            // A locked tyre pushes a bow wave. A driven tyre throws mud behind the tread.
            float tread = speed + slip;
            float sign = Mathf.Sign(Mathf.Abs(tread)>.1f ? -tread : speed);
            Vector3 side = Vector3.Cross(Vector3.up,forward).normalized;
            Vector3 back = Vector3.Cross(side,Vector3.up)*sign;
            side *= index<2 ? -1 : 1;
            float energy = Mathf.Clamp01((move + 1.35f*spin)*.078f);
            while (dirt.credit[index]>=1)
            {
                dirt.credit[index]--;
                Emit(point + side*(.04f+.07f*Random01()) + back*(.12f+.14f*Random01()),
                    back,side,energy,false);
            }
        }

        internal void Foot(Transform walker, Vector3 point, Vector3 direction,
            float speed, float wet, bool right)
        {
            if (speed<.075f || wet<=0) return;
            float energy = Mathf.Clamp01(speed*.24f);
            if (walker && film)
            {
                var dirt = ForWalker(walker);
                int i = right ? 1 : 0;
                if (dirt.films.Count!=0)
                    dirt.tyre[i] = Deposit(dirt.tyre[i], wet*(.31f+.18f*energy));
            }
            var side = Vector3.Cross(Vector3.up,direction).normalized;
            var back = Vector3.Cross(Vector3.up,side);
            side *= right ? 1 : -1;
            int count = Mathf.CeilToInt(Mathf.Clamp01(wet)*(2+4*energy));
            for (int i=0; i<count; i++) Emit(point,back,side,energy,true);
        }

        float Deposit(float current, float dose)
        {
            float next = 1f-(1f-current)*Mathf.Exp(-dose);
            PeakDirt = Mathf.Max(PeakDirt,next);
            return next;
        }

        float Random01()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8)*(1f/16777216f);
        }

        void Emit(Vector3 point, Vector3 back, Vector3 side, float energy, bool foot)
        {
            if (!spray || ActiveClods==Limit) return;
            float power = foot ? .35f+.36f*energy : .53f+1.95f*energy;
            float size = Random01();
            drops[ActiveClods++] = new Drop {
                p = point + Vector3.up*(foot ? .047f : .086f), floor = point.y,
                radius = (foot ? .006f : .011f)*(1+2.1f*size*size),
                v = power*(back*(.7f+1.26f*Random01())+side*(.84f*Random01()-.13f)
                    + Vector3.up*(.64f+.98f*Random01()))
            };
            Sprays++;
        }

        internal void Tick(float dt)
        {
            if (dt<=0) return;
            foreach (var dirt in vehicles) Present(dirt);
            foreach (var dirt in boots) Present(dirt);
            if (ActiveClods==0) return;
            var local = root.worldToLocalMatrix;
            for (int i=0; i<ActiveClods; )
            {
                ref var d = ref drops[i];
                d.p += d.v*dt + Vector3.down*(4.905f*dt*dt);
                d.v.y -= 9.81f*dt;
                if (d.p.y<=d.floor) { d = drops[--ActiveClods]; continue; }
                var p = local.MultiplyPoint3x4(d.p);
                var z = local.MultiplyVector(d.v).normalized;
                var x = Vector3.Cross(Vector3.up,z).normalized;
                if (x.sqrMagnitude<.5f) x=Vector3.right;
                float size = d.radius*Mathf.Clamp01((d.p.y-d.floor)*24f);
                Pair(i*6,p,x,size);
                Pair(i*6+2,p,Vector3.Cross(z,x),size*.81f);
                Pair(i*6+4,p,z,size*1.53f);
                i++;
            }
            spray.enabled = ActiveClods!=0;
            if (!spray.enabled) return;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices,0,ActiveClods*24,0);
        }

        void Pair(int k, Vector3 p, Vector3 axis, float radius)
        {
            points[k]=p+axis*radius;
            points[k+1]=p-axis*radius;
            normals[k]=axis;
            normals[k+1]=-axis;
        }

        // Only the new, disposable overlays have a property block. Reuse the live
        // damaged mesh and the original skeleton without writing to either.
        sealed class Film
        {
            internal Renderer source, copy;
            internal MeshFilter from, to;
            internal Transform anchor;
            internal int wheel;
            internal readonly MaterialPropertyBlock block = new();
        }

        Dirt ForCar(NivaPilotCar car)
        {
            var dirt = new Dirt { owner = car.transform };
            if (!film) return dirt;
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name=="Wet soil film") continue; // Pending Destroy after a reset.
                int wheel=-1;
                for (int i=0; i<4; i++)
                {
                    var pivot=car.WheelPivot(i);
                    if (pivot && r.transform.IsChildOf(pivot)) { wheel=i; break; }
                }
                if (wheel<0 && !(r.name is "Patrol" or "ShellFrame" or "DoorL" or "DoorR"
                    or "FrontBumper" or "RearBumper" or "Tailgate")) continue;
                if (!r.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
                var overlay = new GameObject("Wet soil film");
                overlay.transform.SetParent(r.transform,false);
                var child = overlay.AddComponent<MeshFilter>();
                child.sharedMesh = filter.sharedMesh;
                Add(dirt,new Film {
                    source=r, copy=overlay.AddComponent<MeshRenderer>(), from=filter, to=child,
                    wheel=wheel, anchor=wheel<0 ? car.transform : car.WheelPivot(wheel)
                },filter.sharedMesh.subMeshCount);
            }
            return dirt;
        }

        Dirt ForWalker(Transform walker)
        {
            foreach (var d in boots) if (d.owner==walker) return d;
            var dirt = new Dirt { owner=walker };
            if (boots.Count==MaxWalkers)
            {
                Release(boots[oldest]);
                boots[oldest]=dirt;
                oldest=(oldest+1)%MaxWalkers;
            }
            else boots.Add(dirt);
            var animator=walker.GetComponentInChildren<Animator>();
            if (animator && animator.avatar && animator.avatar.isValid && animator.isHuman)
            {
                dirt.left=animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                dirt.right=animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            foreach (var skin in walker.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.sharedMesh) continue;
                var bones=skin.bones;
                bool feet=false;
                foreach (var b in bones)
                {
                    if (!b) continue;
                    if (b.name is "Bip01 L Foot" or "LeftFoot" or "mixamorig:LeftFoot") dirt.left=b;
                    if (b.name is "Bip01 R Foot" or "RightFoot" or "mixamorig:RightFoot") dirt.right=b;
                    feet |= b==dirt.left || b==dirt.right;
                }
                if (!feet || !dirt.left || !dirt.right) continue;
                var overlay=new GameObject("Wet soles");
                overlay.transform.SetParent(root,false);
                var copy=overlay.AddComponent<SkinnedMeshRenderer>();
                copy.sharedMesh=skin.sharedMesh;
                copy.bones=bones;
                copy.rootBone=skin.rootBone;
                copy.localBounds=skin.localBounds;
                copy.quality=skin.quality;
                Add(dirt,new Film { source=skin, copy=copy, wheel=-2 },skin.sharedMesh.subMeshCount);
            }
            return dirt;
        }

        void Add(Dirt dirt, Film f, int count)
        {
            f.copy.enabled=false;
            f.copy.gameObject.layer=f.source.gameObject.layer;
            f.copy.shadowCastingMode=ShadowCastingMode.Off;
            var materials=new Material[count];
            for (int i=0; i<count; i++) materials[i]=film;
            f.copy.sharedMaterials=materials;
            dirt.films.Add(f);
        }

        // Imported pivots and skeletons may use centimetre scales.
        static Matrix4x4 Metres(Transform t) =>
            Matrix4x4.TRS(t.position,t.rotation,Vector3.one).inverse;

        static void Present(Dirt d)
        {
            if (d==null) return;
            foreach (var f in d.films)
            {
                if (!f.copy) continue;
                bool show=d.owner && f.source && f.source.enabled && !f.source.forceRenderingOff
                    && f.source.gameObject.activeInHierarchy;
                if (f.wheel==-2) show=show && d.left && d.right;
                else show=show && f.anchor && f.from && f.from.sharedMesh &&
                    (f.wheel<0 || d.tyre[f.wheel]>0);
                f.copy.enabled=show;
                if (!show) continue;
                var block=f.block;
                if (f.wheel==-2)
                {
                    var t=f.source.transform;
                    f.copy.transform.SetPositionAndRotation(t.position,t.rotation);
                    f.copy.transform.localScale=t.lossyScale;
                    block.SetMatrix("_Local",Metres(d.left));
                    block.SetMatrix("_Other",Metres(d.right));
                    block.SetVector("_Dose",d.tyre);
                }
                else
                {
                    if (f.to.sharedMesh!=f.from.sharedMesh) f.to.sharedMesh=f.from.sharedMesh;
                    block.SetMatrix("_Local",Metres(f.anchor));
                    block.SetVector("_Dose",f.wheel<0 ? d.body : Vector4.one*d.tyre[f.wheel]);
                }
                block.SetFloat("_Mode",f.wheel==-2 ? 2 : f.wheel<0 ? 1 : 0);
                f.copy.SetPropertyBlock(block);
            }
        }

        static void Release(Dirt dirt)
        {
            if (dirt==null) return;
            foreach (var f in dirt.films)
                if (f.copy) { f.copy.enabled=false; Object.Destroy(f.copy.gameObject); }
        }

        internal void Clear()
        {
            ActiveClods=Sprays=oldest=0;
            PeakDirt=0;
            state=Seed;
            if (spray) spray.enabled=false;
            foreach (var dirt in vehicles) Release(dirt);
            System.Array.Clear(vehicles,0,vehicles.Length);
            foreach (var dirt in boots) Release(dirt);
            boots.Clear();
        }

        internal void Dispose()
        {
            Clear();
            if (spray) Object.Destroy(spray.gameObject);
            if (mesh) Object.Destroy(mesh);
            if (mud) Object.Destroy(mud);
            if (film) Object.Destroy(film);
        }
    }
}
#endif
