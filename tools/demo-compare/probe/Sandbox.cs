using System;
using System.Collections.Generic;
using System.Linq;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;

// The room's sandbox settings, damage and car on both engines.
static class Sandbox
{
    const float Speed = 11f, CarMass = 1210f;

    sealed class Fighter : IDisposable
    {
        public DemoSession Session;
        public IRoomBackend Backend;
        public ISandboxBody Body => (ISandboxBody)Backend;
        int sequence;

        public Fighter(string engine, OpenSdk sdk, BodyTuning tuning)
        {
            Backend = engine == "arsa" ? new ArsaBackend() : (IRoomBackend)new OpenBackend(sdk);
            Session = new DemoSession(Backend);
            Must(Session.Init(new SessionConfig(60, 0, "flat-lab",
                engine == "arsa" ? ArsaBackend.Standard : OpenBackend.Lead, "probe")));
            if (tuning != null) Must(Body.Tune(tuning));
        }

        public static void Must(Reply reply)
        {
            if (!reply.Ok) throw new InvalidOperationException(reply.Status + " " + reply.Reason);
        }

        public Vec3[] Read()
        {
            Must(Session.Snapshot(out var snapshot));
            return snapshot.Parts.Select(p => p.Position).ToArray();
        }

        public float Top() => Read().Max(v => v.Y);

