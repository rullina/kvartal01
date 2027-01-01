using System;
using System.Runtime.InteropServices;
using Kvartal.DemoCompare.ActorView;
using UnityEngine;

namespace Kvartal.BodyLab
{
    sealed class ArsaRig : Rig
    {
        const string D = "kv_p21_arsa";
        [DllImport(D)] static extern IntPtr p21_create(float x,float y,float z,float kg);
        [DllImport(D)] static extern void p21_free(IntPtr w);
        [DllImport(D)] static extern int p21_box(IntPtr w,int id,float x,float y,float z,float hx,float hy,float hz,float vz);
        [DllImport(D)] static extern void p21_active(IntPtr w,int on);
        [DllImport(D)] static extern void p21_impulse(IntPtr w,UIntPtr id,float x,float y,float z);
        [DllImport(D)] static extern int p21_read(IntPtr w,int advance,[Out] float[] data,UIntPtr size);
        readonly float[] raw = new float[136];
        IntPtr world;
        public ArsaRig(Vector3 p,float kg)
        {
            world = p21_create(p.x,p.y,p.z,kg);
            if(world==IntPtr.Zero) throw new InvalidOperationException("ARSA create");
            try
            {
                // y=0 is the world's built-in floor.
                for (int i=1;i<Course.Solid.Length;i++) Box(-1,Course.Solid[i],0,0);
                Read(0);
            }
            catch { Dispose(); throw; }
        }
        void Box(int id,Bounds box,float z,float v)
        {
            var c=box.center;
            var h=box.extents;
            if(p21_box(world,id,c.x,c.y,c.z+z,h.x,h.y,h.z,v)!=0) throw new InvalidOperationException("ARSA box");
        }
        void Read(int advance)
        {
            if(p21_read(world,advance,raw,(UIntPtr)(uint)raw.Length)!=0) throw new InvalidOperationException("ARSA pose");
            for(int i=0;i<17;i++)
            {
                int k=i*8;
                Pose[i]=new PartPose(i,new(raw[k],raw[k+1],raw[k+2]),new(raw[k+3],raw[k+4],raw[k+5],raw[k+6]));
                Mass[i]=raw[k+7];
            }
        }
        public override void Balance(bool on) => p21_active(world,on?1:0);
        public override void Impulse(int part,Vector3 j) => p21_impulse(world,(UIntPtr)(uint)part,j.x,j.y,j.z);
        public override void Step(float z,float speed)
        {
            for(int i=0;i<Course.Car.Length;i++) Box(i,Course.Car[i],z,-speed);
            Read(1);
        }
        public override void Dispose() { p21_free(world); world=IntPtr.Zero; }
    }

    sealed class OpenRig : Rig
    {
        const string D="delirium_physics";
        [DllImport(D)] static extern int nm_unlock_own(IntPtr profile);
        [DllImport(D)] static extern int nm_numbers_are_provisional();
        [DllImport(D)] static extern int nm_own_character([Out] byte[] bytes,int capacity);
        [DllImport(D)] static extern int nm_init_character(byte[] bytes);
        [DllImport(D)] static extern IntPtr nm_build_from_character(byte[] bytes);
        [DllImport(D)] static extern int nm_build_set_weight(IntPtr build,float kg);
        [DllImport(D)] static extern float nm_build_get_weight(IntPtr build);
        [DllImport(D)] static extern void nm_build_destroy(IntPtr build);
        [DllImport(D)] static extern IntPtr nm_world_create();
        [DllImport(D)] static extern void nm_world_destroy(IntPtr w);
        [DllImport(D)] static extern int nm_world_add_floor(IntPtr w,float x,float y,float z,float half);
        [DllImport(D)] static extern int nm_world_set_boxes(IntPtr w,float[] data,int count);
        [DllImport(D)] static extern int nm_world_set_walls(IntPtr w,float[] data,int count);
        [DllImport(D)] static extern int nm_world_set_box_kinds(IntPtr w,int[] kinds,int count);
        [DllImport(D)] static extern IntPtr nm_agent_create(IntPtr build,ref Vector3 p,float yaw,float seed);
        [DllImport(D)] static extern void nm_agent_destroy(IntPtr a);
        [DllImport(D)] static extern int nm_agent_set_mode(IntPtr a,int mode);
        [DllImport(D)] static extern int nm_agent_task_balance(IntPtr a,IntPtr w,IntPtr set,IntPtr look);
        [DllImport(D)] static extern int nm_agent_task_relax(IntPtr a,float stiffness,float damping);
        [DllImport(D)] static extern int nm_agent_set_strength(IntPtr a,float strength);
        [DllImport(D)] static extern int nm_agent_step(IntPtr a,IntPtr w,float dt);
        [DllImport(D)] static extern int nm_agent_get_part_body(IntPtr a,int i,out float mass,out Vector3 inertia,out Vector3 box);
        [DllImport(D)] static extern int nm_agent_get_part_transforms(IntPtr a,[Out] float[] pose,int count);
        [DllImport(D)] static extern int nm_agent_apply_impulse(IntPtr a,int part,ref Vector3 at,ref Vector3 j);
        static byte[] character;
        static readonly int[] Vehicle = new int[Course.Car.Length];
        readonly float[] boxes=new float[13*Course.Car.Length], raw=new float[147];
        IntPtr agent, world;

