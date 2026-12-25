using System;
using Kvartal.Contracts;

namespace Kvartal.Doors
{
    /// <summary>
    /// Hatch from the west wing roof to the second-floor corridor (scripts/school/hatch.gd). The west-hinged lid opens
    /// 105° with a TRANS_BACK/EASE_OUT Tween and closes with TRANS_QUAD/EASE_IN. The host builds the shaft and ladder.
    /// </summary>
    public sealed class Hatch
    {
        public const double CenterX = -18.95;
        public const double CenterZ = -1.65;
        public static readonly double LidOpenAngle = 105.0 * Math.PI / 180.0;

        public bool IsOpen;
        public Vec3 Center = Vec3.Zero;     // center of the opening at attic floor level
        public double RoofY = 9.02;         // height of the sloping roof over the hatch
        public double CurbTop = 9.4;
        public Vec3 LidPivot = Vec3.Zero;   // lid hinge in world space
        /// <summary>Lid rotation.z about the hinge in radians.</summary>
        public double LidAngle;
        public int LidCollisionLayer = 1 << (CollisionLayers.World - 1);
        public bool LidVisible = true;
        /// <summary>The lid is fully open. Godot emits opened when the Tween finishes.</summary>
        public Action Opened;

        // Tween animates one angle at a time
        bool _moving;
        bool _opening;
        double _elapsed, _duration, _from, _to;
        bool _started;

        /// <summary>Height of the "kvartal-12" roof slope at (x, z), or −∞ outside the roof.</summary>
        public static double RoofHeight(double x, double z)
        {
            const double a = 5.52, b = 7.02, k = 4.6368;
            double u = a - Math.Abs(x + 23.0), v = b - Math.Abs(z + 4.5);
            if (u < 0 || v < 0)
                return double.NegativeInfinity;
            return 8.5 + 1.64 * Math.Max(0.0, Math.Min(u / a, v / k));
        }

        /// <summary>build() derives these values from the hatch bottom (bottom.x, bottom.z) and the top surface of the attic floor (top).</summary>
        public void Build(double bottomX, double bottomZ, double top)
        {
            Center = new Vec3((float)bottomX, (float)top, (float)bottomZ);
            RoofY = RoofHeight(bottomX + 0.45, bottomZ);
            CurbTop = RoofHeight(bottomX - 0.45, bottomZ) + 0.3;
            double x0 = bottomX - 0.45;
            LidPivot = new Vec3((float)(x0 - 0.1), (float)(CurbTop + 0.03), (float)bottomZ);
        }

        /// <summary>Foot position on the roof beside the hatch. Approach from the side, outside the arc of the west hinge.</summary>
        public Vec3 TopPoint()
        {
            float z = Center.Z - 1.1f;
            return new Vec3(Center.X, (float)RoofHeight(Center.X, z), z);
        }

        /// <summary>Player foot positions during descent from the roof → above the opening → down the ladder → corridor floor.</summary>
        public Vec3[] DescendPath()
        {
            float lx = (float)(Center.X + 0.45 - 0.12 - 0.35);
            float curb = (float)(CurbTop + 0.12);
            return new[]
            {
                new Vec3(Center.X, curb, Center.Z - 1.1f),
                new Vec3(lx, curb, Center.Z),
                new Vec3(lx, (float)(CurbTop - 1.0), Center.Z),
                new Vec3(lx, 4.37f, Center.Z),
                new Vec3(Center.X - 0.9f, 4.35f, Center.Z),
            };
        }

        /// <summary>Open in sec seconds (default 1.2). The host plays "metal" at −2 dB.</summary>
        public void Open(IDoorHost host, double sec = 1.2)
        {
            if (IsOpen)
                return;
            IsOpen = true;
            Start(LidOpenAngle, sec, true);
            host.Play(SurfaceKinds.Metal, LidPivot, -2.0);
        }

        /// <summary>Close in sec seconds (default 0.8). The host plays "metal" at 0 dB when the motion ends.</summary>
        public void Close(IDoorHost host, double sec = 0.8)
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            _closeHost = host;
            Start(0.0, sec, false);
        }

        IDoorHost _closeHost;

        void Start(double to, double sec, bool opening)
        {
            _moving = true;
            _opening = opening;
            _elapsed = 0.0;
            _duration = sec;
            _to = to;
            _started = false;
        }

