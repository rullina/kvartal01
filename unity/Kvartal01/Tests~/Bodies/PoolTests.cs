using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies.Tests
{
    public sealed class FakePerson
    {
        public string Kind, Model;
        public bool Spare, Active, InGroups;
        public Vector3 Position;
    }

    public sealed class FakeFactory : IActorFactory<FakePerson>
    {
        public int Assembled;

        public FakePerson BuildSpare(string kind, string model)
        {
            Assembled++;
            return new FakePerson { Kind = kind, Model = model.Length == 0 ? "m" + (Assembled % 2) : model, Spare = true, Position = new Vector3(0, -900, 0) };
        }

        public FakePerson BuildNow(string kind, string model, Vector3 position)
        {
            Assembled++;
            return new FakePerson { Kind = kind, Model = model, Active = true, InGroups = true, Position = position };
        }

        public void Activate(FakePerson a, string kind, Vector3 position)
        {
            a.Spare = false;
            a.Active = true;
            a.InGroups = true;
            a.Position = position;
        }

        public string Variant(FakePerson a) => a.Model;
    }

    public static class PoolTests
    {
        public static void Run(TestContext t)
        {
            var factory = new FakeFactory();
            var pool = new ActorPool<FakePerson>(factory);
            pool.Warm("swat", 3);
            pool.Warm("civ", 1);
            t.Check(pool.Count("swat") == 3 && pool.Ready("swat") == 0 && pool.Built == 0, "pool: warm only queues");
            pool.Update();
            t.Check(factory.Assembled == 1 && pool.Built == 1 && pool.Ready("swat") == 1, "pool: one spare per frame");
            pool.Update(); pool.Update(); pool.Update();
            t.Check(pool.Built == 4 && pool.Count("swat") == 3 && pool.Count("civ") == 1, "pool: queue drains in order");
            pool.Update();
            t.Check(pool.Built == 4, "pool: empty queue builds nothing");

            var first = pool.Take("swat", new Vector3(1, 0, 2));
            t.Check(first.Active && !first.Spare && first.InGroups && first.Position == new Vector3(1, 0, 2), "pool: spare is activated at the spot");
            t.Check(pool.Taken == 1 && pool.Missed == 0 && pool.Ready("swat") == 2, "pool: counters after a hit");

            var miss = pool.Take("zombie", Vector3.Zero);
            t.Check(miss.Active && pool.Missed == 1 && pool.Taken == 2, "pool: miss builds on the spot");

            // Выбор модели: берётся заготовка нужного варианта, остальные остаются.
            var picky = new ActorPool<FakePerson>(new FakeFactory());
            picky.Warm("swat", 2, "boss");
            picky.Warm("swat", 1, "grunt");
            picky.Update(); picky.Update(); picky.Update();
            var grunt = picky.Take("swat", Vector3.Zero, "grunt");
            t.Check(grunt.Model == "grunt" && picky.Ready("swat") == 2 && picky.Missed == 0, "pool: model filter picks the matching spare");
            var none = picky.Take("swat", Vector3.Zero, "sniper");
            t.Check(none.Model == "sniper" && picky.Missed == 1 && picky.Ready("swat") == 2, "pool: no matching model builds a new one");
            var any = picky.Take("swat", Vector3.Zero);
            t.Check(any.Model == "boss", "pool: no filter takes the first spare");
        }
    }
}
