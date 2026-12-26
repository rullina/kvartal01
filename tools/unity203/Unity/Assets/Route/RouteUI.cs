using System;
using System.IO;
using UnityEngine;

namespace Kvartal.Route
{
    // Same actions for mouse, keyboard and the in-player test.
    internal enum Choice { New, Continue, Resume, Retry, Options, Title, Quit, Confirm, Cancel,
        Fov, Look, Invert, Volume, Marker, Back }

    internal sealed class RouteUI
    {
        static readonly Choice[] Title = {Choice.New,Choice.Continue,Choice.Options,Choice.Quit};
        static readonly Choice[] Pause = {Choice.Resume,Choice.Options,Choice.Retry,Choice.Title,Choice.Quit};
        static readonly Choice[] Confirm = {Choice.Confirm,Choice.Cancel};
        static readonly Choice[] Options = {Choice.Fov,Choice.Look,Choice.Invert,Choice.Volume,Choice.Marker,Choice.Back};
        const string Pref = "Route01.";
        readonly RouteGame game;
        readonly Texture2D shade;
        GUIStyle label;
        float scale, width, height;
        Choice[] rows;
        int current;
        int held = -1;
        bool hasFile, marker;
        public float Fov { get; private set; }
        public float Sensitivity { get; private set; }
        public bool Invert { get; private set; }
        public Choice Selected => rows[current];

        static readonly Color Paper = new Color32(244,241,231,255);
        static readonly Color Muted = new Color32(185,197,202,255);
        static readonly Color Accent = new Color32(255,193,99,255);
        static readonly Color Ink = new Color32(8,19,25,255);
        static readonly Color Panel = new Color32(17,35,43,218);
        static readonly Color PanelDark = new Color32(6,17,23,214);

