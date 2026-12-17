using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using static Kvartal.Route.RouteAssets;

namespace Kvartal.Route
{
    static class NivaImport
    {
        public static RouteCar Build(Transform parent, RouteAssets assets)
        {
            var source = new NivaSource(Path.Combine(Repository,NivaSource.FileName),
                                        JsonUtility.FromJson<NivaSource.Document>);
            var data = source.Data;
            var materials = new Material[data.materials.Length];
            for (int i=0; i<materials.Length; i++)
            {
                var s = data.materials[i];
                bool glass = s.name=="niva_glass";
                var mat = glass
                    ? Create("Kvartal/Glass",new Color(.60f,.76f,.81f,.28f))
                    : Create("Kvartal/Room", Color.white);
                if (!glass)
                {
                    var color = new Texture2D(2,2,TextureFormat.RGBA32,true) { anisoLevel = 4 };
                    if (!color.LoadImage(source.Albedo(s))) throw new InvalidDataException(s.name);
                    mat.mainTexture = assets.Save(color,s.name+"_base");
                    mat.SetFloat("_Cull",0);
                    mat.SetFloat("_Metal",s.name=="niva_mirror" ? .92f : i==0 ? .22f : .07f);
                    mat.SetFloat("_Rough",s.name=="niva_mirror" ? .08f : i==0 ? .34f : .56f);
                }
                materials[i] = assets.Save(mat,s.name);
            }

            var parts = new Dictionary<string,Transform>();
            Transform ReadNode(int index, Transform t)
            {
                var node = data.nodes[index];
                var child = Child(t,node.name).transform;
                parts.Add(node.name,child);
                if (node.translation!=null && node.translation.Length==3)
                    child.localPosition = SliceData.P(node.translation);
                if (!node.IsPivot)
                {
                    int surface = 0;
                    foreach (var primitive in data.meshes[node.mesh].primitives)
                    {
                        string id = node.name+"_"+surface++;
                        var mesh = MakeMesh(source,primitive);
                        var item = Child(child,id);
                        item.AddComponent<MeshFilter>().sharedMesh = assets.Save(mesh,"Niva_"+id);
                        var renderer = item.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = materials[primitive.material];
                        if (primitive.material==3) renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                if (node.children!=null) foreach (int i in node.children) ReadNode(i,child);
                return child;
            }

            var root = ReadNode(data.scenes[0].nodes[0], parent);
            root.localPosition = new Vector3(RouteRun.Park.X,RouteRun.Park.Y,-RouteRun.Park.Z);
            var car = new RouteCar
            {
                root = root, shell = parts["Shell"], lid = parts["Tailgate"],
                wheels = new[] {parts["WheelFL"],parts["WheelRL"],parts["WheelFR"],parts["WheelRR"]},
                boot = Lamp(parts["Shell"],"Boot",new Vector3(0,1.26f,-1.43f),new Color(1,.78f,.51f),1.85f,0),
                brakeLeft = Lamp(parts["TailLampL"],"BrakeL",Vector3.back*.11f,Color.red,.56f,0),
                brakeRight = Lamp(parts["TailLampR"],"BrakeR",Vector3.back*.11f,Color.red,.56f,0),
                motor = Sound(root), effects = Sound(root),
                stop = assets.Local<AudioClip>("audio/cars/stop.wav"),
                latch = assets.Local<AudioClip>("audio/cars/door.wav")
            };
            car.motor.clip = assets.Local<AudioClip>("audio/cars/low.wav");
            car.motor.volume = .40f;
            car.motor.loop = true;
            foreach (var block in RoutePlan.Car())
            {
                var box = Child(root, block.Name+"Collider").AddComponent<BoxCollider>();
                var c=block.Centre;
                box.transform.position = new Vector3(c.X,c.Y,-c.Z);
                var s=block.Size;
                box.size = new Vector3(s.X,s.Y,s.Z);
            }
            return car;
        }

        static Mesh MakeMesh(NivaSource source, NivaSource.Primitive primitive)
        {
            var a = primitive.attributes;
            var points = source.Floats(a.POSITION,3);
            var normals = source.Floats(a.NORMAL,3);
            var uv = source.Floats(a.TEXCOORD_0,2);
            var v = new Vector3[points.Length/3];
            var n = new Vector3[v.Length];
            var texture = new Vector2[v.Length];
            for (int i=0; i<v.Length; i++)
            {
                v[i] = SliceData.P(points,3*i);
                n[i] = SliceData.P(normals,3*i).normalized;
                texture[i] = new Vector2(uv[2*i],1-uv[2*i+1]);
            }
            var mesh = new Mesh { vertices=v, normals=n, uv=texture, triangles=source.Triangles(primitive) };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
