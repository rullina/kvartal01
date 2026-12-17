using System;
using System.Collections.Generic;

namespace Kvartal.Route
{
    // Decorative geometry is kept out of the walker's collision layers. A solid
    // railing in the physics plan is drawn as a rail and individual balusters.
    public sealed class SchoolDetails
    {
        public readonly List<Block> Pieces = new List<Block>();
        readonly Random random = new Random(1105);
        float Random(float lo, float hi) => lo + (hi-lo)*(float)random.NextDouble();

        void Part(string finish, float x, float y, float z, float w, float h, float d, float pitch=0)
        {
            Pieces.Add(new Block("Detail",finish,x,y,z,w,h,d,pitch));
        }

        public SchoolDetails(RoutePlan plan)
        {
            foreach (var b in plan.Solids)
            {
                var c = b.Centre;
                var s = b.Size;
                switch (b.Finish)
                {
                    case null: break;
                    case "tile":
                        // Only the wearing surface is tiled. The lower face of a
                        // floor slab is the ceiling of the room underneath it.
                        const float layer = .014f;
                        Part("tile",c.X,c.Y+(s.Y-layer)/2,c.Z,s.X,layer,s.Z);
                        Part("white",c.X,c.Y-layer/2,c.Z,s.X,s.Y-layer,s.Z);
                        break;
                    case "guard":
                    case "fence":
                    case "handrail": Rail(b); break;
                    case "glass":
                        Pieces.Add(b);
                        Frame(c.X,c.Y,c.Z,s.X,s.Y);
                        break;
                    case "wall":
                        Wall(b);
                        break;
                    case "wood":
                        Pieces.Add(b);
                        if (b.Name == "Desk103" || b.Name == "Chair103")
                        {
                            float floor = RoutePlan.First;
                            foreach (int side in new[] {-1,1})
                            {
                                float x = c.X + side*(s.X*.5f-.045f);
                                float z = c.Z + s.Z*.5f-.055f;
                                Part("iron",x,(c.Y+floor)*.5f,z,.034f,c.Y-floor,.034f);
                                Part("iron",x,(c.Y+floor)*.5f,2*c.Z-z,.034f,c.Y-floor,.034f);
                                Part("iron",x,floor+.07f,c.Z,.031f,.031f,s.Z-.08f);
                            }
                            if (b.Name == "Chair103") Part("wood",c.X+.17f,c.Y+.20f,c.Z,.04f,.42f,.4f);
                        }
                        break;
                    default: Pieces.Add(b); break;
                }
            }
            Flight(RoutePlan.UpX,6,10.5f,.6f);
            Flight(RoutePlan.ReturnX,10.5f,6,RoutePlan.Mid);
            Interior();
            Entrance();
            Yard(plan);
            Neighbourhood();
        }

        void Wall(Block b)
        {
            var c = b.Centre;
            float y = c.Y-b.Size.Y/2, top = c.Y+b.Size.Y/2;
            void BandAt(float end, string finish)
            {
                end = Math.Min(top,end);
                if (end-y<.001f) return;
                Part(finish,c.X,(y+end)*.5f,c.Z,b.Size.X,end-y,b.Size.Z);
                y = end;
            }
            foreach (var floor in new[] {RoutePlan.First,RoutePlan.Second})
            {
                BandAt(floor,"white");
                BandAt(floor+.1f,"trim");
                BandAt(floor+1.43f,"paint");
                BandAt(floor+1.47f,"darkpaint");
                BandAt(floor+3.75f,"white");
            }
            BandAt(top,"white");
        }

        void Frame(float x, float y, float z, float w, float h)
        {
            foreach (int sign in new[] {-1,1})
            {
                Part("enamel",x+sign*(w-.065f)*.5f,y,z,.065f,h,.17f);
                Part("enamel",x,y+sign*(h-.07f)*.5f,z,w,.07f,.17f);
            }
            Part("enamel",x-.22f,y,z,.055f,h,.135f);
            Part("enamel",x,y+.50f,z,w,.055f,.13f);
            Part("stone",x,y-h*.5f,z,w+.14f,.065f,.56f);
        }

        void Rail(Block b)
        {
            var c = b.Centre;
            bool along = b.Size.Z>b.Size.X;
            bool outside = b.Finish=="fence";
            bool sloped = b.Finish=="handrail";
            float length = along ? b.Size.Z : b.Size.X;
            double radians = Math.PI*b.Pitch/180;
            float vertical = (float)Math.Sin(radians)*length;
            float span = (float)Math.Cos(radians)*length;
            float h = b.Size.Y;
            string steel = outside ? "fence" : "iron";
            Part(outside ? "fence" : "wood",c.X,c.Y+h*.48f,c.Z,along?.075f:length,.072f,along?length:.075f,b.Pitch);
            if (outside) Part(steel,c.X,c.Y-.51f,c.Z,along?.05f:length,.06f,along?length:.05f);
            int n=(int)Math.Ceiling(span/(sloped?.32f:outside?.19f:.14f));
            for (int i=0; i<=n; i++)
            {
                float t=(float)i/n-.5f;
                float width = outside && i%10==0 ? .08f : .024f;
                Part(steel,c.X+(along ? 0 : t*span),c.Y+t*vertical-.045f,c.Z+(along ? t*span : 0),width,h+.11f,width);
            }
        }

