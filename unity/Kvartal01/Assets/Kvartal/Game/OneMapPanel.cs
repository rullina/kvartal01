#if KVARTAL_ONE_MAP
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game
{
    public sealed partial class OneMapGuide
    {
        Texture2D plan;
        bool wide;
        GUIStyle type;
        static readonly Color Sheet = new Color32(13,29,34,253);
        static readonly Color Subtle = new Color32(26,48,54,252);
        static readonly Color Teal = new Color32(106,225,201,255);
        static readonly Color Ochre = new Color32(255,196,103,255);
        static readonly Color Quiet = new Color32(202,219,218,255);
        static readonly Color LightText = new Color32(238,244,239,255);
        static readonly Rect MapBox = new Rect(416,89,816,555);
        static readonly Rect Track = new Rect(48,587,158,48);
        static readonly Rect Travel = new Rect(216,587,178,48);
        static readonly Rect Zoom = new Rect(965,36,196,38);
        static readonly Rect Back = new Rect(1171,36,61,38);
        static readonly Rect LocalMap = new Rect(655,681,148,100.66f);
        static readonly Rect FullMap = new Rect(309,600,882,600);
        static Rect Row(int i) => new Rect(48,91+60*i,346,56);
        Rect Visible => wide ? FullMap : LocalMap;
        Rect Picture => MapBox;
        float Ratio => Picture.width / Visible.width;
        Vector2 Point(Vector3 pos) => Picture.position + (TavdaWorld.Plot(pos)-Visible.position)*Ratio;
        bool InLocal(Vector3 pos) => LocalMap.Contains(TavdaWorld.Plot(pos));
        static float Scale => Mathf.Min(Screen.width * .78f / 1280f, Screen.height / 720f);
        static Vector2 Origin => new Vector2((Screen.width*.78f-1280*Scale)*.5f,(Screen.height-720*Scale)*.5f);
        static Vector2 Pointer
        {
            get
            {
                if (ReplayWindow.Virtual || Mouse.current==null) return new Vector2(-1,-1);
                Vector2 p=Mouse.current.position.ReadValue();
                return (new Vector2(p.x,Screen.height-p.y)-Origin)/Scale;
            }
        }

        void SelectPoint(int i)
        {
            choice=i;
            if (!InLocal(Stop(i))) wide=true;
        }

        void MapInput(Keyboard keys)
        {
            bool click=Mouse.current?.leftButton.wasPressedThisFrame==true;
            var ptr=Pointer;
            if (keys.mKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame ||
                (click && Back.Contains(ptr)))
            {
                Toggle(false);
                return;
            }
            if (keys.f7Key.wasPressedThisFrame) { modules=true; return; }
            if (keys.tabKey.wasPressedThisFrame || (click && Zoom.Contains(ptr))) wide=!wide;
            if (keys.f5Key.wasPressedThisFrame) { Toggle(false); hidden=false; credits=true; return; }
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame)
                SelectPoint((choice+Names.Length-1)%Names.Length);
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame)
                SelectPoint((choice+1)%Names.Length);
            for (int i=0;i<Names.Length;i++)
            {
                if (keys[(Key)((int)Key.Digit1+i)].wasPressedThisFrame || (click && Row(i).Contains(ptr)))
                    SelectPoint(i);
            }
            if (click && Picture.Contains(ptr))
            {
                float best=24;
                int nearest=-1;
                for (int i=0;i<Names.Length;i++)
                {
                    float d=Vector2.Distance(Point(Stop(i)),ptr);
                    if (d>=best) continue;
                    nearest=i;
                    best=d;
                }
                if (nearest>=0) SelectPoint(nearest);
            }
            if (!Available(choice)) return;
            if (keys.spaceKey.wasPressedThisFrame || (click && Track.Contains(ptr)))
            {
                Destination=choice==Destination ? -1 : choice;
                until=0;
                hidden=false;
                Toggle(false);
            }
            else if (!pilot.IsDriving && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame ||
                (click && Travel.Contains(ptr))))
            {
                pending=choice;
                requestFrame=Time.frameCount;
                hidden=false;
                Toggle(false);
            }
        }

        static void Block(Rect r, Color color)
        {
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=old;
        }
        void Text(Rect r,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft,bool bold=false)
        {
            type ??= new GUIStyle(GUI.skin.label) {font=Resources.Load<Font>("KvartalPauseFont"),
                padding=new RectOffset(0,0,0,0), clipping=TextClipping.Clip, wordWrap=false};
            type.alignment=align;
            type.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
            type.normal.textColor=color;
            type.fontSize=size;
            GUI.Label(r,value,type);
        }
        static void Line(Vector2 a,Vector2 b,float thickness,Color c)
        {
            Vector2 d=b-a;
            if (d.sqrMagnitude < .00001f) return;
            var old=GUI.matrix;
            try
            {
                GUI.matrix=TavdaWorld.MapStroke(old,a,b);
                Block(new Rect(0,-thickness*.5f,d.magnitude,thickness),c);
            }
            finally { GUI.matrix=old; }
        }
        void Button(Rect box, string caption, bool primary=false, bool disabled=false)
        {
            Color fill=primary ? Teal : Subtle;
            if (box.Contains(Pointer) && !disabled) fill=primary ? LightText : new Color(.18f,.31f,.32f);
            Block(box,fill);
            Text(box,caption,15,disabled ? Quiet : primary ? Sheet : LightText,TextAnchor.MiddleCenter,primary);
        }
        void Tag(Vector2 p,string value,Color c,bool right=false)
        {
            type.fontSize=14;
            type.fontStyle=FontStyle.Bold;
            float w=Mathf.Ceil(type.CalcSize(new GUIContent(value)).x)+18;
            var box=new Rect(right?p.x+15:p.x-w-15,p.y-13,w,26);
            if (box.xMin < Picture.x || box.xMax>Picture.xMax) box.x=right?p.x-w-15:p.x+15;
            box.y=Mathf.Clamp(box.y,Picture.y+6,Picture.yMax-32);
            Block(box,Sheet);
            Text(box,value,14,c,TextAnchor.MiddleCenter,true);
        }

        bool modules;
        static readonly Rect RoadPose = new Rect(91, 650, 318, 42);
        static readonly Rect LimbButton = new Rect(420, 650, 340, 42);
        static readonly Rect AnimalButton = new Rect(771, 650, 416, 42);
        bool OpenDog => game.Fauna.DogBody.Backend == Predators.QuadrupedBackend.OpenDelirium;
        bool Severing => game.NativeActors[0].DismembermentEnabled;
        static readonly Rect CarsButton=new Rect(91,587,234,48);
        static readonly string[] ModuleNames={"ARSA  ·  1", "ARSA  ·  2", "Open Delirium++", "Укрытия", "Животные",
            "Материалы", "Прохожие", "Ярик", "Огонь вне сектора"};
        static readonly string[] Detail={"В штатском и съёмная стенка", "Боец в броне   ·   H — потянуть",
            "Взрослый в штатском   ·   H — потянуть", "Три бетонных блока и стекло", "Овчарка и волк",
            "Стекло, дерево, кирпич и ящики", "Три взрослых пешехода", "Спутник у ворот школы",
            "Только если включена атака"};
        static Rect Card(int i) => new Rect(91+369*(i%3),175+135*(i/3),358,123);
        static readonly Rect DrillButton=new Rect(459,77,197,44);
        static readonly Rect GroundButton=new Rect(668,77,203,44);
        static readonly Rect MudButton=new Rect(303,77,146,44);
        static readonly Rect RoadButton=new Rect(883,77,304,44);
        static readonly Rect RestartButton=new Rect(690,587,269,48);
        double confirmUntil;
        bool Confirming => Time.realtimeSinceStartupAsDouble<confirmUntil;
        void ModuleInput(Keyboard k)
        {
            bool click=Mouse.current?.leftButton.wasPressedThisFrame==true;
            if (game.Mud && (k.jKey.wasPressedThisFrame || click && MudButton.Contains(Pointer)))
            {
                confirmUntil=0;
                game.Mud.Toggle();
                return;
            }
            if (k.lKey.wasPressedThisFrame || click && RoadPose.Contains(Pointer))
            {
                confirmUntil=0;
                if(game.RoadActive) foreach(var actor in game.Road) actor.TripOnRoad();
                return;
            }
            if(k.xKey.wasPressedThisFrame || click && LimbButton.Contains(Pointer))
            {
                confirmUntil=0;
                bool enable=!Severing;
                foreach(var actor in game.NativeActors) actor.DismembermentEnabled=enable;
                return;
            }
            if(k.bKey.wasPressedThisFrame || click && AnimalButton.Contains(Pointer))
            {
                confirmUntil=0;
                var a=Predators.QuadrupedBackend.Arsa;
                var o=Predators.QuadrupedBackend.OpenDelirium;
                bool swap=OpenDog;
                game.Fauna.ConfigureBodies(swap?a:o,swap?o:a);
                if (game.Fauna.isActiveAndEnabled) game.Fauna.ResetEncounter();
                return;
            }
            if(k.yKey.wasPressedThisFrame || click && GroundButton.Contains(Pointer))
            {
                confirmUntil=0;
                game.GroundReturn=!game.GroundReturn;
                game.TargetDrill=false;
                return;
            }
            if(k.gKey.wasPressedThisFrame || click && DrillButton.Contains(Pointer))
            {
                confirmUntil=0;
                game.TargetDrill=!game.TargetDrill;
                game.GroundReturn=false;
                return;
            }
            if(k.tKey.wasPressedThisFrame || click && RoadButton.Contains(Pointer))
            {
                confirmUntil=0;
                game.ToggleRoad();
                return;
            }
            if(k.backspaceKey.wasPressedThisFrame || click && RestartButton.Contains(Pointer))
            {
                if(!Confirming) { confirmUntil=Time.realtimeSinceStartupAsDouble+4; return; }
                confirmUntil=0;
                Toggle(false);
                modules=false;
                Checks.GameReplay.ManualReset();
                return;
            }
            if (click || k.anyKey.wasPressedThisFrame) confirmUntil=0;
            if (k.f7Key.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame ||
                click && new Rect(973,587,214,48).Contains(Pointer))
            {
                Toggle(false);
                modules=false;
                return;
            }
            if (k.mKey.wasPressedThisFrame) { modules=false; return; }
            if (k.digit0Key.wasPressedThisFrame || click && CarsButton.Contains(Pointer)) { ToggleCars(); return; }
            for (int i=0;i<ModuleNames.Length;i++)
            {
                if (!(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame || click && Card(i).Contains(Pointer))) continue;
                game.Flip(i);
                if (Destination>=0 && !Available(Destination)) Destination=-1;
                break;
            }
        }

        void PaintModules()
        {
            int depth=GUI.depth;
            var old=GUI.matrix;
            var prior=GUI.color;
            GUI.depth=-240;
            GUI.color=Color.white;
            Block(new Rect(0,0,Screen.width,Screen.height),new Color(.015f,.035f,.042f,.76f));
            GUI.matrix=Matrix4x4.TRS(Origin,Quaternion.identity,new Vector3(Scale,Scale,1));
            try
            {
                Block(new Rect(61,56,1158,653),Sheet);
                Text(new Rect(91,76,202,54),"Школа № 1",29,LightText,TextAnchor.MiddleLeft,true);
                Text(new Rect(91,126,1100,28),"Y — отвечает только тот, в кого вы попали. G — раненые стреляют по мишени. Оба режима изначально выключены.",17,Quiet);
                if(game.Mud) Button(MudButton,game.Mud.Active ? "J   Грязь   ВКЛ" : "J   Грязь   ВЫКЛ",game.Mud.Active);
                Button(DrillButton,"G   Мишень   ·   "+(game.TargetDrill?"ВКЛ":"ВЫКЛ"),game.TargetDrill);
                Button(GroundButton,"Y   Ответ   ·   "+(game.GroundReturn?"ВКЛ":"ВЫКЛ"),game.GroundReturn);
                Button(RoadButton,"T   Люди на дороге   ·   "+(game.RoadActive?"ВКЛ":"ВЫКЛ"),game.RoadActive);
                for(int i=0;i<ModuleNames.Length;i++)
                {
                    Rect box=Card(i);
                    bool on=game.Installed(i);
                    bool unavailable=i==8 && game.Team.Officers.Count==0;
                    Block(box,!unavailable && box.Contains(Pointer) ? new Color(.16f,.29f,.31f) : Subtle);
                    Block(new Rect(box.x,box.y,box.width,3),on ? Teal : new Color(.27f,.37f,.37f));
                    Text(new Rect(box.x+17,box.y+11,70,26),"0"+(i+1),15,Quiet);
                    Text(new Rect(box.xMax-146,box.y+11,128,26),unavailable ? "НЕДОСТУПНО" : on ? "ВКЛ" : "ВЫКЛ",14,on ? Teal : Quiet,TextAnchor.MiddleRight,true);
                    Text(new Rect(box.x+17,box.y+39,326,36),ModuleNames[i],22,LightText,TextAnchor.MiddleLeft,true);
                    Text(new Rect(box.x+17,box.y+79,330,30),unavailable ? "На поле нет патруля" : Detail[i],15,Quiet);
                }
                Button(RoadPose,"L   Подсечка на дороге",false,!game.RoadActive);
                Button(LimbButton,"X   Отделение конечностей   ·   "+(Severing?"ВКЛ":"ВЫКЛ"),Severing);
                Button(AnimalButton,OpenDog ? "B   Поменять   ·   Пёс Open++   /   Волк ARSA" :
                    "B   Поменять   ·   Пёс ARSA   /   Волк Open++");
                Button(CarsButton,"0   Машины    ·    "+(CarsVisible?"ВКЛ":"ВЫКЛ"),CarsVisible,!CanChangeCars);
                string hint=CanChangeCars ? "F2   К стенкам      F9   Сброс бойца" :
                    CarsVisible ? "Остановитесь и выйдите из машины" : "Отойдите от места стоянки на три метра";
                Text(new Rect(350,585,340,50),Confirming ? "Вернуть всех и обнулить прогресс?" : hint,15,Confirming ? Ochre : Quiet);
                Button(RestartButton,Confirming ? "Ещё раз для сброса" : "Backspace   Сброс района",Confirming);
                Button(new Rect(973,587,214,48),"F7   Продолжить",true);
            }
            finally { GUI.depth=depth; GUI.matrix=old; GUI.color=prior; }
        }

        void PaintMap()
        {
            int depth=GUI.depth;
            var old=GUI.matrix;
            var prior=GUI.color;
            GUI.depth=-240;
            GUI.color=Color.white;
            Block(new Rect(0,0,Screen.width,Screen.height),new Color(.015f,.035f,.042f,.85f));
            GUI.matrix=Matrix4x4.TRS(Origin,Quaternion.identity,new Vector3(Scale,Scale,1));
            try
            {
                Block(new Rect(24,18,1232,684),Sheet);
                Block(new Rect(48,39,5,33),Teal);
                Text(new Rect(68,32,212,46),"КВАРТАЛ  01",27,LightText,TextAnchor.MiddleLeft,true);
                Text(new Rect(273,36,140,38),"ТАВДА",16,Teal);
                Text(new Rect(416,36,530,38),wide ? "Школа и дорога   /   300 × 600 м" : "Спортплощадка   /   Школа № 1",20,LightText);
                Button(Zoom,wide ? "Tab   Ближе" : "Tab   Дорога");
                Button(Back,"Esc");
                for (int i=0;i<Names.Length;i++)
                {
                    Rect row=Row(i);
                    bool pick=i==choice;
                    if (pick || row.Contains(Pointer)) Block(row,pick ? new Color(.12f,.26f,.26f) : Subtle);
                    Block(new Rect(row.x,row.y+1,pick?4:1,row.height-2),pick ? Teal : Subtle);
                    Text(new Rect(row.x+12,row.y,28,row.height), (i+1).ToString("00"),15,pick ? Teal : Quiet,TextAnchor.MiddleCenter);
                    Text(new Rect(row.x+51,row.y+3,221,26),Names[i],17,LightText,TextAnchor.MiddleLeft,pick);
                    Text(new Rect(row.x+51,row.y+27,268,24), Available(i) ? (i==6 && game.Mud && game.Mud.Active ? "Грязь позади Нивы" : Subtitles[i]) : "Выключено   ·   F7",14,Available(i) ? Quiet : Ochre);
                    float d=Distance(Position,Stop(i));
                    Text(new Rect(row.xMax-82,row.y+4,70,25),d<3 ? "здесь" : $"{d:0} м",14,pick?Teal:Quiet,TextAnchor.MiddleRight);
                }
                Button(Track,Destination==choice ? "Пробел   Снять" : "Пробел   Вести");
                Button(Travel,pilot.IsDriving ? "Выйдите из машины" : "Enter   Перейти",!pilot.IsDriving,pilot.IsDriving);
                Block(MapBox,new Color(.07f,.13f,.15f));
                var pic=Picture;
                var crop=Visible;
                GUI.DrawTextureWithTexCoords(pic,plan,new Rect(crop.x/1800f,1-crop.yMax/1200f,crop.width/1800f,crop.height/1200f),false);
                var grid=new Color(.60f,.84f,.78f,.15f);
                for (int i=0;i<=1800;i+=300)
                {
                    if (i>=crop.x && i<crop.xMax) Block(new Rect(pic.x+(i-crop.x)*Ratio,pic.y,1,pic.height),grid);
                    if (i>=crop.y && i<crop.yMax) Block(new Rect(pic.x,pic.y+(i-crop.y)*Ratio,pic.width,1),grid);
                }
                var bounds=new Rect(pic.x+3,pic.y+3,pic.width-6,pic.height-6);
                for (int pass=0;pass<2;pass++)
                {
                    var prev=Point(spine[0]);
                    for (int i=1;i<spine.Length;i++)
                    {
                        var point=Point(spine[i]);
                        if (TavdaWorld.ClipMapSegment(bounds,prev,point,out var from,out var to))
                            Line(from,to,pass==0 ? 6 : 3,pass==0 ? Sheet : i<=park ? Ochre : Teal);
                        prev=point;
                    }
                }
                for(int i=0;i<Names.Length;i++)
                {
                    if (i==choice || !Available(i)) continue;
                    if (wide && ((i>0 && i<6) || (i==7 && Distance(Stop(6),Stop(7))<20))) continue;
                    Marker(i,false);
                }
                if (Available(choice)) Marker(choice,true);
                if (wide)
                {
                    if (choice==0 || choice>=6) Tag(Point(Stop(1)),"Спортплощадка",LightText,true);
                    if (choice<6 && CarsVisible) Tag(Point(spine[park]),"Стоянка",Teal,false);
                }
                Vector2 here=Point(Position);
                if (pic.Contains(here))
                {
                    float yaw=game.Range.View.transform.eulerAngles.y*Mathf.Deg2Rad;
                    Vector2 look=new Vector2(-Mathf.Sin(yaw),Mathf.Cos(yaw));
                    if (TavdaWorld.ClipMapSegment(bounds,here,here+look*20,out var from,out var to))
                    {
                        Line(from,to,6,Sheet);
                        Line(from,to,3,LightText);
                    }
                    Block(new Rect(here.x-7,here.y-7,14,14),Sheet);
                    Block(new Rect(here.x-4,here.y-4,8,8),LightText);
                }
                Vector2 compass=new Vector2(pic.xMax-32,pic.y+42);
                Block(new Rect(compass.x-17,compass.y-32,34,64),Sheet);
                Text(new Rect(compass.x-15,compass.y-29,30,20),"С",14,LightText,TextAnchor.MiddleCenter,true);
                Line(compass+Vector2.up*20,compass-Vector2.up*5,2,LightText);
                Line(compass-new Vector2(6,-4),compass-Vector2.up*6,2,Teal);
                Line(compass+new Vector2(6,4),compass-Vector2.up*6,2,Teal);
                float span=wide ? 100 : 20;
                Block(new Rect(pic.x+13,pic.yMax-38,span*Ratio+18,30),Sheet);
                Block(new Rect(pic.x+22,pic.yMax-15,span*Ratio,2),LightText);
                Text(new Rect(pic.x+22,pic.yMax-38,100,24),$"{span:0} м",13,LightText);
                Text(new Rect(48,649,360,32),"1–8   Выбор       F7   Модули       M   Закрыть",15,Quiet);
                Text(new Rect(416,649,295,32),"Дорога к школе",15,LightText);
                Block(new Rect(586,664,29,3),Ochre);
                Text(new Rect(627,649,98,32),"на машине",14,Quiet);
                Block(new Rect(736,664,29,3),Teal);
                Text(new Rect(777,649,78,32),"пешком",14,Quiet);
                Text(new Rect(868,649,364,32),"© OpenStreetMap contributors   ·   F5   Источники",13,Quiet,TextAnchor.MiddleRight);
            }
            finally { GUI.depth=depth; GUI.matrix=old; GUI.color=prior; }
        }

        void Marker(int i,bool active)
        {
            Vector2 p=Point(Stop(i));
            if (!Picture.Contains(p)) return;
            Color ink=active ? Teal : i==Destination ? Ochre : Quiet;
            if (active && Vector2.Distance(p,Point(Position))<22)
            {
                Block(new Rect(p.x-4,p.y-4,8,8),ink);
                Tag(p,$"{i+1:00}   {Names[i]}",ink,i>=3);
                return;
            }
            if (!wide && !active)
            {
                var pin=new Rect(p.x-11,p.y-11,22,22);
                Block(pin,Sheet);
                Text(pin,(i+1).ToString(),14,ink,TextAnchor.MiddleCenter,true);
                return;
            }
            float size=active ? 22 : 12;
            var rect=new Rect(p.x-size*.5f,p.y-size*.5f,size,size);
            Block(rect,Sheet);
            if (active)
            {
                Block(new Rect(rect.x+1,rect.y+1,size-2,size-2),ink);
                Text(rect,(i+1).ToString(),14,Sheet,TextAnchor.MiddleCenter,true);
                Tag(p,Names[i],ink,i>=3);
            }
            else Block(new Rect(p.x-3,p.y-3,6,6),ink);
        }
    }
}
#endif
