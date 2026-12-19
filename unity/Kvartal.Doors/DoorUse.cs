using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Doors
{
    /// <summary>Идущий мимо дверей: боец, толпа или Ярик (в Godot — узлы группы actor и yarik_leader).</summary>
    public struct Walker
    {
        public int Id;
        public Vec3 Position;
    }

    /// <summary>
    /// scripts/school/door_use.gd: взаимодействие с дверями. Игрок: E открывает и закрывает створку, на которую смотрит
    /// (луч и подсказка — на хосте). Бойцы и Ярик: закрытую створку на пути открывают сами (проверка раз в 0,12 с).
    /// </summary>
    public sealed class DoorUse
    {
        public const double Reach = 2.2;
        public const double ScanStep = 0.12;
        public const double WalkerMinSpeed = 0.5;
        public const double WalkerMaxSpeed = 12.0;    // быстрее — телепортировали, а не шли
        public const double Ahead = 1.15;             // за сколько метров до створки идущий начинает её открывать

        /// <summary>Сколько раз дверь открыл не игрок (для тестов).</summary>
        public int OpenedByNpc;

        double _scanT;
        Dictionary<int, Vec3> _prev = new Dictionary<int, Vec3>();

        static readonly string[] DeadStates = { "down", "dying", "knocked", "rising" };

        /// <summary>Идёт ли актёр: жив, не лежит, не заморожен.</summary>
        public static bool IsWalking(bool alive, string state, bool frozen)
        {
            return alive && Array.IndexOf(DeadStates, state) < 0 && !frozen;
        }

        /// <summary>Подсказка у прицела: «E — открыть дверь» / «E — закрыть дверь». keyName — название клавиши из настроек.</summary>
        public static string Prompt(string keyName, bool isOpen)
        {
            return keyName + " — " + (isOpen ? "закрыть" : "открыть") + " дверь";
        }

        /// <summary>_process: копит время и раз в ScanStep запускает Scan.</summary>
        public void Tick(double dt, IEnumerable<Walker> walkers, IReadOnlyList<DoorLeaf> leaves, IDoorHost host)
        {
            _scanT += dt;
            if (_scanT >= ScanStep)
            {
                Scan(_scanT, walkers, leaves, host);
                _scanT = 0.0;
            }
        }

        public void Scan(double dt, IEnumerable<Walker> walkers, IReadOnlyList<DoorLeaf> leaves, IDoorHost host)
        {
            var closed = new List<DoorLeaf>();
            foreach (DoorLeaf leaf in leaves)
                if (leaf != null && !leaf.Knocked && !leaf.IsOpen && !leaf.IsMoving)
                    closed.Add(leaf);
            var now = new Dictionary<int, Vec3>();
            foreach (Walker w in walkers)
            {
                now[w.Id] = w.Position;
                Vec3 before;
                if (closed.Count == 0 || !_prev.TryGetValue(w.Id, out before))
                    continue;
                Vec3 v = (w.Position - before) / (float)Math.Max(dt, 0.001);
                v = new Vec3(v.X, 0f, v.Z);
                float speed = v.Length;
                if (speed < WalkerMinSpeed || speed > WalkerMaxSpeed)
                    continue;
                foreach (DoorLeaf leaf in closed)
                    if (leaf.WalkerAhead(w.Position, v, Ahead) && leaf.OpenFor(w.Position, host))
                        OpenedByNpc++;
            }
            _prev = now;
        }

        /// <summary>Нажатие E: створка, на которую смотрит игрок, переключается от позиции игрока. true — нажатие обработано.</summary>
        public static bool Interact(DoorLeaf target, Vec3 playerPosition, IDoorHost host)
        {
            if (target == null)
                return false;
            target.Toggle(playerPosition, host);
            return true;
        }
    }
}
