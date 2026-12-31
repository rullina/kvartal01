#if KVARTAL_ONE_MAP
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class OneMapGuide
    {
        readonly int[] hits = new int[3];
        readonly CourtyardHudLabel board = new();
        D1Session session;
        int EngineIndex => lane && lane.Visible ? lane.Slot : -1;
        public int StandHits => EngineIndex < 0 ? 0 : hits[EngineIndex];
        float flashed;
        int engineAtHit=-1;
        string result;

        void Score(BulletHitInfo hit)
        {
            foreach (var actor in game.Lanes)
                if (actor.Owns(hit.Collider)) { game.AimLane(actor); break; }
            int id=EngineIndex;
            if (id<0 || !lane.NearStand || pilot.IsDriving) return;
            if(!lane.Owns(hit.Collider)) return;
            string weapon=hit.Source switch
            {
                "arrow"=>"Стрела", "bolt"=>"Болт", "knife"=>"Нож", "rifle"=>"Пуля", _=>null
            };
            if (weapon==null) return;
            hits[id]++;
            flashed=Time.time+2.25f;
            result=weapon + "   ·   Попадание";
            engineAtHit=id;
        }

        void LabelLanes()
        {
            float factor=CourtyardHudLayout.Current.Factor;
            foreach(var station in game.Lanes)
            {
                if (!station.Visible) continue;
                var p=game.Range.View.WorldToScreenPoint(station.Lane+Vector3.up*2.19f);
                if (p.z<1.8f || p.z>11 || p.x<100*factor || p.x>Screen.width-100*factor) continue;
                float y=(Screen.height-p.y)/factor;
                if (y<100 || y>CourtyardHudLayout.Current.Height-100) continue;
                float width=station.Slot==2 ? 157 : 110;
                float x=p.x/factor-width*.5f;
                if (y<280 && x<210) x=210;
                if (y<CourtyardHudLayout.Current.Height*.34f && x+width>CourtyardHudLayout.Current.Width*.75f) continue;
                var rect=new Rect(x,y-14,width,28);
                Color colour=station.Slot==0 ? new Color32(132,207,255,255) : station.Slot==1 ? Teal : Ochre;
                var matrix=GUI.matrix;
                GUI.matrix=Matrix4x4.Scale(new Vector3(factor,factor,1));
                Block(rect,Sheet);
                Block(new Rect(rect.x,rect.y,3,28),colour);
                Text(rect,station.Slot==2 ? station.Engine : "ARSA  ·  "+(station.Slot+1),14,colour,TextAnchor.MiddleCenter,true);
                GUI.matrix=matrix;
            }
        }

        void PaintBoard()
        {
            if (EngineIndex<0) return;
            LabelLanes();
            bool held=lane.Pinned;
            string top=engineAtHit==EngineIndex && flashed>Time.time ? result : "Попадания";
            string panel=held ? "Крепление активно" : lane.Reaction ?? (lane.Panel && lane.Panel.activeSelf ? "Стена поднята" : "Стена убрана");
            string life=lane.Alive ? $"Жив   ·   {Mathf.CeilToInt(lane.Life)} %" : "Выбыл";
            board.Draw(new Rect(20,165,183,100),$"{top}   ·   {StandHits}\n{lane.Engine}\n{life}\n{panel}",15,TextAnchor.MiddleLeft);
        }

        // Same north-up geometry as M. The ochre leg ends before the school footpath.
        void PaintNavigator(float top)
        {
            if (!plan || !city.Online) return;
            const float width=220, height=147;
            var matrix=GUI.matrix;
            var color=GUI.color;
            float ratio=CourtyardHudLayout.Current.Factor;
            GUI.matrix=Matrix4x4.Scale(new Vector3(ratio,ratio,1));
            GUI.color=Color.white;
            Block(new Rect(20,top,224,height+4),Sheet);
            GUI.matrix=GUI.matrix*Matrix4x4.Translate(new Vector3(22,top+2,0));
            try
            {
                float zoom=pilot.IsDriving ? 1.26f : 2.05f;
                Vector2 origin=TavdaWorld.Plot(Position);
                var centre=new Vector2(width*.5f,height*.5f);
                Vector2 Here(Vector3 pos) => centre+(TavdaWorld.Plot(pos)-origin)*zoom;
                var r=new Rect(0,0,width,height);
                var view=new Rect((origin.x-centre.x/zoom)/1800,1-(origin.y+centre.y/zoom)/1200,width/(1800*zoom),height/(1200*zoom));
                GUI.DrawTextureWithTexCoords(r,plan,view,false);
                bool toBay=Destination>=6 && Distance(Stop(Destination),spine[park])<12;
                if (Destination==0 || Destination==1 || toBay)
                {
                    var bounds=new Rect(3,3,width-6,height-6);
                    var a=Here(spine[0]);
                    for (int i=1;i<spine.Length;i++)
                    {
                        var b=Here(spine[i]);
                        if (TavdaWorld.ClipMapSegment(bounds,a,b,out var from,out var to))
                        {
                            Line(from,to,5,Sheet);
                            Line(from,to,2,i<=park ? Ochre : Teal);
                        }
                        a=b;
                    }
                }
                for(int i=0;i<Names.Length;i++)
                {
                    if (i==2 && Destination!=2 || (i==6 && pilot.ActiveCar==niva) || (i==7 && pilot.ActiveCar==patrol)) continue;
                    var p=Here(Stop(i));
                    if(!new Rect(8,9,width-16,height-18).Contains(p)) continue;
                    if(i==Destination || i<=1 || i>=6)
                    {
                        Block(new Rect(p.x-8,p.y-8,16,16),i==Destination?Teal:Sheet);
                        Text(new Rect(p.x-8,p.y-9,16,18),(i+1).ToString(),12,i==Destination?Sheet:LightText,TextAnchor.MiddleCenter,true);
                    }
                }
                if (Destination>=0 && !r.Contains(Here(Stop(Destination))))
                {
                    Vector2 d=Here(Stop(Destination))-centre;
                    float k=Mathf.Max(Mathf.Abs(d.x)/(centre.x-8),Mathf.Abs(d.y)/(centre.y-8));
                    Vector2 p=centre+d/k;
                    Block(new Rect(p.x-5,p.y-5,10,10),Sheet);
                    Block(new Rect(p.x-3,p.y-3,6,6),Teal);
                }
                float yaw=game.Range.View.transform.eulerAngles.y*Mathf.Deg2Rad;
                Vector2 head=new Vector2(-Mathf.Sin(yaw),Mathf.Cos(yaw));
                var across=new Vector2(-head.y,head.x);
                var tip=centre+head*10;
                for(int side=-1;side<=1;side+=2)
                {
                    var basePoint=centre+across*(side*5)-head*5;
                    Line(basePoint,tip,6,Sheet);
                }
                Line(centre-across*5-head*5,tip,3,LightText);
                Line(centre+across*5-head*5,tip,3,LightText);
                Line(centre,tip,3,LightText);
                Block(new Rect(width-25,5,20,23),Sheet);
                Text(new Rect(width-25,5,20,23),"С",13,LightText,TextAnchor.MiddleCenter,true);
                Block(new Rect(5,height-26,87,21),Sheet);
                Text(new Rect(11,height-26,37,21),"20 м",12,LightText);
                Block(new Rect(87-20*zoom,height-16,20*zoom,2),Teal);
            }
            finally
            {
                GUI.matrix=matrix;
                GUI.color=color;
            }
        }
    }
}
#endif
