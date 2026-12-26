using System;
using System.Collections;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.Story.Yarik
{
    /// <summary>
    /// Port of scripts/yarik/yarik_actions.gd for Yarik's cutscene actions. Each action runs as a coroutine
    /// (<see cref="Coroutine"/>) that the host advances by calling <see cref="Tick"/> once per physics step.
    /// Starting an action cancels the previous one. <see cref="Cancel"/> interrupts the current action.
    /// The method starts the action and runs its first step immediately, like a Godot call without await.
    /// On completion <see cref="Busy"/> becomes "" and <see cref="ActionDone"/> fires.
    /// Pass the original line for “Here!” ("Держи!") through IYarikBody.Say. Preserve the exact line.
    /// </summary>
    public sealed class YarikActions
    {
        /// <summary>Default physics step for the first action step before any Tick call.</summary>
        public const float DefaultDt = 1f / 60f;

        public event Action<string> ActionDone;
        public event Action<string> Handed;

        readonly IYarikBody _y;
        readonly IPlayerRef _player;
        readonly IYarikWorld _world;
        readonly ISfxService _sfx;
        readonly IYarikGun _gun;

        /// <summary>Actions stop the AI leader (YarikLeader) if connected.</summary>
        public YarikLeader Leader;

        Coroutine _current;
        readonly List<Coroutine> _background = new List<Coroutine>();
        float _dt = DefaultDt;

        /// <summary>Name of the current action or "".</summary>
        public string Busy { get; private set; } = "";

        public YarikActions(IYarikBody yarik, IPlayerRef player, IYarikWorld world, ISfxService sfx = null, IYarikGun gun = null)
        {
            _y = yarik; _player = player; _world = world; _sfx = sfx; _gun = gun;
        }

        /// <summary>Advance the current action and tweens by one physics step.</summary>
        public void Tick(float dt)
        {
            _dt = dt;
            var cur = _current;
            cur?.Tick(dt);
            // iterate over a copy because Tick may replace background tweens started by the action
            for (int i = 0; i < _background.Count; i++)
            {
                var b = _background[i];
                b.Tick(dt);
            }
            _background.RemoveAll(b => b.Done);
        }

        // ---------------------------------------------------------------- helpers

        void Interrupt()
        {
            _current = null;
            _background.Clear();
        }

        /// <summary>Cancel the current action and reset poses (cancel in Godot).</summary>
        public void Cancel()
        {
            Interrupt();
            Busy = "";
            _y.ExtSpeed = 0f;
            _y.PoseLK = 0f; _y.PoseRK = 0f;
            _y.Crouch = 0f;
            _y.YawLock = false;
        }

        void Begin(string name, IEnumerator routine)
        {
            Interrupt();
            Busy = name;
            if (Leader != null && (Leader.State == LeaderState.Run || Leader.State == LeaderState.Wait || Leader.State == LeaderState.Window))
                Leader.Halt();
            var co = new Coroutine(routine);
            _current = co;
            co.Tick(_dt);   // first step runs immediately, like a call without await
        }

        void End(string name)
        {
            Busy = "";
            _y.ExtSpeed = 0f;
            ActionDone?.Invoke(name);
        }

        /// <summary>Background tween (tween_property without await). Interrupting the action stops the tween.</summary>
        void Bg(IEnumerator routine)
        {
            var co = new Coroutine(routine);
            _background.Add(co);
            co.Tick(_dt);
        }

        IEnumerator Tween(Func<float> get, Action<float> set, float to, float seconds) =>
            Tweens.Property(get, set, to, seconds, () => _dt);

        IEnumerator TweenCrouch(float to, float sec) => Tween(() => _y.Crouch, v => _y.Crouch = v, to, sec);
        IEnumerator TweenPoseL(float to, float sec) => Tween(() => _y.PoseLK, v => _y.PoseLK = v, to, sec);
        IEnumerator TweenPoseR(float to, float sec) => Tween(() => _y.PoseRK, v => _y.PoseRK = v, to, sec);

        /// <summary>Wait for the background coroutine to finish (await tween.finished).</summary>
        static IEnumerator Until(Coroutine co)
        {
            while (!co.Done) yield return null;
        }

        /// <summary>Wait in seconds of physics time.</summary>
        IEnumerator Frames(float sec)
        {
            float t = 0f;
            while (t < sec)
            {
                yield return null;
                t += _dt;
            }
        }

        // ---------------------------------------------------------------- movement

        float Ground(Vec3 p) => _world.GroundY(p, 0.8f, 1.5f) ?? p.Y;

        /// <summary>Run straight toward the point, following the floor, until within stopDist.</summary>
        IEnumerator Go(Vec3 pos, float speed, float stopDist = 0.12f)
        {
            while (true)
            {
                Vec3 to = (pos - _y.Position).WithY(0f);
                float d = to.Length;
                if (d <= stopDist) break;
                float step = Math.Min(d, speed * _dt);
                Vec3 p = _y.Position + to.Normalized() * step;
                p = p.WithY(Ground(p));
                _y.Position = p;
                _y.TargetYaw = YMath.YawTo(to.X, to.Z);
                _y.ExtSpeed = speed;
                yield return null;
            }
            _y.ExtSpeed = 0f;
        }

        void Face(Vec3 p)
        {
            Vec3 d = p - _y.Position;
            _y.TargetYaw = YMath.YawTo(d.X, d.Z);
        }

        public void RunTo(Vec3 pos, float speed = 5.6f)
        {
            Begin("run_to", RunToRoutine(pos, speed));
        }

        IEnumerator RunToRoutine(Vec3 pos, float speed)
        {
            _y.YawLock = false;
            yield return Go(pos, speed);
            End("run_to");
        }

        // ---------------------------------------------------------------- weapon handover

        /// <summary>
        /// Local item transform on the hand (carry_transform). The barrel points forward along the extended wing.
        /// The 12 values are the origin followed by basis columns X, Y, Z as in the exported pose. The basis is Euler(−π/2, 0, π)
        /// in YXZ order, with origin = −(basis · grip).
        /// </summary>
        public static float[] CarryTransform(Vec3? grip = null)
        {
            Vec3 g = grip ?? new Vec3(0f, -0.03f, -0.3f);
            // Rx(−π/2) · Rz(π), with Ry(0) equal to the identity
            float cx = (float)Math.Cos(-Math.PI * 0.5), sx = (float)Math.Sin(-Math.PI * 0.5);
            float cz = (float)Math.Cos(Math.PI), sz = (float)Math.Sin(Math.PI);
            // matrix rows
            float[,] rx = { { 1, 0, 0 }, { 0, cx, -sx }, { 0, sx, cx } };
            float[,] rz = { { cz, -sz, 0 }, { sz, cz, 0 }, { 0, 0, 1 } };
            var b = new float[3, 3];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    for (int k = 0; k < 3; k++) b[i, j] += rx[i, k] * rz[k, j];
            float ox = -(b[0, 0] * g.X + b[0, 1] * g.Y + b[0, 2] * g.Z);
            float oy = -(b[1, 0] * g.X + b[1, 1] * g.Y + b[1, 2] * g.Z);
            float oz = -(b[2, 0] * g.X + b[2, 1] * g.Y + b[2, 2] * g.Z);
            return new[]
            {
                ox, oy, oz,
                b[0, 0], b[1, 0], b[2, 0],
                b[0, 1], b[1, 1], b[2, 1],
                b[0, 2], b[1, 2], b[2, 2],
            };
        }

        /// <summary>
        /// Yarik picks up prop, runs to the player, extends his left wing and passes the item to the player.
        /// grant gives the player the weapon (story.take_rifle in the game). Hide the prop.
        /// </summary>
        public void HandOver(ICarryProp prop, string itemName = "item", Action grant = null, float[] carryPose = null)
        {
            Begin("hand_over", HandOverRoutine(prop, itemName, grant, carryPose));
        }

        IEnumerator HandOverRoutine(ICarryProp prop, string itemName, Action grant, float[] carryPose)
        {
            GunDown();
            if (prop != null)
            {
                prop.AttachToLeftHand(carryPose ?? CarryTransform());
                prop.Visible = true;
            }
            // run to within 1.1 m of the player and face them
            Vec3 toP = (_player.Position - _y.Position).WithY(0f);
            Vec3 spot = _player.Position - toP.Normalized() * 1.1f;
            _y.YawLock = false;
            yield return Go(spot, 5.2f, 0.1f);
            Face(_player.Position);
            yield return Frames(0.25f);
            // extend the wing forward and slightly up, moving the item toward the player's camera
            _y.PoseL = new Vec3(-((float)Math.PI * 0.5f + 0.12f), -0.25f, -0.05f);
            var tw = new Coroutine(TweenPoseL(1.0f, 0.35f));
            _background.Add(tw);
            yield return Until(tw);
            if (_y.Talking <= 0f) _y.Say("", "Держи!", 1.0f);
            yield return Frames(0.55f);
            if (prop != null)
            {
                Vec3 target = _player.CameraPosition + new Vec3(0, -0.25f, 0);
                var tw2 = new Coroutine(MoveProp(prop, target, 0.25f));
                _background.Add(tw2);
                yield return Until(tw2);
                prop.Visible = false;
            }
            grant?.Invoke();
            Handed?.Invoke(itemName);
            var tw3 = new Coroutine(TweenPoseL(0f, 0.3f));
            _background.Add(tw3);
            yield return Until(tw3);
            End("hand_over");
        }

        IEnumerator MoveProp(ICarryProp prop, Vec3 to, float seconds)
        {
            Vec3 from = prop.Position;
            float t = 0f;
            while (true)
            {
                yield return null;
                t += _dt;
                if (t >= seconds) break;
                prop.Position = Vec3.Lerp(from, to, t / seconds);
            }
            prop.Position = to;
        }

        // ---------------------------------------------------------------- hatch

        /// <summary>Run up to the hatch from TopPoint, lift the lid and look into the opening.</summary>
        public void OpenHatch(IHatch hatch, float sec = 0.9f)
        {
            Begin("open_hatch", OpenHatchRoutine(hatch, sec));
        }

        IEnumerator OpenHatchRoutine(IHatch hatch, float sec)
        {
            GunDown();
            yield return Go(hatch.TopPoint, 5.6f, 0.15f);
            _y.TargetYaw = YMath.YawTo(hatch.Center.X - _y.Position.X, hatch.Center.Z - _y.Position.Z);
            // pull the lid up with both wings
            _y.PoseL = new Vec3(-1.9f, 0f, -0.2f); _y.PoseR = new Vec3(-1.9f, 0f, 0.2f);
            var tw = new Coroutine(Tweens.Parallel(_dt, TweenPoseL(1.0f, 0.25f), TweenPoseR(1.0f, 0.25f)));
            _background.Add(tw);
            yield return Until(tw);
            hatch.Open(sec);
            yield return Frames(sec * 0.8f);
            _y.PoseLK = 0f; _y.PoseRK = 0f;
            End("open_hatch");
        }

        /// <summary>Take cover 0.5 m west of the raised lid's plane (hinge at x0−0.1).</summary>
        public static Vec3 LidCoverPoint(IHatch hatch)
        {
            Vec3 pivot = hatch.LidPivotPosition;
            Vec3 p = new Vec3(pivot.X - 0.5f, 0f, pivot.Z + 0.25f);
            float y = hatch.RoofHeight(p.X, p.Z);
            if (y < -1e5f) y = pivot.Y - 0.3f;
            return p.WithY(y);
        }

        /// <summary>Crouch behind the raised lid shield for seconds. threat is the source of incoming fire.</summary>
        public void CoverBehindHatch(IHatch hatch, Vec3 threat, float seconds = 3.0f)
        {
            Begin("cover_hatch", CoverBehindHatchRoutine(hatch, threat, seconds));
        }

        IEnumerator CoverBehindHatchRoutine(IHatch hatch, Vec3 threat, float seconds)
        {
            GunDown();
            hatch.InstallLid();
            if (!hatch.IsOpen) hatch.Open(0.6f);
            Vec3 spot = LidCoverPoint(hatch);
            yield return Go(spot, 6.0f, 0.1f);
            Face(threat);
            Bg(TweenCrouch(0.9f, 0.25f));
            // head tucked in, eyes on the player
            yield return Frames(seconds);
            var tw2 = new Coroutine(TweenCrouch(0f, 0.3f));
            _background.Add(tw2);
            yield return Until(tw2);
            End("cover_hatch");
        }

        /// <summary>Jump down the hatch with the player along DescendPath over dur seconds, landing in the corridor.</summary>
        public void DescendHatch(IHatch hatch, float dur = 2.1f)
        {
            Begin("descend", DescendHatchRoutine(hatch, dur));
        }

        IEnumerator DescendHatchRoutine(IHatch hatch, float dur)
        {
            GunDown();
            var path = hatch.DescendPath;
            _y.YawLock = false;
            float total = 0f;
            for (int i = 1; i < path.Count; i++) total += path[i].DistanceTo(path[i - 1]);
            _y.Flying = false;
            int seg = 0;
            float segT = 0f;
            _y.Position = path[0];
            while (seg < path.Count - 1)
            {
                yield return null;
                segT += _dt * total / dur;
                Vec3 a = path[seg], b = path[seg + 1];
                float len = a.DistanceTo(b);
                if (segT >= len)
                {
                    segT -= len; seg++;
                    if (seg >= path.Count - 1) break;
                    a = path[seg]; b = path[seg + 1]; len = a.DistanceTo(b);
                }
                _y.Position = Vec3.Lerp(a, b, YMath.Clamp(segT / Math.Max(len, 0.001f), 0f, 1f));
                Vec3 d = (b - a).WithY(0f);
                if (d.Length > 0.01f) _y.TargetYaw = YMath.YawTo(d.X, d.Z);
                _y.ExtSpeed = 3.0f;
                _y.Crouch = 0f;
            }
            _y.Position = path[path.Count - 1];
            End("descend");
        }

        // ---------------------------------------------------------------- desk and cover

        /// <summary>Stand on the side of the desk opposite dir and push it dist meters with wings extended forward.</summary>
        public void PushDesk(IDesk desk, Vec3 dir, float dist = 1.5f, float speed = 1.6f)
        {
            Begin("push_desk", PushDeskRoutine(desk, dir, dist, speed));
        }

        IEnumerator PushDeskRoutine(IDesk desk, Vec3 dir, float dist, float speed)
        {
            GunDown();
            dir = dir.WithY(0f).Normalized();
            Vec3 behind = desk.Position - dir * 0.85f;
            behind = behind.WithY(Ground(behind));
            yield return Go(behind, 5.4f, 0.08f);
            Face(desk.Position);
            _y.PoseL = new Vec3(-1.35f, 0.1f, -0.2f); _y.PoseR = new Vec3(-1.35f, -0.1f, 0.2f);
            var tw = new Coroutine(Tweens.Parallel(_dt, TweenPoseL(1.0f, 0.2f), TweenPoseR(1.0f, 0.2f)));
            _background.Add(tw);
            yield return Until(tw);
            if (!desk.IsValid) yield break;
            if (desk.Frozen) desk.Frozen = false;
            Vec3 start = desk.Position;
            float soundT = 0f, elapsed = 0f, lastMoved = 0f, stall = 0f;
            while (desk.IsValid)
            {
                float moved = (desk.Position - start).Dot(dir);
                if (moved >= dist) break;
                elapsed += _dt;
                if (moved - lastMoved < 0.02f * _dt * 60.0f * 0.2f) stall += _dt;
                else stall = 0f;
                lastMoved = Math.Max(lastMoved, moved);
                if (stall > 1.5f || elapsed > 10.0f) break;   // blocked by a wall or another desk
                desk.LinearVelocity = Vec3.Lerp(desk.LinearVelocity, dir * speed, 0.25f);
                Vec3 p = desk.Position - dir * 0.85f;
                p = p.WithY(Ground(p));
                _y.Position = p;
                _y.TargetYaw = YMath.YawTo(dir.X, dir.Z);
                _y.ExtSpeed = speed * 1.8f;
                soundT -= _dt;
                if (soundT <= 0f)
                {
                    soundT = 0.55f;
                    _sfx?.PlayAt("fence", desk.Position, -16.0f);
                }
                yield return null;
            }
            _y.ExtSpeed = 0f;
            if (!desk.IsValid) yield break;
            desk.LinearVelocity = Vec3.Zero;
            _y.PoseLK = 0f; _y.PoseRK = 0f;
            End("push_desk");
        }

        /// <summary>Crouch behind the object at radius from its center on the side away from the threat. If shoot=true, occasionally peek out and fire.</summary>
        public void CoverBehind(ICoverObject obj, Vec3 threat, float seconds = 4.0f, bool shoot = true, float radius = 0.7f)
        {
            Begin("cover", CoverBehindRoutine(obj, threat, seconds, shoot, radius));
        }

        IEnumerator CoverBehindRoutine(ICoverObject obj, Vec3 threat, float seconds, bool shoot, float radius)
        {
            Vec3 away = (obj.Position - threat).WithY(0f).Normalized();
            Vec3 spot = obj.Position + away * radius;
            spot = spot.WithY(Ground(spot));
            _y.YawLock = false;
            yield return Go(spot, 5.8f, 0.1f);
            Face(threat);
            float t = 0f;
            if (_gun != null && shoot)
            {
                _gun.Enabled = true; _gun.BodyTurn = true;
            }
            while (t < seconds)
            {
                yield return null;
                t += _dt;
                // crouch until a target appears, then pop up for 1.1 s and fire
                bool up = _gun != null && shoot && _gun.HasTarget && YMath.FMod(t, 3.2f) < 1.1f;
                _y.Crouch = YMath.MoveToward(_y.Crouch, up ? 0.25f : 0.85f, _dt * 5.0f);
            }
            _gun?.Lower();
            _y.Crouch = 0f;
            End("cover");
        }

        // ---------------------------------------------------------------- other actions

        public void GunDown()
        {
            if (_gun != null)
            {
                _gun.Enabled = false;
                _gun.Lower();
            }
        }

        /// <summary>Run ahead of the player to lead them along the waypoints. Requires an attached Leader.</summary>
        public void Lead(IEnumerable<Vec3> route)
        {
            if (Leader == null) throw new InvalidOperationException("Lead: Leader not connected (YarikCombat.setup)");
            Interrupt();
            Busy = "lead";
            Leader.SetPath(route);
            if (_gun != null) _gun.Enabled = true;
            Leader.Go();
        }

        /// <summary>Yarik flinches and crouches as a helicopter burst passes overhead.</summary>
        public void Flinch(float sec = 0.8f)
        {
            Leader?.Duck(sec);
            Bg(Tweens.Sequence(TweenCrouch(0.7f, 0.1f), Tweens.Interval(sec), TweenCrouch(0f, 0.3f)));
        }
    }
}
