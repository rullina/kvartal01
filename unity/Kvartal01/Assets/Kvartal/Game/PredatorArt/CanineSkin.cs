using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Game.PredatorArt
{
    // Original cross sections in millimetres. Each loop carries up to two joint
    // weights. Sections run toward the nose, or from top to bottom on the legs.
    internal sealed partial class CanineSkin
    {
        readonly CanineRig rig;
        readonly List<Vector3> points = new List<Vector3>(6000);
        readonly List<int> indices = new List<int>(32000);
        readonly List<BoneWeight> weights = new List<BoneWeight>(6000);
        readonly List<Color32> colours = new List<Color32>(6000);
        readonly List<Vector2> uv = new List<Vector2>(6000);
        readonly bool wolf;
        readonly int saddle, guard, flank, cream;
        const int Black=0x19191c, Lip=0x292526, Pink=0x8f5153, Ivory=0xf5ead0;

        internal CanineSkin(CanineRig rig)
        {
            this.rig = rig;
            wolf = rig.Wolf;
            saddle = wolf ? 0x484644 : 0x35261f;
            guard = wolf ? 0x837c71 : 0x854620;
            flank = wolf ? 0xb6a78e : 0xc57838;
            cream = wolf ? 0xe2daca : 0xe0ad71;
        }

        internal Mesh Build(Matrix4x4[] bind)
        {
            Trunk();
            Face();
            for (int i=0;i<4;i++) Limb(i);
            var mesh = new Mesh { name = wolf ? "Grey wolf" : "Black saddle dog" };
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.bindposes = bind;
            mesh.boneWeights = weights.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        readonly struct Ring
        {
            internal readonly int X,Y,Z,W,H,A,B,Top,Base;
            internal readonly float Blend;
            internal Ring(int y,int z,int w,int h,int joint,int top,int low=0,
                int x=0,int other=0,float mix=0)
            {
                X=x; Y=y; Z=z; W=w; H=h; A=joint; B=other;
                Top=top; Base=low==0 ? top : low; Blend=mix;
            }
        }

        static Color32 Tint(int code) => new Color32((byte)(code>>16),(byte)(code>>8),(byte)code,255);

        void Loft(int count,bool vertical,params Ring[] rings)
        {
            int start = points.Count;
            for (int row=0;row<rings.Length;row++)
            {
                Ring r = rings[row];
                for (int k=0;k<count;k++)
                {
                    float angle = 2*Mathf.PI*k/count;
                    float u = Mathf.Cos(angle), v = Mathf.Sin(angle);
                    float x = r.X+r.W*u, y = r.Y+(vertical ? 0 : r.H*v);
                    float z = r.Z+(vertical ? r.H*v : 0);
                    points.Add(rig.Point(.001f*x,.001f*y,.001f*z));
                    float grizzle = Mathf.Sin(row*17.7f+k*41.6f);
                    float fade = Mathf.SmoothStep(0,1,.47f+.82f*v+grizzle*.088f);
                    Color32 colour = Color32.Lerp(Tint(r.Base),Tint(r.Top),fade);
                    colour.a = r.Top==r.Base ? (byte)0 : (byte)255;
                    colours.Add(colour);
                    uv.Add(new Vector2((vertical ? y : z)*.001f,k/(float)count));
                    bool swap = r.Blend>.5f;
                    weights.Add(new BoneWeight {
                        boneIndex0=swap ? r.B : r.A, weight0=swap ? r.Blend : 1-r.Blend,
                        boneIndex1=swap ? r.A : r.B, weight1=swap ? 1-r.Blend : r.Blend
                    });
                    if (row==0) continue;
                    int a = start+(row-1)*count+k, b = start+(row-1)*count+(k+1)%count;
                    Tri(a,b,a+count);
                    Tri(a+count,b,b+count);
                }
            }
            int end = points.Count-count;
            for (int k=1;k<count-1;k++)
            {
                Tri(start,start+k+1,start+k);
                Tri(end,end+k,end+k+1);
            }
        }

        void Tri(int a,int b,int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        void Trunk()
        {
            // Rump, tucked loin, deep thorax, brisket and sloping ruff.
            Loft(24,false,
                new Ring(621,-495,38,45,2,guard,flank),
                new Ring(598,-470,91,107,2,guard,cream),
                new Ring(589,-403,137,155,2,saddle,flank),
                new Ring(596,-315,151,168,2,saddle,flank),
                new Ring(608,-206,133,145,2,saddle,flank,mix:.45f),
                new Ring(623,-110,118,133,0,saddle,flank),
                new Ring(608,-15,131,157,0,saddle,cream),
                new Ring(588,87,158,191,0,saddle,cream,other:1,mix:.38f),
                new Ring(588,183,167,209,1,saddle,cream),
                new Ring(602,268,163,208,1,guard,cream),
                new Ring(624,344,151,189,1,guard,cream,other:3,mix:.12f),
                new Ring(658,402,132,171,1,guard,cream,other:3,mix:.34f),
                new Ring(721,460,116,131,1,guard,cream,other:3,mix:.65f),
                new Ring(761,534,91,103,3,guard,cream),
                new Ring(767,585,53,68,3,guard,cream));
            if (wolf)
                Loft(16,false,
                    new Ring(229,-815,5,10,8,saddle,guard),
                    new Ring(267,-799,37,55,8,saddle,guard),
                    new Ring(326,-751,58,99,8,guard,cream),
                    new Ring(401,-700,71,114,8,guard,cream),
                    new Ring(512,-646,75,112,8,guard,cream,other:7,mix:.48f),
                    new Ring(587,-579,72,91,7,saddle,flank),
                    new Ring(661,-501,52,59,7,guard,flank),
                    new Ring(677,-409,31,38,7,guard,flank));
            else
                Loft(14,false,
                    new Ring(802,-858,6,11,8,cream),
                    new Ring(761,-838,19,42,8,flank,cream),
                    new Ring(685,-772,29,46,8,guard,flank),
                    new Ring(640,-655,37,41,8,guard,flank,other:7,mix:.55f),
                    new Ring(633,-559,43,46,7,saddle,flank),
                    new Ring(683,-428,42,47,7,saddle,flank));
        }

        void Limb(int i)
        {
            int a=9+4*i, b=a+1, c=a+2, d=a+3;
            int x = (i%2==0 ? -1 : 1)*(i<2 ? 100 : 92);
            if (i<2)
                Loft(16,true,
                    new Ring(731,247,17,41,1,saddle,guard,x),
                    new Ring(655,264,62,96,1,guard,saddle,x,a,.22f),
                    new Ring(587,279,77,105,a,flank,guard,x,1,.43f),
                    new Ring(511,255,72,102,a,flank,guard,x),
                    new Ring(440,215,59,82,a,flank,cream,x),
                    new Ring(374,179,44,52,a,flank,cream,x,b,.5f),
                    new Ring(326,201,40,48,b,flank,cream,x),
                    new Ring(217,251,28,33,b,cream,flank,x),
                    new Ring(149,280,25,28,b,cream,flank,x),
                    new Ring(119,290,29,34,b,cream,guard,x,c,.5f),
                    new Ring(82,302,26,28,c,cream,flank,x),
                    new Ring(39,312,32,38,c,cream,flank,x,d,.46f));
            else
                Loft(16,true,
                    new Ring(719,-306,15,54,2,saddle,guard,x),
                    new Ring(661,-318,52,102,2,saddle,guard,x,a,.4f),
                    new Ring(584,-313,74,124,a,guard,flank,x,2,.45f),
                    new Ring(492,-281,68,110,a,flank,cream,x),
                    new Ring(414,-229,58,83,a,flank,cream,x),
                    new Ring(361,-197,48,63,a,flank,cream,x,b,.52f),
                    new Ring(324,-241,47,61,b,flank,cream,x),
                    new Ring(259,-332,38,51,b,flank,cream,x),
                    new Ring(204,-403,32,40,b,flank,cream,x,c,.24f),
                    new Ring(184,-414,30,38,b,flank,cream,x,c,.78f),
                    new Ring(139,-407,24,29,c,cream,flank,x),
                    new Ring(56,-392,26,30,c,cream,flank,x,d,.35f),
                    new Ring(33,-389,31,34,d,cream,flank,x));
            int z = i<2 ? 312 : -392;
            Loft(14,true,new Ring(80,z,22,26,d,cream,flank,x),
                new Ring(51,z+11,42,49,d,cream,flank,x),
                new Ring(22,z+15,46,55,d,cream,flank,x),
                new Ring(3,z+11,35,44,d,guard,x:x));
            for (int k=-3;k<=3;k+=2)
            {
                int toe=x+11*k, tip=z+(Mathf.Abs(k)==1 ? 91 : 77);
                Loft(8,false,new Ring(28,z+25,11,15,d,flank,x:toe),
                    new Ring(25,tip-21,15,24,d,cream,guard,toe),
                    new Ring(21,tip-4,11,15,d,cream,flank,toe),
                    new Ring(18,tip,7,10,d,flank,x:toe));
                Loft(6,false,new Ring(20,tip-6,6,8,d,Lip,x:toe),
                    new Ring(11,tip+9,2,2,d,Black,x:toe));
            }
        }
    }
}
