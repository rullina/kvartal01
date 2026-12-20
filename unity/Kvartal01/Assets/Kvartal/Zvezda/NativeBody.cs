using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Kvartal.I13
{
    // Axis convention inside the stage: the officer looks down -Z, anatomical left is +X.
    public sealed class NativeBody : IDisposable
    {
        const string A = "arsa_c_abi", B = "delirium_physics";
        [DllImport(A)] static extern int kv_car(IntPtr w,float[] boxes);
        [DllImport(B)] static extern int nm_world_set_boxes(IntPtr w,float[] boxes,int count);
        [DllImport(A)] static extern int kv_car_moving(IntPtr w,float[] boxes,float[] spin);
        [DllImport(B)] static extern int nm_world_set_box_spins(IntPtr w,float[] spins,int count);
        [DllImport(B)] static extern int nm_agent_get_part_contact(IntPtr a,int part);
        readonly float[] boxes=new float[26], spins=new float[6];
        bool movingPanels;
        public static Vector3 Center(int j)=>j==0?new Vector3(0,.61f,0):new Vector3(0,1.22f,-.46f);
        public static Vector3 Half(int j)=>j==0?new Vector3(.79f,.34f,1.765f):new Vector3(.735f,.37f,1.07f);
        internal int PartContact(int i)=>open?nm_agent_get_part_contact(a,i):-1;
        internal Vector3 RawPoint(int i){
            int j=Part(i)*7;
            return open ? new Vector3(raw[j],raw[j+2],raw[j+1]) : new Vector3(raw[j],raw[j+1],-raw[j+2]);
        }
        internal void Car(Pose car,Vector3 origin,Vector3 velocity,Vector3 angular,Vector3 com,bool moving){
            var q=car.rotation;
            for(int j=0;j<2;j++){
                var point=car.position+q*Center(j);
                var center=point-origin;
                var speed=moving?velocity+Vector3.Cross(angular,point-com):velocity;
                var half=Half(j);
                int k=j*13;
                boxes[k++]=center.x;boxes[k++]=open?center.z:center.y;boxes[k++]=open?center.y:center.z;
                boxes[k++]=open?-q.x:q.x;boxes[k++]=open?-q.z:q.y;boxes[k++]=open?-q.y:q.z;boxes[k++]=q.w;
                boxes[k++]=half.x;boxes[k++]=open?half.z:half.y;boxes[k++]=open?half.y:half.z;
                boxes[k++]=speed.x;boxes[k++]=open?speed.z:speed.y;boxes[k]=open?speed.y:speed.z;
            }
            if(open){
                Check(nm_world_set_boxes(w,boxes,2));
                if(moving){
                    // Angular velocity is an axial vector under the Y/Z reflection.
                    spins[0]=spins[3]=-angular.x;spins[1]=spins[4]=-angular.z;spins[2]=spins[5]=-angular.y;
                    Check(nm_world_set_box_spins(w,spins,2));
                }
            }else if(moving){
                spins[0]=angular.x;spins[1]=angular.y;spins[2]=angular.z;
                if(kv_car_moving(w,boxes,spins)<0)throw new Exception("kv_car_moving");
                movingPanels=true;
            }
            else if(kv_car(w,boxes)<0)throw new Exception("kv_car");
        }
        [DllImport(A)] static extern IntPtr arsa_world_create();
        [DllImport(A)] static extern void arsa_world_destroy(IntPtr w);
        [DllImport(A)] static extern UIntPtr arsa_world_spawn_ragdoll_profile(IntPtr w,float x,float y,float z,float height,float kg,float muscle);
        [DllImport(A)] static extern void arsa_world_step(IntPtr w,float dt);
        [DllImport(A)] static extern UIntPtr arsa_world_get_transforms(IntPtr w,[Out]float[] p,UIntPtr n);
        [DllImport(A)] static extern UIntPtr arsa_world_get_ragdoll_telemetry(IntPtr w,[Out]float[] p,UIntPtr n);
        [DllImport(A)] static extern int kv_impulse(IntPtr w,UIntPtr id,float x,float y,float z,float fx,float fy,float fz);
        [DllImport(B)] static extern int nm_unlock_own(IntPtr profile);
        [DllImport(B)] static extern int nm_numbers_are_provisional();
        [DllImport(B)] static extern int nm_own_character([Out]byte[] buf,int n);
        [DllImport(B)] static extern int nm_init_character(byte[] buf);
        [DllImport(B)] static extern IntPtr nm_build_from_character(byte[] buf);
        [DllImport(B)] static extern int nm_build_part_count(IntPtr b);
        [DllImport(B)] static extern void nm_build_destroy(IntPtr b);
        [DllImport(B)] static extern IntPtr nm_world_create();
        [DllImport(B)] static extern void nm_world_destroy(IntPtr w);
        [DllImport(B)] static extern int nm_world_add_floor(IntPtr w,float x,float y,float z,float half);
        [DllImport(B)] static extern IntPtr nm_agent_create(IntPtr b,IntPtr pos,float yaw,float seed);
        [DllImport(B)] static extern void nm_agent_destroy(IntPtr a);
        [DllImport(B)] static extern int nm_agent_set_mode(IntPtr a,int mode);
        [DllImport(B)] static extern int nm_agent_task_balance(IntPtr a,IntPtr w,IntPtr set,IntPtr look);
        [DllImport(B)] static extern int nm_agent_step(IntPtr a,IntPtr w,float dt);
        [DllImport(B)] static extern int nm_agent_get_part_transforms(IntPtr a,[Out]float[] p,int n);
        [DllImport(B)] static extern int nm_agent_support_status(IntPtr a,[Out]float[] status,int size);
        [DllImport(B)] static extern int nm_agent_apply_impulse(IntPtr a,int part,float[] at,float[] impulse);
        [DllImport(B)] static extern int nm_last_error([Out]byte[] buf,int n);
        readonly bool open;
        IntPtr w,b,a;
        readonly float[] raw = new float[147], telemetry = new float[16];
        public readonly Vector3[] P = new Vector3[21];
        public readonly Quaternion[] Q = new Quaternion[21];
        public bool Support {get;private set;}
        public const float Dt=1f/60;
        public string Name => open ? "Open Delirium++" : "ARSA";
        public string Mode => open ? "LEAD" : "Standalone";
        public string Version => open ? "2ff3653" : "f93b0d8+kv";
        // Common order = SDK order. Extra spine levels/collars share a source only on A.
        public static readonly int[] MapA={0,11,12,13,14,15,16,1,1,2,2,3,4,2,5,6,7,2,8,9,10};
        public int Part(int slot) => open ? slot : MapA[slot];
        public NativeBody(bool sdk,int seed,bool baseline=false)
        {
            open=sdk;
            try {
                if(open){
                    Check(nm_unlock_own(IntPtr.Zero));
                    if(nm_numbers_are_provisional()!=1) throw new Exception("Open++ hybrid profile");
                    var json=new byte[131072];
                    int n=nm_own_character(json,json.Length);
                    if(n<=0 || n>=json.Length) throw new Exception("Open++ character");
                    Check(nm_init_character(json));
                    b=nm_build_from_character(json);
                    if(b==IntPtr.Zero || nm_build_part_count(b)!=21) throw new Exception("Open++ build != 21");
                    w=nm_world_create();
                    Check(nm_world_add_floor(w,0,0,0,50));
                    a=nm_agent_create(b,IntPtr.Zero,0,seed);
                    if(a==IntPtr.Zero) throw new Exception("Open++ agent");
                    Check(nm_agent_set_mode(a,0));
                    Check(nm_agent_task_balance(a,w,IntPtr.Zero,IntPtr.Zero));
                } else {
                    w=arsa_world_create();
                    if(w==IntPtr.Zero || arsa_world_spawn_ragdoll_profile(w,0,0,0,1.78f,baseline?75:77.69f,1)!=UIntPtr.Zero)
                        throw new Exception("ARSA spawn");
                }
                for(int i=0;i<45;i++) Step();
            } catch { Dispose();throw; }
        }
        static void Check(int status){
            if(status>=0)return;
            var buf=new byte[1024];nm_last_error(buf,buf.Length);
            throw new Exception("Open++ "+status+" "+System.Text.Encoding.UTF8.GetString(buf).TrimEnd('\0'));
        }
        public void Step(float seconds=Dt){
            if(open){
                Check(nm_agent_step(a,w,seconds));
                if(nm_agent_get_part_transforms(a,raw,21)!=21) throw new Exception("Open++ pose");
                Check(nm_agent_support_status(a,telemetry,16));
                Support=telemetry[1]>0;
            } else {
                arsa_world_step(w,seconds);
                if(arsa_world_get_transforms(w,raw,(UIntPtr)147).ToUInt64()!=(movingPanels?133UL:119UL) ||
                  arsa_world_get_ragdoll_telemetry(w,telemetry,(UIntPtr)16).ToUInt64()!=16) throw new Exception("ARSA pose");
                Support=telemetry[5]+telemetry[6]>0;
            }
            for(int i=0;i<21;i++){
                int j=Part(i)*7;
                P[i]=RawPoint(i);
                Q[i]=open ? new Quaternion(-raw[j+3],-raw[j+5],-raw[j+4],raw[j+6])
                    : new Quaternion(-raw[j+3],-raw[j+4],raw[j+5],raw[j+6]);
                if(!(P[i].sqrMagnitude<10000)) throw new Exception(Name+" invalid pose "+i);
            }
            if(!open){
                P[7]=Vector3.Lerp(P[0],P[8],.5f);
                P[9]=Vector3.Lerp(P[8],P[10],.5f);
                for(int i=13;i<=17;i+=4) P[i]=Vector3.Lerp(P[11],P[i+1],.48f);
            }
        }
        public void Hit(int slot,Vector3 f){
            Vector3 at=P[slot];
            if(open) Check(nm_agent_apply_impulse(a,slot,new[]{at.x,at.z,at.y},new[]{f.x,f.z,f.y}));
            else if(kv_impulse(w,(UIntPtr)Part(slot),at.x,at.y,-at.z,f.x,f.y,-f.z)!=0)
                throw new Exception("ARSA impulse");
        }
        public void Dispose(){
            if(a!=IntPtr.Zero)nm_agent_destroy(a);
            if(b!=IntPtr.Zero)nm_build_destroy(b);
            if(w!=IntPtr.Zero){if(open)nm_world_destroy(w);else arsa_world_destroy(w);}
            w=b=a=IntPtr.Zero;
        }
    }
}
