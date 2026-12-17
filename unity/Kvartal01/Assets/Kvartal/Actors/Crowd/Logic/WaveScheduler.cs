using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Crowd
{
    /// <summary>Комната, как её видит волна тревоги: этаж (y0) и z передней стены (rect.position.y в Godot).</summary>
    public readonly struct WaveRoom
    {
        public readonly double Y0, FrontZ;
        public WaveRoom(double y0, double frontZ) { Y0 = y0; FrontZ = frontZ; }
    }

    /// <summary>
    /// Тревога по комнатам после выстрела (hear_shot, _physics_process, _next_room из audience.gd):
    /// сначала комната выстрела, потом остальные на этаже выстрела по расстоянию до двери, потом другой этаж;
    /// интервал 0,78 с, +1,45 с при смене этажа.
    /// </summary>
    public sealed class WaveScheduler
    {
        readonly Dictionary<string, WaveRoom> _rooms;
        readonly List<string> _wave = new List<string>();
        double _wait;
        public readonly List<KeyValuePair<string, double>> Alerted = new List<KeyValuePair<string, double>>();
        public double OriginFloor { get; private set; }

        public WaveScheduler(Dictionary<string, WaveRoom> rooms) { _rooms = rooms; }

        public bool Active { get { return _wave.Count > 0; } }
        public bool AllAlerted { get { return Alerted.Count == AudienceData.DoorCodes.Length; } }
        public bool IsAlerted(string code)
        {
            foreach (var kv in Alerted)
                if (kv.Key == code)
                    return true;
            return false;
        }

        /// <summary>Перегрузка для контракта Kvartal.Contracts.ShotFired (точка выстрела Vec3).</summary>
        public List<string> HearShot(Vec3 origin, string roomName, double elapsed) { return HearShot(origin.X, origin.Y, origin.Z, roomName, elapsed); }

        /// <summary>Выстрел услышан в точке (x, y, z) в комнате с названием roomName (room_at). Возвращает комнаты, поднятые прямо сейчас.</summary>
        public List<string> HearShot(float x, float y, float z, string roomName, double elapsed)
        {
            var now = new List<string>();
            if (_wave.Count > 0 || AllAlerted)
                return now;
            OriginFloor = y >= AudienceData.Floor2 - 0.3 ? AudienceData.Floor2 : AudienceData.Floor1;
            var distances = new Dictionary<string, double>();
            foreach (string code in AudienceData.DoorCodes)
            {
                WaveRoom r = _rooms[code];
                float dx = (float)AudienceData.DoorX(code) - x;
                float dz = (float)r.FrontZ - z;
                distances[code] = roomName.StartsWith(code, StringComparison.Ordinal) ? -1.0 : (double)(dx * dx + dz * dz);
                _wave.Add(code);
            }
            double floor = OriginFloor;
            _wave.Sort((a, b) =>
            {
                bool nearA = _rooms[a].Y0 == floor, nearB = _rooms[b].Y0 == floor;
                if (nearA != nearB)
                    return nearA ? -1 : 1;
                return distances[a].CompareTo(distances[b]);
            });
            Next(elapsed, now);
            return now;
        }

        /// <summary>Шаг физики: возвращает комнаты, у которых вышло время ожидания.</summary>
        public List<string> Step(double dt, double elapsed)
        {
            var now = new List<string>();
            if (_wave.Count == 0)
                return now;
            _wait -= dt;
            if (_wait <= 0.0)
                Next(elapsed, now);
            return now;
        }

        /// <summary>Тревога из прямого попадания в комнату (_alarm): повтор по той же комнате игнорируется.</summary>
        public bool Alarm(string code, double elapsed)
        {
            if (IsAlerted(code))
                return false;
            Alerted.Add(new KeyValuePair<string, double>(code, elapsed));
            return true;
        }

        void Next(double elapsed, List<string> now)
        {
            string code = _wave[0];
            _wave.RemoveAt(0);
            if (Alarm(code, elapsed))
                now.Add(code);
            if (_wave.Count == 0)
                return;
            _wait = AudienceData.RoomGap;
            if (_rooms[_wave[0]].Y0 != _rooms[code].Y0)
                _wait += AudienceData.FloorGap;
        }
    }
}
