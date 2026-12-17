using System;
using System.Collections.Generic;

namespace Kvartal.Route
{
    // One description for the Unity importer and the independent PhysX walker.
    // The exported boxes of #6 supply the rest of the second floor. No extra
    // floor over the stair opening, no duplicate wall in front of room 203.
    public readonly struct Block
    {
        public readonly string Name, Finish;
        public readonly Feet Centre, Size;
        public readonly float Pitch; // degrees about Unity X after reflecting Z
        public Block(string name, string finish, float x, float y, float z,
            float width, float height, float depth, float pitch = 0)
        {
            Name = name; Finish = finish;
            Centre = new Feet(x, y, z);
            Size = new Feet(width, height, depth);
            Pitch = pitch;
        }
    }

    public sealed class RoutePlan
    {
        public const float First = .6f, Mid = 2.475f, Second = 4.35f;
        public const float Start = 6, End = 10.5f, UpX = 10.05f, ReturnX = 8.35f;
        public const float DriveLeft = 12.35f, DriveRight = 17.65f;
        public const float Left = -7.7f, Right = 21.62f;
        public readonly List<Block> Solids = new List<Block>();
        // Same parked chassis as scripts/vehicles/drive/chassis.gd and niva.tres.
        public static IEnumerable<Block> Car()
        {
            yield return new Block("Chassis", null, 13.5f, .669f, 20.85f, 1.68f, .66f, 3.74f);
            yield return new Block("Cabin", null, 13.5f, 1.344f, 21.224f, 1.68f*.91f, .69f, 3.74f*.66f);
        }

        void Box(string name, string finish, float x1, float x2, float y1, float y2, float z1, float z2)
        {
            if (!(x1 < x2 && y1 < y2 && z1 < z2)) throw new ArgumentException(name);
            Solids.Add(new Block(name, finish, (x1+x2)/2, (y1+y2)/2, (z1+z2)/2, x2-x1, y2-y1, z2-z1));
        }

        void Slope(string name, string finish, float x, float width, float z0, float z1,
            float y0, float y1, float thickness, float offset)
        {
            float dz = z1 - z0, dy = y1 - y0;
            float pitch = (float)(Math.Atan(dy/dz) * 180/Math.PI);
            Solids.Add(new Block(name, finish, x, (y1+y0)/2-offset, (z1+z0)/2,
                width, thickness, (float)Math.Sqrt(dz*dz + dy*dy), pitch));
        }

        public RoutePlan()
        {
            Courtyard();
            School();
            Stairs();
        }

        void Courtyard()
        {
            // Free arrival has an open 2.10 m entrance and a ramp over the porch.
            Box("Yard", "grass", -32, 36, -.35f, 0, 14, 53);
            Box("Drive", "paving", DriveLeft, DriveRight, 0, .038f, 14, 38.05f);
            Box("Road", "asphalt", -32, 36, 0, .028f, 38.05f, 53);
            foreach (float x in new[] {11.5f, 18.5f})
                Box("Planter", "concrete", x-.675f, x+.675f, 0, .32f, 19.1f, 24.9f);
            Box("Bench", "wood", 2.83f, 5.17f, .425f, .50f, 18.76f, 19.24f);
            var trees = new Random(327);
            for (int i=0; i<28; i++)
            {
                float x = i<12 ? -10+i*1.72f : i<18 ? 23+i%4*3 : -5+i%10*3.25f;
                float z = i<18 ? 24+12*(float)trees.NextDouble() : 47+5*(float)trees.NextDouble();
                float h = 4.1f+3.05f*(float)trees.NextDouble();
                Box("Tree","bark",x-.12f,x+.12f,0,h,z-.12f,z+.12f);
            }
            Slope("Porch", "concrete", 15, 2, 15.325f, 18.375f, .64f, -.04f, .12f, .06f);
            Box("PorchTop", "concrete", 14, 16, .5f, .64f, 13.94f, 15.36f);
            for (int i = 0; i < 4; i++)
            {
                float front = 17.37f - i*.64f;
                Box("PorchWest", "concrete", 12.7f, 14, 0, .145f+i*.141f, 14, front);
                Box("PorchEast", "concrete", 16, 17.3f, 0, .145f+i*.141f, 14, front);
            }
            Box("Threshold", "stone", 13.95f, 16.05f, .5f, First, 13.62f, 14);
            // The route slice ends at the garden fence, not at an invisible reset trigger.
            Box("Fence", "fence", -8, -7.91f, 0, 1.8f, 14, 46);
            Box("Fence", "fence", 21.85f, 21.94f, 0, 1.8f, 14, 46);
            Box("Fence", "fence", -8, 21.94f, 0, 1.8f, 46, 46.10f);
        }