        public RouteUI(RouteGame owner)
        {
            game = owner;
            // Horizontal 94° -> ~62° vertical at 16:9.
            Fov = Mathf.Clamp(PlayerPrefs.GetFloat(Pref+"Fov",94),70,110);
            Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Pref+"Look",2),.2f,6);
            marker = PlayerPrefs.GetInt(Pref+"Marker",1)!=0;
            Invert = PlayerPrefs.GetInt(Pref+"Invert",0)!=0;
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(Pref+"Volume",.8f));
            shade = new Texture2D(256,1,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
            for (int i=0; i<256; i++)
            {
                Color c = Ink;
                c.a = .06f+.93f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(24,224,i)));
                shade.SetPixel(i,0,c);
            }
            shade.Apply(false,true);
        }

        public void Dispose() => UnityEngine.Object.Destroy(shade);

        void Show(Choice[] items, int focus)
        {
            rows = items;
            current = focus;
            held = -1;
        }

        public void Reset()
        {
            hasFile = File.Exists(game.FileName);
            if (game.Run.Paused) Show(Pause,0);
            else Show(Title,game.Run.Stored ? 1 : 0);
        }

        public bool Enabled(Choice item)
        {
            if (item==Choice.Continue) return game.Run.Stored;
            if (item==Choice.Retry) return game.Run.CanRetry;
            return true;
        }

        public void Select(Choice item)
        {
            if (game.Busy || Array.IndexOf(rows,item)<0 || !Enabled(item)) return;
            switch (item)
            {
                case Choice.New:
                    if (hasFile) Show(Confirm,1);
                    else game.Begin(false);
                    break;
                case Choice.Confirm: game.Begin(false); break;
                case Choice.Cancel: Reset(); break;
                case Choice.Continue: game.Begin(true); break;
                case Choice.Options: Show(Options,0); break;
                case Choice.Marker: marker = !marker; break;
                case Choice.Invert: Invert = !Invert; break;
                case Choice.Back:
                    if (!game.Verifying)
                    {
                        PlayerPrefs.SetFloat(Pref+"Fov",Fov);
                        PlayerPrefs.SetFloat(Pref+"Look",Sensitivity);
                        PlayerPrefs.SetInt(Pref+"Marker",marker ? 1 : 0);
                        PlayerPrefs.SetInt(Pref+"Invert",Invert ? 1 : 0);
                        PlayerPrefs.SetFloat(Pref+"Volume",AudioListener.volume);
                        PlayerPrefs.Save();
                    }
                    Reset();
                    current = Array.IndexOf(rows,Choice.Options);
                    break;
                case Choice.Resume: game.Pause(false); break;
                case Choice.Retry: game.Retry(); break;
                case Choice.Title: game.BackToTitle(); break;
                case Choice.Quit: Application.Quit(); break;
            }
        }

        public void Keys()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (rows==Options) Select(Choice.Back);
                else if (rows==Confirm) Select(Choice.Cancel);
                else if (rows==Pause) Select(Choice.Resume);
                return;
            }
            if (rows==Pause && Input.GetKeyDown(KeyCode.B)) { Select(Choice.Retry); return; }
            int dir = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -1 :
                Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : 0;
            if (dir!=0)
                do { current = (current+rows.Length+dir)%rows.Length; } while (!Enabled(Selected));
            int change = Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
            if (rows==Options && change!=0)
            {
                if (Selected==Choice.Invert || Selected==Choice.Marker) Select(Selected);
                else Adjust(Selected,Fraction(Selected)+change/(Selected==Choice.Fov ? 40f : 20f));
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) ||
                Input.GetKeyDown(KeyCode.KeypadEnter)) Select(Selected);
        }

        float Fraction(Choice item) => item switch
        {
            Choice.Fov => Mathf.InverseLerp(70,110,Fov),
            Choice.Look => Mathf.InverseLerp(.2f,6,Sensitivity),
            Choice.Volume => AudioListener.volume,
            _ => -1
        };

        void Adjust(Choice item, float fraction)
        {
            switch (item)
            {
                case Choice.Fov: Fov = Mathf.Round(Mathf.Lerp(70,110,fraction)); break;
                case Choice.Look: Sensitivity = Mathf.Lerp(.2f,6,fraction); break;
                case Choice.Volume: AudioListener.volume = Mathf.Clamp01(fraction); break;
            }
        }

        string Label(string english, string original) => game.Label(english, original);

        string CheckpointName(RouteSave point) => game.English
            ? (point.Id == PointId.Yard ? "Block A" : "Main stairs")
            : point.Name;

        string Caption(Choice item) => item switch
        {
            Choice.New => Label("New game", "Новая игра"), Choice.Continue => Label("Continue", "Продолжить"),
            Choice.Options => Label("Settings", "Настройки"), Choice.Quit => Label("Exit", "Выход"),
            Choice.Resume => Label("Resume", "Продолжить"), Choice.Retry => Label("Retry from checkpoint", "С контрольной точки"),
            Choice.Title => Label("Main menu", "Главное меню"), Choice.Confirm => Label("Restart", "Начать заново"),
            Choice.Cancel => Label("Cancel", "Отмена"), Choice.Back => Label("Back", "Назад"),
            Choice.Fov => (game.English ? $"Field of view   {Fov:0}°" : $"Поле зрения   {Fov:0}°"),
            Choice.Look => (game.English ? $"Sensitivity   {Sensitivity:0.0}" : $"Мышь   {Sensitivity:0.0}"),
            Choice.Marker => Label("Objective marker       ", "Указатель цели       ")+(marker?Label("Yes", "Да"):Label("No", "Нет")),
            Choice.Invert => Label("Invert Y       ", "Инверсия по Y       ")+(Invert?Label("Yes", "Да"):Label("No", "Нет")),
            Choice.Volume => (game.English ? $"Volume   {AudioListener.volume*100:0}%" : $"Громкость   {AudioListener.volume*100:0}%"),
            _ => ""
        };

        Rect Area(float x,float y,float w,float h) => new Rect(x*scale,y*scale,w*scale,h*scale);

        void Fill(float x,float y,float w,float h,Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(Area(x,y,w,h),Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Text(float x,float y,float w,float h,string value,int size,Color color,bool bold=false,
            TextAnchor align=TextAnchor.MiddleLeft)
        {
            label.fontSize = Mathf.RoundToInt(size*scale);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = color;
            label.alignment = align;
            GUI.Label(Area(x,y,w,h),value,label);
        }

        public void Draw()
        {
            if (label==null)
                label = new GUIStyle(GUI.skin.label) { wordWrap=false, padding = new RectOffset(), richText=false };
            scale = Mathf.Min(Screen.width/1152f,Screen.height/720f);
            if (scale<=0) return;
            width = Screen.width/scale;
            height = Screen.height/scale;
            if (game.Busy || game.Run.Stage==Phase.Title || game.Run.Paused)
            {
                GUI.DrawTexture(Area(0,0,width,height),shade);
                if (game.Busy || game.Run.Paused) Fill(0,0,width,height,new Color(0,.02f,.04f,.44f));
                if (game.Busy) Loading();
                else Menu();
            }
            else Hud();
        }

        void Loading()
        {
            float x = width*.071f;
            Text(x,height-195,600,32,Label("KVARTAL  01     /     ROLL CALL", "КВАРТАЛ  01     /     ПЕРЕКЛИЧКА"),17,Accent,true);
            string caption = game.Run.Stage==Phase.Loading ? Label("Loading Block A", "Загрузка блока А") : Label("Returning to menu", "Возврат в меню");
            Text(x,height-159,670,54,caption,35,Paper,true);
            Text(width-x-170,height-148,170,40,$"{game.Progress*100:0} %",23,Paper,true,TextAnchor.MiddleRight);
            Fill(x,height-82,width-2*x,4,Panel);
            Fill(x,height-82,(width-2*x)*game.Progress,4,Accent);
        }

        void Menu()
        {
            float x = width*.071f, y = (height-556)*.5f;
            bool title = rows==Title;
            Text(x,y,580,28,title?Label("CHAPTER  01     /     ROLL CALL", "ГЛАВА  01     /     ПЕРЕКЛИЧКА"):Label("KVARTAL  01     /     ROLL CALL", "КВАРТАЛ  01     /     ПЕРЕКЛИЧКА"),17,Accent,true);
            if (title)
            {
                Text(x-3,y+33,500,95,Label("KVARTAL", "КВАРТАЛ"),78,Paper,true);
                float length = label.CalcSize(new GUIContent(Label("KVARTAL", "КВАРТАЛ"))).x/scale;
                Text(x+length+11,y+33,128,95,"01",78,Accent,true);
            }
            else
            {
                string heading = rows==Pause ? Label("PAUSED", "ПАУЗА") : rows==Options ? Label("SETTINGS", "НАСТРОЙКИ") : Label("NEW GAME", "НОВАЯ ИГРА");
                Text(x-2,y+32,580,78,heading,56,Paper,true);
                if (rows==Confirm) Text(x,y+115,650,34,Label("Starting a new game will overwrite your save.", "Новая игра заменит текущее сохранение."),22,Paper);
            }
            y += rows==Options ? 135 : 175;
            for (int i=0; i<rows.Length; i++,y+=63)
            {
                var item = rows[i];
                if (item==Choice.Retry && !Enabled(item)) { y-=63; continue; }
                if (Row(i,x,y)) return;
            }
            string footer = title ? game.Error ?? (game.Run.Stored ? Label("Last checkpoint   /   ", "Последняя точка   /   ")+CheckpointName(game.Run.Checkpoint) :
                hasFile ? Label("Save file corrupted", "Сохранение повреждено") : Label("No save file", "Нет сохранения")) :
                rows==Options ? Label("WASD    Walk      Shift    Run      E    Door      B    Retry", "WASD    идти      Shift    бежать      E    дверь      B    повтор") :
                rows==Pause ? Label("Esc    Resume", "Esc    вернуться в игру") : "";
            Text(x,y+16,725,30,footer,18,Muted);
        }

        bool Row(int i,float x,float y)
        {
            const float w = 446;
            var item = rows[i];
            var ev = Event.current;
            bool available = Enabled(item);
            bool hover = available && !game.Verifying && Area(x,y,w,55).Contains(ev.mousePosition);
            bool slider = Fraction(item)>=0;
            if (hover && ev.type==EventType.MouseMove) current = i;
            if (hover && ev.type==EventType.MouseDown && ev.button==0)
            {
                current = held = i;
                if (slider) Adjust(item,(ev.mousePosition.x/scale-x-239)/184);
                ev.Use();
            }
            if (held==i && ev.type==EventType.MouseDrag && slider)
            {
                Adjust(item,(ev.mousePosition.x/scale-x-239)/184);
                ev.Use();
            }
            if (held==i && ev.type==EventType.MouseUp)
            {
                ev.Use();
                held = -1;
                if (hover && !slider) { Select(item); return true; }
            }
            bool active = current==i && available;
            Fill(x,y,w,55,active ? Accent : Panel);
            var ink = active ? Ink : available ? Paper : new Color(.48f,.53f,.55f);
            Text(x+20,y,w-36,55,Caption(item),slider?20:23,ink,true);
            if (slider)
            {
                Fill(x+239,y+26,184,4,active ? new Color(0,0,0,.22f) : Ink);
                Fill(x+239,y+26,184*Fraction(item),4,ink);
                Fill(x+235+184*Fraction(item),y+19,8,18,ink);
            }
            if (!slider && active) Text(x+w-42,y,32,55,">",21,Ink,true);
            return false;
        }

        void Hint(string message,float length)
        {
            Fill((width-length)/2,height-83,length,43,PanelDark);
            Text((width-length)/2,height-83,length,43,message,19,Paper,true,TextAnchor.MiddleCenter);
        }

        // Keep the marker in the safe area, including when the player faces away.
        void Marker(Vector3 target)
        {
            var eye = game.World.eye;
            var local = eye.transform.InverseTransformPoint(target);
            float distance = local.magnitude;
            if (distance<.65f) return;
            Vector3 projected = eye.WorldToScreenPoint(target)/scale;
            var centre = new Vector2(width*.5f,height*.5f);
            var point = new Vector2(projected.x,height-projected.y);
            var delta = point-centre;
            if (local.z<=0) delta = new Vector2(local.x<0 ? -width : width,-local.y/distance*height*.5f);
            float edge = Mathf.Max(Mathf.Abs(delta.x)/(centre.x-58),Mathf.Abs(delta.y)/(centre.y-129));
            if (edge>1) point = centre+delta/edge;
            var matrix = GUI.matrix;
            float rotation = edge>1 ? Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg : 0;
            GUIUtility.RotateAroundPivot(45+rotation,point*scale);
            void Stroke(float size,Color color)
            {
                Fill(point.x+9-size*.5f,point.y-9-size*.5f,size,18+size,color);
                Fill(point.x-9-size*.5f,point.y-9-size*.5f,18+size,size,color);
                if (edge>1) return;
                Fill(point.x-9-size*.5f,point.y-9-size*.5f,size,18+size,color);
                Fill(point.x-9-size*.5f,point.y+9-size*.5f,18+size,size,color);
            }
            Stroke(6,Ink);
            Stroke(3,Accent);
            GUI.matrix = matrix;
            Fill(point.x-30,point.y+19,60,24,PanelDark);
            Text(point.x-30,point.y+19,60,24,(game.English ? $"{Mathf.Max(1,Mathf.RoundToInt(distance))} m" : $"{Mathf.Max(1,Mathf.RoundToInt(distance))} м"),16,Paper,true,TextAnchor.MiddleCenter);
        }

        // Guide to the next turn, without moving or steering the capsule.
        static Vector3 Waypoint(Feet p)
        {
            if (p.Z>13.62f) return new Vector3(15,1.9f,-13.5f);
            if (p.Y>=4.15f)
                return p.X>2.65f ? new Vector3(1.5f,5.6f,-4.32f) : new Vector3(1.5f,5.6f,-6.3f);
            if (p.Y>=2.3f)
                return p.X>9.05f ? new Vector3(8.35f,3.8f,-11.4f) : new Vector3(8.35f,5.55f,-5.55f);
            if (p.Y>.95f || (p.X>9.4f && p.X<10.74f && p.Z>5.5f))
                return new Vector3(10.05f,3.7f,-11.25f);
            if (p.Z>4.65f && p.X<2.82f) return new Vector3(1.5f,1.9f,-3.65f);
            if (p.Z>4.65f && p.X>11) return new Vector3(15,1.9f,-3.65f);
            if (Mathf.Abs(p.X-10.05f)>.65f) return new Vector3(10.05f,1.85f,-3.65f);
            return new Vector3(10.05f,1.85f,-6.5f);
        }

        void Hud()
        {
            var run = game.Run;
            if (run.Stage==Phase.Driving) { Hint(Label("Space     Skip ride", "Пробел     Пропустить поездку"),366); return; }
            if (run.Stage==Phase.Parked)
            {
                if (run.Ticks>=RouteRun.UnlockTicks) Hint(Label("Space     Get out", "Пробел     Выйти"),222);
                return;
            }
            if (!run.Controlling) return;
            var p = run.At;
            if (marker && !run.Reached203 && game.Focus==null) Marker(Waypoint(p));
            string goal = run.Reached203 ? Label("Room 203 found", "Кабинет 203 найден") :
                p.Z>13.62f ? Label("Enter Block A", "Войдите в блок А") :
                p.Y>=4.15f ? Label("Enter room 203", "Войдите в кабинет 203") :
                p.Y>=2.3f ? Label("Go up to the second floor", "Поднимитесь на второй этаж") :
                p.Y>.95f ? Label("Go up to the landing", "Поднимитесь на площадку") :
                run.Visited103 ? Label("Return to the main stairs", "Вернитесь к главной лестнице") : Label("Go straight to the stairs or via 103", "К лестнице напрямую или через 103");
            Fill(30,29,445,68,PanelDark);
            Fill(30,29,4,68,Accent);
            Text(51,37,407,19,run.Reached203 ? Label("ROUTE COMPLETE", "МАРШРУТ ПРОЙДЕН") : Label("BLOCK  A     /     203", "БЛОК  А     /     203"),14,Accent,true);
            Text(51,56,407,33,goal,20,Paper,true);
            if (game.Focus!=null) Hint(game.Focus.Direction==0 ? Label("E     Open door", "E     Открыть дверь") : Label("E     Close door", "E     Закрыть дверь"),254);
            else if (run.Ticks<270) Hint(Label("WASD    Walk      Shift    Run      Esc    Pause", "WASD    идти      Shift    бежать      Esc    пауза"),508);
            Fill(width*.5f-2,height*.5f-2,4,4,Paper);
            if (run.Stored && run.Ticks-run.CheckpointTick<192)
            {
                Fill(width-438,29,408,42,PanelDark);
                Text(width-432,29,386,42,Label("Checkpoint   /   ", "Контрольная точка   /   ")+CheckpointName(run.Checkpoint),17,Accent,true,TextAnchor.MiddleRight);
            }
            if (!run.Stored)
                Text(31,106,630,32,Label("Save failed. Checkpoint lost on return to menu.", "Ошибка записи. Точка доступна до выхода в меню."),18,Accent,true);
        }
    }
}