        void Flight(float x, float z0, float z1, float bottom)
        {
            float dz=(z1-z0)/12;
            const float dy=1.875f/12;
            for (int i=0; i<12; i++)
            {
                float z=z0+dz*(i+.5f);
                float y=bottom+dy*(i+1);
                Part("stone",x,y-.09f,z,1.5f,.18f,.395f);
                Part("nosing",x,y-.014f,z-dz*.46f,1.5f,.032f,.06f);
            }
            Part("concrete",x,bottom+.9375f-.22f,8.25f,1.5f,.12f,4.875f,Math.Sign(dz)*22.62f);
        }

        void Interior()
        {
            Part("sign",15,3.41f,2.32f,2.73f,.41f,.075f);
            Part("sign",8.35f,6.64f,2.32f,2.67f,.41f,.075f);
            Part("sign",1.5f,3.25f,4.87f,.72f,.42f,.075f);
            Part("sign",1.5f,7,5.87f,.72f,.42f,.075f);
            Part("sign",10.05f,3.44f,5.5f,1.56f,.35f,.08f);
            foreach (int side in new[] {-1,1}) Part("iron",10.05f+side*.53f,3.83f,5.5f,.022f,.44f,.025f);
            // Door frames stop at the edge of the opening. The imported frame
            // of 203 is already present in the slice.
            foreach (float x in new[] {.86f,2.14f}) Part("trim",x,1.75f,5,.078f,2.30f,.215f);
            Part("trim",1.5f,2.945f,5,1.36f,.09f,.215f);
            Part("wood",-7.51f,2.15f,9.3f,.095f,1.38f,3.8f);
            Part("chalk",-7.45f,2.15f,9.3f,.035f,1.28f,3.7f);
            Part("wood",-7.38f,1.47f,9.3f,.19f,.04f,3.78f);
            for (int i=0;i<8;i++) Part("trim",2.22f,1.57f,8+i*.61f,.03f,1.94f,.03f);
            foreach (float x in new[]{-5.3f,-2.4f,.50f})
                foreach (float z in new[]{7.25f,10.2f,12.5f})
                {
                    Part("iron",x,4.01f,z,1.1f,.075f,.28f);
                    Part("light",x,3.951f,z,1.04f,.045f,.24f);
                }
            // Panelling and hooks along the cloakroom.
            for (int i=0; i<13; i++)
            {
                float z=3.12f+.73f*i;
                Part(i%2==0?"paint":"darkpaint",21.28f,1.59f,z,.60f,1.98f,.715f);
                Part("enamel",20.95f,1.71f,z-.21f,.06f,.15f,.038f);
                for (int j=0; j<3; j++) Part("iron",20.97f,2.30f+j*.055f,z,.024f,.018f,.35f);
            }
            // Closed side rooms give a clear endpoint to the playable branch.
            foreach (var p in new[] {new Feet(4.3f,.6f,4.92f),new Feet(4.3f,4.35f,5.92f),new Feet(12.4f,4.35f,5.92f)})
            {
                Part("trim",p.X,p.Y+1.145f,p.Z-.025f,1.04f,2.29f,.07f);
                Part("wood",p.X,p.Y+1.105f,p.Z-.066f,.93f,2.21f,.03f);
                Part("iron",p.X+.33f,p.Y+1.03f,p.Z-.106f,.135f,.04f,.073f);
            }
            for (int i=0; i<7; i++)
            {
                float x=-5+i*3.85f;
                foreach(float ceiling in new[]{4.05f,8.2f})
                {
                    Part("iron",x,ceiling-.043f,3.60f,1.1f,.075f,.28f);
                    Part("light",x,ceiling-.097f,3.60f,1.04f,.045f,.24f);
                }
                Part("trim",x,2.45f,2.25f,1.92f,1.14f,.08f);
                Part("notice",x,2.45f,2.30f,1.83f,1.055f,.04f);
                for (int j=0; j<4; j++)
                {
                    Part("paper",x-.65f+j*.43f,2.46f,2.326f,.33f,.54f,.01f);
                    for (int k=0;k<6;k++)
                        Part("ink",x-.65f+j*.43f,2.62f-k*.044f,2.333f,Random(.16f,.28f),.009f,.004f);
                }
            }
        }

