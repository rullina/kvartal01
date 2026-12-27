using System;
using Kvartal.Contracts;
using Kvartal.DemoReactions;

int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    checks++;
}

var b = new SwatBalance();
bool Plate(double damage = 25) => b.Hit("torso", damage, true, Vec3.Forward);
bool Steady() => !b.Reacting && !b.Staggered && b.Balance == 1 && b.Drift == Vec3.Zero;
Check(Steady(), "spawn");
Check(!Plate() && b.Reacting && !b.Staggered && b.Balance == .76f, "flinch keeps fighting");
float pitch = b.SwayPitch;
foreach (var dt in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
{
    b.Tick(dt);
    Check(b.SwayPitch == pitch && b.Balance == .76f, "paused or invalid step");
}
b.Tick(.4f);
Check(!b.Reacting && b.Balance == .76f && b.SwayPitch != pitch, "hold and pitch");
b.Tick(.2f);
Check(Math.Abs(b.Balance - .88f) < .00001f, "partial recovery");
b.Tick(.21f);
Check(Steady(), "recovered");
for (int i = 1; i <= 5; i++)
{
    Check(Plate() == (i == 5), "plate round " + i);
    if (i < 5) Check(b.Staggered == (i >= 3), "stumble threshold " + i);
    if (i == 3) Check(b.Drift.Z < 0 && b.Drift.Y == 0, "directed step");
    if (i == 4) Check(b.Drift.Length <= 1.6f, "drift capped");
    b.Tick(.1f);
}
b.Reset();
for (int i = 0; i < 12; i++)
{
    Check(!Plate() && !b.Staggered, "isolated plate round " + i);
    b.Tick(1);
}
foreach (string zone in new[] { "leg", "torso" })
{
    b.Reset();
    bool Hit() => b.Hit(zone, 25, zone == "leg", new Vec3(1, -.1f, 0));
    Check(!Hit() && !b.Staggered, zone + " flinch");
    Check(!Hit() && b.Staggered && b.Drift.X > 0 && b.Drift.Y == 0, zone + " stumble");
    Check(Hit(), zone + " drop");
}
b.Reset();
Check(!Plate(49) && !b.Staggered, "B49");
b.Reset();
Check(Plate(50), "B50");
b.Reset();
Check(b.Hit("head", 1, true, Vec3.Zero), "head");
Check(b.Hit("arm", 50, false, Vec3.Zero), "heavy arm");
b.Reset();
for (int i = 0; i <= 60; ++i)
{
    b.Tick(1f / 60);
    if (i % 30 == 0) Check(!Plate(28), "B-series tick " + i);
}
Check(b.Staggered && Math.Abs(b.Balance - .3136f) < .00001f, "B-series ends in stumble");
b.Brace();
Check(b.Drift == Vec3.Zero && b.Staggered, "wall stops drift without restoring aim");
b.Tick(.8f);
Check(b.Staggered, "hysteresis");
b.Tick(.3f);
Check(!b.Staggered && !b.Reacting && b.Balance < 1, "steps end before aim recovers");
b.Stand();
Check(b.Balance == .55f && b.Drift == Vec3.Zero && !b.Reacting, "shaken on stand");
b.Tick(2);
Check(Steady(), "steady after rise");
foreach (float value in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
    Check(!Plate(value) && !b.Vehicle(value, Vec3.Right) && Steady(), "ignore non-damaging impacts");
Check(!b.Vehicle(40, Vec3.Right) && !b.Staggered && b.Balance == .5f, "light car impulse");
b.Reset();
Check(!b.Vehicle(79, Vec3.Right) && b.Staggered && b.Drift.X > 0, "car stumble");
b.Reset();
Check(b.Vehicle(80, Vec3.Right), "heavy impulse");
b.Reset();
Check(Steady(), "reset");
Console.WriteLine($"SwatBalance PASS checks={checks} (pure .NET)");
