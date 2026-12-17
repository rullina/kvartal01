using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using static Kvartal.Route.RouteAssets;

namespace Kvartal.Route
{
    static class SchoolImport
    {
        const string Maps = "assets/env/tex/";

        static Color Rgb(int rgb) =>
            new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        static Material Finish(string kind, RouteAssets assets)
        {
            Material Paint(int tint, string map=null, float metres=2, float rough=.78f)
            {
                var mat = Create("Kvartal/Room",Rgb(tint));
                if (map!=null)
                {
                    mat.mainTexture = assets.Local<Texture2D>(Maps+map+"_albedo_rough.png");
                    mat.mainTextureScale = Vector2.one/metres;
                }
                mat.SetFloat("_Rough",rough);
                return mat;
            }
            switch (kind)
            {
                case "tile":
                    var floor = Paint(0x948c80);
                    floor.SetFloat("_Mode",3);
                    floor.SetColor("_Tile",Rgb(0x615247));
                    return floor;
                case "light":
                    var tube = Paint(0xdde7e5);
                    tube.SetColor("_Glow",new Color(.72f,.81f,.9f));
                    return tube;
                case "white": return Paint(0xfffef7,"plaster");
                case "paint": return Paint(0x649f9b,"plaster",2,.43f);
                case "darkpaint": return Paint(0x2f514d);
                case "chalk": return Paint(0x244339,"plaster");
                case "wood": return Paint(0xa9734b,"plaster",.65f,.49f);
                case "trim": return Paint(0x46301e);
                case "facade": return Paint(0xffe7bb,"plaster",2.8f);
                case "distant": return Paint(0x415561);
                case "grass": return Paint(0xe7f3ee,"grass",3);
                case "bricks": return Paint(0xdcc6bf,"bricks",2.35f);
                case "paving": return Paint(0xdedfea,"paving",1.85f);
                case "asphalt": return Paint(0xf3f6ff,"asphalt",3);
                case "bark": return Paint(0xb8afa5,"bark",1.75f);
                case "earth": return Paint(0x937b68,"dirt",1.8f);
                case "concrete": return Paint(0xcdcecd,"concrete",1.4f);
                case "stone": return Paint(0xe0dcd5,"concrete",2,.58f);
                case "nosing": return Paint(0x514a3d);
                case "sign": return Paint(0x193c3c);
                case "iron": return Paint(0x585b60,"metal",.85f,.4f);
                case "fence": return Paint(0x344245);
                case "enamel": return Paint(0xe8e7dc,null,2,.38f);
                case "paper": return Paint(0xf2e8d6);
                case "ink": return Paint(0x8c837b);
                case "notice": return Paint(0x744a32);
                case "yellow": return Paint(0xf2b625);
                case "petal": return Paint(0xcf4326);
                case "glass": return Create("Kvartal/Glass",new Color(.52f,.68f,.73f,.19f));
                case "leaf":
                case "leafdark":
                    var leaves = Create("Standard",kind=="leaf" ? Rgb(0xfdfaf3) : Rgb(0xbfc6ac));
                    leaves.mainTexture = assets.Local<Texture2D>(Maps+"leaves_birch.png");
                    leaves.SetOverrideTag("RenderType","TransparentCutout");
                    leaves.SetFloat("_Mode",1);
                    leaves.SetFloat("_Cutoff",.42f);
                    leaves.SetFloat("_Glossiness",.12f);
                    leaves.EnableKeyword("_ALPHATEST_ON");
                    leaves.renderQueue = (int)RenderQueue.AlphaTest;
                    return leaves;
                default: throw new ArgumentException("Unknown school surface: "+kind);
            }
        }

