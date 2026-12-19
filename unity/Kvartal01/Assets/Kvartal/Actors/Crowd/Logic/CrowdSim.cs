using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.Crowd
{
    /// <summary>Стул, на котором сидит гость: номер в порядке заполнения, комната, позиция и поворот стула.</summary>
    public sealed class SeatSpot
    {
        public int N;
        public string Room;
        public Vec3 Chair;
        public double ChairYaw;
    }

    /// <summary>Всё, что известно о госте до начала игры: внешность, рост, походка головы, маршрут бегства (свободная игра, short_cast).</summary>
    public sealed class GuestPlan
    {
        public int N;
        public string Room;
        public string Variant;
        public bool Female;
        public double Stature, Delay, Phase, Lean, AlertDelay, ModelYaw;
        public Vec3 Chair;
        public double ChairYaw;
        public Vec3[] Escape;
        public double[][] Track;
    }

    public static class CrowdPlan
    {
        public static GuestPlan[] Build(IList<SeatSpot> seats, IDictionary<string, RectXZ> rooms)
        {
            var plans = new GuestPlan[seats.Count];
            for (int i = 0; i < seats.Count; i++)
            {
                SeatSpot s = seats[i];
                RectXZ rect = rooms[s.Room];
                string variant = AudienceData.VariantFor(s.N, true);
                plans[i] = new GuestPlan
                {
                    N = s.N,
                    Room = s.Room,
                    Variant = variant,
                    Female = AudienceData.IsFemale(variant),
                    Stature = AudienceData.GuestScale(s.N),
                    Delay = AudienceData.Delay(s.N),
                    Phase = AudienceData.Phase(s.N),
                    Lean = AudienceData.Lean(s.N),
                    AlertDelay = AudienceData.AlertDelay(s.N),
                    ModelYaw = AudienceData.ModelYaw(s.Room, s.ChairYaw, s.Chair.X, s.Chair.Z, rect),
                    Chair = s.Chair,
                    ChairYaw = s.ChairYaw,
                    Escape = AudienceData.Escape(s.Room, rect, s.Chair, s.N),
                    Track = Gestures.TrackFor(s.N),
                };
            }
            return plans;
        }
    }

    /// <summary>Что слышит массовка: где комната точки (building.room_at). Пустая строка — снаружи.</summary>
    public interface ICrowdWorld
    {
        string RoomAt(Vec3 point);
    }

    /// <summary>
    /// Свободная игра: гости сидят, пока их комнату не поднимет тревога, потом бегут по маршруту (audience.gd с short_cast).
    /// Тревога идёт волной по комнатам от выстрела (WaveScheduler), прямое попадание в комнату поднимает её сразу.
    /// Тик — из FixedUpdate. Сверено с Godot: план гостей (CrowdPlan) и волна тревоги; бег гостя по эталону не сверялся.
    /// </summary>
    public sealed class CrowdSim
    {
        public readonly GuestPlan[] Plans;
        public readonly GuestRunner[] Guests;
        public readonly WaveScheduler Wave;
        readonly ICrowdWorld _world;
        public double Elapsed { get; private set; }

        /// <summary>Комната поднята тревогой: (код комнаты, сколько гостей).</summary>
        public event Action<string, int> RoomAlerted;
        /// <summary>Гость вскочил (guest.startled / _stand).</summary>
        public event Action<GuestRunner> Stood;
        /// <summary>Гость кричит на бегу.</summary>
        public event Action<GuestRunner> Screamed;

        public CrowdSim(GuestPlan[] plans, IDictionary<string, RectXZ> rooms, IDictionary<string, double> floors, ICrowdWorld world)
        {
            Plans = plans;
            _world = world;
            var waveRooms = new Dictionary<string, WaveRoom>();
            foreach (string code in AudienceData.DoorCodes)
                waveRooms[code] = new WaveRoom(floors[code], rooms[code].Z);
            Wave = new WaveScheduler(waveRooms);
            Guests = new GuestRunner[plans.Length];
            for (int i = 0; i < plans.Length; i++)
            {
                GuestPlan p = plans[i];
                Guests[i] = new GuestRunner(p.N, p.Chair, p.ModelYaw - Math.PI, p.Escape);
            }
        }

        /// <summary>hear_shot: выстрел услышан; повторные сигналы очередь не сбивают.</summary>
        public void HearShot(Vec3 origin)
        {
            foreach (string code in Wave.HearShot(origin.X, origin.Y, origin.Z, _world.RoomAt(origin), Elapsed))
                Raise(code);
        }

        /// <summary>hear_impact: попадание пули слышно в комнате точки, чуть позади удара по ходу пули.</summary>
        public void HearImpact(Vec3 point, Vec3 velocity)
        {
            Vec3 back = point - velocity.Normalized() * 0.25f;
            string room = _world.RoomAt(back);
            foreach (string code in AudienceData.DoorCodes)
            {
                if (room.StartsWith(code, StringComparison.Ordinal))
                {
                    if (Wave.Alarm(code, Elapsed))
                        Raise(code);
                    return;
                }
            }
        }

        void Raise(string code)
        {
            int count = 0;
            foreach (GuestPlan p in Plans)
            {
                if (p.Room != code)
                    continue;
                Guests[IndexOf(p.N)].Alert(p.AlertDelay);
                count++;
            }
            if (RoomAlerted != null)
                RoomAlerted(code, count);
        }

        int IndexOf(int n)
        {
            for (int i = 0; i < Plans.Length; i++)
                if (Plans[i].N == n)
                    return i;
            return -1;
        }

        public void Step(double dt, Func<double> random)
        {
            Elapsed += dt;
            foreach (string code in Wave.Step(dt, Elapsed))
                Raise(code);
            foreach (GuestRunner g in Guests)
            {
                bool wasSeated = g.Seated;
                bool scream = g.Step(dt, random);
                if (wasSeated && !g.Seated && Stood != null)
                    Stood(g);
                if (scream && Screamed != null)
                    Screamed(g);
            }
        }
    }
}
