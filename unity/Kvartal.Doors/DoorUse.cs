using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Doors
{
    /// <summary>A walker passing doors can be a fighter, crowd member or Yarik (Godot groups actor and yarik_leader).</summary>
    public struct Walker
    {
        public int Id;
        public Vec3 Position;
    }

    /// <summary>
    /// Door interaction from scripts/school/door_use.gd. E toggles the door the player faces. The host handles the ray and prompt.
    /// Fighters and Yarik check every 0.12 s for closed doors in their path and open them automatically.
    /// </summary>
    public sealed class DoorUse
    {
        public const double Reach = 2.2;
        public const double ScanStep = 0.12;
        public const double WalkerMinSpeed = 0.5;
        public const double WalkerMaxSpeed = 12.0;    // higher speeds indicate teleportation
        public const double Ahead = 1.15;             // distance in meters at which a walker starts opening a door

        /// <summary>Number of times NPCs opened doors, for tests.</summary>
        public int OpenedByNpc;

        double _scanT;
        Dictionary<int, Vec3> _prev = new Dictionary<int, Vec3>();

        static readonly string[] DeadStates = { "down", "dying", "knocked", "rising" };

        /// <summary>A walking actor must be alive, upright and unfrozen.</summary>
        public static bool IsWalking(bool alive, string state, bool frozen)
        {
            return alive && Array.IndexOf(DeadStates, state) < 0 && !frozen;
        }

        /// <summary>Crosshair prompt, «E — открыть дверь» / «E — закрыть дверь». keyName comes from the key bindings.</summary>
        public static string Prompt(string keyName, bool isOpen)
        {
            return keyName + " — " + (isOpen ? "закрыть" : "открыть") + " дверь";
        }

        /// <summary>Accumulate time in _process and run Scan once per ScanStep.</summary>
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

        /// <summary>Pressing E toggles the targeted leaf from the player's position. Return true if handled.</summary>
        public static bool Interact(DoorLeaf target, Vec3 playerPosition, IDoorHost host)
        {
            if (target == null)
                return false;
            target.Toggle(playerPosition, host);
            return true;
        }
    }
}
