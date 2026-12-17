using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Actors.AI.Tests
{
    public static class PoliceTests
    {
        const double Dt = 1.0 / 60.0;

        static PoliceAI Make(IRandom rng, out FakePoliceSpawner spawner, out FakeLos los, out FakeTarget player, FakeMap map = null)
        {
            spawner = new FakePoliceSpawner(rng);
            los = new FakeLos();
            player = new FakeTarget { Pos = Vec3.Zero };
            var p = player;
            return new PoliceAI(rng, los, spawner, map) { FindPlayer = () => p };
        }

        public static void Run(TestContext t)
        {
            Waves(t);
            CoverChoice(t);
            StateCycle(t);
            LostCoverAndDeath(t);
            GotUpAndDown(t);
            MaxCover(t);
        }

        static void Waves(TestContext t)
        {
            t.Check(PoliceAI.Waves[1].Police == 4 && PoliceAI.Waves[1].Swat == 0, "волна 1: 4 ППС");
            t.Check(PoliceAI.Waves[2].Police == 4 && PoliceAI.Waves[2].Swat == 8, "волна 2: 4 ППС и 8 SWAT");
            // Постоянное 0,5: randf_range(-1.5, 1.5) = 0, значит x = x маркера, z = e.z + (i - cnt/2) * 1,1
            var rng = new ConstRandom(0.5);
            var map = new FakeMap();
            map.Markers["PoliceEntry"] = new Vec3(40, 0, -30);
            map.Markers["PoliceStop1"] = new Vec3(1, 0, 2);
            var ai = Make(rng, out var spawner, out _, out _, map);
            WaveSpawnedCount = 0;
            ai.WaveSpawned += (n, list) => WaveSpawnedCount = list.Count;
            var made = ai.StartWave(1);
            t.Check(made.Count == 4 && WaveSpawnedCount == 4, "волна 1 высаживает 4 бойцов и сообщает о них");
            for (int i = 0; i < 4; i++)
            {
                var p = made[i].Position;
                t.Near(p.X, 40.0, 1e-4, "ППС " + i + " x");
                t.Near(p.Y, 0.05, 1e-4, "ППС " + i + " y");
                t.Near(p.Z, -30.0 + (i - 2) * 1.1, 1e-4, "ППС " + i + " z");
                t.Check(made[i].Kind == "police", "вид ППС");
            }
            // неизвестный номер волны ведёт себя как волна 2: 12 бойцов, SWAT у запасной точки (40, 0, -30)
            var ai2 = Make(new ConstRandom(0.5), out var sp2, out _, out _);
            var wave9 = ai2.StartWave(9);
            t.Check(wave9.Count == 12, "волна 9 = волна 2: 12 бойцов (получилось " + wave9.Count + ")");
            int swat = 0;
            foreach (var a in wave9) if (a.Kind == "swat") swat++;
            t.Check(swat == 8, "в волне 2 восемь SWAT");
            t.Near(wave9[0].Position.X, 40.0, 1e-4, "без маркера вход в (40, 0, -30)");
        }

        static int WaveSpawnedCount;

        static void CoverChoice(TestContext t)
        {
            var rng = new ConstRandom(0.0); // без добавки случайности: выбор по расстоянию
            var ai = Make(rng, out var spawner, out _, out var player);
            player.Pos = new Vec3(0, 0, 0);
            var near = new FakeCover(10, 0, 0);
            var far = new FakeCover(30, 0, 0);
            ai.Setup(new[] { far, near });
            var a1 = new FakePolice(rng, "police") { Position = new Vec3(11, 0, 0) };
            var a2 = new FakePolice(rng, "police") { Position = new Vec3(11, 0, 1) };
            var u1 = ai.Add(a1);
            var u2 = ai.Add(a2);
            t.Check(u1.Cover == near, "первый берёт ближайшее укрытие");
            t.Check(u2.Cover == far, "второй не берёт занятое укрытие");
            // точка за укрытием — с противоположной от игрока стороны: игрок в (0,0,0), укрытие в (10,0,0) -> x = 10 + (0,9 + 0,55)
            t.Near(a1.LastCoverPoint.X, 10.0 + 0.9 + 0.55, 1e-3, "точка за укрытием дальше от игрока");
            t.Check(u1.State == PoliceAI.UnitState.Moving, "после отправки к укрытию состояние «идёт»");
            t.Check(a1.AimNode == null && !a1.AimHold, "по пути оружие опущено");
        }

        static void StateCycle(TestContext t)
        {
            // Постоянное 0,5: сидение за укрытием после бега 0,8 с (0,4..1,2), ППС потом 1,85 с (1,45..2,25), SWAT 1,12 с.
            var rng = new ConstRandom(0.5);
            var ai = Make(rng, out var spawner, out var los, out var player);
            player.Pos = new Vec3(0, 0, 0);
            ai.Setup(new[] { new FakeCover(5, 0, 0), new FakeCover(-5, 0, 0) });
            var cop = new FakePolice(rng, "police") { Position = new Vec3(5, 0, 8) };
            var swat = new FakePolice(rng, "swat") { Position = new Vec3(-5, 0, 8) };
            var uc = ai.Add(cop);
            var us = ai.Add(swat);
            for (int i = 0; i < 600; i++) { ai.Step(Dt); cop.Step(Dt); swat.Step(Dt); if (uc.State == PoliceAI.UnitState.Cover) break; }
            t.Check(uc.State == PoliceAI.UnitState.Cover && cop.Crouch, "прибыл: сидит за укрытием и присел");
            t.Check(cop.AimNode == player && !cop.AimHold, "в укрытии целится на игрока без удержания");
            t.Near(uc.T, 0.8, 0.03, "сидение после бега 0,8 с");
            // дальше считаем состояния по времени
            double tCover = 0;
            while (uc.State == PoliceAI.UnitState.Cover && tCover < 5) { ai.Step(Dt); tCover += Dt; }
            t.Check(uc.State == PoliceAI.UnitState.Peek, "время вышло: выглянул");
            t.Check(!cop.Crouch && cop.Shots >= 1, "выглянул, встал и дал очередь (1–2 выстрела ППС)");
            t.Near(uc.T, 0.95 - Dt, 0.02, "ППС выглядывает на 0,95 с");
            double tPeek = 0;
            while (uc.State == PoliceAI.UnitState.Peek && tPeek < 5) { ai.Step(Dt); tPeek += Dt; }
            t.Near(tPeek, 0.95, 0.03, "длительность выглядывания ППС");
            t.Check(uc.State == PoliceAI.UnitState.Cover, "спрятался");
            t.Near(uc.T, 1.85, 0.03, "ППС сидит 1,45..2,25 с (середина 1,85)");
            t.Check(cop.Crouch, "спрятавшись, присел");
            // SWAT: свои числа
            for (int i = 0; i < 600; i++) { ai.Step(Dt); swat.Step(Dt); if (us.State == PoliceAI.UnitState.Cover) break; }
            while (us.State == PoliceAI.UnitState.Cover) ai.Step(Dt);
            t.Near(us.T, 1.25 - Dt, 0.02, "SWAT выглядывает на 1,25 с");
            t.Check(swat.Shots >= 3, "SWAT даёт очередь из трёх");
            // очередь вслепую: нет прямой видимости -> целится с удержанием, не стреляет
            los.Clear = false;
            int shotsBefore = cop.Shots;
            while (uc.State != PoliceAI.UnitState.Cover) ai.Step(Dt);
            while (uc.State == PoliceAI.UnitState.Cover) ai.Step(Dt);
            t.Check(cop.Shots == shotsBefore && cop.AimHold, "без прямой видимости: целится и держит, не стреляет");
        }

        static void LostCoverAndDeath(TestContext t)
        {
            var rng = new ConstRandom(0.0);
            var ai = Make(rng, out _, out _, out _);
            var c1 = new FakeCover(5, 0, 0);
            var c2 = new FakeCover(-12, 0, 0);
            ai.Setup(new[] { c1, c2 });
            var a = new FakePolice(rng, "police") { Position = new Vec3(4, 0, 4) };
            var u = ai.Add(a);
            t.Check(u.Cover == c1, "занял ближайшее укрытие");
            c1.Valid = false; // WorldBreaker убрал укрытие из группы
            ai.Step(Dt);
            t.Check(u.Cover == c2 && !u.LostCover, "укрытие разрушено: перешёл к другому");
            t.Check(ai.Covers.Count == 1, "разрушенное убрано из списка");
            a.IsAlive = false;
            ai.Step(Dt);
            t.Check(ai.Units.Count == 0, "убитый больше не в списке");
            var b = new FakePolice(rng, "police") { Position = new Vec3(-10, 0, 0) };
            var ub = ai.Add(b);
            t.Check(ub.Cover == c2, "освободившееся укрытие снова доступно");
        }

        static void GotUpAndDown(TestContext t)
        {
            var rng = new ConstRandom(0.5);
            var ai = Make(rng, out _, out _, out var player);
            ai.Setup(new[] { new FakeCover(5, 0, 0) });
            var a = new FakePolice(rng, "swat") { Position = new Vec3(5, 0, 6) };
            var u = ai.Add(a);
            for (int i = 0; i < 300; i++) { ai.Step(Dt); a.Step(Dt); if (u.State == PoliceAI.UnitState.Cover) break; }
            a.State = "down";
            double before = u.T;
            for (int i = 0; i < 120; i++) ai.Step(Dt);
            t.Near(u.T, before, 1e-9, "упавший не живёт по таймеру");
            a.State = "rising";
            for (int i = 0; i < 30; i++) ai.Step(Dt);
            t.Near(u.T, before, 1e-9, "встающий тоже стоит");
            a.State = "idle";
            int shots = a.Shots;
            a.RaiseGotUp();
            t.Check(u.State == PoliceAI.UnitState.Peek && !a.Crouch, "после подъёма сразу выглядывает");
            t.Check(a.Shots == shots + 3, "и сразу стреляет очередью (SWAT)");
            t.Near(u.T, 1.25, 1e-9, "время выглядывания SWAT 1,25 с");
            // погибший не реагирует на подъём
            var b = new FakePolice(rng, "police") { Position = new Vec3(5, 0, 6) };
            var ub = ai.Add(b);
            b.IsAlive = false;
            var stateBefore = ub.State;
            b.RaiseGotUp();
            t.Check(ub.State == stateBefore, "погибший не встаёт и не стреляет");
        }

        static void MaxCover(TestContext t)
        {
            var rng = new ConstRandom(0.0);
            var ai = Make(rng, out _, out _, out _);
            ai.Setup(new[] { new FakeCover(50, 0, 0) });
            var a = new FakePolice(rng, "police") { Position = new Vec3(0, 0, 0) };
            var u = ai.Add(a, new Vec3(0, 0, 0), 20.0);
            t.Check(u.Cover == null, "укрытие дальше предела не рассматривается");
            t.Near(a.LastCoverPoint.X, 0.0, 1e-6, "без укрытия бежит к исходной точке");
            t.Check(u.Reloc == 1e9, "с пределом перебежки отключены");
        }
    }
}
