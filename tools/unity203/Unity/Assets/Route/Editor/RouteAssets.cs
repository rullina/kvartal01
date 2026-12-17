using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Kvartal.Route
{
    // All derived content remains local in an ignored folder. The source GLB,
    // map textures and sounds are read directly from the same checkout.
    internal sealed class RouteAssets
    {
        public const string Folder = "Assets/GeneratedRoute";
        public static string Repository => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../.."));
        readonly Dictionary<string,Object> cache = new Dictionary<string,Object>();
        int roomIndex;

        public RouteAssets()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "GeneratedRoute");
        }

        public void RoomAsset(Object asset)
        {
            Save(asset, asset is Texture2D ? asset.name : "Room" + roomIndex++);
        }

        public T Save<T>(T obj, string name) where T : Object
        {
            obj.name = name;
            string file = Folder+"/"+name+(obj is Material ? ".mat" : ".asset");
            AssetDatabase.CreateAsset(obj,file);
            if (!AssetDatabase.Contains(obj)) throw new IOException("Asset creation failed: "+file);
            return obj;
        }

        public T Local<T>(string relative) where T : Object
        {
            if (cache.TryGetValue(relative,out var existing)) return (T)existing;
            string path = Folder+"/"+Path.GetFileName(relative);
            File.Copy(Path.Combine(Repository, relative),path,true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidDataException("Cannot import "+relative);
            cache.Add(relative,asset);
            return asset;
        }

        public static GameObject Child(Transform parent, string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent,false);
            return obj;
        }

        public static Material Create(string shader, Color tint)
        {
            var program = Shader.Find(shader);
            if (!program || !program.isSupported) throw new InvalidDataException("Missing shader "+shader);
            return new Material(program) { color = tint };
        }

        public static AudioSource Sound(Transform t, bool spatial=true)
        {
            var sound = t.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = spatial ? .65f : 0;
            sound.minDistance = 2;
            sound.maxDistance = 24;
            return sound;
        }

        public static Light Lamp(Transform parent, string name, Vector3 position, Color tint,
            float range, float intensity)
        {
            var lamp = Child(parent,name).AddComponent<Light>();
            lamp.transform.localPosition = position;
            lamp.type = LightType.Point;
            lamp.range = range;
            lamp.color = tint;
            lamp.intensity = intensity;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.ForcePixel;
            return lamp;
        }
    }
}
