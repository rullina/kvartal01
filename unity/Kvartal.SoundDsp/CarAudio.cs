using Kvartal.Contracts;
using System;

namespace Kvartal.SoundDsp
{
    /// <summary>Параметры шин после «салонного» глушения (CarAudio._cabin_mix): что выставить в AudioMixer.</summary>
    public readonly struct CabinMix
    {
        public readonly double CarsCutoffHz, CarsVolumeDb, ImpactsCutoffHz, ImpactsVolumeDb;
        public readonly bool Enabled;

        public CabinMix(double amount)
        {
            CarsCutoffHz = 20000.0 * Math.Pow(0.09, amount);
            CarsVolumeDb = -5.5 * amount;
            ImpactsCutoffHz = 20000.0 * Math.Pow(0.28, amount);
            ImpactsVolumeDb = -2.0 * amount;
            Enabled = amount > 0.0;
        }
    }

    /// <summary>
    /// scripts/sound/car/audio.gd без узлов: состояние, `drive`, `route`, `arrival`. Петли и воспроизведение — на IAudioOut.
    /// </summary>
    public sealed class CarAudio
    {
        public const double MinLayerPitch = 0.62;
        public const double MaxLayerPitch = 1.65;

        public EngineMix Engine = new EngineMix();
        public BrakeMix Brakes = new BrakeMix();
        public ContactMix Contact = new ContactMix();
        public RoadMix Road = new RoadMix();
        public MechanicsMix Mechanics = new MechanicsMix();
        public string Kind = "niva";
        public bool Running;
        public double Cabin;
        /// <summary>Вызывается при смене «салонного» глушения; хост применяет CabinMix к AudioMixer.</summary>
        public Action<double> CabinChanged;

        double _lastSpeed;

        /// <summary>Питч петли ограничивается так, чтобы не уходить за пределы записей.</summary>
        public static double ClampLayerPitch(double pitch) { return GdMath.Clamp(pitch, MinLayerPitch, MaxLayerPitch); }

        public void Start(string profile = "niva")
        {
            if (Running)
                return;
            Kind = profile;
            Running = true;
            _lastSpeed = 0.0;
            Engine.Rpm = 850.0;
            Engine.LoadFactor = 0.0;
        }

        /// <summary>Остановить звук (петли гасит хост).</summary>
        public void Silence()
        {
            Running = false;
            Contact.Stop();
            Road = new RoadMix();
            Mechanics.Gear = 0;
            Brakes = new BrakeMix();
            SetCabin(0.0);
        }

        void SetCabin(double amount)
        {
            if (amount == Cabin)
                return;
            Cabin = amount;
            if (CabinChanged != null)
                CabinChanged(amount);
        }

        public void Drive(IAudioOut o, ICarTelemetry car, bool inside, double dt)
        {
            if (!Running)
                return;
            SetCabin(GdMath.MoveToward(Cabin, inside ? 1.0 : 0.0, dt * 7.0));
            double gain = Mechanics.Drive(o, car.Gear, dt);
            Engine.Mix(o, Kind, dt, car.Rpm, car.Gas, car.Shift, gain);
            Road.Drive(o, car, dt);
            Brakes.Drive(o, car, dt);
            Contact.Update(o, dt);
        }

        public void Bottomed(IAudioOut o, Vec3 localPoint, double rate)
        {
            if (Running)
                Road.Bump(o, localPoint, rate);
        }

        /// <param name="massKg">масса кузова: dv = импульс / масса</param>
        public void Impact(IAudioOut o, Vec3 localPoint, Vec3 localNormal, double impulse, double slide, double massKg)
        {
            if (!Running)
                return;
            Contact.Hit(o, localPoint, localNormal, impulse / massKg, slide, Cabin > 0.5);
        }

        /// <summary>Машины на кривой не имеют трансмиссии. Используем скорость и её производную.</summary>
        public void Route(IAudioOut o, double speed, double dt, double level = -1.0, double gain = 1.0)
        {
            if (!Running)
                return;
            double acceleration = (speed - _lastSpeed) / Math.Max(dt, 0.001);
            _lastSpeed = speed;
            double gas = level < 0 ? GdMath.Clamp(speed / 26.0 + acceleration * 0.09, 0.0, 1.0) : level;
            double rpm = 850.0 + speed * (Kind == "swat" ? 165.0 : 210.0);
            Engine.Mix(o, Kind, dt, Math.Min(rpm, 5100.0), gas, 0.0, gain);
            Brakes.Mix(o, dt, speed, GdMath.Smoothstep(1.0, 7.5, -acceleration) * gain);
            Road.Mix(o, dt, speed, new Vec4((float)(gain * gain), 0f, 0f, 0f));
        }

        /// <summary>Подъезд «Нивы» к школе по параметру u 0…1.</summary>
        public void Arrival(IAudioOut o, double u, double dt, double pressure)
        {
            if (!Running)
                return;
            double k = 1.0 - u * u;
            Engine.Mix(o, Kind, dt, 850.0 + 1120.0 * k, 0.42 * (1.0 - GdMath.Smoothstep(0.4, 0.75, u)), 0.0, 1.0);
            double speed = 17.0 * 1.5 * k / 6.4;
            Brakes.Mix(o, dt, speed, pressure);
            Road.Mix(o, dt, speed, new Vec4(0f, 1f, 0f, 0f));
        }

        /// <summary>Заглушить и повернуть ключ в «выкл».</summary>
        public ScheduledShot? Park(IAudioOut o)
        {
            if (!Running)
                return null;
            Silence();
            return Mechanics.Key(o, false);
        }

        public ScheduledShot? Boot(IAudioOut o) { return Mechanics.Door(o, MechanicsMix.Boot, false); }
    }
}
