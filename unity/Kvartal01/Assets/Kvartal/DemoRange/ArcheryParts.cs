using UnityEngine;

namespace Kvartal.DemoRange
{
    internal sealed partial class ArcheryMesh
    {
        public void Riser()
        {
            // Cutaway sight window, narrow throat and broad limb pockets.
            Loft(Walnut,X,true, R(0,-218,0,19,16), R(-5,-174,8,21,23),
                R(-20,-133,7,20,25), R(-22,-97,0,15,19), R(-22,-48,-4,14,16),
                R(-23,-21,2,20,26), R(-27,5,5,11,26), R(-29,70,8,11,20),
                R(-18,105,17,14,17), R(-4,152,14,20,22), R(0,218,0,19,16));
            Loft(Maple,X,true,R(-30,0,-20,4,2),R(-32,70,-11,4,2),R(-18,105,1,4,2),
                R(-4,152,-7,4,2),R(0,205,-15,4,2));
            Block(Black,-8,-10,1,35,9,28);
            Rod(Steel,V(-22,3,-4),V(-7,3,-4),4);
            for (int j = 0; j < 10; ++j)
                Rod(Leather,V(-22,-127+10*j,0),V(-22,-118+10*j,0),21);
            foreach (int s in new[] { -1, 1 })
            {
                Block(Carbon,0,207*s,0,44,56,38);
                Block(Maple,0,185*s,0,45,5,39);
                Rod(Edge,V(0,207*s,-20),V(0,207*s,-25),12);
                Rod(Black,V(0,207*s,-24),V(0,207*s,-26),6);
            }
        }

        public void Stock()
        {
            Loft(Walnut,X,true, R(0,-73,-675,29,55), R(0,-65,-580,30,47),
                R(0,-43,-494,23,23), R(0,-39,-386,26,28), R(0,-31,-235,25,18),
                R(0,-38,-121,29,26), R(0,-28,-21,22,16));
            Block(Black,0,-24,-565,64,23,170);
            Block(Carbon,0,-32,-220,52,32,465);
            Block(Edge,0,-28,0,126,43,53);
            foreach (int s in new[] { -1, 1 })
            {
                // Leave the track open between rails for the downward vane.
                Block(Edge,14*s,-12,-210,20,15,420);
                Block(Steel,6*s,-5,-211,5,4,419);
                Block(Carbon,49*s,-12,-4,51,42,50);
                Rod(Steel,V(49*s,7,-4),V(49*s,13,-4),10);
                Rod(Black,V(49*s,12,-4),V(49*s,14,-4),5);
                Block(Black,s*23,-1,-441,12,61,61);
                Block(Orange,s*23,29,-460,6,5,18);
                Block(Maple,s*24,-48,-270,4,5,95);
                for (int j = 0; j < 5; ++j)
                    Block(Black,s*27,-33,-125-16*j,7,20,9);
                Rod(Carbon,V(s*33,-26,14),V(s*59,-26,114),7);
            }
            Rod(Carbon,V(-59,-26,114),V(59,-26,114),8);
            Block(Black,0,0,-456,40,32,40);
            Loft(Steel,X,true,R(0,14,-450,7,3),R(0,22,-408,6,2),
                R(0,16,-380,5,2),R(0,8,-352,4,1));
            Block(Carbon,0,-13,-21,41,14,27);
            Rod(Orange,V(0,-8,-17),V(0,5,-17),2);
            Loft(Carbon,X,true,R(0,-53,-451,19,25),R(0,-100,-470,16,22),R(0,-162,-481,21,22));
            Rod(Black,V(0,-51,-156),V(0,-161,-156),21);
            Rod(Edge,V(0,-48,-381),V(0,-109,-405),5);
            Rod(Edge,V(0,-109,-405),V(0,-109,-460),5);
            Rod(Steel,V(0,-54,-428),V(0,-89,-421),5);
        }

        public void Latch()
        {
            Rod(Steel,V(-24,0,0),V(24,0,0),5);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 11;
                Loft(Edge,X,true,R(x,0,0,4,6),R(x,15,0,4,4),R(x,20,-6,4,3));
            }
        }

