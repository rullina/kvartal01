#if KVARTAL_ONE_MAP
using System;
using Kvartal.Vehicles.Pilot;
using Kvartal.Vehicles.Drive;
using UnityEngine;
using Mathf = UnityEngine.Mathf;
using NumVector = System.Numerics.Vector3;

namespace Kvartal.Game
{
    public sealed partial class KvartalGame
    {
        internal SchoolMud Mud { get; private set; }
    }

    // One terrain-conforming patch on the street behind the school parking bay.
    // The map collider stays authoritative. Tracks have no collider or separate scene.
    internal sealed partial class SchoolMud : MonoBehaviour
    {
        const int Size=1024;
        const float Extent=14f;
        static readonly int Mask=Shader.PropertyToID("_Stamp_Render_Texture_1");
        static readonly int Source=Shader.PropertyToID("_Tex2");
        static readonly int Print=Shader.PropertyToID("_Tex");
        readonly MudSoil soil=new();
        readonly float[] groundY=new float[MudSoil.Count], initialY=new float[MudSoil.Count];
        Vector3[] points, normals;
        Vector4[] tangents;
        SchoolMudEffects effects;
        float refresh;
        internal float Strength { get; private set; }=1;
        internal float DepthScale { get; private set; }=1;
        internal float PeakSink { get; private set; }
        internal float PeakSlip { get; private set; }
        internal int LeftSteps { get; private set; }
        internal int RightSteps { get; private set; }
        internal int Sprays => effects?.Sprays ?? 0;
        internal int Clods => effects?.ActiveClods ?? 0;
        internal float Dirt => effects?.PeakDirt ?? 0;
        internal int Deposits => soil.Deposits;
        internal float PeakRut => soil.Peak;
        internal float Rut(Vector3 world)
        {
            var p=Flat(world);
            return soil.Read(p.x,p.y);
        }
        internal void Tune(float strength,float depth)
        {
            Strength=Mathf.Clamp(strength,.25f,1);
            DepthScale=Mathf.Clamp(depth,.5f,1.4f);
            foreach(var car in cars)
                if(car)
                {
                    car.MudDepthScale=DepthScale;
                    if(Active) car.RecheckMud();
                }
        }
        readonly NivaPilotCar[] cars=new NivaPilotCar[2];
        readonly RenderTexture[] surface=new RenderTexture[2];
        int index;
        Texture2D tread,boot;
        Material skin,stamp;
        Mesh land;
        MeshRenderer layer;
        NivaPilot pilot;
        Vector3 center;
        Quaternion road,local;

        internal bool Active => layer && layer.enabled;
        internal int Tracks {get; private set;}
        internal int Steps {get; private set;}
        internal int ContactMask {get; private set;}
        internal int Clears {get; private set;}
        internal float PeakDepth {get; private set;}
        internal Vector3 At(float side,float along) => center+road*new Vector3(side,0,along);
        internal string Hint(Vector3 point, NivaPilotCar car)
        {
            if(!Active || !Near(point)) return null;
            if(Depth(Flat(point))>.03f)
                return car ? "Грязь   ·   Скользко" : "Грязь   ·   Следы обуви";
            if(!car) return "Грязь у стоянки";
            var delta=car.transform.InverseTransformPoint(center);
            return delta.z<0 && Mathf.Abs(delta.x)<2 ? "S   Назад в грязь" : null;
        }

        internal bool Near(Vector3 point) => (point-center).sqrMagnitude<22*22;
        internal RenderTexture Map => surface[index];

