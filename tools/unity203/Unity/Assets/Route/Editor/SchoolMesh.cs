using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.Route
{
    // One static mesh per finish. UVs continue over wall panels, kerbs and steps.
    sealed class SchoolMesh
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> indices = new List<int>();

        void Face(Vector3 centre, Vector3 width, Vector3 height, bool card=false)
        {
            var n = Vector3.Cross(width,height).normalized;
            int start = points.Count;
            Vector3 u = width.normalized, v = height.normalized;
            void Vertex(float x, float y)
            {
                var p = centre+width*(x-.5f)+height*(y-.5f);
                points.Add(p);
                normals.Add(n);
                uv.Add(card ? new Vector2(x,y) : new Vector2(Vector3.Dot(p,u),Vector3.Dot(p,v)));
            }
            Vertex(0,0); Vertex(1,0); Vertex(1,1); Vertex(0,1);
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
            indices.Add(start); indices.Add(start+2); indices.Add(start+3);
        }

        public void Add(Block b)
        {
            var p = b.Centre;
            var c = new Vector3(p.X,p.Y,-p.Z);
            var q = Quaternion.Euler(b.Pitch,0,0);
            var x = Vector3.right*b.Size.X;
            var y = q*Vector3.up*b.Size.Y;
            var z = q*Vector3.forward*b.Size.Z;
            if (b.Finish=="leaf" || b.Finish=="leafdark")
            {
                // Two-sided, crossed leaf sprays, varied in inclination and yaw.
                float angle = Mathf.Repeat(p.X*78+p.Z*32,120);
                for (int i=0; i<3; i++)
                {
                    var r = Quaternion.Euler(21*(i-1),angle+60*i,5*i);
                    Face(c,r*x,r*y,true);
                    Face(c,r*-x,r*y,true);
                }
                return;
            }
            // Only one two-sided pane per window. No stacked transparent faces.
            if (b.Finish=="glass")
            {
                Face(c,x,y);
                return;
            }
            Face(c+z*.5f,x,y);
            Face(c-z*.5f,-x,y);
            Face(c+x*.5f,-z,y);
            Face(c-x*.5f,z,y);
            Face(c+y*.5f,x,-z);
            Face(c-y*.5f,x,z);
        }

        public Mesh Bake()
        {
            var mesh = new Mesh();
            if (points.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
