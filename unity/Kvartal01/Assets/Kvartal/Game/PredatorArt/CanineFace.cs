namespace Kvartal.Game.PredatorArt
{
    internal sealed partial class CanineSkin
    {
        void Face()
        {
            int mask = wolf ? guard : Lip;
            Loft(24,false,
                new Ring(790,450,70,76,3,guard,cream),
                new Ring(785,510,110,109,3,guard,cream),
                new Ring(788,561,119,121,3,guard,cream),
                new Ring(792,603,109,110,3,guard,cream),
                new Ring(789,635,89,90,3,mask,cream),
                new Ring(780,662,65,55,3,mask,cream),
                new Ring(770,707,56,40,3,mask,wolf ? cream : 0x524035),
                new Ring(766,760,51,35,3,mask,wolf ? cream : Lip),
                new Ring(767,791,41,28,3,Lip),
                new Ring(772,806,29,19,3,Black));
            Loft(16,false,
                new Ring(779,783,32,20,3,Black),
                new Ring(778,805,38,23,3,0x343338),
                new Ring(776,817,29,17,3,Black));
            // Upper lip, lower jaw and tongue are separate so the gape stays dark.
            Loft(16,false,new Ring(739,601,69,35,3,Lip),
                new Ring(740,671,59,15,3,Black),
                new Ring(739,756,52,11,3,Black),
                new Ring(746,789,39,8,3,Lip));
            Loft(16,false,new Ring(723,553,65,39,4,guard,cream),
                new Ring(707,617,67,35,4,Lip,cream),
                new Ring(707,669,52,26,4,Lip,cream),
                new Ring(709,746,43,20,4,Lip,wolf ? cream : guard),
                new Ring(712,783,28,15,4,Lip,guard));
            Loft(14,false,new Ring(732,620,41,14,4,0x612e35),
                new Ring(729,706,37,9,4,Pink),new Ring(726,769,18,5,4,Pink));
            for (int side=-1;side<=1;side+=2)
            {
                int ear=side<0 ? 5 : 6;
                if (wolf)
                {
                    Loft(14,true,
                        new Ring(1001,516,5,6,ear,saddle,guard,side*103),
                        new Ring(982,516,18,15,ear,saddle,guard,side*100),
                        new Ring(918,532,42,28,ear,flank,guard,side*86),
                        new Ring(864,540,52,34,ear,cream,guard,side*75),
                        new Ring(838,539,34,23,ear,guard,flank,side*70));
                    Loft(10,true,
                        new Ring(979,530,3,3,ear,Lip,x:side*101),
                        new Ring(913,562,29,7,ear,0x55403b,x:side*86),
                        new Ring(880,570,26,6,ear,guard,x:side*77));
                    // Layered cheek ruffs taper backwards.
                    for (int k=0;k<3;k++)
                        Loft(10,false,
                            new Ring(751-36*k,444+16*k,4,6,3,flank,cream,side*(142-6*k)),
                            new Ring(783-30*k,526,35,43,3,flank,cream,side*(108-4*k)),
                            new Ring(783-21*k,609,30,35,3,guard,cream,side*79),
                            new Ring(784-14*k,646,14,17,3,cream,x:side*70));
                }
                else
                {
                    Loft(14,true,
                        new Ring(917,543,15,23,ear,saddle,guard,side*96),
                        new Ring(893,549,49,57,ear,saddle,guard,side*109),
                        new Ring(852,551,35,66,ear,saddle,Lip,side*137),
                        new Ring(779,534,22,57,ear,guard,Lip,side*146),
                        new Ring(731,513,8,19,ear,Lip,x:side*137));
                }

                // Orbital rim, iris, pupil, corneal glint and angled brow.
                int x=side*63;
                Loft(16,false,new Ring(822,618,29,19,3,guard,x:x),
                    new Ring(817,651,22,13,3,Lip,x:x),
                    new Ring(817,665,15,10,3,Black,x:x));
                int iris=wolf ? 0xe6ab46 : 0x965024;
                Loft(14,false,new Ring(817,662,11,9,3,iris,x:x),
                    new Ring(817,668,9,8,3,iris,x:x));
                Loft(12,false,new Ring(817,667,6,8,3,Black,x:x),
                    new Ring(817,670,5,6,3,Black,x:x));
                Loft(8,false,new Ring(820,668,2,2,3,Ivory,x:x-4),
                    new Ring(820,671,1,1,3,Ivory,x:x-4));
                Loft(12,false,new Ring(845,601,33,19,3,guard,flank,side*71),
                    new Ring(837,641,25,12,3,guard,flank,side*62),
                    new Ring(831,658,14,6,3,flank,cream,side*48));
                Loft(10,false,new Ring(781,813,10,7,3,0x080709,x:side*18),
                    new Ring(782,819,7,4,3,0x080709,x:side*18));
                Loft(10,true,new Ring(735,751,9,10,3,Ivory,x:side*37),
                    new Ring(721,754,7,8,3,Ivory,x:side*37),
                    new Ring(702,749,2,2,3,Ivory,x:side*35));
                Loft(10,true,new Ring(745,764,2,2,4,Ivory,x:side*28),
                    new Ring(720,762,7,8,4,Ivory,x:side*28));
                for (int k=0;k<4;k++)
                    Loft(7,true,new Ring(734,675+k*16,6,7,3,Ivory,x:side*(46-k*2)),
                        new Ring(719,676+k*16,2,2,3,Ivory,x:side*(46-k*2)));
            }
        }
    }
}