        static void Check(int n)
        {
            if(n<0) throw new InvalidOperationException("Open SDK error " + n);
        }
        static Vector3 Native(Vector3 p) => new(p.x,p.z,p.y);
        static void Box(float[] data,int k,Bounds b,float z)
        {
            var p=Native(b.center);
            var h=Native(b.extents);
            data[k]=p.x; data[k+1]=p.y+z; data[k+2]=p.z; data[k+6]=1;
            data[k+7]=h.x; data[k+8]=h.y; data[k+9]=h.z;
        }
        public OpenRig(Vector3 at,float kg):base(true)
        {
            if(character==null)
            {
                Check(nm_unlock_own(IntPtr.Zero));
                var bytes=new byte[131072];
                int n=nm_own_character(bytes,bytes.Length);
                if(n<=0 || n>=bytes.Length || nm_numbers_are_provisional()!=1)
                    throw new InvalidOperationException("Expected SDK own-data profile");
                Check(nm_init_character(bytes));
                character=bytes;
            }
            var build=nm_build_from_character(character);
            if(build==IntPtr.Zero) throw new InvalidOperationException("Open build");
            try
            {
                for(int n=0;n<6 && Mathf.Abs(nm_build_get_weight(build)-kg)>.02f;n++)
                    Check(nm_build_set_weight(build,kg));
                world=nm_world_create();
                Check(nm_world_add_floor(world,0,0,0,24));
                int count=Course.Solid.Length-1;
                var walls=new float[10*count];
                for(int i=0;i<count;i++) Box(walls,10*i,Course.Solid[i+1],0);
                Check(nm_world_set_walls(world,walls,count));
                var p=Native(at);
                agent=nm_agent_create(build,ref p,Mathf.PI,.5f);
                if(agent==IntPtr.Zero) throw new InvalidOperationException("Open agent");
                Check(nm_agent_set_mode(agent,0));
                Balance(true);
                for(int i=0;i<21;i++)
                    Check(nm_agent_get_part_body(agent,i,out Mass[i],out _,out _));
                Read();
            }
            catch { Dispose(); throw; }
            finally { nm_build_destroy(build); }
        }
        public override void Balance(bool on)
        {
            Check(nm_agent_set_strength(agent,on?1f:.12f));
            Check(on ? nm_agent_task_balance(agent,world,IntPtr.Zero,IntPtr.Zero) : nm_agent_task_relax(agent,2,.8f));
        }
        public override void Impulse(int part,Vector3 j)
        {
            var p=Native(Pose[part].Position);
            var force=Native(j);
            Check(nm_agent_apply_impulse(agent,part,ref p,ref force));
        }
        public override void Step(float z,float speed)
        {
            for(int i=0;i<Course.Car.Length;i++)
            {
                Box(boxes,13*i,Course.Car[i],z);
                boxes[13*i+11]=-speed;
            }
            Check(nm_world_set_boxes(world,boxes,Course.Car.Length));
            Check(nm_world_set_box_kinds(world,Vehicle,Course.Car.Length));
            Check(nm_agent_step(agent,world,Course.Dt));
            Read();
        }
        void Read()
        {
            if(nm_agent_get_part_transforms(agent,raw,21)!=21) throw new InvalidOperationException("Open snapshot");
            for(int i=0;i<21;i++)
            {
                int k=i*7;
                Pose[i]=new PartPose(i,new(raw[k],raw[k+2],raw[k+1]),new(-raw[k+3],-raw[k+5],-raw[k+4],raw[k+6]));
            }
        }
        public override void Dispose()
        {
            if(agent!=IntPtr.Zero) nm_agent_destroy(agent);
            if(world!=IntPtr.Zero) nm_world_destroy(world);
            agent=world=IntPtr.Zero;
        }
    }
}