        public void Leaf(bool bolt)
        {
            if (bolt)
            {
                Loft(Carbon,X,true,R(0,50,-7,17,13),R(0,122,-4,17,11),R(0,205,-21,16,9),
                    R(0,264,-53,14,8),R(0,319,-80,11,7),R(0,370,-85,9,6));
                Loft(Edge,X,true,R(0,61,-19,4,2),R(0,122,-15,4,2),R(0,205,-30,4,2),
                    R(0,264,-61,3,2),R(0,319,-87,2,2));
                Block(Orange,0,107,-5,36,8,25);
            }
            else
            {
                Loft(Carbon,X,true,R(0,212,0,20,10),R(0,287,-7,20,9),R(0,364,-34,19,8),
                    R(0,440,-77,16,7),R(0,520,-146,14,6),R(0,589,-189,11,5),
                    R(0,632,-194,9,5),R(0,665,-180,8,5));
                Loft(Maple,X,true,R(0,221,-10,6,2),R(0,287,-16,6,2),R(0,364,-42,5,2),
                    R(0,440,-85,5,2),R(0,520,-153,3,2),R(0,589,-195,2,2));
                Block(Orange,0,277,-6,42,9,23);
                Block(Ivory,0,263,-5,42,4,24);
            }
            float y = bolt ? 370 : 665, z = bolt ? -85 : -180;
            Rod(Black,V(-12,y,z),V(12,y,z),10);
            Rod(Maple,V(-13,y,z),V(13,y,z),5);
        }

        public void Sleeve()
        {
            Loft(Canvas,X,false,R(0,0,0,36,34),R(0,0,43,46,44),R(0,0,64,44,42),
                R(0,0,92,50,48),R(0,0,162,52,50),R(0,0,193,60,54),R(0,0,330,67,61));
            Rod(Fabric,Vector3.zero,Z*29,41);
            Rod(Leather,Z*6,Z*19,42);
            Rod(Stitch,Z*9,Z*11,42.5f);
            Rod(Canvas,Z*51,Z*59,46);
        }

        // Local origin is the grip or the string. The draw fingers close above and below the nock.
        public void Glove(int side, bool pinch)
        {
            float s = side, offset = pinch ? -17 : 0;
            Loft(Fabric,Y,false,R(49*s,-30,-66,31,30),R(37*s,-13,-39,43,28),
                R(33*s,offset,-13,43,21),R(31*s,offset,7,37,15));
            Loft(Leather,Y,true,R(49*s,-27,-68,25,26),R(40*s,-14,-49,35,25),
                R(37*s,offset,-28,36,23));
            for (int i = 0; i < 4; ++i)
            {
                float y = (pinch ? 14 : 30) - i * 21, z = pinch ? 11 : 29;
                if (pinch && i > 0) y -= 5;
                float r = i == 3 ? 8 : 10;
                float tip = pinch ? -10 : i == 3 ? -13 : -25;
                Loft(Fabric,Y,false,R(38*s,y,-13,r,13),R(33*s,y,7,r,12),
                    R(18*s,y,z,r,11),R(0,y,z+3,r,10),
                    R(tip*s,y,z-3,r,10),R((tip-2)*s,y,z-15,r-2,7));
                Rod(Leather,V(43*s,y,-13),V(40*s,y,3),r);
                Rod(Stitch,V(45*s,y,-11),V(45*s,y,-8),r-.6f);
            }
            if (pinch)
            {
                Loft(Leather,Y,false,R(37,1,-44,16,15),R(26,14,-31,13,12),
                    R(20,21,-17,11,10),R(17,22,-4,8,8));
                return;
            }
            Loft(Leather,Y,false,R(31*s,7,-47,19,18),R(12*s,20,-38,16,14),
                R(-11*s,29,-27,13,13),R(-23*s,35,-9,11,11),R(-24*s,33,7,8,8));
        }
    }
}
