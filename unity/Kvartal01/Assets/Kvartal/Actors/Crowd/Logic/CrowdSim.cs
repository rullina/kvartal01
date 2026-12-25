using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.Crowd
{
    /// <summary>Guest chair number in fill order, room, position and rotation.</summary>
    public sealed class SeatSpot
    {
        public int N;
        public string Room;
        public Vec3 Chair;
        public double ChairYaw;
    }

    /// <summary>Pre-game guest data covers appearance, height, head motion and escape route (free roam, short_cast).</summary>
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

    /// <summary>Map sounds to rooms via building.room_at. An empty string means outdoors.</summary>
    public interface ICrowdWorld
    {
        string RoomAt(Vec3 point);
    }

    /// <summary>
    /// Free-roam guests stay seated until their room alarm, then flee along their routes (audience.gd with short_cast).
    /// Gunshot alarms spread between rooms (WaveScheduler). A direct hit alerts the room immediately.
    /// Call Tick from FixedUpdate. CrowdPlan and alarm propagation match Godot. Guest running remains unverified.
    /// </summary>
    public sealed class CrowdSim
    {
        public readonly GuestPlan[] Plans;
        public readonly GuestRunner[] Guests;
        public readonly WaveScheduler Wave;
        readonly ICrowdWorld _world;
        public double Elapsed { get; private set; }

        /// <summary>Room alarm (room code, guest count).</summary>
        public event Action<string, int> RoomAlerted;
        /// <summary>Guest jumped up (guest.startled / _stand).</summary>
        public event Action<GuestRunner> Stood;
        /// <summary>Guest screams while running.</summary>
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

        /// <summary>hear_shot signals a gunshot. Repeats preserve the queue.</summary>
        public void HearShot(Vec3 origin)
        {
            foreach (string code in Wave.HearShot(origin.X, origin.Y, origin.Z, _world.RoomAt(origin), Elapsed))
                Raise(code);
        }

        /// <summary>hear_impact alerts the room just beyond the impact along the bullet path.</summary>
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