        void Entrance()
        {
            // The exterior face of #6 has the interior paint. Continue the
            // render between its four existing windows without covering glass.
            const float edge = 14.012f;
            Part("facade",-2.4f,4.75f,edge,10.6f,.80f,.02f);
            Part("facade",-2.4f,7.645f,edge,10.6f,1.11f,.02f);
            float left = RoutePlan.Left;
            foreach (float x in new[]{-6.17f,-3.53f,-.89f,1.75f})
            {
                Part("facade",(left+x-.81f)/2,6.12f,edge,x-.81f-left,1.94f,.02f);
                Part("stone",x,5.15f,14.04f,1.74f,.065f,.32f);
                left=x+.81f;
            }
            Part("facade",(left+2.9f)/2,6.12f,edge,2.9f-left,1.94f,.02f);
            foreach(float x in new[]{-7.69f,2.87f,21.6f})
            {
                Part("white",x,4.28f,14.066f,.42f,7.95f,.14f);
                Part("iron",x+.066f,4.32f,14.22f,.12f,7.8f,.12f);
            }
            foreach(int s in new[]{-1,1})
            {
                Part("enamel",15+1.32f*s,2.24f,14.154f,.33f,3.54f,.35f);
                Part("stone",15+1.32f*s,3.56f,14.33f,.53f,.52f,.60f);
                Part("enamel",15+1.09f*s,1.95f,13.88f,.075f,2.72f,.30f);
            }
            Part("trim",15,3.59f,14.12f,2.13f,.4f,.12f);
            Part("white",15,4.17f,14.4f,3.48f,.33f,1.38f);
            for(int j=0; j<14; j++) Part("facade",15,4.31f+j*.055f,14.25f,3-j*.215f,.07f,.68f);
            Part("stone",7.1f,8.49f,8.1f,30,.20f,12.7f);
            Part("iron",7.1f,8.61f,8.1f,30.18f,.065f,12.88f);
        }

        void Yard(RoutePlan plan)
        {
            foreach(float x in new[]{11.5f,18.5f})
            {
                Part("earth",x,.32f,22,1.20f,.065f,5.62f);
                for (int i=0; i<95; i++)
                {
                    float px=x+Random(-.51f,.51f), pz=Random(19.35f,24.65f);
                    float h=Random(.14f,.38f);
                    Part("leaf",px,.34f+h*.5f,pz,.16f,h,.16f);
                    Part(i%3==0?"yellow":"petal",px,.34f+h,pz,.095f,.07f,.095f);
                }
            }
            foreach (float x in new[] {3.15f,4.85f}) Part("iron",x,.24f,19,.085f,.48f,.5f);
            for(int j=0; j<3; j++) Part("wood",4,.62f+j*.16f,18.77f,2.34f,.134f,.082f);
            for(int i=0; i<9; i++) Part("paper",-6+3*i,.035f,42.15f,1.66f,.008f,.12f);
            foreach(float x in new[]{RoutePlan.DriveLeft,RoutePlan.DriveRight}) Part("concrete",x,.045f,26,.17f,.09f,24);
            foreach (var tree in plan.Solids)
            {
                if (tree.Name != "Tree") continue;
                float x=tree.Centre.X, z=tree.Centre.Z, h=tree.Size.Y;
                for(int j=0; j<14; j++)
                    Part(j%2==0?"leaf":"leafdark",x+Random(-1.25f,1.25f),h+Random(-1,1.45f),
                        z+Random(-1.25f,1.25f),Random(1.4f,2.7f),Random(1.1f,2.65f),Random(1.4f,2.5f));
            }
        }

        void Neighbourhood()
        {
            // Background blocks do not contribute colliders in the playable courtyard.
            Part("grass",0,-.55f,12,240,.12f,220);
            foreach (float z in new[] {-24f,62f})
            for (int i=-2; i<=2; i++)
            {
                int floors=3+random.Next(3);
                float x=26*i+4;
                Part(i%2==0?"bricks":"facade",x,floors*1.55f,z,22,floors*3.1f,10);
                Part("iron",x,floors*3.1f,z,22.35f,.38f,10.35f);
                for (int w=-4; w<=4; w++)
                    for(int f=0; f<floors; f++)
                        Part("distant",x+w*2.35f,1.85f+f*3.1f,z+(z<0?5.03f:-5.03f),1.34f,1.68f,.14f);
            }
            // Continue the school's visible facade beyond the end of the playable hall.
            Part("facade",-17.80f,4.22f,8,20.05f,8.44f,12);
            Part("stone",-17.80f,8.49f,8,20.25f,.20f,12.5f);
            for(int i=0; i<7; i++)
                foreach (float h in new[] {2.17f,6.12f})
                {
                    float x=-24.65f+2.64f*i;
                    Part("distant",x,h,14.015f,1.62f,1.94f,.04f);
                    Frame(x,h,14.065f,1.62f,1.94f);
                }
        }
    }
}
