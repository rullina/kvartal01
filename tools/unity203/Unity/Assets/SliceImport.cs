using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static SliceData;

public static class SliceImport {
    static GameObject Child(string name, Transform parent) {
        var go=new GameObject(name);
        go.transform.SetParent(parent,false);
        return go;
    }

    public static Room203 Create(Action<UnityEngine.Object> persist) {
        var data=Read<SliceData>("slice");
        if(data.version!=1 || data.source!="9ecc86c7140791e254ae2bcfbd655150d6579f03")
            throw new InvalidDataException("Unknown slice");
        var layout=JsonUtility.FromJson<Layout203>(File.ReadAllText(Path.Combine(Application.dataPath,"Layout203.json")));
        layout.Arrange(data);
        int details=Array.Find(data.draws,d=>d.tag=="Details").mesh;
        var root=new GameObject("Room203").AddComponent<Room203>();
        var visuals=Child("Visual",root.transform).transform;
        var physics=Child("World",root.transform).transform;
        root.leaf=Child("Leaf",root.transform).transform;
        Pose(root.leaf,data.door.open);

        var meshes=new List<Mesh>();
        using(var reader=new BinaryReader(File.OpenRead(Path.Combine(Root,"mesh.bin")))) {
            foreach(var g in data.meshes) {
                Mesh mesh=MakeMesh(reader,g);
                mesh.name="Mesh"+meshes.Count;
                if(meshes.Count==details) layout.FitBoard(mesh);
                persist(mesh);
                meshes.Add(mesh);
            }
            if(reader.BaseStream.Position!=reader.BaseStream.Length) throw new InvalidDataException("Bad mesh length");
        }
        var textures=new Dictionary<string,Texture2D>();
        var surfaces=new List<Material>();
        foreach(var s in data.materials) {
            Shader shader=Shader.Find(s.color[3]<1 ? "Kvartal/Glass" : "Kvartal/Room");
            if(!shader || !shader.isSupported) throw new InvalidDataException("Shader "+s.type);
            Material mat=new Material(shader){name=s.type+"_"+surfaces.Count};
            mat.color=C(s.color);
            if(!string.IsNullOrEmpty(s.asset)) {
                if(!s.asset.StartsWith("res://assets/satire/") || s.asset.Contains(".."))
                    throw new InvalidDataException(s.asset);
                Texture2D tex;
                if(!textures.TryGetValue(s.asset,out tex)) {
                    tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name=Path.GetFileName(s.asset),anisoLevel=8};
                    if(!tex.LoadImage(File.ReadAllBytes(Path.Combine(Root,s.asset.Substring(6)))) ||
                       tex.width!=s.dim[0] || tex.height!=s.dim[1]) throw new InvalidDataException(s.asset);
                    persist(tex);
                    textures.Add(s.asset,tex);
                }
                mat.mainTexture=tex;
            }
            if(s.color[3]>=1) {
                mat.SetFloat("_Mode",s.type=="props"?1:s.type=="wall"?2:s.type=="floor"?3+s.kind:s.type=="curtain"?5:0);
                mat.SetFloat("_Rough",s.rough);
                mat.SetFloat("_Metal",s.metal);
                if(s.energy>0) mat.SetColor("_Glow",C(s.emit)*s.energy);
                if(s.type=="floor") { mat.color=C(s.c1); mat.SetColor("_Tile",C(s.c2)); }
                if(s.type=="curtain") {
                    mat.color=C(s.tint);
                    mat.SetFloat("_Cull",0);
                    mat.SetVector("_Pleat",new Vector4(s.pleats,s.depth,s.sheer,0));
                }
            }
            Finishes203.Apply(mat,s);
            persist(mat);
            surfaces.Add(mat);
        }
        var chairs=new Dictionary<string,Transform>();
        foreach(var b in data.boxes) {
            if(b.tag!="Chair" || chairs.ContainsKey(b.owner)) continue;
            var rb=Child("MovableChair",physics).AddComponent<Rigidbody>();
            Pose(rb.transform,b.bodyPose);
            rb.mass=b.mass; rb.isKinematic=b.frozen;
#if UNITY_6000_0_OR_NEWER
            rb.angularDamping=1.25f; rb.linearDamping=.3f;
#else
            rb.angularDrag=1.25f; rb.drag=.3f;
#endif
            chairs.Add(b.owner,rb.transform);
        }
        foreach(var d in data.draws) {
            var go=Child(d.tag,visuals);
            Pose(go.transform,d.pose);
            if(d.tag=="Chair") {
                var match=System.Linq.Enumerable.Single(chairs.Values,t=>(t.position-go.transform.position).sqrMagnitude<.000001f);
                go.transform.SetParent(match,true);
            }
            if(d.tag=="Door") go.transform.SetParent(root.leaf,true);
            go.AddComponent<MeshFilter>().sharedMesh=meshes[d.mesh];
            var renderer=go.AddComponent<MeshRenderer>();
            var mat=surfaces[d.mat];
            if(data.materials[d.mat].type=="curtain") {
                mat=new Material(mat);
                mat.SetFloat("_Phase",d.custom[0]*Mathf.PI*2);
                persist(mat);
                // Win64 Forward A/B traced the jagged cloth silhouettes to received shadows.
                renderer.receiveShadows=false;
            }
            renderer.sharedMaterial=mat;
        }
        foreach(var b in data.boxes) {
            var go=Child(b.tag,physics);
            Pose(go.transform,b.pose);
            go.AddComponent<BoxCollider>().size=Raw(b.size);
            go.layer=b.layer==512?9:b.layer==16?10:0;
            if(b.tag=="Chair") {
                go.transform.SetParent(chairs[b.owner],false);
                go.transform.localPosition=P(b.localPose);
                go.transform.localRotation=Quaternion.LookRotation(-P(b.localPose,9),P(b.localPose,6));
            }
            if(b.tag=="Door") go.transform.SetParent(root.leaf,true);
        }
        foreach(var l in data.lights) {
            var light=Child(l.hall?"HallLight":"RoomLight",root.transform).AddComponent<Light>();
            light.transform.position=P(l.pos);
            light.type=LightType.Point; light.range=l.radius;
            light.color=C(l.color); light.intensity=l.energy;
            light.shadows=l.shadows?LightShadows.Soft:LightShadows.None;
            light.renderMode=LightRenderMode.ForcePixel;
        }
        foreach(var t in chairs.Values) t.GetComponent<Rigidbody>().centerOfMass=new Vector3(.03f,.35f,0);
        root.labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var labelShader = Shader.Find("Kvartal/WorldLabel");
        if (!labelShader || !labelShader.isSupported) throw new InvalidDataException("World label shader");
        root.labelMaterial = new Material(labelShader) { name = "WorldLabel" };
        persist(root.labelMaterial);
        foreach(var t in data.labels) {
            var text=Child("Label",visuals).AddComponent<TextMesh>();
            Pose(text.transform,t.pose);
            text.font=root.labelFont;
            text.GetComponent<MeshRenderer>().sharedMaterial=root.labelMaterial;
            text.text=t.text; text.anchor=TextAnchor.MiddleCenter; text.alignment=TextAlignment.Center;
            text.fontSize=t.font; text.characterSize=10*t.pixel; text.color=C(t.color);
            layout.FitLabel(text);
        }
        root.labelMaterial.mainTexture = root.labelFont.material.mainTexture;
        root.eye=Child("Camera",root.transform).AddComponent<Camera>();
        root.eye.tag="MainCamera";
        root.eye.clearFlags=CameraClearFlags.SolidColor;
        root.eye.backgroundColor=new Color(.035f,.045f,.075f);
        root.View(Read<Shot>("room_203"));
        var player=Child("Player",root.transform);
        player.layer=8;
        player.AddComponent<ChairPush>();
        player.transform.position=P(Read<Shot>("room_203").feet);
        root.cc=player.AddComponent<CharacterController>();
        root.cc.height=1.74f; root.cc.radius=.29f;
        root.cc.center=Vector3.up*.87f;
        root.cc.stepOffset=.03f; root.cc.skinWidth=.005f; root.cc.minMoveDistance=0;
        return root;
    }
}
