using System;

namespace Kvartal.Sound
{
    /// <summary>Выход микшера для шины Mix: громкость и ФНЧ (Buses.apply_mix).</summary>
    public struct MixOutput
    {
        public double VolumeDb;
        public bool LowpassEnabled;
        /// <summary>Частота среза ФНЧ. Пока фильтр выключен: 20000 (в Godot остаётся старое значение, оно не слышно).</summary>
        public double CutoffHz;
    }

    /// <summary>
    /// Приглушение мира голосом (duck) и контузия со звоном в ушах (muffle, ring), как в sound.gd и buses.gd.
    /// Чистая логика: адаптер раз в кадр зовёт Update и пишет результат в exposed-параметры AudioMixer.
    /// </summary>
    public sealed class MixController
    {
        public const double RingSeconds = 2.5;
        public const double DuckAttackPerSecond = 32.0;
        public const double DuckReleasePerSecond = 2.5;
        public const double DuckDb = -16.0;
        public const double MuffleDb = -12.0;
        public const double LowpassThreshold = 0.01;
        public const double LowpassMaxHz = 20000.0;
        public const double LowpassMuffleBase = 0.02;
        public const double MinConcussion = 0.05;

        double ringStrength;
        double ringLeft;

        /// <summary>0..1 приглушение мира под голос.</summary>
        public double Duck { get; private set; }

        /// <summary>0..1 контузия (только мир).</summary>
        public double Muffle { get; private set; }

        /// <summary>Идёт звон: адаптер держит петлю "tinnitus" на шине UI.</summary>
        public bool RingActive { get { return ringLeft > 0.0; } }

        /// <summary>Громкость петли звона, дБ. Имеет смысл, пока RingActive.</summary>
        public double RingVolumeDb
        {
            get { return LinearToDb(Math.Max(0.0001, Muffle)) - 16.0 - 8.0 * Duck; }
        }

        /// <summary>Контузия силой k. Меньше 0.05 игнорируется. Возвращает true, если звон надо (пере)запустить.</summary>
        public bool Concussion(double k)
        {
            if (k < MinConcussion) return false;
            ringStrength = Math.Max(Muffle, Clamp(k, 0.0, 1.0));
            ringLeft = RingSeconds;
            UpdateRing(0.0);
            return true;
        }

        /// <summary>Сбросить состояние (новая попытка).</summary>
        public void Reset()
        {
            Duck = 0.0; Muffle = 0.0; ringStrength = 0.0; ringLeft = 0.0;
        }

        /// <param name="dt">секунды кадра игры (с учётом time_scale)</param>
        /// <param name="timeScale">масштаб времени игры; звук идёт в реальном времени</param>
        /// <param name="talking">сейчас звучит голос Ярика</param>
        public MixOutput Update(double dt, double timeScale, bool talking)
        {
            double seconds = dt / Math.Max(timeScale, 0.001);
            Duck = MoveToward(Duck, talking ? 1.0 : 0.0, seconds * (talking ? DuckAttackPerSecond : DuckReleasePerSecond));
            UpdateRing(seconds);
            return Apply(Duck, Muffle);
        }

        /// <summary>Buses.apply_mix: громкость Mix = −16·duck − 12·muffle; ФНЧ включён при muffle > 0.01.</summary>
        public static MixOutput Apply(double duck, double muffle)
        {
            bool on = muffle > LowpassThreshold;
            return new MixOutput
            {
                VolumeDb = DuckDb * duck + MuffleDb * muffle,
                LowpassEnabled = on,
                CutoffHz = on ? LowpassMaxHz * Math.Pow(LowpassMuffleBase, muffle) : LowpassMaxHz,
            };
        }

        void UpdateRing(double dt)
        {
            if (ringLeft <= 0.0) return;
            ringLeft = Math.Max(0.0, ringLeft - dt);
            Muffle = ringStrength * SmoothStep(0.0, 2.0, ringLeft);
        }

        public static double SmoothStep(double a, double b, double x)
        {
            double t = Clamp((x - a) / (b - a), 0.0, 1.0);
            return t * t * (3.0 - 2.0 * t);
        }

        static double MoveToward(double from, double to, double delta)
        {
            if (Math.Abs(to - from) <= delta) return to;
            return from + Math.Sign(to - from) * delta;
        }

        static double LinearToDb(double lin) { return 20.0 * Math.Log10(lin); }
        static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
