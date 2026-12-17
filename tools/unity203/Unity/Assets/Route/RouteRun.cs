using System;

namespace Kvartal.Route
{
    public enum Phase { Title, Loading, Driving, Parked, Walking }

    public interface IRouteBody
    {
        Feet Position { get; }
        bool Grounded { get; }
        // Only handover, explicit retry or a cold load can place the capsule.
        void Restore(RouteSave point);
        void Move(float dx, float dy, float dz);
        int Door103 { get; }
        int Door203 { get; }
    }

    // One fixed-step clock for the ride, the playable world and the external PhysX test.
    public sealed class RouteRun
    {
        public const int Hz = 60, DriveTicks = 384, UnlockTicks = 54, RevealTicks = 99;
        public const float Dt = 1f / Hz, Radius = .29f, Height = 1.74f, Eye = 1.59f;
        public const float Speed = 3.48f, Gravity = 12.2f, Skin = .005f, Step = .20f;
        public static readonly Feet Park = new Feet(13.5f, .049f, 20.85f);
        public static readonly Feet Yard = new Feet(15, .169f, 20.55f);
        readonly string file;
        IRouteBody body;
        float vx, vy, vz;
        bool continuing, passed103;

        public Phase Stage { get; private set; }
        public bool Paused { get; private set; }
        public int Ticks { get; private set; }
        public bool Controlling => Stage == Phase.Walking && !Paused;
        public bool CanRetry => Stage == Phase.Walking && Checkpoint != null;
        public bool Visited103 { get; private set; }
        public bool Reached203 { get; private set; }
        public RouteSave Checkpoint { get; private set; }
        public bool Stored { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Feet At => body.Position;
        public int Placements { get; private set; }
        public int CheckpointTick { get; private set; }
        public int Saves { get; private set; }
        public int Steps { get; private set; }
        public float DriveTime => Stage == Phase.Driving ? (float)Ticks / DriveTicks : 1;
        public float Distance
        {
            get { float u = DriveTime; return 17 * (1.5f * u - .5f * u * u * u); }
        }
        public float BootTime => Stage == Phase.Parked ? Ticks * Dt : Stage == Phase.Walking ? 1.65f : 0;

        public RouteRun(string saveFile)
        {
            file = saveFile;
            Checkpoint = RouteSave.Read(file);
            Stored = Checkpoint != null;
        }

        public bool Begin(bool resume)
        {
            if (Stage != Phase.Title) return false;
            Checkpoint = resume ? RouteSave.Read(file) : null;
            Stored = Checkpoint != null;
            if (resume && !Stored) return false;
            continuing = resume;
            Stage = Phase.Loading;
            return true;
        }

        public void Loaded(IRouteBody player)
        {
            if (Stage != Phase.Loading) throw new InvalidOperationException("Unexpected scene activation");
            body = player ?? throw new ArgumentNullException(nameof(player));
            if (continuing) Restore();
            else Stage = Phase.Driving;
        }

        public void Pause(bool pause)
        {
            if (Stage != Phase.Title && Stage != Phase.Loading) Paused = pause;
        }

        public void Look(float yawDelta, float pitchDelta)
        {
            if (!Controlling) return;
            Yaw = (Yaw + yawDelta) % 360;
            Pitch = Math.Max(-85, Math.Min(85, Pitch + pitchDelta));
        }

        // Called once per key DOWN, never from a held key or input repeat.
        public void Skip()
        {
            if (Paused) return;
            if (Stage == Phase.Driving) ParkCar();
            else if (Stage == Phase.Parked && Ticks >= UnlockTicks) Handover();
        }

        void ParkCar()
        {
            Stage = Phase.Parked;
            Ticks = 0;
        }

        void Handover()
        {
            Save(new RouteSave(PointId.Yard, Yard, 0, .06f * 180 / (float)Math.PI, false, 1, 1));
            Restore();
        }

        void Save(RouteSave point)
        {
            Checkpoint = point;
            Stored = point.Write(file);
            CheckpointTick = Ticks;
            Saves++;
        }

        void Restore()
        {
            body.Restore(Checkpoint);
            Placements++;
            Visited103 = Checkpoint.Visited103;
            passed103 = Visited103 || Checkpoint.Id==PointId.Stairs;
            Reached203 = false;
            Yaw = Checkpoint.Yaw;
            Pitch = Checkpoint.Pitch;
            vx = vy = vz = 0;
            Stage = Phase.Walking;
            Paused = false;
            CheckpointTick = Ticks = 0;
        }

        public void Retry()
        {
            if (CanRetry) Restore();
        }

        static bool Near(Feet feet, float x, float y, float z, float radius)
        {
            float dx = feet.X-x, dy = feet.Y-y, dz = feet.Z-z;
            return dx*dx+dy*dy+dz*dz < radius*radius;
        }

        // The checkpoint must be on the approach or on the walkable ramp,
        // never in the space below it. Keep the save inside the usable width.
        public static bool AtStairs(Feet p)
        {
            if (!(p.X >= 9.40f && p.X <= 10.74f && p.Z >= 4.35f && p.Z <= 10.6f)) return false;
            float floor = .6f + Math.Max(0, Math.Min(4.5f, p.Z - 6)) * 1.875f / 4.5f;
            return Math.Abs(p.Y - floor) < .10f && (p.Z >= 5 || Near(p,10,1.85f,6.5f,2.4f));
        }

        public void Tick(float right, float forward, bool sprint = false)
        {
            if (Paused || Stage == Phase.Title || Stage == Phase.Loading) return;
            Ticks++;
            if (Stage == Phase.Driving) { if (Ticks == DriveTicks) ParkCar(); return; }
            if (Stage == Phase.Parked) { if (Ticks == RevealTicks) Handover(); return; }

            float norm = (float)Math.Sqrt(right * right + forward * forward);
            float speed = (sprint ? 6 : Speed) / Math.Max(1, norm);
            double a = Yaw * Math.PI / 180;
            float sin = (float)Math.Sin(a), cos = (float)Math.Cos(a);
            const float gain = .15f; // Player._physics_process at 60 Hz
            vx += ((right * cos + forward * sin) * speed - vx) * gain;
            vz += ((right * sin - forward * cos) * speed - vz) * gain;
            // Keep contact on the descending ramps. The capsule, including its
            // vertical component, always moves through collision resolution.
            vy = body.Grounded ? -3.2f : Math.Max(-28, vy - Gravity * Dt);
            body.Move(vx * Dt, vy * Dt, vz * Dt);
            Steps++;
            var p = At;
            if (!body.Grounded) return;
            if (p.X > -7.62f && p.X < 2.82f && p.Z > 5.09f && p.Z < 13.62f && Math.Abs(p.Y - .6f) < .10f)
                Visited103 = true;
            // scripts/core/route.gd::_free_route: via 103 this fires on the
            // approach, directly it fires above 1.3 m on the first flight.
            // Being near the room should never count as having entered it.
            passed103 |= Visited103 || Near(p,1.5f,1.9f,5.1f,2.6f) || p.Y>1.3f;
            if (Checkpoint.Id == PointId.Yard && passed103 && AtStairs(p))
                Save(new RouteSave(PointId.Stairs, p, Yaw, Pitch, Visited103, body.Door103, body.Door203));
            if (p.X > -7.62f && p.X < 2.82f && p.Z > 6.09f && p.Z < 13.62f && Math.Abs(p.Y - 4.35f) < .10f)
                Reached203 = true;
        }
    }
}
