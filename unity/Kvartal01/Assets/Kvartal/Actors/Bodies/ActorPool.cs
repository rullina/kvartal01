using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies
{
    /// <summary>Host API for building and spawning actors. Pooling saves 8–10 ms per actor on the deployment frame.</summary>
    public interface IActorFactory<T> where T : class
    {
        /// <summary>Build a hidden, inactive reserve actor far below the map, outside the "actor" and kind groups.</summary>
        T BuildSpare(string kind, string model);
        /// <summary>On a pool miss, build under the parent at the requested position.</summary>
        T BuildNow(string kind, string model, Vector3 position);
        /// <summary>Reparent a reserve actor, restore its groups and processing, show and position it, and set velocity to 0.</summary>
        void Activate(T actor, string kind, Vector3 position);
        /// <summary>Actor model variant (empty string if unknown).</summary>
        string Variant(T actor);
    }

    /// <summary>
    /// Actor pool from actor_pool.gd. <see cref="Warm"/> queues requests and <see cref="Update"/> builds one actor
    /// per frame. <see cref="Take"/> returns a ready actor or builds one on demand. Live actors cannot return to the pool.
    /// </summary>
    public sealed class ActorPool<T> where T : class
    {
        private readonly IActorFactory<T> _factory;
        private readonly Dictionary<string, List<T>> _spare = new Dictionary<string, List<T>>();
        private readonly Queue<(string kind, string model)> _queue = new Queue<(string, string)>();

        /// <summary>Total reserve actors built.</summary>
        public int Built { get; private set; }
        public int Taken { get; private set; }
        /// <summary>Calls to take() that had to build an actor on demand.</summary>
        public int Missed { get; private set; }

        public ActorPool(IActorFactory<T> factory)
        {
            _factory = factory;
        }

        public void Warm(string kind, int n, string model = "")
        {
            for (int i = 0; i < n; i++) _queue.Enqueue((kind, model));
        }

        /// <summary>Ready and queued actors of this kind.</summary>
        public int Count(string kind)
        {
            int ready = _spare.TryGetValue(kind, out var list) ? list.Count : 0;
            int queued = 0;
            foreach (var q in _queue) if (q.kind == kind) queued++;
            return ready + queued;
        }

        public int Ready(string kind) => _spare.TryGetValue(kind, out var list) ? list.Count : 0;

        public T Take(string kind, Vector3 position, string model = "")
        {
            T actor = null;
            if (_spare.TryGetValue(kind, out var list))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (model.Length == 0 || _factory.Variant(list[i]) == model)
                    {
                        actor = list[i];
                        list.RemoveAt(i);
                        break;
                    }
                }
            }
            if (actor == null)
            {
                Missed++;
                actor = _factory.BuildNow(kind, model, position);
                Taken++;
                return actor;
            }
            _factory.Activate(actor, kind, position);
            Taken++;
            return actor;
        }

        /// <summary>Build one queued actor per frame (_process).</summary>
        public void Update()
        {
            if (_queue.Count == 0) return;
            var q = _queue.Dequeue();
            var actor = _factory.BuildSpare(q.kind, q.model);
            if (!_spare.TryGetValue(q.kind, out var list))
            {
                list = new List<T>();
                _spare[q.kind] = list;
            }
            list.Add(actor);
            Built++;
        }
    }
}
