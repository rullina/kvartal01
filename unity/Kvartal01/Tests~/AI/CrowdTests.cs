using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI.Tests
{
    public static class CrowdTests
    {
        const double Dt = 1.0 / 60.0;

        sealed class CountingRandom : IRandom
        {
            readonly IRandom inner;
            public int Draws;
            public CountingRandom(IRandom inner) { this.inner = inner; }
            public double Randf() { Draws++; return inner.Randf(); }
        }

        static FakeMap Map()
        {
            var m = new FakeMap();
            m.Markers["CrowdCenter"] = new Vec3(100, 0, 100);
            m.Markers["Breach"] = new Vec3(100, 0, 130);
            m.Markers["BackDoor"] = new Vec3(80, 0, 95);
            return m;
        }

        static Crowd Make(IRandom rng, out FakeCivilianSpawner sp, FakeBed bed = null)
        {
            sp = new FakeCivilianSpawner(rng);
            var c = new Crowd(rng, sp);
            if (bed != null) c.CreateBed = () => bed;
            return c;
        }

        public static void Run(TestContext t)
        {
            Placement(t);
            PanicAndRunners(t);
            BreachFlow(t);
            Shots(t);
            Bed(t);
            LaneDraws(t);
        }

        static void Placement(TestContext t)
        {
            var rng = new XorShiftRandom(5);
            var c = Make(rng, out var sp);
            c.Setup(Map(), 24, 12);
            t.Check(c.People.Count == 24 && sp.Made.Count == 24, "24 гражданских");
            t.Check(c.RunnersLeft == 12 && c.HasBreach && c.HasDoor, "12 беглецов, пролом и задняя дверь найдены");
            bool ok = true;
            foreach (var a in sp.Made)
            {
                float dx = a.Position.X - 100f, dz = (a.Position.Z - 100f) / 0.7f;
                double r = Math.Sqrt(dx * dx + dz * dz);
                if (r < 1.49 || r > 8.01 || Math.Abs(a.Position.Y - 0.05f) > 1e-5) ok = false;
            }
            t.Check(ok, "все стоят на 1,5–8 м от центра (эллипс 1 : 0,7), высота 0,05");
            // без маркеров центр в нуле, пролома и двери нет
            var c2 = Make(new XorShiftRandom(5), out _);
            c2.Setup(null, 3, 1);
            t.Check(!c2.HasBreach && !c2.HasDoor && c2.Center.Equals(Vec3.Zero), "без маркеров: центр (0,0,0), ни пролома, ни двери");
        }

        static void PanicAndRunners(TestContext t)
        {
            var rng = new XorShiftRandom(11);
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 10, 3);
            int panics = 0;
            c.PanicStarted += () => panics++;
            c.Step(Dt);
            t.Check(!c.Panicking && sp.Made.Count == 10, "до паники ничего не происходит");
            c.StartPanic(new Vec3(95, 0, 70));
            c.StartPanic(new Vec3(0, 0, 0)); // повторная паника ничего не перезапускает
            t.Check(panics == 1 && c.Panicking, "паника начинается один раз");
            foreach (var a in sp.Made) t.Check(a.Flee, "все побежали");
            t.Check(c.NextRunner == 0.8, "первый беглец через 0,8 с");
            // отложенный разбег: никто не бежит сразу, все побегут за 1,2 с
            int goalsNow = 0;
            foreach (var a in sp.Made) if (a.HasGoal) goalsNow++;
            t.Check(goalsNow == 0, "разбег отложен на 0,15–1,2 с на человека");
            for (int i = 0; i < 80; i++) c.Step(Dt); // 1,33 с
            int goals = 0;
            for (int i = 0; i < 10; i++) if (sp.Made[i].HasGoal && sp.Made[i].PanicCalls > 0) goals++;
            t.Check(goals == 10, "через 1,2 с все 10 разбегаются (" + goals + ")");
            // беглецы из задней двери: 3 штуки, каждые 1,1–2,6 с
            var times = new List<double>();
            double now = 1.33;
            const int before = 10; // первый беглец появился на 0,8 с, до этой выборки
            t.Check(sp.Made.Count == 11 && c.RunnersLeft == 2, "первый беглец вышел на 0,8 с");
            for (int i = 0; i < 60 * 12; i++)
            {
                int n = sp.Made.Count;
                c.Step(Dt);
                now += Dt;
                if (sp.Made.Count > n) times.Add(now);
            }
            t.Check(sp.Made.Count - before == 3 && c.RunnersLeft == 0, "ровно 3 беглеца, потом не появляются (" + (sp.Made.Count - before) + ")");
            for (int i = 1; i < times.Count; i++)
            {
                double gap = times[i] - times[i - 1];
                t.Check(gap >= 1.09 && gap <= 2.62, "промежуток между беглецами 1,1–2,6 с (" + gap.ToString("0.00") + ")");
            }
            var runner = sp.Made[before];
            t.Check(runner.Flee && Math.Abs(runner.Position.X - 80f) <= 0.31f && Math.Abs(runner.Position.Z - 95f) < 1e-4, "беглец стартует у задней двери");
        }

        static void BreachFlow(TestContext t)
        {
            var rng = new XorShiftRandom(21);
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 4, 0);
            var a = sp.Made[0];
            a.Place(new Vec3(100, 0, 125), 0f); // у самого пролома, снаружи пролома дальше по оси
            c.StartPanic(new Vec3(95, 0, 70));
            for (int i = 0; i < 80; i++) c.Step(Dt);
            c.OpenBreach();
            t.Check(c.BreachOpen, "пролом открыт");
            // все бегущие получили цель у пролома: x≈100±(0,8), z≈129 (на 1 м раньше)
            t.Near(a.GoalPos.Z, 129.0, 1e-3, "до прохода цель — на метр перед проломом");
            t.Check(Math.Abs(a.GoalPos.X - 100f) <= 0.81f, "полоса не шире ±0,8 м");
            // прошёл: ближе 2,2 м к пролому -> цель за забором на 30 м
            a.Place(new Vec3(100, 0, 129), 0f);
            c.Step(Dt);
            t.Near(a.GoalPos.Z, 160.0, 1e-3, "прошёл пролом: цель на 30 м дальше");
            // дальше 24 м: считается убежавшим, удаляется
            int escaped = 0;
            c.Escaped += x => escaped++;
            a.Place(new Vec3(100, 0, 160), 0f);
            c.Step(Dt);
            t.Check(escaped == 1 && a.Freed && !c.People.Contains(a), "убежал за 24 м: событие, удалён, из списка убран");
            // упавшие и мёртвые не двигаются
            var b = sp.Made[1];
            b.State = "down";
            b.Goal = false;
            c.Step(Dt);
            t.Check(!b.HasGoal, "упавший не получает цель");
        }

        static void Shots(TestContext t)
        {
            var rng = new XorShiftRandom(3);
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 3, 0);
            c.OnShot("pistol", new Vec3(100, 0, 100), new Vec3(0, 0, -1));
            t.Check(!c.Panicking, "пистолет не пугает");
            c.OnShot("rifle", new Vec3(300, 0, 100), new Vec3(0, 0, -1));
            t.Check(!c.Panicking, "выстрел дальше 55 м не пугает");
            c.OnShot("mg", new Vec3(100, 0, 150), new Vec3(0, 0, -1));
            t.Check(c.Panicking, "пулемёт ближе 55 м пугает");
            // разбег от стрелка: без игрока точка = позиция - нормаль скорости * 40
            var c2 = Make(new XorShiftRandom(3), out var sp2, new FakeBed());
            c2.Setup(Map(), 3, 0);
            c2.OnShot("rifle", new Vec3(100, 0, 150), new Vec3(0, 0, -2));
            // шумит только факт паники и подсчёт; стрелок = (100, 0, 150) - (0,0,-1)*40 = (100, 0, 190)
            t.Check(c2.Panicking, "винтовка пугает");
            var pl = new FakeTarget { Pos = new Vec3(1, 0, 2) };
            var c3 = Make(new XorShiftRandom(3), out _, new FakeBed());
            c3.FindPlayer = () => pl;
            c3.Setup(Map(), 3, 0);
            c3.Panic();
            t.Check(c3.Panicking, "сценарий вызывает панику от игрока");
        }

        static void Bed(TestContext t)
        {
            var bed = new FakeBed();
            var rng = new XorShiftRandom(8);
            var c = Make(rng, out var sp, bed);
            c.Setup(Map(), 12, 0);
            c.StartPanic(new Vec3(95, 0, 70));
            c.Step(Dt);
            // 12 бегущих: цель lerp(-22, -6, min(1, 12/10)) = -6; уходит от -60 со скоростью 20 дБ/с
            t.Near(c.BedDb, -60.0 + 20.0 * Dt, 1e-6, "гул нарастает на 20 дБ в секунду");
            for (int i = 0; i < 180; i++) c.Step(Dt);
            t.Near(c.BedDb, -6.0, 1e-6, "при 10 и более бегущих гул −6 дБ");
            t.Near(bed.Db, -6.0, 1e-4, "громкость передана на гул");
            foreach (var a in sp.Made) a.IsAlive = false;
            for (int i = 0; i < 240; i++) c.Step(Dt);
            t.Near(c.BedDb, -60.0, 1e-6, "никого не бежит: гул затихает до −60");
        }

        static void LaneDraws(TestContext t)
        {
            // GDScript считает randf_range(-1.6, 1.6) даже когда полоса уже сохранена: поток случайных чисел тратится на каждый вызов.
            var rng = new CountingRandom(new XorShiftRandom(1));
            var c = Make(rng, out var sp, new FakeBed());
            c.Setup(Map(), 1, 0);
            var a = sp.Made[0];
            c.StartPanic(new Vec3(95, 0, 70));
            for (int i = 0; i < 90; i++) c.Step(Dt);
            c.OpenBreach();
            int d0 = rng.Draws;
            a.Goal = false;
            c.Step(Dt); // у бегущего нет цели -> повторно к пролому: ровно одна выборка полосы
            t.Check(rng.Draws - d0 == 1, "полоса: одна выборка на вызов, даже при сохранённой полосе (" + (rng.Draws - d0) + ")");
        }
    }
}
