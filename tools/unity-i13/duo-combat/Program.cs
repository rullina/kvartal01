using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.I13;
using Kvartal.Weapons;
using UnityEngine;

const float Tick = 1f / 60f;
var punch = new DuoPunch();
void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
    Console.WriteLine("PASS " + message);
}

bool Advance(bool ready = true, bool press = false, bool reload = false, float dt = Tick) =>
    punch.Advance(ready, press, reload, dt, out _, out _);

Check(!Advance(ready: false, press: true) && !punch.Active, "F on a blocked frame starts no swing");
Check(!Advance() && !punch.Active, "returning on foot does not replay a blocked F press");
Check(!Advance(press: true, reload: true) && !punch.Active, "F leaves a running R reload alone");
Check(!Advance(press: true) && punch.Active && punch.Extension == 0f, "fresh F shows the bench rest pose");

int sweeps = 0;
for (int i = 0; i < 10; i++)
    if (Advance()) sweeps++;
Check(sweeps == 10 && Mathf.Abs(punch.Extension - 1f) < .00001f, "ten 60 Hz ticks reach full extension");
Check(!Advance() && punch.Extension < 1f, "returning fist does not sweep");
Advance(dt: 1f);
Check(!punch.Active && punch.Extension == 0f, "retraction ends in the rest pose");

Advance(press: true);
Check(Advance(), "first forward interval is eligible for contact");
punch.Resolve();
Check(!Advance(press: true) && !Advance() && punch.Active, "one resolution per swing even during further input");
Advance(ready: false);
Check(!Advance() && !punch.Active, "pause or entering the car cancels a swing without replay on return");
Advance(press: true);
punch.Reset();
Check(!Advance(dt: 1f) && !punch.Active, "B cancels pending contact");
Advance(press: true);
bool hitch = punch.Advance(true, false, false, .25f, out float from, out float to);
Check(hitch && from == 0f && to == 1f, "long frame still sweeps to the forward peak");

var start = new Vector3(-.18f, -.16f, .34f);
var end = new Vector3(0f, -.02f, .86f);
var nearCenter = new Vector3(-.09f, -.09f, .60f);
var farCenter = end;
const float Radius = .07f;
var near = new DuoPunchContact(start, end, nearCenter, Radius);
var far = new DuoPunchContact(start, end, farCenter, Radius);
var miss = new DuoPunchContact(start, end, new Vector3(0f, -.02f, 1.10f), Radius);
var sideMiss = new DuoPunchContact(start, end, new Vector3(.4f, -.02f, .7f), Radius);
var noObstacle = new DuoPunchContact(float.PositiveInfinity);
Check(near.Time > 0f && near.Before(far) && far.Before(noObstacle), "two reachable fighters rank by first glove contact");
Check(!miss.Before(noObstacle) && !sideMiss.Before(noObstacle), "targets outside reach or to the side miss");
Check(near.Before(new DuoPunchContact(far.Time)) && !far.Before(new DuoPunchContact(far.Time)),
    "wall limits contact and wins an exact tie");
var overlapNear = new DuoPunchContact(start, end, start + Vector3.up * .01f, Radius);
var overlapFar = new DuoPunchContact(start, end, start + Vector3.up * .10f, Radius);
Check(overlapNear.Time == 0f && overlapNear.Before(overlapFar), "two overlapping targets rank by proximity");
Vector3 direction = (end - start).normalized;
Vector3 point = near.Point(start, end, nearCenter, Radius, direction);
Check(Mathf.Abs(Vector3.Distance(point, nearCenter) - Radius) < .00001f, "contact point is on the target surface");

var pm = new D1Loop(new Player(), new SystemRandomSource(1));
punch.Reset();
void CombatFrame(bool ready = true, bool f = false, bool click = false, bool aim = false, bool r = false)
{
    Advance(ready, f, pm.Weapon.Ammo.Reloading, .25f);
    pm.Frame(ready && !punch.Active, click, aim, r, click, r, true, .25f);
}

CombatFrame();
CombatFrame(click: true, aim: true);
Check(pm.Shots == 1 && pm.Simulation.Shots.Count == 1 && pm.Aiming, "one aimed click emits one D1 token");
CombatFrame(f: true, click: true);
Check(punch.Active && !pm.Enabled && pm.Shots == 1, "F holsters the PM without an extra token");
CombatFrame();
CombatFrame(click: true, aim: true, r: true);
Check(pm.Enabled && !pm.Aiming && !pm.Weapon.Ammo.Reloading && pm.Shots == 1,
    "redraw does not replay held fire, aim or R");
CombatFrame();
CombatFrame(r: true);
CombatFrame(f: true);
Check(pm.Weapon.Ammo.Reloading && !punch.Active, "fresh R reload proceeds through an F press");
for (int i = 0; i < 6; i++) CombatFrame();
Check(pm.Weapon.Ammo.Mag == 8 && pm.Weapon.Ammo.Reserve == 39, "stock PM reload tops up the round from reserve");
CombatFrame(f: true);
CombatFrame(ready: false, click: true);
CombatFrame(click: true);
Check(!punch.Active && pm.Shots == 1 && pm.Weapon.Ammo.Mag == 8, "vehicle transition cancels punch and blocks held gun input");
punch.Reset();
pm.Reset();
Check(!punch.Active && pm.Shots == 0 && pm.Simulation.Shots.Count == 0 && pm.Weapon.Ammo.Reserve == 40,
    "B reset clears both pending combat paths");

sealed class Player : IWeaponUser
{
    public double Crouch => 0;
    public double Zoom => 0;
    public bool Held => false;
    public double Pitch { get; set; }
    public double Yaw { get; set; }
    public Vec3 CamPosition => Vec3.Zero;
    public Vec3 CamForward => new Vec3(0f, 0f, -1f);
    public Vec3 CamRight => new Vec3(1f, 0f, 0f);
    public Vec3 CamUp => new Vec3(0f, 1f, 0f);
}
