using System;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    public sealed partial class TavdaWorld
    {
        // Map coordinates, north up. Match all 6 by 4 cells exactly.
        public const int West = 1969, East = 169, North = -1106, South = 94;
        const int Width = West - East, Height = South - North;
        public static Vector2 Plot(Vector3 districtPoint) =>
            new Vector2(West - districtPoint.x, districtPoint.z - North);

        // Rotate in plan space first. A screen-space pivot detaches the route at non-unit HUD scales.
        public static Matrix4x4 MapStroke(Matrix4x4 panel, Vector2 start, Vector2 end)
        {
            var axis = (end - start).normalized;
            var line = Matrix4x4.identity;
            line.SetColumn(0, new Vector4(axis.x, axis.y, 0, 0));
            line.SetColumn(1, new Vector4(-axis.y, axis.x, 0, 0));
            line.SetColumn(3, new Vector4(start.x, start.y, 0, 1));
            return panel * line;
        }

        // Clip in local coordinates before placing the stroke on screen.
        public static bool ClipMapSegment(Rect visible, Vector2 start, Vector2 end, out Vector2 a, out Vector2 b)
        {
            Vector2 d = end - start;
            float enter = 0f, leave = 1f;
            bool Axis(float p, float delta, float min, float max)
            {
                if (Mathf.Abs(delta) < .00001f) return p >= min && p <= max;
                float lo = (min - p) / delta, hi = (max - p) / delta;
                enter = Mathf.Max(enter, Mathf.Min(lo, hi));
                leave = Mathf.Min(leave, Mathf.Max(lo, hi));
                return leave > enter;
            }
            a = b = default;
            if (d.sqrMagnitude < .00001f ||
                !Axis(start.x, d.x, visible.xMin, visible.xMax) ||
                !Axis(start.y, d.y, visible.yMin, visible.yMax)) return false;
            a = start + enter * d;
            b = start + leave * d;
            return true;
        }

        // Generate from the same signed terrain as the walk collider, without another scene or camera.
        // One pixel per metre. Crop for the local view and use mipmaps for the full 24-cell extent.
        public Texture2D StreetPlan()
        {
            if (!Online) throw new InvalidOperationException("Plan requires a loaded district");
            var pixels = new Color32[Width * Height];
            var ground = new Color32(37,66,65,255);
            Array.Fill(pixels, ground);
            void Triangle(Vector2 a, Vector2 b, Vector2 c, Color32 color)
            {
                if (b.y<a.y) (a,b)=(b,a);
                if (c.y<a.y) (a,c)=(c,a);
                if (c.y<b.y) (b,c)=(c,b);
                int y0 = Math.Max(0,Mathf.CeilToInt(a.y-.5f));
                int y1 = Math.Min(Height,Mathf.CeilToInt(c.y-.5f));
                for (int y=y0;y<y1;y++)
                {
                    float py=y+.5f;
                    float X(Vector2 lhs, Vector2 rhs) =>
                        lhs.x+(rhs.x-lhs.x)*(py-lhs.y)/(rhs.y-lhs.y);
                    float left=X(a,c), right=py<b.y ? X(a,b) : X(b,c);
                    if (right<left) (left,right)=(right,left);
                    int x0=Math.Max(0,Mathf.CeilToInt(left-.5f));
                    int x1=Math.Min(Width,Mathf.CeilToInt(right-.5f));
                    for (int x=x0;x<x1;x++) pixels[(Height-1-y)*Width+x]=color;
                }
            }
            void Paint(TavdaPayload.Batch batch, bool roads)
            {
                foreach (var layer in batch.Ground)
                {
                    Color32 color;
                    switch (layer.key)
                    {
                        case "paving_asphalt": color = new Color32(186,205,193,255); break;
                        case "gravel_road": color = new Color32(142,163,151,255); break;
                        case "sand_road": case "unpaved_estimate": color = new Color32(132,144,126,255); break;
                        case "road_shoulder": color = new Color32(75,101,93,255); break;
                        case "sidewalk_grey": color = new Color32(94,121,111,255); break;
                        case "pond_extent_q21": color = new Color32(55,125,151,255); break;
                        case "stadium_track_clay": color = new Color32(169,125,78,255); break;
                        case "stadium_grass": color = new Color32(63,104,78,255); break;
                        default: continue;
                    }
                    if (roads != (color.r>120)) continue;
                    for (int k=0;k<layer.indices.Length;k+=3)
                    {
                        Vector2 P(int i) => Plot(layer.origin+layer.points[layer.indices[k+i]]);
                        Triangle(P(0),P(1),P(2),color);
                    }
                }
            }
            Paint(terrain,false);
            Paint(loaded["Q01"],false);
            // The persistent central colliders reflect the actual school and lot outlines.
            // Project roof faces onto the plan rather than estimating street addresses.
            var roof = new Color32(78,111,104,255);
            foreach (var pair in loaded)
            {
                if (pair.Key!="Q01" && pair.Key[0]!='K') continue;
                foreach (var box in pair.Value.Root.GetComponentsInChildren<MeshCollider>())
                {
                    if (box.bounds.size.y<2) continue;
                    var vertices=box.sharedMesh.vertices;
                    var triangles=box.sharedMesh.triangles;
                    var move=box.transform.localPosition;
                    var turn=box.transform.localRotation;
                    float minY=box.bounds.min.y+1.8f;
                    for (int i=0;i<triangles.Length;i+=3)
                    {
                        Vector3 a=move+turn*vertices[triangles[i]];
                        if (a.y<minY) continue;
                        Vector3 b=move+turn*vertices[triangles[i+1]];
                        Vector3 c=move+turn*vertices[triangles[i+2]];
                        if (Mathf.Abs(Vector3.Cross(b-a,c-a).y)<.15f) continue;
                        Triangle(Plot(a),Plot(b),Plot(c),roof);
                    }
                }
            }
            Paint(terrain,true);
            Paint(loaded["Q01"],true);
            var texture = new Texture2D(Width,Height,TextureFormat.RGBA32,true,false)
                { name="Схема дорог Тавды", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }
    }
}