        internal static SchoolMud Install(KvartalGame game,TavdaWorld city,NivaPilotCar first,NivaPilotCar second)
        {
            var source=Resources.Load<Material>("K01Mud/Surface");
            if(!source) return null; // A clean project checkout has no licensed textures.
            var brush=Resources.Load<Material>("K01Mud/Stamp");
            var shoe=Resources.Load<Texture2D>("K01Mud/Boot");
            if(!source.shader || !source.shader.isSupported || !source.HasProperty(Mask) || !brush ||
                !brush.shader || !brush.shader.isSupported || !brush.HasProperty(Print) ||
                !(brush.GetTexture(Print) is Texture2D tirePrint) || !tirePrint || !shoe)
            {
                Debug.LogWarning("KV-MUD OFF incomplete or unsupported Living Mud URP resources");
                return null;
            }

            var go=new GameObject("Living Mud · Школа");
            var mud=go.AddComponent<SchoolMud>();
            mud.pilot=game.Range.Pilot;
            mud.cars[0]=first;
            mud.cars[1]=second;
            mud.road=Quaternion.Euler(0,first.transform.eulerAngles.y,0);
            mud.local=Quaternion.Inverse(mud.road);
            Vector3 pos=first.transform.position-mud.road*Vector3.forward*10.6f;
            mud.center=city.Street(pos.x,pos.z);
            go.transform.SetPositionAndRotation(mud.center,mud.road);
            mud.skin=new Material(source);
            mud.stamp=new Material(brush);
            mud.tread=tirePrint;
            mud.boot=shoe;
            // All four wheels can stamp during the same fixed step. Keep a separate
            // input and output target per draw instead of queuing mutable CRT updates.
            for(int i=0;i<2;i++)
            {
                mud.surface[i]=new RenderTexture(Size,Size,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
                {
                    name="Living Mud tracks "+i,wrapMode=TextureWrapMode.Clamp,
                    filterMode=FilterMode.Bilinear,useMipMap=false
                };
                if(!mud.surface[i].Create())
                {
                    Debug.LogWarning("KV-MUD OFF texture allocation failed");
                    Destroy(go);
                    return null;
                }
            }
            mud.Clear();
            mud.skin.SetVector("_Tiling",new Vector4(3.2f,3.2f,0,0));
            mud.skin.SetFloat("_Flip_UV",1f);
            mud.skin.SetFloat("_Stamp_Darken",.54f);
            mud.skin.SetFloat("_Smoothness",.74f);
            mud.skin.SetColor("_Tint",new Color(.65f,.588f,.508f,1));
            mud.skin.SetFloat("_Normal_Strength",.91f);
            mud.land=mud.Shape(city);
            go.AddComponent<MeshFilter>().sharedMesh=mud.land;
            mud.layer=go.AddComponent<MeshRenderer>();
            mud.layer.sharedMaterial=mud.skin;
            mud.layer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            mud.effects=new SchoolMudEffects(go.transform,mud.cars);
            mud.soil.Print=mud.MarkTread;
            mud.InstallWalking(game);
            mud.Bind(true);
            Debug.Log($"KV-MUD READY dms={source.shader.name} brush={brush.shader.name} pos={mud.center:F2} size={Size}");
            return mud;
        }

        void Bind(bool enabled)
        {
            foreach(var car in cars)
            {
                if(!car) continue;
                if(!enabled) car.ClearMud();
                car.MudAt=enabled ? Sample : null;
                car.RutAt=enabled ? SampleRut : null;
                car.MudDepthScale=enabled ? DepthScale : 1;
                car.OnMudStep=enabled ? Wheels : null;
            }
        }

        void Clear()
        {
            index=Tracks=Steps=ContactMask=LeftSteps=RightSteps=0;
            PeakDepth=PeakSink=PeakSlip=refresh=0;
            soil.Clear();
            if(land) RefreshSurface();
            ClearWalking();
            effects?.Clear();
            var old=RenderTexture.active;
            try
            {
                foreach(var rt in surface) {RenderTexture.active=rt;GL.Clear(false,true,Color.clear);}
            }
            finally {RenderTexture.active=old;}
            skin.SetTexture(Mask,Map);
            Clears++;
        }

        internal void Toggle()
        {
            bool enable=!Active;
            Bind(enable);
            layer.enabled=enable;
            if(!enable) Clear();
        }

        Vector2 Flat(Vector3 p)
        {
            Vector3 t=local*(p-center);
            return new Vector2(t.x,t.z);
        }

        // The same irregular shoreline drives the visible edge and tyre response.
        static float Depth(Vector2 p)
        {
            if(Mathf.Abs(p.x)>5f || Mathf.Abs(p.y)>6.98f) return 0;
            float x=(p.x-.23f*Mathf.Sin(p.y*1.31f))*.319f;
            float z=p.y*.185f;
            float radius=x*x+z*z;
            if(radius<.4f) return 1;
            if(radius>1.58f) return 0;
            // Leave dry grains between the wet clumps at the edge of the road.
            float rim=.52f*(Mathf.PerlinNoise(13.3f+p.x*.87f,18+p.y*.77f)-.5f)
                +.76f*(Mathf.PerlinNoise(9+p.x*.35f,8+p.y*.39f)-.5f)
                +.54f*(Mathf.PerlinNoise(8+p.x*3.74f,14+p.y*3.24f)-.5f);
            return Mathf.Clamp01((1-radius+rim*Mathf.InverseLerp(.43f,.92f,radius))*2.25f);
        }

        static Vector3 FromDrive(NumVector p) => new Vector3(p.X,p.Y,-p.Z);

        // Use the same survey as the overlay. Reject contact above the street,
        // even if the projection of a roof, bridge or actor lies inside the patch.
        float Wet(Vector3 world)
        {
            if(!Active || !Near(world)) return 0;
            var p=Flat(world);
            float cover=MudSoil.Sample(soil.Cover,p.x,p.y);
            if(cover<=0 || Mathf.Abs(world.y-center.y-MudSoil.Sample(groundY,p.x,p.y))>.22f) return 0;
            return Strength*cover;
        }

        double Sample(NumVector point) => Wet(FromDrive(point));
        double SampleRut(NumVector point) => Rut(FromDrive(point));

        Mesh Shape(TavdaWorld city)
        {
            const int nx=MudSoil.Nx,nz=MudSoil.Nz;
            points=new Vector3[MudSoil.Count];
            var uv=new Vector2[points.Length];
            var tris=new int[nx*nz*6];
            int at=0;
            for(int j=0;j<=nz;j++)
            for(int i=0;i<=nx;i++)
            {
                int k=j*(nx+1)+i;
                var xy=new Vector2(10f*(i/(float)nx-.5f),Extent*(j/(float)nz-.5f));
                var p=At(xy.x,xy.y);
                if(!city.Ground(new Vector2(p.x,p.z),out var ground))
                    throw new InvalidOperationException("Missing Tavda mud ground");
                float depth=Depth(xy);
                float lumps=Mathf.PerlinNoise(7+xy.x*1.7f,8+xy.y*1.6f);
                float height=Mathf.Lerp(-.019f,.013f+.024f*lumps,Mathf.Min(1,depth*4));
                soil.Cover[k]=depth;
                groundY[k]=ground.y-center.y;
                initialY[k]=groundY[k]+height;
                points[k]=new Vector3(xy.x,initialY[k],xy.y);
                uv[k]=xy/Extent+Vector2.one*.5f;
                if(i==nx || j==nz) continue;
                tris[at++]=k;tris[at++]=k+nx+1;tris[at++]=k+1;
                tris[at++]=k+1;tris[at++]=k+nx+1;tris[at++]=k+nx+2;
            }
            var mesh=new Mesh {name="Tavda · Living Mud",vertices=points,uv=uv,triangles=tris};
            mesh.MarkDynamic();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            normals=mesh.normals;
            tangents=mesh.tangents;
            soil.Acknowledge();
            return mesh;
        }

        void RefreshSurface()
        {
            if(!soil.Dirty) return;
            const int nx=MudSoil.Nx,nz=MudSoil.Nz,row=MudSoil.Row;
            for(int z=soil.MinZ;z<=soil.MaxZ;z++)
            for(int x=soil.MinX;x<=soil.MaxX;x++)
            {
                int i=z*row+x;
                points[i].y=initialY[i]+soil.Relief(i,initialY[i]-groundY[i]);
            }
            // Rebuild the changed normals and their one-cell border only.
            for(int z=Mathf.Max(0,soil.MinZ-1);z<=Mathf.Min(nz,soil.MaxZ+1);z++)
            for(int x=Mathf.Max(0,soil.MinX-1);x<=Mathf.Min(nx,soil.MaxX+1);x++)
            {
                int i=z*row+x;
                var tx=(points[x<nx?i+1:i]-points[x>0?i-1:i]).normalized;
                var tz=points[z<nz?i+row:i]-points[z>0?i-row:i];
                normals[i]=Vector3.Cross(tz,tx).normalized;
                tangents[i]=new Vector4(tx.x,tx.y,tx.z,-1);
            }
            land.SetVertices(points);
            land.SetNormals(normals);
            land.SetTangents(tangents);
            soil.Acknowledge();
        }

        void Wheels(NivaPilotCar car,Wheel[] wheels)
        {
            if(!Active || !pilot || pilot.MenuPaused || Time.timeScale<=0) return;
            int vehicle=car==cars[0]?0:1;
            for(int i=0;i<4;i++)
            {
                var w=wheels[i];
                int slot=4*vehicle+i;
                if(!w.Touching || w.LoadN<40 || w.Mud<.02)
                {
                    soil.Break(slot);
                    continue;
                }
                float wet=(float)w.Mud, speed=(float)w.GroundSpeed, slip=(float)(w.Speed-w.GroundSpeed);
                PeakDepth=Mathf.Max(PeakDepth,wet);
                PeakSink=Mathf.Max(PeakSink,(float)w.MudSink);
                PeakSlip=Mathf.Max(PeakSlip,Mathf.Abs(slip));
                var world=FromDrive(w.MudPoint);
                var p=Flat(world);
                int before=Tracks;
                soil.Travel(slot,p.x,p.y,wet,(float)w.LoadN,speed,slip,Time.fixedDeltaTime);
                if(Tracks!=before) ContactMask|=1<<slot;
                effects.Wheel(vehicle,i,world,FromDrive(w.Heading),speed,slip,wet,Time.fixedDeltaTime);
            }
        }

        void LateUpdate()
        {
            if(!Active || !pilot || pilot.MenuPaused || Time.deltaTime<=0) return;
            TickWalking(Time.deltaTime);
            effects.Tick(Time.deltaTime);
            refresh-=Time.deltaTime;
            if(soil.Dirty && refresh<=0)
            {
                RefreshSurface();
                refresh=.05f;
            }
        }

        void MarkTread(float x,float z,float dx,float dz)
        {
            Mark(new Vector2(x,z),Mathf.Atan2(dx,dz)*Mathf.Rad2Deg,false,false);
            Tracks++;
        }

        void Footprint(Transform walker,Vector3 worldPoint,Vector3 direction,Vector3 facing,
            float speed,float wet,bool right)
        {
            var p=Flat(worldPoint);
            var toe=local*facing;
            Mark(p,Mathf.Atan2(toe.x,toe.z)*Mathf.Rad2Deg,true,right);
            Steps++;
            if(right) RightSteps++; else LeftSteps++;
            worldPoint.y=center.y+MudSoil.Sample(groundY,p.x,p.y);
            effects.Foot(walker,worldPoint,direction,speed,wet,right);
        }

        void Mark(Vector2 p,float yaw,bool foot,bool rightFoot)
        {
            stamp.SetTexture(Print,foot?boot:tread);
            stamp.SetTexture(Source,Map);
            stamp.SetFloat("_PosX",.5f+p.x/Extent);
            stamp.SetFloat("_PosY",.5f+p.y/Extent);
            // The stamp shader mirrors the sample coordinates before rotating them.
            bool mirror=foot && rightFoot;
            stamp.SetFloat("_Degrees",mirror ? -yaw : yaw);
            stamp.SetFloat("_Scale",(foot ? .36f : .46f)/Extent);
            stamp.SetFloat("_Bend",0);
            stamp.SetFloat("_FlipX",mirror?1:0);
            stamp.SetFloat("_FlipY",0);
            var next=surface[1-index];
            var old=RenderTexture.active;
            try {Graphics.Blit(Map,next,stamp,0);}
            finally {RenderTexture.active=old;}
            index=1-index;
            skin.SetTexture(Mask,Map);
        }

        void OnDestroy()
        {
            Bind(false);
            DisposeWalking();
            effects?.Dispose();
            foreach(var rt in surface)
                if(rt){rt.Release();Destroy(rt);}
            if(skin) Destroy(skin);
            if(stamp) Destroy(stamp);
            if(land) Destroy(land);
        }
    }
}
#endif
