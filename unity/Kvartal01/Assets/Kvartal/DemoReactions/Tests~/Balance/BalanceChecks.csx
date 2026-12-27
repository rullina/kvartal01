using System;
using Kvartal.DemoReactions;

int checks = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    checks++;
}

var body = new SwatBalance();
bool Steady() => !body.Staggered && body.AimFactor == 1f;
Check(Steady(), "spawn ready");
Check(!body.Hit(25) && body.Staggered && body.AimFactor > 0 && body.AimFactor < 1, "light hit keeps aim");
float first = body.AimFactor;
foreach (var dt in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
    body.Tick(dt);
Check(body.AimFactor == first, "pause and invalid time");
body.Tick(.175f);
Check(body.AimFactor > first && body.AimFactor < 1, "partial aim recovery");
Check(!body.Hit(25) && body.AimFactor > 0 && body.AimFactor < first, "stacked error");
body.Tick(.35f);
Check(Steady(), "stagger expires before burst");
Check(body.Hit(25), "three normal hits cause a fall");

body.Reset();
Check(!body.Hit(49) && body.AimFactor > 0 && body.AimFactor < first, "49 stays up");
body.Reset();
Check(body.Hit(50), "50 falls");
Check(!body.Hit(28), "fresh burst after fall");
body.Tick(.5f);
Check(!body.Hit(28), "second lab hit");
body.Tick(.5f);
Check(body.Hit(28), "lab series");

foreach (int steps in new[] { 99, 100 })
{
    body.Reset();
    Check(!body.Hit(25), "first round");
    for (int i = 0; i < steps; ++i)
    {
        body.Tick(.02f);
        if (i == 49) Check(!body.Hit(25), "second round");
    }
    Check(body.Hit(25) == (steps < 100), "two seconds from first round, exclusive");
}

body.Reset();
foreach (float value in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
    Check(!body.Hit(value, value) && Steady(), "ignore tokens and invalid inputs");
Check(!body.Hit(0, 40) && body.AimFactor == first, "light car impulse without HP damage");
Check(!body.Hit(25, 40) && body.AimFactor > 0, "one contact counts once");
body.Reset();
Check(Steady() && !body.Hit(0, 79), "reset clears aim and burst");
body.Reset();
Check(body.Hit(0, 80), "heavy impulse without HP damage");
Check(body.Hit(double.NaN, 80) && body.Hit(50, float.NaN), "independent valid signals");
Check(!body.Hit(25, 40) && body.AimFactor == first, "one contact uses stronger signal only");
body.Tick(5);
Check(Steady() && !body.Hit(25) && !body.Hit(25), "long frame expires both timers");
Console.WriteLine($"SwatBalance PASS checks={checks} (pure .NET)");