        public static void Build(RouteScene scene, RouteAssets assets)
        {
            var world = Child(scene.transform,"RouteColliders").transform;
            var plan = new RoutePlan();
            foreach (var b in plan.Solids)
            {
                var box = Child(world,b.Name).AddComponent<BoxCollider>();
                var c = b.Centre;
                box.transform.SetPositionAndRotation(new Vector3(c.X,c.Y,-c.Z),Quaternion.Euler(b.Pitch,0,0));
                box.size = new Vector3(b.Size.X,b.Size.Y,b.Size.Z);
            }
            var visual = Child(scene.transform,"RouteVisual").transform;
            var details = new SchoolDetails(plan);
            foreach (var group in details.Pieces.GroupBy(b=>b.Finish))
            {
                var batch = new SchoolMesh();
                foreach (var b in group) batch.Add(b);
                var node = Child(visual,group.Key);
                string name = "School_"+group.Key;
                node.AddComponent<MeshFilter>().sharedMesh = assets.Save(batch.Bake(),name);
                var renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = assets.Save(Finish(group.Key,assets),name);
                if (group.Key=="glass" || group.Key=="light") renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            void Sign(string caption, float x, float y, float z, float height, bool north=false)
            {
                var text = Child(visual,"Sign").AddComponent<TextMesh>();
                text.transform.SetPositionAndRotation(new Vector3(x,y,-z),Quaternion.Euler(0,north?180:0,0));
                text.font = scene.labelFont;
                var renderer = text.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = scene.labelMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontSize = 64;
                text.characterSize = 10*height/text.fontSize;
                text.color = Rgb(0xfff1cd);
                text.text = caption;
            }
            Sign("БЛОК  А",15,3.59f,14.194f,.245f);
            Sign("<   103      ЛЕСТНИЦА",15,3.41f,2.37f,.203f);
            Sign("<   КАБИНЕТ  203",8.35f,6.64f,2.37f,.222f);
            Sign("2 ЭТАЖ",10.05f,3.44f,5.44f,.204f,true);
            Sign("103",1.5f,3.25f,4.818f,.285f,true);
            Sign("203",1.5f,7,5.818f,.285f,true);
            Debug.Log($"Route geometry: {plan.Solids.Count} colliders, {details.Pieces.Count} detail blocks");
        }

        public static void Lighting(Transform parent, RouteAssets assets)
        {
            var sky = Shader.Find("Skybox/Panoramic");
            if (!sky || !sky.isSupported) throw new InvalidOperationException("Missing sky shader");
            var panorama = new Material(sky);
            panorama.mainTexture = assets.Local<Texture2D>(Maps+"kloofendal_overcast_puresky_2k.hdr");
            panorama.SetFloat("_Exposure",.72f);
            RenderSettings.skybox = assets.Save(panorama,"Overcast");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Rgb(0x919fae);
            RenderSettings.ambientEquatorColor = Rgb(0x757a83);
            RenderSettings.ambientGroundColor = Rgb(0x554c45);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 20;
            RenderSettings.fogEndDistance = 110;
            RenderSettings.fogColor = Rgb(0xc0cbd4);
            var sun = Child(parent,"Morning").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(39,-33,0);
            sun.color = Rgb(0xffedd1);
            sun.intensity = .98f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .85f;
            sun.shadowNormalBias = .18f;
            RenderSettings.sun = sun;
            // The standalone slice used a 39 m hall light. Bound its influence
            // in the larger world so it cannot shine into the courtyard.
            foreach (var light in parent.GetComponentsInChildren<Light>())
                if (light.name=="HallLight") light.range = 9.5f;
            var cool = Rgb(0xe4edf9);
            var lights = Child(parent,"SchoolLights").transform;
            foreach (float x in new[]{-3f,6.55f,14.25f}) Lamp(lights,"Hall",new Vector3(x,3.76f,-3.65f),cool,8.6f,1.55f);
            foreach (float x in new[]{6.55f,14.25f}) Lamp(lights,"Hall",new Vector3(x,7.90f,-3.65f),cool,8.6f,1.8f);
            Lamp(lights,"Vestibule",new Vector3(15,3.62f,-10),cool,8,1.84f);
            Lamp(lights,"Class103",new Vector3(-2.5f,3.65f,-9.85f),cool,9,1.7f);
            Lamp(lights,"Staircase",new Vector3(9.4f,5.65f,-9.62f),Rgb(0xfff2d5),8.25f,1.60f);
            Lamp(lights,"Porch",new Vector3(15,3.2f,-14.38f),Rgb(0xffebc8),5,1.05f);
        }
    }
}
