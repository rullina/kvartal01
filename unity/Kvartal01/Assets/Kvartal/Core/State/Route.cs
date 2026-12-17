using System;

namespace Kvartal.Core.State
{
    public enum RouteMode
    {
        /// <summary>Свободный выход из «Нивы» пешком (FreeRoam).</summary>
        FreeRoam,
        /// <summary>Постановочное вступление (Prologue): цели по шагам BEATS.</summary>
        Prologue,
        /// <summary>Вступления нет: цели идут от сюжета и эпизода.</summary>
        Scenario,
    }

    /// <summary>Всё, что маршрут читает из мира за кадр (значения, а не узлы).</summary>
    public sealed class RouteInput
    {
        public RouteMode Mode = RouteMode.Scenario;
        public bool Paused, Loading, Changing;

        // игрок
        public Vec3 PlayerPos;
        public bool OnFloor, InHatch, ControlsEnabled = true, Downed;

        // FreeRoam
        public bool Walking, Driving;
        public string Room = "";

        // Prologue
        public bool PrologueRunning;
        public int BeatState;

        // сюжет
        public string StoryPhase = "";
        public string CrateState = "none";
        public object RifleItem, Crate, Heli1;
        public Vec3 RoofSpawn, YarikDrop, HatchTop;

        // эпизод школы
        public string Stage = "none";
        public bool HasDefense;
        public int DefenseWave, DefenseWaves = 3;
    }

    /// <summary>
    /// Порт scripts/core/route.gd (без узлов и ввода): навигационные цели и точки сохранения.
    /// Сюжетом по-прежнему управляют сцены; маршрут только выбирает подпись цели и сообщает «достигнуто».
    /// </summary>
    public sealed class Route
    {
        public static readonly Vec3 Entrance = new Vec3(15.0f, 1.9f, 13.5f);
        public static readonly Vec3 Room103 = new Vec3(1.5f, 1.9f, 5.1f);
        public static readonly Vec3 Stairs = new Vec3(10.0f, 1.85f, 6.5f);
        public static readonly Vec3 Landing = new Vec3(9.2f, 3.7f, 11.25f);
        public static readonly Vec3 Upstairs = new Vec3(8.35f, 5.55f, 5.55f);
        public static readonly Vec3 Room203 = new Vec3(1.5f, 5.6f, 6.3f);
        public static readonly Vec3 LibraryExit = new Vec3(-19.7f, 5.6f, 3.6f);
        public static readonly Vec3 CorridorEnd = new Vec3(3.2f, 5.6f, 4.0f);

        public static readonly string[] Beats =
        {
            "Доберитесь до блока А", "Откройте багажник", "Заберите кофры", "Отнесите кофры в кабинет 203",
            "Прислушайтесь к объявлению", "Дослушайте запись", "Дождитесь эвакуации",
            "Поднимитесь за Яриком", "Следуйте за Яриком", "Выйдите в эфир", "Дождитесь ответа", "Свяжитесь со стадионом",
        };

        readonly Objectives _goals;

        public bool Passed103;
        bool _nearStairs;

        /// <summary>Идёт восстановление из контрольной точки: новые точки не пишем.</summary>
        public Func<bool> Restoring = () => false;

        /// <summary>id точки и номер волны (для «defense»).</summary>
        public event Action<string, int> Reached;

        public Route(Objectives goals) { _goals = goals ?? throw new ArgumentNullException(nameof(goals)); }

        // ---------- события мира ----------

        public void OnFoot() => Reached?.Invoke("yard", 0);
        public void RoofReady() => Reached?.Invoke("roof", 0);

        public void OnPhase(string phase)
        {
            if (Restoring()) return;
            switch (phase)
            {
                case "wave1": Reached?.Invoke("call", 0); break;
                case "heli1": Reached?.Invoke("heli", 0); break;
                case "heli2": Reached?.Invoke("hatch", 0); break;
            }
        }

        /// <summary>stage == "run": вызывающий откладывает на кадр, затем зовёт ConfirmRun (дверям нужно расставиться).</summary>
        public bool OnStage(string stage) => !Restoring() && stage == "run";

        public void ConfirmRun(string currentStage)
        {
            if (currentStage == "run") Reached?.Invoke("run", 0);
        }

        public void OnWave(int wave)
        {
            if (Restoring()) return;
            Reached?.Invoke("defense", wave);
        }

        /// <summary>Проход к лестнице и кабинету 103 восстанавливается по id точки.</summary>
        public bool RestoreWalk(string pointId)
        {
            Passed103 = pointId == "stairs";
            _nearStairs = Passed103;
            return Passed103; // opening.entered
        }

