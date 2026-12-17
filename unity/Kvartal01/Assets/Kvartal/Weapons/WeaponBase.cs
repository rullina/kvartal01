using System;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons
{
    /// <summary>Что в Unity зависит от файлов с анимациями, а не от логики оружия.</summary>
    public sealed class WeaponOptions
    {
        /// <summary>Есть ли анимированные руки (vm в Godot). От этого зависят пауза РПГ и способ узнать длину перезарядки.</summary>
        public bool HasViewModel = true;
        /// <summary>Длина клипа «перезарядка» в секундах (vm.play_once("reload")); 0 — клипа нет, берётся запасное время.</summary>
        public double ReloadClipSeconds;
        /// <summary>Длина клипа «полная перезарядка при пустом магазине»; 0 — такого клипа нет.</summary>
        public double ReloadFullClipSeconds;
    }

    /// <summary>
    /// Общая основа оружия игрока (scripts/weapons/weapon.gd, логика без модели, покачивания, частиц и звука).
    /// Порядок тактов как в движке: ввод (Trigger, Reload), Hold у игрока, PhysicsStep, затем Process.
    /// Все эффекты наружу идут событиями: вспышка, гильза, звуки; их рисует и играет адаптер Unity.
    /// </summary>
    public abstract class WeaponBase
    {
        public const double Tau = Math.PI * 2.0;
        public const double ReloadFraction = 0.92;   // магазин встаёт за 92% клипа

        protected readonly IWeaponUser player;
        protected readonly IBulletSink bullets;
        protected readonly IRandom random;
        protected readonly WeaponOptions options;

        public string Id { get; protected set; } = "";

        /// <summary>0 — только достали, 1 — готово. Растёт за 1/2.6 с.</summary>
        public double DrawT { get; set; }
        /// <summary>Отдача модели (0..1.5), для адаптера.</summary>
        public double Kick { get; protected set; }
        /// <summary>Подброс камеры вверх и боковой рывок; игрок прибавляет их к обзору.</summary>
        public double ViewPitchKick { get; protected set; }
        public double ViewRollKick { get; protected set; }

        /// <summary>Вспышка выстрела.</summary>
        public event Action Flashed;
        /// <summary>Гильза: точка окна выброса в осях модели, длина, радиус, задержка вылета (с).</summary>
        public event Action<Vec3, float, float, double> ShellEjected;
        /// <summary>Звук без привязки к месту (Sfx.play): имя, громкость дБ.</summary>
        public event Action<string, double> SfxPlayed;
        /// <summary>Звук выстрела (Sfx.shot): "mg", "pistol", "rifle".</summary>
        public event Action<string> ShotSound;
        /// <summary>Началась перезарядка: полная ли (пустой магазин) и сколько длится клип.</summary>
        public event Action<bool, double> ReloadStarted;

        protected WeaponBase(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options)
        {
            this.player = player; this.bullets = bullets; this.random = random; this.options = options ?? new WeaponOptions();
        }

        // --- переопределяется ---
        public virtual void Trigger() { }
        public virtual void Hold() { }
        public virtual double ViewAngle(double z) => 62.0 - 14.0 * z;

        /// <summary>
        /// Множитель чувствительности мыши в прицеле: отношение тангенсов половин углов обзора,
        /// чтобы градус на экране соответствовал одному сдвигу мыши при любом зуме (свод 4.6).
        /// </summary>
        public virtual double ViewScale(double z) =>
            Math.Tan(DegToRad(ViewAngle(z) * 0.5)) / Math.Tan(DegToRad(ViewAngle(0.0) * 0.5));

        public virtual bool Scoped => false;
        public virtual bool HasAmmo => false;

        /// <summary>Игрок взял оружие в руки.</summary>
        public virtual void OnDraw() => DrawT = 0.0;

        public virtual void OnHolster() { }

        public virtual void PhysicsStep(double dt) { }

        /// <summary>Кадр процесса: достаём оружие, затухает отдача. dt в секундах реального времени.</summary>
        public virtual void Process(double dt)
        {
            DrawT = Math.Min(1.0, DrawT + dt * 2.6);
            Kick = Lerp(Kick, 0.0, 1.0 - Math.Exp(-dt * 14.0));
            ViewPitchKick = Lerp(ViewPitchKick, 0.0, 1.0 - Math.Exp(-dt * 10.0));
            ViewRollKick = Lerp(ViewRollKick, 0.0, 1.0 - Math.Exp(-dt * 9.0));
        }

        /// <summary>Множитель обзора игрока в прицеле (player.view_scale): тангенс относительно 31° (62° по вертикали).</summary>
        public static double PlayerViewScale(WeaponBase current, double zoom) =>
            current == null ? 1.0 : Math.Tan(DegToRad(current.ViewAngle(zoom) * 0.5)) / Math.Tan(DegToRad(31.0));

        // --- помощники ---
        public static double DegToRad(double d) => d * Math.PI / 180.0;

        protected static double Lerp(double a, double b, double t) => a + (b - a) * t;

        protected static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>Отдача камеры: подброс вверх и случайный крен в сторону.</summary>
        protected void RecoilView(double pitch, double roll = 0.0)
        {
            ViewPitchKick += pitch;
            double sign = random.Next() < 0.5 ? 1.0 : -1.0;
            ViewRollKick += roll * sign * random.Range(0.5, 1.0);
        }

        /// <summary>Разброс по кругу: направление прицеливания плюс случайный сдвиг в плоскости камеры радиусом до sp.</summary>
        protected Vec3 SpreadDirection(Vec3 aim, double sp)
        {
            double a = random.Next() * Tau;
            double r = Math.Sqrt(random.Next()) * sp;
            Vec3 right = player.CamRight, up = player.CamUp;
            return (aim + right * (float)Math.Cos(a) * (float)r + up * (float)Math.Sin(a) * (float)r).Normalized();
        }

        protected void RaiseFlash() => Flashed?.Invoke();
        protected void RaiseShell(Vec3 port, float length, float radius, double delay = 0.0) => ShellEjected?.Invoke(port, length, radius, delay);
        protected void RaiseSfx(string name, double db) => SfxPlayed?.Invoke(name, db);
        protected void RaiseShot(string kind) => ShotSound?.Invoke(kind);
        protected void RaiseReload(bool full, double clip) => ReloadStarted?.Invoke(full, clip);

        protected Vec3 Muzzle(double upOffset) => player.CamPosition + player.CamUp * (float)upOffset;

        protected void PitchKick(double amount) => player.Pitch = Clamp(player.Pitch + amount, -1.46, 1.43);
    }

    /// <summary>Оружие с магазином и перезарядкой: общая часть АК и ПМ.</summary>
    public abstract class MagazineWeapon : WeaponBase
    {
        public AmmoMagazine Ammo { get; protected set; }
        public override bool HasAmmo => true;

        protected MagazineWeapon(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options)
            : base(player, bullets, random, options) { }

        protected abstract double ReadyThreshold { get; }
        protected abstract double FallbackReloadSeconds { get; }

        public string AmmoText => Ammo.Text;
        public bool AmmoLow => Ammo.Low || Ammo.Reloading;

        /// <summary>R: сменить магазин. Пустой — длинный клип (затвор), иначе короткий.</summary>
        public void Reload()
        {
            if (!Ammo.CanReload || DrawT < ReadyThreshold) return;
            bool full = Ammo.Mag <= 0 && options.HasViewModel && options.ReloadFullClipSeconds > 0.0;
            double clip = options.HasViewModel ? (full ? options.ReloadFullClipSeconds : options.ReloadClipSeconds) : 0.0;
            if (clip <= 0.0) clip = FallbackReloadSeconds;
            Ammo.Start(clip * ReloadFraction);
            RaiseReload(full, clip);
            RaiseSfx("metal", -18.0);
        }

        public override void OnHolster()
        {
            base.OnHolster();
            Ammo.Cancel();
        }

        public override void Process(double dt)
        {
            base.Process(dt);
            if (Ammo.Step(dt)) RaiseSfx("metal", -14.0);   // магазин встал
        }
    }
}
