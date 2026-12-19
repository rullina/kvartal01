using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Kvartal.DemoReactions.Editor
{
    // A deterministic snapshot from Source~/extract.gd. Paths here are for authoring only.
    // Unity serializes the meshes, material maps and clips into the imported profile.
    [ScriptedImporter(3, "d2swat")]
    public sealed class SwatImporter : ScriptedImporter
    {
        const string Lit = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";

        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnArtifact(Lit);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(Lit);
            if (!shader) throw new InvalidDataException("D2 requires URP Lit");
            using var r = new BinaryReader(File.OpenRead(ctx.assetPath));
            if (Text(r) != "D2.1") throw new InvalidDataException("Unknown D2 rig format");

            var p = ScriptableObject.CreateInstance<SwatProfile>();
            p.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            int count = r.ReadInt32();
            var paths = new string[count];
            var bind = new Matrix4x4[count];
            p.names = new string[count];
            p.slots = new string[count];
            p.parents = new int[count];
            p.bindPositions = new Vector3[count];
            p.bindRotations = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                p.names[i] = p.slots[i] = Text(r);
                int parent = p.parents[i] = r.ReadInt32();
                p.bindPositions[i] = Vector(r);
                p.bindRotations[i] = Rotation(r);
                paths[i] = (parent < 0 ? "" : paths[parent] + "/") + p.names[i];
                var local = Matrix4x4.TRS(p.bindPositions[i], p.bindRotations[i], Vector3.one);
                bind[i] = parent < 0 ? local : bind[parent] * local;
            }
            for (int i = 0; i < count; i++) bind[i] = bind[i].inverse;
            p.body = Geometry(r, ctx, shader, bind, out p.uniform);
            p.impactSurfaces = Array.ConvertAll(p.uniform, material => material.name switch
            {
                "m158_body" => "fabric",
                "m158_head" => "skin",
                "m158_equipment" or "m158_helmet" or "m158_pistol" => "gear",
                "m158_opacity" => "none",
                _ => throw new InvalidDataException("Unmapped D2 material " + material.name)
            });
            // On m158_body the central panels of the vest share a texture with the sleeves
            // and trousers. Only tag these panels, not every point on a torso collider.
            int cloth = Array.IndexOf(p.impactSurfaces, "fabric");
            p.regions = new[] {
                new SwatProfile.SurfaceRegion { submesh = cloth, surface = "gear",
                    uv = Rect.MinMaxRect(.39f, .37f, .61f, .94f) }
            };
            p.rifle = Geometry(r, ctx, shader, null, out p.weapon);
            ReadMotions(r, ctx, p, paths);
            if (r.BaseStream.Position != r.BaseStream.Length)
                throw new InvalidDataException("D2 unread rig data");
            ctx.AddObjectToAsset("profile", p);
            ctx.SetMainObject(p);
        }

        static string Text(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        static Vector3 Vector(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        static Quaternion Rotation(BinaryReader r) =>
            new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).normalized;

        static Mesh Geometry(BinaryReader r, AssetImportContext ctx, Shader shader, Matrix4x4[] bind,
            out Material[] materials)
        {
            int parts = r.ReadInt32();
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var triangles = new int[parts][];
            materials = new Material[parts];
            for (int s = 0; s < parts; s++)
            {
                string label = Text(r);
                materials[s] = Surface(ctx, shader, label, bind == null ? s : -1);
                int first = positions.Count, n = r.ReadInt32();
                for (int j = 0; j < n; j++)
                {
                    positions.Add(Vector(r));
                    normals.Add(Vector(r));
                    uv.Add(new Vector2(r.ReadSingle(), r.ReadSingle()));
                    if (bind == null) continue;
                    var w = new BoneWeight {
                        boneIndex0 = r.ReadInt32(), weight0 = r.ReadSingle(),
                        boneIndex1 = r.ReadInt32(), weight1 = r.ReadSingle(),
                        boneIndex2 = r.ReadInt32(), weight2 = r.ReadSingle(),
                        boneIndex3 = r.ReadInt32(), weight3 = r.ReadSingle()
                    };
                    float total = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                    if (total <= 0) throw new InvalidDataException("D2 unbound vertex on " + label);
                    w.weight0 /= total;
                    w.weight1 /= total;
                    w.weight2 /= total;
                    w.weight3 /= total;
                    weights.Add(w);
                }
                var indices = triangles[s] = new int[r.ReadInt32()];
                for (int j = 0; j < indices.Length; j++) indices[j] = first + r.ReadInt32();
            }
            var mesh = new Mesh { name = bind != null ? "Police_Male_02" : "swat_rifle" };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = parts;
            for (int i = 0; i < parts; i++) mesh.SetTriangles(triangles[i], i, false);
            if (bind != null)
            {
                mesh.bindposes = bind;
                mesh.boneWeights = weights.ToArray();
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            ctx.AddObjectToAsset(mesh.name, mesh);
            return mesh;
        }

        static Texture2D Map(AssetImportContext ctx, string file, bool linear, bool metallic = false)
        {
            // Use the existing repository images in place. No additional raw art in Git.
            string source = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../assets/characters", file));
            var map = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) {
                name = Path.GetFileNameWithoutExtension(file),
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            if (!map.LoadImage(File.ReadAllBytes(source)))
                throw new InvalidDataException("D2 texture decode failed " + file);
            if (metallic)
            {
                var pixels = map.GetPixels32();
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(pixels[i].b, 0, 0, (byte)(255 - pixels[i].g));
                map.Reinitialize(map.width, map.height, TextureFormat.RGBA32, true);
                map.SetPixels32(pixels);
            }
            map.Apply(true, true);
            ctx.AddObjectToAsset(map.name, map);
            return map;
        }

        static Material Surface(AssetImportContext ctx, Shader shader, string label, int gunPart)
        {
            var mat = new Material(shader) { name = label };
            bool opacity = label == "m158_opacity";
            string ext = opacity ? ".png" : ".jpg";
            string baseName = "Police_Male_02/" + label;
            string weapon = "weapons/swat_rifle_";
            string color = gunPart < 0 ? baseName + "_color" + ext : weapon + (gunPart*3) + ".png";
            string bump = gunPart < 0 ? baseName + "_normal" + ext : weapon + (gunPart*3 + 2) + ".png";
            mat.SetTexture("_BaseMap", Map(ctx, color, false));
            mat.SetTexture("_BumpMap", Map(ctx, bump, true));
            mat.SetFloat("_BumpScale", .8f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", label == "m158_head" ? .38f :
                (label == "m158_body" || opacity ? .18f : .50f));
            if (gunPart >= 0)
            {
                mat.SetTexture("_MetallicGlossMap", Map(ctx, weapon + (gunPart*3 + 1) + ".png", true, true));
                mat.SetFloat("_Smoothness", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (opacity)
            {
                mat.SetFloat("_AlphaClip", 1);
                mat.SetFloat("_Cutoff", .45f);
                mat.SetFloat("_Cull", 0);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = 2450;
            }
            ctx.AddObjectToAsset("material_" + label, mat);
            return mat;
        }

        sealed class Motion
        {
            public string name;
            public float duration, stride;
            public Vector3[,] position;
            public Quaternion[,] rotation;

            public Motion(BinaryReader r, int boneCount)
            {
                name = Text(r);
                duration = r.ReadSingle();
                stride = r.ReadSingle();
                int frames = r.ReadInt32();
                position = new Vector3[boneCount,frames];
                rotation = new Quaternion[boneCount,frames];
                for (int frame = 0; frame < frames; frame++)
                    for (int bone = 0; bone < boneCount; bone++)
                    {
                        position[bone,frame] = Vector(r);
                        var q = Rotation(r);
                        if (frame > 0 && Quaternion.Dot(rotation[bone,frame-1],q) < 0)
                            q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        rotation[bone,frame] = q;
                    }
            }

            public Quaternion World(SwatProfile profile, string key)
            {
                int i = Array.IndexOf(profile.names, key);
                var value = rotation[i,0];
                while ((i = profile.parents[i]) >= 0) value = rotation[i,0] * value;
                return value;
            }

            public AnimationClip Clip(AssetImportContext ctx, string[] paths, Motion grip)
            {
                var clip = new AnimationClip { name = name, frameRate = 30f };
                var curves = new List<AnimationCurve>();
                var bindings = new List<EditorCurveBinding>();
                int frames = position.GetLength(1);
                var keys = new Keyframe[frames];
                for (int i = 0; i < paths.Length; i++)
                {
                    // Preserve authored finger curls around both grips during every locomotion clip.
                    bool finger = paths[i].Contains(" Finger");
                    for (int axis = 0; axis < 7; axis++)
                    {
                        bool constant = true;
                        for (int f = 0; f < frames; f++)
                        {
                            Motion source = finger ? grip : this;
                            int j = finger ? 0 : f;
                            float x = axis < 3 ? source.position[i,j][axis] : source.rotation[i,j][axis-3];
                            keys[f] = new Keyframe(duration * f / (frames-1), x);
                            if (Mathf.Abs(keys[0].value - x) > 1e-6f) constant = false;
                        }
                        string property = axis < 3 ? "m_LocalPosition." + "xyz"[axis]
                            : "m_LocalRotation." + "xyzw"[axis-3];
                        bindings.Add(EditorCurveBinding.FloatCurve(paths[i], typeof(Transform), property));
                        curves.Add(constant ? AnimationCurve.Constant(0, duration, keys[0].value)
                            : new AnimationCurve(keys));
                    }
                }
                AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
                clip.EnsureQuaternionContinuity();
                ctx.AddObjectToAsset("animation_" + name, clip);
                return clip;
            }
        }

        static void ReadMotions(BinaryReader r, AssetImportContext ctx, SwatProfile p, string[] paths)
        {
            var motions = new Dictionary<string, Motion>();
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var value = new Motion(r, paths.Length);
                motions.Add(value.name, value);
            }
            var aim = motions["ar_aim"];
            p.rightGrip = aim.World(p, "Bip01 R Hand");
            p.leftGrip = aim.World(p, "Bip01 L Hand");
            p.idle = motions["m_idle_look_around_01"].Clip(ctx, paths, aim);
            p.walk = motions["walk_forward"].Clip(ctx, paths, aim);
            p.run = motions["run_forward"].Clip(ctx, paths, aim);
            p.crouch = motions["m_crouch_idle"].Clip(ctx, paths, aim);
            p.aim = aim.Clip(ctx, paths, aim);
            p.walkStride = motions["walk_forward"].stride;
            p.runStride = motions["run_forward"].stride;
        }
    }
}