        /// <summary>Можно начать «Перекличку»: на ногах, не в машине, управление есть, не лежим и не в люке, в кабинете 203.</summary>
        public static bool CanStartRollcall(RouteInput s) =>
            !s.Changing && s.Mode == RouteMode.FreeRoam && s.Walking && !s.Driving && s.ControlsEnabled && !s.Downed &&
            !s.InHatch && s.Room.StartsWith("203", StringComparison.Ordinal);

        // ---------- цели ----------

        /// <summary>Как _goal в Godot: та же подпись и та же точка ничего не меняют (флаг cinematic не сравнивается).</summary>
        void SetGoal(string text, object point = null, bool cinematic = false)
        {
            var next = new Goal(text, point, cinematic);
            var cur = _goals.Current;
            if (cur.Text == next.Text && new Goal("", cur.Target).SameAs(new Goal("", next.Target))) return;
            _goals.Set(next);
        }

        /// <summary>Один шаг маршрута за кадр (аналог _process).</summary>
        public void Tick(RouteInput s)
        {
            if (s.Changing || s.Paused || s.Loading) return;
            if (s.Mode == RouteMode.FreeRoam) { FreeRoute(s); return; }
            if (s.Mode == RouteMode.Prologue)
            {
                if (s.PrologueRunning) SetGoal(Beats[Math.Max(0, Math.Min(Beats.Length - 1, s.BeatState))], null, true);
                return;
            }
            if (s.Stage != "none") { SchoolRoute(s); return; }
            switch (s.StoryPhase)
            {
                case "intro": SetGoal("Подойдите к Ярику за винтовкой", s.RifleItem); break;
                case "choice": SetGoal("Примите вызов со стадиона"); break;
                case "play": SetGoal("Дождитесь ответа стадиона"); break;
                case "wave1": SetGoal("Удержите крышу   ·   1 / 2", s.RoofSpawn); break;
                case "wave2": SetGoal("Удержите крышу   ·   2 / 2", s.RoofSpawn); break;
                case "heli1":
                    if (s.CrateState == "landed") SetGoal("Заберите снаряжение Ярика", s.Crate);
                    else if (s.CrateState == "taken") SetGoal("Остановите вертолёт", s.Heli1);
                    else SetGoal("Дождитесь Ярика на крыше", s.YarikDrop);
                    break;
                case "gap": SetGoal("Доберитесь до люка", s.HatchTop); break;
                case "heli2": SetGoal("Спуститесь через люк", s.HatchTop); break;
                default: _goals.Clear(); break;
            }
        }

        void FreeRoute(RouteInput s)
        {
            if (!s.Walking || s.Driving)
            {
                SetGoal("Доберитесь до блока А", s.Walking ? (object)Entrance : null);
                return;
            }
            Vec3 p = s.PlayerPos;
            string room = s.Room ?? "";
            if (CanStartRollcall(s))
            {
                SetGoal("Enter   Начать «Перекличку» с Яриком");
                return;
            }
            if (room.Length == 0)
            {
                SetGoal("Войдите в блок А", Entrance);
                return;
            }
            if (!Passed103 && (p.DistanceTo(Room103) < 2.6f || room.StartsWith("103", StringComparison.Ordinal) || p.Y > 1.3f))
                Passed103 = true;
            if (Passed103 && !_nearStairs && s.OnFloor && !s.InHatch)
            {
                if (room.Contains("лестница") || p.Y >= 4.3f || p.DistanceTo(Stairs) < 2.4f)
                {
                    _nearStairs = true;
                    Reached?.Invoke("stairs", 0);
                }
            }
            if (!Passed103) SetGoal("Найдите кабинет 103 на первом этаже", Room103);
            else if (p.Y >= 4.15f) SetGoal("Войдите в кабинет 203", Room203);
            else if (p.Y >= 2.3f) SetGoal("Поднимитесь на второй этаж", Upstairs);
            else if (p.Y > 0.95f) SetGoal("Поднимитесь на площадку", Landing);
            else SetGoal("Вернитесь к главной лестнице", Stairs);
        }

        void SchoolRoute(RouteInput s)
        {
            switch (s.Stage)
            {
                case "descent":
                case "corridor":
                    SetGoal("Следуйте за Яриком вниз");
                    break;
                case "run":
                    if (s.PlayerPos.Z < 1.65f) SetGoal("Выйдите из библиотеки в коридор", LibraryExit);
                    else SetGoal("Доберитесь до лестницы по коридору", CorridorEnd);
                    break;
                case "defense":
                    if (!s.HasDefense || s.DefenseWave == 0) SetGoal("Зайдите в кабинет 203", Room203);
                    else SetGoal("Удержите кабинет 203   ·   " + s.DefenseWave + " / " + s.DefenseWaves, Room203);
                    break;
                default:
                    _goals.Clear();
                    break;
            }
        }

        /// <summary>Выход из сцены снимает цель (_exit_tree).</summary>
        public void Dispose() => _goals.Clear();
    }
}
