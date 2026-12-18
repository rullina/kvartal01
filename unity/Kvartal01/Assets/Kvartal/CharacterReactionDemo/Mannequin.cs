using UnityEngine;
using static Kvartal.CharacterReactionDemo.ReactionRig;
using static Kvartal.CharacterReactionDemo.TestStage;

namespace Kvartal.CharacterReactionDemo
{
    internal sealed class Mannequin
    {
        public readonly SkinnedMeshRenderer Skin;
        public readonly Material Fabric;
        public const int Slices = 48;
        const int Rows = 16;
        // The middle ring has equal weights from the two spine segments.
        public static int ContactVertex(int side) => (Rows / 2 + (side == 0 ? 2 : 0)) * (Slices + 1) + Slices / 2 + side * 3;

        public Mannequin(TestStage stage, ReactionRig rig)
        {
            Transform Bone(int i) => rig.Body[i].transform;
            void Oval(int bone, string name, Vector3 pos, Vector3 size, Material mat) =>
                Shape(PrimitiveType.Sphere, Bone(bone), name, pos, size, mat);

            Oval(Pelvis, "Hip shell", Vector3.zero, new Vector3(.336f, .20f, .236f), stage.Joint);
            Oval(Spine, "Waist", Vector3.up * .01f, new Vector3(.315f, .085f, .23f), stage.Stripe);
            Oval(Chest, "Neck", Vector3.up * .266f, new Vector3(.14f, .175f, .14f), stage.Joint);
            Oval(Head, "Cranium", Vector3.up * .12f, new Vector3(.201f, .255f, .218f), stage.Shell);
            Oval(Head, "Visor", new Vector3(0, .122f, -.06f), new Vector3(.192f, .097f, .133f), stage.Visor);
            Oval(Head, "Indicator", new Vector3(0, .123f, -.125f), new Vector3(.064f, .011f, .009f), stage.Accent);
            for (int k = 0; k < 2; k++)
            {
                float s = k * 2 - 1;
                Oval(Head, "Hinge", new Vector3(.096f * s, .12f, 0), new Vector3(.022f, .065f, .065f), stage.Stripe);
                Oval(Arm + k, "Shoulder", Vector3.zero, new Vector3(.14f, .14f, .14f), stage.Stripe);
                Oval(Arm + k, "Upper arm", Vector3.down * .14f, new Vector3(.119f, .318f, .13f), stage.Shell);
                Oval(Elbow + k, "Elbow", Vector3.zero, Vector3.one * .104f, stage.Joint);
                Oval(Elbow + k, "Forearm", Vector3.down * .132f, new Vector3(.109f, .265f, .119f), stage.Shell);
                Oval(Elbow + k, "Cuff", Vector3.down * .235f, new Vector3(.091f, .054f, .095f), stage.Stripe);
                Oval(Elbow + k, "Grip", Vector3.down * .30f, new Vector3(.081f, .141f, .10f), stage.Joint);
                Oval(Hip + k, "Thigh", Vector3.down * .196f, new Vector3(.182f, .428f, .197f), stage.Shell);
                Oval(Knee + k, "Knee", Vector3.zero, Vector3.one * .14f, stage.Joint);
                Oval(Knee + k, "Patella", Vector3.back * .042f, new Vector3(.123f, .135f, .092f), stage.Stripe);
                Oval(Knee + k, "Shin", Vector3.down * .19f, new Vector3(.141f, .411f, .15f), stage.Shell);
                Oval(Foot + k, "Ankle", Vector3.up * .025f, new Vector3(.121f, .13f, .124f), stage.Joint);
                Oval(Foot + k, "Foot", new Vector3(0, -.026f, -.054f), new Vector3(.137f, .115f, .27f), stage.Stripe);
                Shape(PrimitiveType.Cube, Bone(Foot + k), "Sole", new Vector3(0, -.066f, -.056f),
                    new Vector3(.119f, .036f, .225f), stage.Joint);
            }

            var torso = new GameObject("Flexible torso");
            torso.transform.SetParent(stage.Root, false);
            Skin = torso.AddComponent<SkinnedMeshRenderer>();
            Skin.bones = new[] { Bone(Pelvis), Bone(Spine), Bone(Chest) };
            Skin.rootBone = Bone(Spine);
            Skin.quality = SkinQuality.Bone2;
            Skin.updateWhenOffscreen = true;
            Skin.sharedMesh = stage.Own(BuildTorso());
            Skin.sharedMaterial = Fabric = stage.Paint("Woven shell", 0xFFFFFF);
        }

        static Mesh BuildTorso()
        {
            int cols = Slices + 1;
            var v = new Vector3[cols * (Rows + 1)];
            var uv = new Vector2[v.Length];
            var weights = new BoneWeight[v.Length];
            var triangles = new int[Slices * Rows * 6];
            int t = 0;
            float[] width = { .136f, .158f, .15f, .144f, .14f, .144f, .15f, .16f,
                .17f, .18f, .19f, .198f, .202f, .208f, .195f, .143f, .064f };
            for (int j = 0; j <= Rows; j++)
            for (int i = 0; i <= Slices; i++)
            {
                int n = j * cols + i;
                float u = (float)i / Slices, y = (float)j / Rows;
                float a = (u - .5f) * 2 * Mathf.PI;
                float depth = width[j] * .46f + .035f;
                v[n] = new Vector3(width[j] * Mathf.Sin(a), .94f + .56f * y, -depth * Mathf.Cos(a));
                uv[n] = new Vector2(u, y);
                int lower = j < 5 ? Pelvis : Spine;
                float w = lower == Pelvis ? Mathf.InverseLerp(0, 4, j) : Mathf.InverseLerp(5, 11, j);
                weights[n] = new BoneWeight { boneIndex0 = lower, weight0 = 1 - w, boneIndex1 = lower + 1, weight1 = w };
                if (j == Rows || i == Slices) continue;
                triangles[t++] = n; triangles[t++] = n + cols; triangles[t++] = n + 1;
                triangles[t++] = n + 1; triangles[t++] = n + cols; triangles[t++] = n + cols + 1;
            }
            var mesh = new Mesh { name = "Pelvis / spine / chest", vertices = v, uv = uv, triangles = triangles,
                boneWeights = weights, bindposes = new[] { Matrix4x4.Translate(-Rest[Pelvis]),
                    Matrix4x4.Translate(-Rest[Spine]), Matrix4x4.Translate(-Rest[Chest]) } };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
