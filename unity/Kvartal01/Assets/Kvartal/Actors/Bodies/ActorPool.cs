using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies
{
    /// <summary>Как хост собирает и выдаёт людей. Сборка актёра стоит 8–10 мс, пул прячет её от кадра высадки.</summary>
    public interface IActorFactory<T> where T : class
    {
        /// <summary>Собрать актёра в запасе: скрыт, без обработки, далеко под картой, вне групп «actor» и вида.</summary>
        T BuildSpare(string kind, string model);
        /// <summary>Собрать на месте (промах пула): добавлен в родителя, на позиции.</summary>
        T BuildNow(string kind, string model, Vector3 position);
        /// <summary>Достать из запаса: перенести к родителю, вернуть в группы, включить обработку, показать, на позицию, скорость 0.</summary>
        void Activate(T actor, string kind, Vector3 position);
        /// <summary>Вариант модели актёра («» — неизвестен).</summary>
        string Variant(T actor);
    }

    /// <summary>
    /// Пул заготовленных людей (порт actor_pool.gd): <see cref="Warm"/> ставит заказ, <see cref="Update"/> собирает по одному
    /// за кадр, <see cref="Take"/> выдаёт готового или собирает на месте. Живого в пул вернуть нельзя (намеренно).
    /// </summary>
    public sealed class ActorPool<T> where T : class
    {
        private readonly IActorFactory<T> _factory;
        private readonly Dictionary<string, List<T>> _spare = new Dictionary<string, List<T>>();
        private readonly Queue<(string kind, string model)> _queue = new Queue<(string, string)>();

        /// <summary>Собрано заготовок за всё время.</summary>
        public int Built { get; private set; }
        public int Taken { get; private set; }
        /// <summary>take() без заготовки: собрали на месте.</summary>
        public int Missed { get; private set; }

        public ActorPool(IActorFactory<T> factory)
        {
            _factory = factory;
        }

        public void Warm(string kind, int n, string model = "")
        {
            for (int i = 0; i < n; i++) _queue.Enqueue((kind, model));
        }

        /// <summary>Заготовки данного вида: готовые плюс ещё в очереди.</summary>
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

        /// <summary>Кадр: собрать одну заготовку из очереди (_process).</summary>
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
