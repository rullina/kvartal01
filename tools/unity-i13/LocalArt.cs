#if I13_PORTABLE
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Kvartal.DemoPistol;
using Kvartal.Vehicles.Pilot;
namespace Kvartal.I13
{
    // Player-only path for a workstation without the Editor. Same source geometry as the importers.
    static class LocalArt
    {
        static string PathOf(string name)=>Path.Combine(Application.dataPath,"../I13",name);
        static Vector3 V(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static Quaternion Q(BinaryReader r)=>new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static byte[] Bytes(BinaryReader r)=>r.ReadBytes(r.ReadInt32());
        static string Text(BinaryReader r)=>System.Text.Encoding.UTF8.GetString(Bytes(r));
        static Material Surface(byte[] bytes,Color color){
            var m=Bench.Paint(color);
            if(bytes.Length>0){
                var tex=new Texture2D(2,2);
                if(!tex.LoadImage(bytes,true))throw new IOException("image");
                m.SetTexture("_BaseMap",tex);
            }
            return m;
        }
        static Transform[] Nodes(BinaryReader r,Transform root,bool d2){
            var nodes=new Transform[r.ReadInt32()];
            var parents=new int[nodes.Length];
            for(int i=0;i<nodes.Length;i++){
                var t=nodes[i]=new GameObject(Text(r)).transform;
                parents[i]=r.ReadInt32();
                t.localPosition=V(r);t.localRotation=Q(r);
                if(!d2)t.localScale=V(r);
            }
            for(int i=0;i<nodes.Length;i++)nodes[i].SetParent(parents[i]<0?root:nodes[parents[i]],false);
            return nodes;
        }
        static BoneWeight Weight(BinaryReader r,bool d2){
            if(d2)return new BoneWeight{boneIndex0=r.ReadInt32(),weight0=r.ReadSingle(),boneIndex1=r.ReadInt32(),weight1=r.ReadSingle(),boneIndex2=r.ReadInt32(),weight2=r.ReadSingle(),boneIndex3=r.ReadInt32(),weight3=r.ReadSingle()};
            return new BoneWeight{boneIndex0=(int)r.ReadSingle(),boneIndex1=(int)r.ReadSingle(),boneIndex2=(int)r.ReadSingle(),boneIndex3=(int)r.ReadSingle(),weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()};
        }
        static void MeshPart(BinaryReader r,Transform parent,Material m,Transform[] nodes,bool d2){
            int n=r.ReadInt32();
            var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            var v=new Vector3[n];var normal=new Vector3[n];var uv=new Vector2[n];var weights=new BoneWeight[n];
            for(int j=0;j<n;j++){
                v[j]=V(r);normal[j]=V(r);uv[j]=new Vector2(r.ReadSingle(),r.ReadSingle());
                if(d2)weights[j]=Weight(r,true);
            }
            var tri=new int[r.ReadInt32()];for(int j=0;j<tri.Length;j++)tri[j]=r.ReadInt32();
            mesh.vertices=v;mesh.normals=normal;mesh.uv=uv;mesh.triangles=tri;
            var part=new GameObject("mesh");part.transform.SetParent(parent,false);
            int joints=d2?nodes.Length:r.ReadInt32();
            if(joints==0){
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial=m;return;
            }
            var bones=d2?nodes:Enumerable.Range(0,joints).Select(_=>nodes[r.ReadInt32()]).ToArray();
            var poses=bones.Select(t=>t.worldToLocalMatrix).ToArray();
            if(!d2){
                for(int j=0;j<joints;j++)for(int k=0;k<16;k++)poses[j][k]=r.ReadSingle();
                for(int j=0;j<n;j++)weights[j]=Weight(r,false);
            }
            mesh.bindposes=poses;mesh.boneWeights=weights;
            var skin=part.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;skin.bones=bones;skin.sharedMaterial=m;skin.updateWhenOffscreen=true;
        }
        public static Transform Officer(){
            using var r=new BinaryReader(File.OpenRead(PathOf("D2Swat.d2swat")));
            if(Text(r)!="D2.1")throw new IOException("D2.1");
            var root=new GameObject("D2").transform;var nodes=Nodes(r,root,true);
            int count=r.ReadInt32();
            for(int i=0;i<count;i++){
                string label=Text(r);
                var mat=Surface(File.ReadAllBytes(PathOf(label+"_color"+(label=="m158_opacity"?".png":".jpg"))),Color.white);
                if(label=="m158_opacity"){mat.EnableKeyword("_ALPHATEST_ON");mat.SetFloat("_AlphaClip",1);}
                MeshPart(r,root,mat,nodes,true);
            }
            return root;
        }
        static AnimationClip Motion(BinaryReader r,Transform root,Transform[] nodes){
            var clip=new AnimationClip{legacy=true};
            int count=r.ReadInt32();
            for(int i=0;i<count;i++){
                Transform t=nodes[r.ReadInt32()];int mode=r.ReadInt32(),n=r.ReadInt32(),size=mode==1?4:3;
                string path=t.name;
                for(t=t.parent;t!=root;t=t.parent)path=t.name+"/"+path;
                var keys=new Keyframe[size][];for(int j=0;j<size;j++)keys[j]=new Keyframe[n];
                for(int k=0;k<n;k++){
                    float time=r.ReadSingle();
                    for(int j=0;j<size;j++)keys[j][k]=new Keyframe(time,r.ReadSingle());
                }
                for(int j=0;j<size;j++)clip.SetCurve(path,typeof(Transform),new[]{"localPosition.","localRotation.","localScale."}[mode]+"xyzw"[j],new AnimationCurve(keys[j]));
            }
            clip.EnsureQuaternionContinuity();return clip;
        }
        static Transform Model(string file,Transform parent,D1View hand=null){
            using var r=new BinaryReader(File.OpenRead(PathOf(file+".dat")));
            var root=new GameObject(file).transform;root.SetParent(parent,false);
            var mats=new Material[r.ReadInt32()];
            for(int i=0;i<mats.Length;i++){
                byte[] buf=Bytes(r);Vector3 c=V(r);mats[i]=Surface(buf,new Color(c.x,c.y,c.z,r.ReadSingle()));
            }
            var nodes=Nodes(r,root,false);
            for(int i=r.ReadInt32();i>=0;i=r.ReadInt32())MeshPart(r,nodes[i],mats[r.ReadInt32()],nodes,false);
            if(hand){
                hand.hands=root.gameObject;
                hand.idleClip=Motion(r,root,nodes);hand.flashClip=Motion(r,root,nodes);hand.reloadClip=Motion(r,root,nodes);
                hand.idleClip.SampleAnimation(root.gameObject,0);
                parent.localPosition-=parent.parent.InverseTransformPoint(nodes.First(t=>t.name.ToLower().Contains("rif_0")).position);
                var mount=new GameObject("Mount").transform;mount.SetParent(nodes.First(t=>t.name=="PBody_058"),false);
                mount.localPosition=new Vector3(-.051f,.0461f,.0571f);mount.localRotation=Quaternion.Euler(-16.06f,0,0);mount.localScale=Vector3.one*.6f;
                var pm=Model("pm",mount);hand.pistol=pm.gameObject;
                var parts=pm.GetComponentsInChildren<Transform>();
                hand.slide=parts.First(t=>t.name=="head_base_low.002");
                hand.magazine=parts.First(t=>t.name=="oboima_low.003");
                hand.flash=Bench.Block(hand.transform,new Vector3(.006f,.008f,.185f),new Vector3(.043f,.04f,.09f),new Color(1,.65f,.09f)).transform;
            }
            return root;
        }
        public static GameObject Gun(){
            var obj=new GameObject("PM");var holder=new GameObject("Hands").transform;holder.SetParent(obj.transform,false);
            Model("fp_pistol",holder,obj.AddComponent<D1View>());obj.SetActive(false);return obj;
        }
        public static NivaPilotCar Car(){
            var obj=new GameObject("Нива");obj.SetActive(false);obj.layer=10;
            var model=Model("niva_v2",obj.transform);model.localRotation=Quaternion.Euler(0,180,0);
            var col=obj.AddComponent<BoxCollider>();col.center=new Vector3(0,.86f,0);col.size=new Vector3(1.58f,1.18f,3.53f);
            var car=obj.AddComponent<NivaPilotCar>();car.SetModel(model);
            obj.GetComponent<Rigidbody>().collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            return car;
        }
    }
}
#endif
