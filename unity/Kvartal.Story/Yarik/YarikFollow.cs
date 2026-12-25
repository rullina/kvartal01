using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Story.Yarik
{
    /// <summary>
    /// Yarik walks behind the player along the player's own trail, so he takes the same doors, and stops a short way
    /// back. New in Unity; the Godot Yarik only led. Godot coordinates, like <see cref="YarikLeader"/>.
    /// </summary>
    public sealed class YarikFollow
    {
        /// <summary>He stops this close to the player and moves again beyond <see cref="Resume"/>.</summary>
        public const float Stop = 1.8f, Resume = 2.6f;
        public const float Speed = 5.2f, SpeedFar = 6.4f;
        const float Step = 0.4f, Jump = 3f, Lost = 6f, Side = 0.3f;

        readonly IYarikBody _yarik;
        readonly IPlayerRef _player;
        readonly IYarikWorld _world;
        readonly List<Vec3> _trail = new List<Vec3>();
        double _speed;

        public YarikFollow(IYarikBody yarik, IPlayerRef player, IYarikWorld world)
        {
            _yarik = yarik; _player = player; _world = world;
        }

        public bool Moving { get; private set; }

        /// <summary>Forget the old trail. Call when following starts or after the player leaves a vehicle.</summary>
        public void Reset()
        {
            _trail.Clear();
            Moving = false;
            _speed = 0;
            _yarik.ExtSpeed = 0f;
        }

        /// <summary>One physics step.</summary>
        public void Tick(float dt)
        {
            Vec3 player = _player.Position;
            if (_trail.Count > 0 && Flat(player - _trail[_trail.Count - 1]) > Jump) _trail.Clear();
            if (_trail.Count == 0 || Flat(player - _trail[_trail.Count - 1]) >= Step) _trail.Add(player);
            // Cut corners and loops: drop a point once the next one is in plain view.
            while (_trail.Count > 1 && Clear(_yarik.Position, _trail[1])) _trail.RemoveAt(0);

            float away = Flat(player - _yarik.Position);
            // The player left without him (a drive, a restart): appear where they are instead of walking through walls.
            if (Flat(_trail[0] - _yarik.Position) > Lost && !Clear(_yarik.Position, _trail[0]))
            {
                _yarik.Position = _trail[0];
                away = Flat(player - _yarik.Position);
            }
            bool near = away <= (Moving ? Stop : Resume) && Clear(_yarik.Position, player);
            Moving = !near;
            _speed = YMath.MoveToward(_speed, Moving ? (away > 5f ? SpeedFar : Speed) : 0.0, dt * 14.0);
            _yarik.ExtSpeed = (float)_speed;
            if (!Moving) return;

            float left = (float)_speed * dt;
            Vec3 from = _yarik.Position, at = from;
            while (left > 0f && _trail.Count > 0)
            {
                Vec3 to = (_trail[0] - at).WithY(0f);
                float length = to.Length;
                if (length <= left)
                {
                    at += to;
                    left -= length;
                    if (_trail.Count == 1) break;
                    _trail.RemoveAt(0);
                }
                else
                {
                    at += to * (left / length);
                    left = 0f;
                }
            }
            _yarik.Position = at.WithY(_world.GroundY(at, 0.8f, 1.2f) ?? at.Y);
            Vec3 moved = (at - from).WithY(0f);
            if (moved.Length > 0.001f) _yarik.TargetYaw = YMath.YawTo(moved.X, moved.Z);
        }

        /// <summary>Whether a body as wide as Yarik can walk straight from a to b.</summary>
        public bool Clear(Vec3 a, Vec3 b) => Clear(_world, a, b);

        public static bool Clear(IYarikWorld world, Vec3 a, Vec3 b)
        {
            Vec3 to = (b - a).WithY(0f);
            float length = to.Length;
            if (length < 0.05f) return true;
            Vec3 ahead = to * (1f / length), side = ahead.Cross(Vec3.Up).Normalized() * Side;
            Vec3 eye = a + new Vec3(0f, 0.45f, 0f);
            return !world.Blocked(eye, ahead, length) && !world.Blocked(eye + side, ahead, length) &&
                !world.Blocked(eye - side, ahead, length);
        }

        static float Flat(Vec3 v) => v.WithY(0f).Length;
    }
}
