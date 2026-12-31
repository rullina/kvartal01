using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.Weapons;

void Check(bool ok, string label)
{
    if (!ok) throw new InvalidOperationException(label);
    Console.WriteLine("PASS " + label);
}

var pulse = new GunFlashPulse();
var pistol = WeaponSlot.M1911;
var rifle = WeaponSlot.AKX200;
foreach (var slot in new[] { pistol, rifle })
{
    pulse.Fire(slot, 0);
    Check(pulse.Sample(slot, 0, true) == 1, $"{slot} full on first frame");
    Check(pulse.Sample(slot, .02, true) is > 0 and < 1, $"{slot} short fade");
    Check(pulse.Sample(slot, slot == pistol ? .037 : .046, true) == 0, $"{slot} expires before next round");
    pulse.Fire(slot, 1);
    Check(pulse.Sample(slot, 1, true) == 1, $"{slot} retriggers");
    Check(pulse.Sample(slot, 1.01, false) == 0 && pulse.Sample(slot, 1.02, true) == 0, $"{slot} no stale resume");
    pulse.Fire(slot, 2);
    Check(pulse.Sample(WeaponSlot.Knife, 2, true) == 0 && !pulse.Active, $"{slot} switch cancels");
    pulse.Fire(slot, 3);
    pulse.Cancel();
    Check(pulse.Sample(slot, 3, true) == 0, $"{slot} concealment or reset stays hidden");
}
foreach (var slot in new[] { WeaponSlot.Knife, WeaponSlot.Bow, WeaponSlot.Crossbow, (WeaponSlot)99 })
{
    pulse.Fire(slot, 0);
    Check(!pulse.Active, $"{slot} rejected");
}

var fixture = new Fixture();
var loop = new D1Loop(fixture, new SystemRandomSource(1), fixture);
int flashes = 0, arrows = 0;
loop.LaunchArrow = (_, _) => { arrows++; return true; };
loop.Shot += _ => { pulse.Fire(loop.Selected, 0); flashes++; };
void Frame(WeaponSlot? slot = null, bool down = false, bool held = false, bool reload = false, bool clear = true) =>
    loop.Frame(true, down || held, false, reload, down, reload, clear, 2, slot);
Frame();
Frame(down:true, clear:false);
Check(flashes == 0, "obstructed origin");
for (int i = 0; i < 8; i++)
{
    Frame(down:true);
    loop.Step(.2, fixture);
    Frame();
}
Frame(down:true);
Check(loop.Magazine == 0 && flashes == 8 && pulse.Slot == pistol, "empty trigger adds no flash");
Frame(reload:true);
Frame(rifle);
Frame(down:true);
Frame(held:true);
Check(flashes == 9 && pulse.Slot == rifle, "rifle cooldown");
loop.Step(.2, fixture);
Frame(held:true, clear:false);
Check(flashes == 9, "blocked automatic shot");
Frame(held:true);
Check(flashes == 10, "next allowed automatic shot");
Frame(WeaponSlot.Knife);
Frame(down:true);
loop.Step(.4, fixture);
Frame(WeaponSlot.Bow);
Frame(down:true);
Frame();
Frame(WeaponSlot.Crossbow);
Frame(reload:true);
Frame(down:true);
loop.QueueFixtureVisualToken();
Check(fixture.Swings == 1 && arrows == 2 && flashes == 10, "knife, arrow, bolt and lab token add no gun flash");

sealed class Fixture : IArcheryRig, IWeaponUser, IBulletWorld
{
    public int Swings;
    public WeaponOptions Timings(WeaponSlot slot) => new WeaponOptions();
    public void Select(WeaponSlot slot) { }
    public void Fire() { }
    public void Reload(bool empty) { }
    public float Swing() { Swings++; return 1; }
    public void Show(bool visible) { }
    public void SetBaseFieldOfView(float degrees) { }
    public void PresentArchery(bool aim, float draw, bool loaded, float reload, bool fired) { }
    public void Dispose() { }
    public double Crouch => 0;
    public double Zoom => 0;
    public bool Held => false;
    public double Pitch { get; set; }
    public double Yaw { get; set; }
    public Vec3 CamPosition => Vec3.Zero;
    public Vec3 CamForward => new Vec3(0, 0, -1);
    public Vec3 CamRight => new Vec3(1, 0, 0);
    public Vec3 CamUp => new Vec3(0, 1, 0);
    public bool TryGetPlayerPosition(out Vec3 p) { p = default; return false; }
    public bool Raycast(Vec3 a, Vec3 b, bool excludePlayer, out RayHit hit) { hit = default; return false; }
}
