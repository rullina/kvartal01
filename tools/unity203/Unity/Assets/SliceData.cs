using System;
using System.IO;
using UnityEngine;

[Serializable] public class SliceData {
    public int version;
    public string source;
    public Geometry[] meshes;
    public Surface[] materials;
    public Draw[] draws;
    public Box[] boxes;
    public Door door;
    public Label[] labels;
    public Lamp[] lights;
    public Room[] rooms;
    public Hole[] holes;

    [Serializable] public class Geometry { public int offset, vertices, indices; }
    [Serializable] public class Surface {
        public string type, asset;
        public float[] color, emit, c1, c2, tint;
        public float energy, rough, metal, pleats, depth, sheer;
        public int kind;
        public int[] dim;
    }
    [Serializable] public class Draw { public string tag; public int mesh, mat; public float[] pose, custom; }
    [Serializable] public class Box { public string tag, owner; public float[] pose, bodyPose, localPose, size; public int layer, mask; public bool frozen; public float mass; }
    [Serializable] public class Door { public float[] open, closed, hinge; public float angle; }
    [Serializable] public class Label { public string text; public float[] pose, color; public float pixel; public int font; }
    [Serializable] public class Lamp { public float[] pos, color; public float energy, radius, attenuation; public bool shadows, hall; }
    [Serializable] public class Room { public string title; public float[] min,max; }
    [Serializable] public class Hole { public string tag; public float[] pos; public float width, height; }
    [Serializable] public class Target { public float[] point,pixel; public bool behind; }
    [Serializable] public class Shot { public float[] pose, feet; public float fov, nearClip, farClip; public Target[] targets; }
    public static string Root => Path.Combine(Application.streamingAssetsPath,"203");
    public static T Read<T>(string name) => JsonUtility.FromJson<T>(File.ReadAllText(Path.Combine(Root,name+".json")));
    public static Vector3 Raw(float[] a,int i=0) => new Vector3(a[i],a[i+1],a[i+2]);
    public static Vector3 Flip(Vector3 v) => new Vector3(v.x,v.y,-v.z);
    public static Vector3 P(float[] a,int i=0) => Flip(Raw(a,i));
    public static Color C(float[] a) => new Color(a[0],a[1],a[2],a[3]);

    public static void Pose(Transform t,float[] a) {
        Vector3 right=P(a,3), up=P(a,6), forward=-P(a,9);
        if(Vector3.Dot(Vector3.Cross(right,up),forward)<=0) throw new InvalidDataException("Reflected transform");
        t.SetPositionAndRotation(P(a),Quaternion.LookRotation(forward,up));
        t.localScale=new Vector3(right.magnitude,up.magnitude,forward.magnitude);
    }

    public static Mesh MakeMesh(BinaryReader reader, Geometry g) {
        reader.BaseStream.Position=g.offset;
        var v=new Vector3[g.vertices];
        var normals=new Vector3[v.Length];
        var uv=new Vector2[v.Length];
        var color=new Color[v.Length];
        for(int i=0;i<v.Length;i++) {
            v[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),-reader.ReadSingle());
            normals[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),-reader.ReadSingle()).normalized;
            uv[i]=new Vector2(reader.ReadSingle(),1-reader.ReadSingle());
            color[i]=new Color(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        }
        // Both engines specify clockwise fronts. Reflection already fixes cross product vs normal.
        var ix=new int[g.indices];
        for(int i=0;i<ix.Length;i++) ix[i]=reader.ReadInt32();
        var mesh=new Mesh();
        if(v.Length>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices=v; mesh.normals=normals; mesh.uv=uv; mesh.colors=color; mesh.triangles=ix;
        mesh.RecalculateBounds();
        return mesh;
    }
}