        public void Step()
        {
            Must(Session.Step(Session.Tick + 1));
            Must(Body.AfterStep());
        }

        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) Step();
        }

        public bool Shoot(int part, float strength, bool broad = true)
        {
            var c = Read()[part];
            Vec3 from = new(c.X, c.Y, c.Z + 3), to = new(c.X, c.Y, c.Z - 3);
            var probe = Backend.Probe(from, to);
            if (!probe.Ok) return false;
            var command = new ContactCommand(Session.Epoch, Session.Tick, ++sequence, from, to, strength);
            var at = probe.Event.Value.Point.Value;
            Vec3? plate = broad && part == (Backend is ArsaBackend ? 2 : 10) ? at : null;
            return (Backend is ArsaBackend a ? a.Strike(command, part, plate) : ((OpenBackend)Backend).Strike(command, part, plate)).Ok;
        }

        public void Dispose() => Session.Dispose();
    }

    // The arena car's low nose and cabin (ArenaCar.Shape), its middle at z.
    static CarBox[] Car(float z, float speed)
    {
        CarBox Box(float y, float along, float halfX, float halfY, float halfZ) => new CarBox(new Vec3(0, y, z + along),
            new Rotation(0, 0, 0, 1), new Vec3(halfX, halfY, halfZ), new Vec3(0, 0, speed), CarMass);
        return new[] { Box(.625f, 0f, .79f, .355f, 1.765f), Box(1.215f, -.425f, .74f, .235f, 1.075f) };
    }

    static float Distance(Vec3 a, Vec3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
    static float Drift(Vec3[] a, Vec3[] b) => Enumerable.Range(0, a.Length).Max(i => Distance(a[i], b[i]));

    public static void Run(OpenSdk sdk, List<string> failures)
    {
        void Check(bool ok, string what)
        {
            Console.WriteLine($"   {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) failures.Add(what);
        }

        foreach (var engine in sdk == null ? new[] { "arsa" } : new[] { "arsa", "open" })
        {
            Console.WriteLine($"\n== {engine} sandbox");
            int chest = engine == "arsa" ? 2 : 10, thigh = engine == "arsa" ? 11 : 1;
            float push = engine == "arsa" ? 62f : 44f;

            // A push replayed under one changed setting: how far any part ends from the default run.
            Vec3[] Pushed(BodyTuning tuning)
            {
                using var f = new Fighter(engine, sdk, tuning);
                f.Run(30);
                f.Shoot(chest, push);
                f.Run(90);
                return f.Read();
            }

            var reference = Pushed(new BodyTuning());
            Check(Drift(reference, Pushed(new BodyTuning())) < 1e-3f, "same settings replay the same push");
            var changes = new List<(string, Action<BodyTuning>)> { ("mass 110 kg", t => t.mass = 110) };
            if (engine == "arsa")
            {
                changes.Add(("gravity 3", t => t.arsa.gravity = 3));
                changes.Add(("floor friction 0.1", t => t.arsa.floorFriction = .1f));
                changes.Add(("substeps 4", t => t.arsa.substeps = 4));
                changes.Add(("iterations 10", t => t.arsa.iterations = 10));
                changes.Add(("height 2.0", t => t.arsa.height = 2));
                changes.Add(("muscle 0.3", t => t.arsa.muscle = .3f));
                changes.Add(("auto get-up off", t => t.arsa.autoGetUp = false));
                changes.Add(("chest mass x4", t => t.arsa.partMass[chest] = 4));
                changes.Add(("foot friction 0.05", t => t.arsa.partFriction[13] = t.arsa.partFriction[16] = .05f));
                changes.Add(("all joint damping x8", t => Array.Fill(t.arsa.jointDamping, 8)));
                changes.Add(("all joint swing x0.2", t => Array.Fill(t.arsa.jointSwing, .2f)));
                changes.Add(("all joint twist x0.2", t => Array.Fill(t.arsa.jointTwist, .2f)));
            }
            else
            {
                changes.Add(("strength 0.3", t => t.open.strength = .3f));
                changes.Add(("floor friction 0.1", t => t.open.floorFriction = .1f));
                changes.Add(("body hold 30", t => t.open.holdStiffness = 30));
                changes.Add(("chest radius x2", t => t.open.partRadius[chest] = 2));
                changes.Add(("thigh length x1.4", t => t.open.partLength[thigh] = 1.4f));
                foreach (var (p, i) in OpenTuning.Behaviour().Select((p, i) => (p, i)))
                    changes.Add((p.label, t =>
                    {
                        var x = t.open.behaviour[i];
                        x.set = true;
                        x.value = x.toggle ? 1 : x.start == x.min ? x.max : x.min + (x.start - x.min) * .25f;
                    }));
            }
            foreach (var (name, change) in changes)
            {
                var tuning = new BodyTuning();
                change(tuning);
                try { Console.WriteLine($"   {name,-28} differs {Drift(reference, Pushed(tuning)):F3} m"); }
                catch (Exception e) { Check(false, name + ": " + e.Message); }
            }

            foreach (var mass in new[] { 75f, 110f, 150f })
            {
                var tuning = new BodyTuning { mass = mass };
                using (var f = new Fighter(engine, sdk, tuning))
                {
                    var start = f.Read();
                    f.Run(600);
                    Check(f.Top() > 1.4f && !f.Body.Down, $"{mass} kg stands for 10 s (top {f.Top():F2} m, drift {Drift(start, f.Read()):F3} m)");
                }
                foreach (var strength in new[] { 62f, 70f, 80f, 100f })
                {
                    float single, lowest = 9;
                    using (var f = new Fighter(engine, sdk, tuning))
                    {
                        f.Run(60);
                        f.Shoot(chest, strength);
                        single = 9;
                        for (int i = 0; i < 300; i++) { f.Step(); single = Math.Min(single, f.Top()); }
                    }
                    int fellAt = 0;
                    using (var f = new Fighter(engine, sdk, tuning))
                    {
                        f.Run(60);
                        int landed = 0;
                        for (int i = 0; i < 600; i++)
                        {
                            if (i < 180 && i % 6 == 0 && f.Shoot(chest, strength)) landed++;
                            f.Step();
                            lowest = Math.Min(lowest, f.Top());
                            if (f.Top() < 1f && fellAt == 0) fellAt = landed;
                        }
                        Console.WriteLine($"   {mass,4} kg, push {strength,3}: one hit top {single:F2} m; burst of {landed} " +
                            (fellAt == 0 ? $"stays up (lowest {lowest:F2})" : $"falls at hit {fellAt}"));
                    }
                }
            }

            using (var f = new Fighter(engine, sdk, new BodyTuning()))
            {
                f.Run(30);
                Fighter.Must(f.Body.Damage(chest, 30, false));
                Check(f.Body.Health == 70 && !f.Body.Down, $"plate damage 30 leaves {f.Body.Health}");
                Fighter.Must(f.Body.Damage(thigh, 30, true));
                Check(f.Body.Health == 40, $"leg wound 30 leaves {f.Body.Health}");
                Fighter.Must(f.Body.Damage(chest, 35, true));
                Check(f.Body.Down, $"health {f.Body.Health} is down");
                f.Run(300);
                Check(f.Top() < 1f, $"downed fighter lies (top {f.Top():F2} m)");
                Fighter.Must(f.Session.Reset());
                f.Run(120);
                Check(f.Body.Health == 100 && !f.Body.Down && f.Top() > 1.4f, "reset stands up again with full health");
            }

            using (var target = new Fighter(engine, sdk, new BodyTuning()))
            using (var neighbor = new Fighter(engine, sdk, new BodyTuning()))
            using (var control = new Fighter(engine, sdk, new BodyTuning()))
            {
                target.Run(60);
                neighbor.Run(60);
                control.Run(60);
                bool struck = true;
                for (int shot = 0; shot < 2; shot++)
                {
                    struck &= target.Shoot(chest, engine == "arsa" ? 44f * .48f : 44f, broad: false);
                    Fighter.Must(target.Body.Damage(chest, 20f, true));
                    Fighter.Must(target.Body.React(chest, 20f, new Vec3(0f, 0f, -1f)));
                    target.Run(6);
                    neighbor.Run(6);
                    control.Run(6);
                }
                float lowest = 5f;
                for (int tick = 0; tick < 180; tick++)
                {
                    target.Step();
                    neighbor.Step();
                    control.Step();
                    lowest = Math.Min(lowest, target.Top());
                }
                Check(struck && target.Body.Health == 60f && neighbor.Body.Health == 100f &&
                    Drift(neighbor.Read(), control.Read()) < .001f, "two hits affect only their target");
                if (engine == "arsa")
                    Check(lowest > 1.1f && !target.Body.Down, $"two arena-strength torso hits leave ARSA on its feet (top {lowest:F2} m)");
                Fighter.Must(target.Session.Reset());
                neighbor.Run(30);
                control.Run(30);
                Check(neighbor.Body.Health == 100f && Drift(neighbor.Read(), control.Read()) < .001f,
                    "resetting the target does not disturb another world");
            }

            // A car drives through from behind the fighter's back (-Z to +Z), in the arena's two boxes.
            foreach (var (mass, speed, wait) in new[] { (75f, 3f, 30), (75f, 5.5f, 600), (75f, Speed, 600), (110f, Speed, 30), (150f, Speed, 30), (75f, 22f, 30) })
            {
                using var f = new Fighter(engine, sdk, new BodyTuning { mass = mass });
                f.Run(wait);
                var start = f.Read()[0];
                bool touched = false;
                // Highest the hips get while they are over the car: a body thrown onto the hood.
                float onCar = 0f;
                for (int i = 0; i < 360; i++)
                {
                    float z = -3.5f + speed * i / 60f;
                    bool near = z < 3.5f;
                    if (near && !touched && f.Read().Any(v => Math.Abs(v.X) < .91f && Math.Abs(v.Z - z) < 1.89f + speed / 30f))
                    {
                        // Contact is found two ticks ahead, as ArenaCar.Collide does.
                        touched = true;
                        Fighter.Must(f.Body.Damage(chest, SandboxRules.CarDamage(speed, CarMass, 1f), true));
                        Fighter.Must(f.Body.Knock(new Vec3(0, 0, speed)));
                    }
                    Fighter.Must(f.Body.Car(near ? Car(z, speed) : null));
                    f.Step();
                    Fighter.Must(f.Body.CarHit());
                    var hips = f.Read()[0];
                    if (near && Math.Abs(hips.X) < .8f && Math.Abs(hips.Z - z) < 1.77f) onCar = Math.Max(onCar, hips.Y);
                }
                var end = f.Read()[0];
                Console.WriteLine($"   car at {speed * 3.6f,3:F0} km/h into {mass} kg after {wait} ticks: pelvis moved {Distance(start, end):F2} m, " +
                    $"highest on the car {onCar:F2} m, top {f.Top():F2} m, health {f.Body.Health:F0}, down {f.Body.Down}");
                float expected = 100f - SandboxRules.CarDamage(speed, CarMass, 1f);
                Check(touched && MathF.Abs(f.Body.Health - MathF.Max(0f, expected)) < .5f && Distance(start, end) > .5f,
                    $"one contact, one damage (expected health {MathF.Max(0f, expected):F0}) and thrown");
                // From 20 to 40 km/h ARSA's body rides the hood; a crawl only pushes it over.
                if (engine == "arsa" && speed >= 5f && speed < 20f) Check(onCar > .9f, $"thrown onto the car, not under it ({onCar:F2} m)");
            }

            // An unprotected hit in the leg: the body answers and stays up.
            foreach (var leg in engine == "arsa" ? new[] { 11, 14 } : new[] { 1, 4 })
            {
                using var f = new Fighter(engine, sdk, new BodyTuning());
                f.Run(60);
                var rest = f.Read();
                var hands = engine == "arsa" ? new[] { 7, 10 } : new[] { 16, 20 };
                float Reach(Vec3[] p) => hands.Min(h => Distance(p[h], p[leg]));
                f.Shoot(leg, 44f * .48f);
                Fighter.Must(f.Body.Damage(leg, 12f, true));
                var at = f.Read()[leg];
                Fighter.Must(f.Body.React(leg, 12f, new Vec3(0, 0, -1)));
                int head = engine == "arsa" ? 4 : 12;
                float nearest = 9f, hips = 9f, bowed = 9f;
                for (int i = 0; i < 240; i++)
                {
                    f.Step();
                    var now = f.Read();
                    nearest = Math.Min(nearest, Reach(now));
                    hips = Math.Min(hips, now[0].Y);
                    bowed = Math.Min(bowed, now[head].Y);
                }
                Console.WriteLine($"   leg {leg}: hand to wound {Reach(rest):F2} -> {nearest:F2} m, hips {rest[0].Y:F2} -> {hips:F2} m, " +
                    $"head {rest[head].Y:F2} -> {bowed:F2} m, top {f.Top():F2} m");
                Check(nearest < Reach(rest) - .03f && bowed < rest[head].Y - .08f && f.Top() > 1.2f && !f.Body.Down,
                    $"the wounded leg {leg} is held and the body bends without falling");
            }

            // Knocked over alive, it gets back up.
            {
                using var f = new Fighter(engine, sdk, new BodyTuning());
                f.Run(60);
                Fighter.Must(f.Body.Car(Car(-1.95f, 6f)));
                Fighter.Must(f.Body.Knock(new Vec3(0, 0, 6f)));
                f.Run(1);
                Fighter.Must(f.Body.Car(null));
                float lowest = 9f;
                int upAt = -1;
                for (int i = 0; i < 1200; i++)
                {
                    f.Step();
                    float top = f.Top();
                    lowest = Math.Min(lowest, top);
                    if (lowest < .8f && top > 1.4f && upAt < 0) upAt = i;
                }
                Console.WriteLine($"   knocked over: lowest top {lowest:F2} m, up again after {upAt / 60f:F1} s, top now {f.Top():F2} m");
                Check(lowest < .8f && upAt > 0 && f.Top() > 1.3f, "a knocked-over fighter gets up again");
            }

            // As in the arena: the car runs a fighter down, brakes and stops beside it, its boxes still passed.
            // Open only: ARSA gets up by itself.
            if (engine == "open")
                foreach (var stop in new[] { 6f, 9f, 11f, 14f })
                {
                    using var f = new Fighter(engine, sdk, new BodyTuning());
                    f.Run(60);
                    float z = -6f, v = Speed;
                    bool touched = false;
                    for (int i = 0; i < 1100; i++)
                    {
                        if (z >= stop - v * v / 16f) v = Math.Max(0f, v - 8f / 60f);
                        z += v / 60f;
                        var parts = f.Read();
                        if (!touched && parts.Any(p => Math.Abs(p.X) < .91f && Math.Abs(p.Z - z) < 1.89f + v / 30f))
                        {
                            touched = true;
                            Fighter.Must(f.Body.Damage(chest, 52f, true));
                            Fighter.Must(f.Body.Knock(new Vec3(0, 0, v)));
                        }
                        Fighter.Must(f.Body.Car(Math.Abs(parts[0].Z - z) < 5.5f ? Car(z, v) : null));
                        f.Step();
                        Fighter.Must(f.Body.CarHit());
                    }
                    Check(touched && f.Top() > 1.3f, $"run down, it gets up with the car stopped at {stop} m (top {f.Top():F2} m)");
                }

            // A car parked a couple of metres away passes its boxes on; that must not keep a fighter down.
            {
                using var f = new Fighter(engine, sdk, new BodyTuning());
                f.Run(60);
                Fighter.Must(f.Body.Car(Car(-1.95f, 6f)));
                Fighter.Must(f.Body.Knock(new Vec3(0, 0, 6f)));
                f.Run(1);
                Fighter.Must(f.Body.Car(null));
                f.Run(30);
                float parked = f.Read()[0].Z + 4f;
                for (int i = 0; i < 1200; i++)
                {
                    Fighter.Must(f.Body.Car(Car(parked, 0f)));
                    f.Step();
                }
                Check(f.Top() > 1.3f, $"it gets up with the car parked nearby (top {f.Top():F2} m)");
            }

            // The room probes every fighter for a grab: a miss must leave two recoveries alone, a hit must land.
            {
                using var a = new Fighter(engine, sdk, new BodyTuning());
                using var b = new Fighter(engine, sdk, new BodyTuning());
                var both = new[] { a, b };
                foreach (var f in both)
                {
                    f.Run(60);
                    Fighter.Must(f.Body.Car(Car(-1.95f, 6f)));
                    Fighter.Must(f.Body.Knock(new Vec3(0, 0, 6f)));
                    f.Run(1);
                    Fighter.Must(f.Body.Car(null));
                }
                bool lay = false, rising = false;
                for (int i = 0; i < 1200 && !rising; i++)
                {
                    foreach (var f in both) f.Step();
                    lay |= both.All(f => f.Top() < .6f);
                    rising = lay && both.All(f => f.Top() > .75f && f.Top() < 1.25f);
                }
                var before = both.Select(f => f.Top()).ToArray();
                Vec3 far = new(50, 1, 50), beyond = new(50, 1, 56);
                bool missed = both.All(f => f.Backend.Probe(far, beyond).Status == Status.Miss &&
                    f.Backend.BeginGrab(far, beyond).Status == Status.Miss);
                Check(rising && missed && both.Select((f, i) => Math.Abs(f.Top() - before[i]) < .02f).All(x => x),
                    $"a missed grab leaves two rising fighters alone (tops {before[0]:F2}, {before[1]:F2} -> " +
                    $"{a.Top():F2}, {b.Top():F2} m)");
                var hips = a.Read()[0];
                var grab = a.Backend.BeginGrab(new Vec3(hips.X, hips.Y, hips.Z + 3), new Vec3(hips.X, hips.Y, hips.Z - 3));
                Check(grab.Ok, "a rising fighter can be grabbed " + grab.Reason);
                if (grab.Ok) Fighter.Must(a.Backend.EndGrab());
                hips = b.Read()[0];
                var shove = b.Backend.Contact(new ContactCommand(b.Session.Epoch, b.Session.Tick, 1,
                    new Vec3(hips.X, hips.Y, hips.Z + 3), new Vec3(hips.X, hips.Y, hips.Z - 3), 40f));
                Check(shove.Ok, "a rising fighter can be pushed " + shove.Reason);
                a.Run(5);
                b.Run(5);
            }
        }
    }
}