        /// <summary>Skipping on any frame and completing the descent produce the same end state.</summary>
        public void RemoveLid()
        {
            _moving = false;
            IsOpen = true;
            LidCollisionLayer = 0;
            LidVisible = false;
        }

        public void ResetLid(bool openedNow, bool attached)
        {
            _moving = false;
            IsOpen = openedNow;
            if (IsOpen)
                LidAngle = LidOpenAngle;
            LidVisible = attached;
            LidCollisionLayer = attached ? 1 : 0;
        }

        /// <summary>Advance the lid animation by one process frame.</summary>
        public void Update(double dt)
        {
            if (!_moving)
                return;
            if (!_started)
            {
                _started = true;
                _from = LidAngle;
            }
            _elapsed += dt;
            double time = Math.Min(_elapsed, _duration);
            double t = _duration > 0.0 ? time / _duration : 1.0;
            double eased = _opening ? BackOut(t) : t * t;
            LidAngle = _from + (_to - _from) * eased;
            if (time >= _duration)
            {
                _moving = false;
                if (_opening)
                {
                    if (Opened != null)
                        Opened();
                }
                else if (_closeHost != null)
                {
                    _closeHost.Play(SurfaceKinds.Metal, LidPivot, 0.0);
                }
            }
        }

        /// <summary>Tween.TRANS_BACK + EASE_OUT slightly overshoots and settles back.</summary>
        static double BackOut(double t)
        {
            const double s = 1.70158;
            t -= 1.0;
            return t * t * ((s + 1.0) * t + s) + 1.0;
        }
    }

    /// <summary>
    /// In scripts/yarik/yarik_lid.gd the raised lid acts as a shield. Helicopter rounds make it ring, spark and shudder
    /// in a damped oscillation about its base angle. The host provides the time (Time.get_ticks_msec in Godot).
    /// </summary>
    public sealed class LidShield
    {
        public int Hits;
        double _kick;
        double _base;

        public double Kick { get { return _kick; } }

        /// <summary>On bullet_hit the host plays "metal" at −8 dB. angleNow is the lid's current rotation.z.</summary>
        public void Hit(double angleNow)
        {
            Hits += 1;
            if (_kick < 0.001)
                _base = angleNow;
            _kick = Math.Min(_kick + 0.9, 1.6);
        }

        /// <summary>Decay by 5 per second in _process. Return the new lid angle or null if there is no oscillation.</summary>
        public double? Update(double dt, double ticksMsec)
        {
            if (_kick <= 0.0)
                return null;
            _kick = Math.Max(0.0, _kick - dt * 5.0);
            double angle = _base + 0.025 * _kick * Math.Sin(ticksMsec * 0.06);
            if (_kick <= 0.0)
                angle = _base;
            return angle;
        }
    }

    /// <summary>The helicopter fires 26 rounds per burst at the hatch at 26 rounds per second (scripts/school/hatch_scene.gd).</summary>
    public sealed class LidBurst
    {
        public const int RoundsPerBurst = 26;
        public const double Rate = 26.0;

        public int Left;
        double _acc;

        public bool Active { get { return Left > 0; } }

        public void Start(int rounds = RoundsPerBurst)
        {
            Left = rounds;
            _acc = 0.0;
        }

        public void Stop() { Left = 0; }

        /// <summary>Shots this _physics_process frame. Aim points cluster around the lid center, 0.55 m above the hinge (pivot).
        /// The host applies 0.15 camera shake after the last shot of the burst.</summary>
        public System.Collections.Generic.List<Vec3> Step(double dt, Vec3 pivot, IRandom random, out bool finished)
        {
            var shots = new System.Collections.Generic.List<Vec3>();
            finished = false;
            if (Left <= 0)
                return shots;
            _acc += dt * Rate;
            Vec3 c = pivot + new Vec3(0f, 0.55f, 0f);
            while (_acc >= 1.0 && Left > 0)
            {
                _acc -= 1.0;
                Left -= 1;
                float x = (float)random.RandfRange(-0.2, 0.25), y = (float)random.RandfRange(-0.45, 0.5), z = (float)random.RandfRange(-0.55, 0.55);
                shots.Add(c + new Vec3(x, y, z));
            }
            finished = Left == 0;
            return shots;
        }
    }
}
