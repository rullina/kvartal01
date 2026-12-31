#if KVARTAL_ONE_MAP
using System;
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game
{
    // Navigation and removable fixtures share one live district.
    [DefaultExecutionOrder(300)]
    public sealed partial class OneMapGuide : MonoBehaviour
    {
        KvartalGame game;
        TavdaWorld city;
        SchoolFixtures lane => game.Focus;
        NivaPilot pilot;
        NivaPilotCar niva, patrol;
        bool hidden, credits;
        string notice;
        float until;
        public NivaPilotCar Niva => niva;
        public NivaPilotCar Patrol => patrol;
        public bool Open { get; private set; }
        public Vector3 Position => pilot.PlayerPosition;
        public bool AtGate => Distance(Position,stops[0])<2;
        public string Area => Distance(Position,stops[1])<48 || Distance(Position,stops[0])<17 ? "Школа № 1" :
            city.CellAt(Position) ?? "Тавда";
        public int Destination { get; private set; } = -1;
        Vector3[] stops, spine;
        int park, choice=1, pending=-1, requestFrame;
        bool priorAudio;
        float priorScale;
        static readonly string[] Names = { "Ворота школы № 1", "Школьный полигон", "Прохожие",
            "Материалы", "Животные", "Укрытия", "Нива", "Патрульная машина" };
        static readonly string[] Subtitles = { "Пушкина, 29", "Три бойца у стенок",
            "Трое взрослых у школы", "Стекло, кирпич, ящики и огонь", "Овчарка и волк",
            "Бетонные блоки и стекло", "К водительской двери", "К водительской двери" };
        static readonly float[] Heading = {-162.8f,180,168,180,0,0,90,90};

        internal void Install(KvartalGame owner, TavdaWorld district,
            SchoolFixtures stand, NivaPilotCar first, NivaPilotCar second)
        {
            game = owner;
            city = district;
            pilot = game.Range.Pilot;
            niva = first;
            patrol = second;
            spine = OneMapRoute.Build(city,out park);
            Vector3 Street(float x,float z) => city.Street(x,z) + .035f*Vector3.up;
            stops = new[] { Street(1229.36f,-317.85f), stand.Lane + new Vector3(0,.04f,3.6f),
                Street(1247,-364), Street(KvartalGame.WoodX,KvartalGame.WoodZ+6),
                Street(KvartalGame.AnimalX-5,KvartalGame.AnimalZ),
                Street(KvartalGame.SquadX,KvartalGame.SquadZ-10) };
            plan = city.StreetPlan();
            session=game.Range.Session;
            session.HitLanded+=Score;
            Debug.Log($"KV-ONE GUIDE player={pilot.GetInstanceID()} niva={niva.name} patrol={patrol.name}");
        }

        Vector3 Stop(int id) => id < stops.Length ? stops[id] :
            (id==6 ? niva : patrol).transform.TransformPoint(-1.75f,.035f,.02f);

        public string Objective()
        {
            if (!city.Online) return "Тавда недоступна\nПроверьте папку Tavda";
            if (hidden || Open) return null;
            if (until > Time.unscaledTime) return notice;
            if (Destination >= 0) return Navigate(Destination);
            if (game.InGroup && game.Station<3 && !pilot.IsDriving)
                return game.GroupSummary();
            if (lane.NearStand && game.Station<3 && !pilot.IsDriving)
                return $"Школа № 1   /   {lane.Engine}\nF4   К бойцу     F8   Стена     F9   Сброс";
            if (game.Station>=3 && !pilot.IsDriving && Distance(Position,Stop(game.Station))<47)
                return game.Station switch
                {
                    4 => "Овчарка впереди, волк позади\nПодойдите к животному",
                    5 => "Укрытия\nF9   Восстановить стекло",
                    _ => "Материалы\nСтекло, кирпич и дерево"
                };
            if (Distance(Position,stops[0])<16 && !pilot.IsDriving)
                return "Тавда   ·   Школа № 1\nПушкина, 29";
            var address = city.ViewedAddress();
            if (address!=null) return address + "\nM   Карта Тавды";
            return null;
        }

        string Navigate(int id)
        {
            Vector3 target=Stop(id);
            float total=Distance(Position,target);
            string tag=Names[id];
            if (pilot.IsDriving && ((id==6 && pilot.ActiveCar==niva) || (id==7 && pilot.ActiveCar==patrol)))
                return tag+"\nВы уже за рулём";
            bool school=id==0 || id==1;
            bool originalBay=(id==6 || id==7) && Distance(target,spine[park])<12;
            if (school && pilot.IsDriving && Distance(Position,spine[park])<12)
                return "Дальше пешком до школы\nПробел   Тормоз     E   Выйти из машины";
            if ((school || originalBay) && total>12)
            {
                int end=pilot.IsDriving ? park : id==0 ? spine.Length-2 : spine.Length-1;
                float nearest=float.PositiveInfinity;
                Vector3 next=target;
                for (int i=0;i<end;i++)
                {
                    var d=spine[i+1]-spine[i];
                    float t=Mathf.Clamp01(Vector3.Dot(Position-spine[i],d)/d.sqrMagnitude);
                    float dist=Distance(Position,spine[i]+d*t);
                    if (dist>=nearest) continue;
                    nearest=dist;
                    int dir=originalBay && i>=park ? -1 : 1;
                    int pick=dir<0 ? i : i+1;
                    if (Distance(Position,spine[pick])<(pilot.IsDriving ? 6 : 1.7f)) pick+=dir;
                    next=pick>=0 && pick<=end && !(originalBay && ((i>=park && pick<=park) || (i<park && pick>=park))) ? spine[pick] : target;
                }
                if (nearest<20) target=next;
            }
            return $"{tag}   ·   {total:0} м\n" + Cue(target,Distance(target,Stop(id))>1);
        }

        static float Distance(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;
        string Cue(Vector3 target,bool waypoint)
        {
            var delta = target - Position;
            delta.y = 0;
            float angle = Mathf.DeltaAngle(game.Range.View.transform.eulerAngles.y,
                Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg);
            var cue = Mathf.Abs(angle)<16 ? "Прямо" : Mathf.Abs(angle)>150 ? "Позади" : angle>0 ? "Направо" : "Налево";
            return waypoint ? $"{cue}   ·   {delta.magnitude:0} м до точки" : $"{cue}   ·   по прямой";
        }

        void Announce(string message)
        {
            notice = message;
            until = Time.unscaledTime + 2.8f;
        }

        bool Visit(int id)
        {
            if (id==1) return lane.Visible && lane.VisitLane();
            if (id<6) return lane.Visit(Stop(id),Heading[id],id==3 ? 12 : id==4 ? 8 : 3);
            var body = id==6 ? niva : patrol;
            if (body.Speed > .15f || body.transform.up.y < .82f) return false;
            var tr = body.transform;
            city.PrepareVisit(tr.position);
            foreach (float x in new[] {-1.72f,-2.1f,1.72f,2.1f})
            {
                var approach=tr.TransformPoint(x,0,0);
                if (!Physics.Raycast(approach+Vector3.up*1.2f,Vector3.down,out var hit,2.3f,
                    NivaPilotCar.RoadMask,QueryTriggerInteraction.Ignore) || hit.normal.y < .8f) continue;
                if (lane.Visit(hit.point+Vector3.up*.035f,tr.eulerAngles.y+(x<0 ? 90 : -90),8)) return true;
            }
            return false;
        }

        bool CarsVisible => niva.gameObject.activeSelf && patrol.gameObject.activeSelf;
        bool CanChangeCars => !pilot.IsDriving && (CarsVisible
            ? Mathf.Max(niva.Speed,patrol.Speed)<.20f
            : Distance(Position,niva.transform.position)>3 && Distance(Position,patrol.transform.position)>3);
        void ToggleCars()
        {
            if (!CanChangeCars) return;
            bool active=!CarsVisible;
            niva.gameObject.SetActive(active);
            patrol.gameObject.SetActive(active);
            Physics.SyncTransforms();
            if (!active && Destination>=6) Destination=-1;
            Debug.Log($"KV-CAMPUS CARS active={active}");
        }
        bool Available(int id) => id switch
        {
            1=>lane.Visible, 2=>game.Installed(6), 3=>game.Installed(5), 4=>game.Installed(4), 5=>game.Installed(3), 6 or 7=>CarsVisible, _=>true
        };

        void Toggle(bool open)
        {
            if (open==Open) return;
            if (open)
            {
                if (pilot.ComparisonOpen || pilot.MenuPaused || Time.timeScale<=0 ||
                    game.Range.RestartPending) return;
                priorAudio=AudioListener.pause;
                priorScale=Time.timeScale;
                AudioListener.pause=true;
                Time.timeScale=0;
                pilot.ComparisonOpen=true;
                choice=Destination>=0 ? Destination : 1;
                wide = !InLocal(Position) || !InLocal(Stop(choice));
                credits=false;
            }
            else
            {
                pilot.ComparisonOpen=false;
                AudioListener.pause=priorAudio;
                Time.timeScale=priorScale;
            }
            Open=open;
            if (!ReplayWindow.Virtual)
            {
                Cursor.lockState=open ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible=open;
            }
            Debug.Log($"KV-ONE MAP open={open} pilot={pilot.GetInstanceID()} area={Area} selection={choice}");
        }

        void Update()
        {
            if (!pilot || pilot.MenuPaused || pilot.InCutscene || game.Range.Health.IsDowned ||
                !ReplayWindow.Focused || !city.Online)
            {
                if (game) game.ReleaseGroup();
                return;
            }
            var k=Keyboard.current;
            if (k==null) { game.ReleaseGroup(); return; }
            if (Open)
            {
                game.ReleaseGroup();
                if (modules) ModuleInput(k);
                else MapInput(k);
                return;
            }
            if (k.f7Key.wasPressedThisFrame && (pilot.IsDriving || pilot.CanUseWeapon))
            {
                game.ReleaseGroup();
                modules=true;
                Toggle(true);
                return;
            }
            modules=false;
            game.ArenaShortcuts(k);
            if (game.GroupResetKey(k)) return;
            if (!pilot.IsDriving && lane.NearStand)
            {
                var eye=game.Range.View.transform;
                float best=.93f;
                foreach (var actor in game.Lanes)
                {
                    if (!actor.Visible) continue;
                    Vector3 delta=actor.Lane+Vector3.up*1.3f-eye.position;
                    float dot=Vector3.Dot(delta.normalized,eye.forward);
                    if (dot<=best || delta.sqrMagnitude>100) continue;
                    best=dot;
                    if (actor!=lane) game.AimLane(actor);
                }
            }
            if (k.mKey.wasPressedThisFrame && (pilot.IsDriving || pilot.CanUseWeapon))
            {
                Toggle(true);
                return;
            }
            if (k.f9Key.wasPressedThisFrame && (pilot.IsDriving || Distance(Position,Stop(6))<55))
            {
                if(game.RoadActive) game.ResetRoad();
                return;
            }
            if (k.f9Key.wasPressedThisFrame && pilot.CanUseWeapon)
            {
                if (game.Station>=3) game.ResetStation();
                else if (lane.NearStand) lane.ResetLane();
            }
            if (game.Station>=3 && Distance(Position,Stop(game.Station))>56) game.SelectStation(-1);
            if (k.f5Key.wasPressedThisFrame) { credits=!credits; hidden=false; }
            if (k.f6Key.wasPressedThisFrame) { hidden=!hidden; credits=false; }
            if (k.f2Key.wasPressedThisFrame || k.f11Key.wasPressedThisFrame)
            {
                if (pilot.IsDriving) Announce("Для быстрого перехода выйдите из машины.");
                else if (pilot.CanUseWeapon)
                {
                    pending=k.f2Key.wasPressedThisFrame?1:0;
                    requestFrame=Time.frameCount;
                }
            }
            if (pending>=0 && Time.frameCount-requestFrame > 15) pending=-1;
            if (pending>=0 && pilot.CanUseWeapon)
            {
                int id=pending;
                pending=-1;
                if (!Available(id)) { Announce("Модуль выключен   ·   F7"); return; }
                bool arrived=Visit(id);
                Debug.Log($"KV-ONE VISIT id={id} ok={arrived} at={Position:F2} scene={gameObject.scene.handle} pilot={pilot.GetInstanceID()}");
                if (arrived)
                {
                    game.SelectStation(id);
                    Destination=-1;
                    until=0;
                    credits=false;
                }
                else Announce("Место занято. Выберите другую точку.");
            }
            if (Destination>=0 && (!pilot.IsDriving || Destination==2) && Distance(Position,Stop(Destination))<3.5f)
            {
                if (Destination>=3 && Destination<=5 && !pilot.IsDriving) game.SelectStation(Destination);
                Announce("На месте   ·   "+Names[Destination]);
                Destination=-1;
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !pilot || pilot.MenuPaused || pilot.InCutscene ||
                game.Range.Health.IsDowned) return;
            if (Open) { if (modules) PaintModules(); else PaintMap(); return; }
            if (hidden) return;
            var layout = CourtyardHudLayout.Current;
            if (!credits && game.RoadActive && (pilot.IsDriving || Distance(Position,Stop(6))<55))
                board.Draw(new Rect(layout.Width-295,layout.Height*.49f,275,84),game.RoadReport,15,TextAnchor.MiddleLeft);
            if (credits) info.Draw(new Rect(30,156,layout.Width*.68f,220), city.Credits +
                "\nPoly Haven · CC0   /   Tavda/TERRAIN_ATTRIBUTION.md", 16);
            else if (pilot.ShowControlHints)
            {
                bool onFoot=!pilot.IsDriving;
                string help = "M   Карта    F7   Модули";
                if (onFoot && game.Station>=3) help+="\nF9   Сброс   F11   Ворота";
                else if (onFoot) help += lane.NearStand ? "\nF11   К воротам" : "\nF2   Школьный полигон";
                help+=onFoot ? "\nEsc   Физика     K   Группа" : "\nK   Заезд с места";
                string hint=game.Mud ? game.Mud.Hint(Position,onFoot ? null : pilot.ActiveCar) : null;
                if(hint!=null) help+="\n"+hint;
                int helpHeight=(onFoot ? 68 : 49)+(hint==null ? 0 : 20);
                info.Draw(new Rect(20,96,192,helpHeight), help, 14,TextAnchor.MiddleLeft);
                if (onFoot && lane.NearStand && game.Station<3 && Destination<0) PaintBoard();
                else if (Destination>=0 || pilot.IsDriving) PaintNavigator(96+helpHeight);
                if (onFoot && lane.NearStand && game.Station<3)
                    standHelp.Draw(new Rect(layout.Width-250,layout.Height*.49f,230,118),
                        "4   Лук      5   Арбалет\nP   Толчок     H   Потянуть\nF3   Мышцы   ·   "+lane.Response+"\nF10   Модель\nI   Подсечка    O   Травма", 15,TextAnchor.MiddleLeft);
            }
        }
        readonly CourtyardHudLabel info = new(), standHelp = new();

        void OnDestroy()
        {
            if (pilot && Open) Toggle(false);
            if (session) session.HitLanded-=Score;
            if (plan) Destroy(plan);
        }
    }
}
#endif