        void School()
        {
            Box("LowerFloor", "tile", Left, Right, 0, First, 2, 13.62f);
            Box("HallExtension", "tile", Left, 2.9f, 4.05f, Second, 2, 3);
            Box("Bridge", "tile", 2.9f, Right, 4.05f, Second, 2, 6);
            Box("StaffFloor", "tile", 2.9f, 7.6f, 4.05f, Second, 6, 13.62f);
            Box("EastFloor", "tile", 10.8f, Right, 4.05f, Second, 6, 13.62f);
            Box("RearFloor", "tile", 7.6f, 10.8f, 4.05f, Second, 12.5f, 13.62f);
            Box("Roof", "white", Left, 2.9f, 8.2f, 8.45f, 2, 3);
            Box("Roof", "white", 2.9f, Right, 8.2f, 8.45f, 2, 13.62f);

            Box("North", "wall", Left, Right, 0, 8.45f, 1.99f, 2.20f);
            Box("West", "wall", Left-.08f, Left+.08f, 0, 4.05f, 2, 13.62f);
            Box("West", "wall", Left-.08f, Left+.08f, Second, 8.2f, 2, 6);
            Box("East", "wall", Right, 22, 0, 8.45f, 2, 14);
            Box("103", "wall", Left, .9f, First, 4.05f, 4.92f, 5.08f);
            Box("103", "wall", 2.1f, 5.7f, First, 4.05f, 4.92f, 5.08f);
            Box("103", "wall", .9f, 2.1f, 2.9f, 4.05f, 4.92f, 5.08f);
            Box("103East", "wall", 2.82f, 2.98f, First, 4.05f, 5, 13.62f);
            Box("Staff", "wall", 2.9f, 5.7f, Second, 8.2f, 5.92f, 6.08f);
            Box("204", "wall", 11, Right, Second, 8.2f, 5.92f, 6.08f);
            Box("StairWest", "wall", 5.62f, 5.78f, First, 8.2f, 5, 13.62f);
            Box("StairEast", "wall", 10.92f, 11.08f, Second, 8.2f, 6, 13.62f);
            Box("Arch", "wall", 10.92f, 11.08f, First, 4.05f, 5, 5.30f);
            Box("Arch", "wall", 10.92f, 11.08f, 3.4f, 4.05f, 5.30f, 8.70f);
            Box("Arch", "wall", 10.92f, 11.08f, First, 4.05f, 8.70f, 13.62f);
            Box("Foyer", "wall", 16.42f, 16.58f, First, 4.05f, 2, 4.1f);
            Box("Foyer", "wall", 16.42f, 16.58f, 3.4f, 4.05f, 4.1f, 11.1f);
            Box("Foyer", "wall", 16.42f, 16.58f, First, 4.05f, 11.1f, 13.62f);

            Facade(Left, 13.95f, 0, 4.05f, 2.17f);
            Facade(16.05f, Right, 0, 4.05f, 2.17f);
            Box("Lintel", "facade", 13.95f, 16.05f, 3.3f, 4.05f, 13.62f, 14);
            Facade(2.9f, Right, 4.05f, 8.45f, 6.12f);
            Box("Sill", "facade", Left, 2.9f, 4.05f, Second, 13.62f, 14);
            Box("Sill", "facade", Left, 2.9f, 8.2f, 8.45f, 13.62f, 14);

            Box("Cupboard103", "wood", 2.235f, 2.765f, First, First+1.94f, 7.875f, 12.625f);
            Box("Lockers", null, 20.98f, 21.58f, First, First+1.98f, 2.765f, 12.235f);
            for (int i=0; i<5; i++)
                for (int j=0; j<3; j++)
                {
                    float x = -4.5f + i*1.17f, z = 6.96f + j*2.35f;
                    Box("Desk103", "wood", x-.29f, x+.29f, First+.68f, First+.76f, z-.61f, z+.61f);
                    Box("Chair103", "wood", x+.30f, x+.68f, First+.39f, First+.46f, z-.20f, z+.20f);
                }
        }

        void Facade(float from, float to, float y0, float y1, float centre)
        {
            Box("Plinth", "facade", from, to, y0, centre-.97f, 13.62f, 14);
            Box("Lintel", "facade", from, to, centre+.97f, y1, 13.62f, 14);
            for (int i=-8; i<=2; i++)
            {
                float x = 14.95f + i*2.64f;
                if (i==0 || x-.81f < from || x+.81f > to) continue;
                Box("Pier", "facade", from, x-.81f, centre-.97f, centre+.97f, 13.62f, 14);
                Box("Window", "glass", x-.81f, x+.81f, centre-.97f, centre+.97f, 13.85f, 13.87f);
                from = x+.81f;
            }
            Box("Pier", "facade", from, to, centre-.97f, centre+.97f, 13.62f, 14);
        }

        void Stairs()
        {
            // scripts/school/school.gd::_flight: visual treads, continuous inclined collision.
            Slope("Flight1", null, UpX, 1.5f, Start, End, First, Mid, .12f, .07f);
            Slope("Flight2", null, ReturnX, 1.5f, End, Start, Mid, Second, .12f, .07f);
            Box("Landing", "tile", 7.6f, 10.8f, Mid-.20f, Mid, 10.5f, 12.6f);
            Box("LandingGuard", "guard", 7.6f, 10.8f, Mid, Mid+1, 12.55f, 12.60f);
            foreach (float x in new[] {7.6f,10.8f})
                Box("LandingGuard", "guard", x-.025f, x+.025f, Mid, Mid+1, 10.5f, 12.55f);
            foreach (float x in new[] {9.3f, 10.8f})
                Slope("Handrail", "handrail", x, .05f, Start, End, First+.49f, Mid+.49f, .84f, 0);
            Slope("Handrail", "handrail", 9.1f, .05f, End, Start, Mid+.49f, Second+.49f, .84f, 0);
            // Inner barrier between flights and the open west side under the upper corridor.
            Slope("Handrail", "handrail", 7.6f, .05f, End, Start, Mid+.49f, Second+.49f, .84f, 0);
            Box("Guard", "guard", 9.1f, 10.8f, Second, Second+1, 5.975f, 6.025f);
            Box("Guard", "guard", 7.575f, 7.625f, Second, Second+1, 6, 12.5f);
            Box("Guard", "guard", 10.775f, 10.825f, Second, Second+1, 6, 12.5f);
            Box("Guard", "guard", 7.6f, 10.8f, Second, Second+1, 12.475f, 12.525f);
        }
    }
}
