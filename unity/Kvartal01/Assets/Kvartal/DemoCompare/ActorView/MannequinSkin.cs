using UnityEngine;

namespace Kvartal.DemoCompare.ActorView
{
    // All geometry/dimensions and the palette below are authored here. No loaded model,
    // no skinned animation, physics primitive, collider, external texture or physics code.
    internal static class MannequinSkin
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        internal static Material Surface()
        {
#if KVARTAL_SCHOOL
            var shader = Shader.Find("Universal Render Pipeline/Lit");
#else
            var shader = Resources.Load<Shader>("DemoCompareActor319/C2Surface");
#endif
            return shader && (shader.isSupported || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) ? new Material(shader) {name = "C2 neutral shell"} : null;
        }

        internal static Mesh MakeMesh()
        {
            const int sides = 8;
            float[] height = { -.5f, -.39f, .39f, .5f };
            float[] radius = { .38f, .5f, .5f, .38f };
            var v = new Vector3[sides * 4 + 2];
            var t = new int[sides * 24];
            int k = 0;
            for (int band = 0; band < 4; ++band)
                for (int i = 0; i < sides; ++i)
                {
                    float a = (i + .5f) * (2 * Mathf.PI / sides);
                    v[band*sides+i] = new Vector3(Mathf.Cos(a)*radius[band], height[band], Mathf.Sin(a)*radius[band]);
                }
            v[32] = new Vector3(0,-.5f,0);
            v[33] = new Vector3(0,.5f,0);
            for (int i = 0; i < sides; ++i)
            {
                int j = (i+1)%sides;
                for (int band = 0; band < 3; ++band)
                {
                    int a = band*sides+i, b = band*sides+j, c = b+sides, d = a+sides;
                    t[k++] = a; t[k++] = d; t[k++] = c;
                    t[k++] = a; t[k++] = c; t[k++] = b;
                }
                t[k++] = 32; t[k++] = i; t[k++] = j;
                t[k++] = 33; t[k++] = 24+j; t[k++] = 24+i;
            }
            var mesh = new Mesh {name = "C2 bevelled octagon", vertices = v, triangles = t};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Transform Build(Transform anchor, VisualSlot slot, Mesh mesh, Material mat)
        {
            Vector3 size;
            var color = new Color32(160, 195, 199, 255);
            switch (slot)
            {
                case VisualSlot.Head: size = new Vector3(.205f,.25f,.21f); break;
                case VisualSlot.Neck: size = new Vector3(.12f,.115f,.12f); break;
                case VisualSlot.Chest: size = new Vector3(.41f,.29f,.22f); break;
                case VisualSlot.LowerSpine: size = new Vector3(.30f,.21f,.19f); break;
                case VisualSlot.Pelvis: size = new Vector3(.32f,.19f,.21f); break;
                case VisualSlot.LeftUpperArm: case VisualSlot.RightUpperArm: size = new Vector3(.13f,.285f,.135f); break;
                case VisualSlot.LeftForearm: case VisualSlot.RightForearm: size = new Vector3(.105f,.245f,.11f); break;
                case VisualSlot.LeftHand: case VisualSlot.RightHand: size = new Vector3(.088f,.15f,.075f); break;
                case VisualSlot.LeftThigh: case VisualSlot.RightThigh: size = new Vector3(.16f,.40f,.17f); break;
                case VisualSlot.LeftShin: case VisualSlot.RightShin: size = new Vector3(.12f,.36f,.135f); break;
                case VisualSlot.LeftFoot: case VisualSlot.RightFoot: size = new Vector3(.12f,.095f,.235f); break;
                default: return null;
            }
            if (slot == VisualSlot.LeftHand || slot == VisualSlot.LeftFoot) color = new Color32(74,165,196,255);
            if (slot == VisualSlot.RightHand || slot == VisualSlot.RightFoot) color = new Color32(232,163,89,255);
            var shape = new GameObject(slot.ToString());
            shape.layer = anchor.gameObject.layer;
            shape.transform.SetParent(anchor,false);
            shape.transform.localScale = size;
            shape.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = shape.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColor, color);
            r.SetPropertyBlock(block);
            return shape.transform;
        }
    }
}
