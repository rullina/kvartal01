using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.Weapons;
var loop = new D1Loop(new User(), new SystemRandomSource(1));
var world = new World();
int sounds = 0, contacts = 0, reloads = 0, zeroContacts = 0;
loop.Shot += k => { if (k == "pistol") sounds++; };
loop.Reload += () => reloads++;
loop.Simulation.HitLanded += h => {
    if (h.Source == "rifle" && h.Damage == D1Loop.TargetDamage) contacts++;
    if (h.Source == "rifle" && h.Damage == 0) zeroContacts++;
};
void Is(bool b, string s) { if (!b) throw new Exception(s); Console.WriteLine("PASS " + s); }
void Frame(bool use=true, bool fire=false, bool re=false, bool clear=true, bool aim=false) =>
    loop.Frame(use,fire,aim,re,fire,re,clear,0.2);
void Physics(int n=15) { for (int i=0;i<n;i++) loop.Step(1.0/60,world); }
Is(loop.Weapon.Ammo.Mag == 8 && loop.Weapon.Ammo.Reserve == 40,"initial 8/40");
Frame(fire:true,aim:true); Frame(fire:true,aim:true);
Is(loop.Shots == 0 && !loop.Aiming,"enable blocks held buttons");
Frame(); Frame(fire:true,clear:false);
Is(loop.Shots == 0,"obstructed origin");
Frame(fire:true); Physics(3);
Is(loop.Shots == 1 && contacts == 0 && world.Segments == 3 && sounds == 1,"three segments and no contact before barrier");
Physics();
Is(contacts == 1 && loop.Simulation.Shots.Count == 0 && world.Target.Hits == 1 && world.Observer.Hits == 0,"one simulated target contact, observer excluded");
Is(world.Target.TotalDamage == 25, "positive game points delivered once through BulletHitInfo");
loop.QueueFixtureVisualToken();
Physics();
Is(world.Target.Hits == 2 && zeroContacts == 1 && contacts == 1 && world.Target.TotalDamage == 25 &&
    loop.Shots == 1 && loop.Weapon.Ammo.Mag == 7, "zero contact stays visual, without game points or ammunition changes");
var miss = new World { Block = false };
Frame(fire:true);
for (int i=0;i<241;i++) loop.Step(1.0/60,miss);
Is(contacts == 1 && loop.Simulation.Shots.Count == 0 && miss.Segments > 3,"miss expires without a contact");
var covered = new World { HasWall = true };
Frame(fire:true);
for (int i=0;i<15;i++) loop.Step(1.0/60,covered);
Is(contacts == 2 && covered.Target.Hits == 0 && covered.Wall.Hits == 1,"nearest wall intercepts before target");
Frame(false,fire:true,re:true); Frame(true,fire:true,re:true); Frame(true,fire:true,re:true);
Is(loop.Shots == 3 && reloads == 0 && loop.Weapon.Ammo.Mag == 5,"ammo persists and re-entry blocks held fire/reload");
Frame(); Frame(re:true);
Is(reloads == 1 && loop.Weapon.Ammo.Reloading,"reload starts once");
Frame(false); Frame(); Frame();
Is(!loop.Weapon.Ammo.Reloading && loop.Weapon.Ammo.Mag == 5 && loop.Weapon.Ammo.Reserve == 40,"holster cancels reload without consuming reserve");
for (int i=0;i<5;i++) {Frame(fire:true); Physics();}
Frame(fire:true); Is(loop.Shots == 8 && reloads == 1 && sounds == 8,"empty input does not fire or start auto reload");
Frame(); Frame(re:true);
for(int i=0;i<9;i++) Frame();
Is(loop.Weapon.Ammo.Mag == 8 && loop.Weapon.Ammo.Reserve == 32 && reloads == 2,"reload loads from reserve");
Frame(fire:true);
Is(loop.Simulation.Shots.Count == 1,"token queued before reset");
loop.Reset();
Is(loop.Shots == 0 && loop.Simulation.Shots.Count == 0 && loop.Weapon.Ammo.Reserve == 40,"reset restores state and clears token");
for (int i=0;i<14;i++) {
    bool press = i==13;
    loop.Frame(true,press,false,false,press,false,true,1.0/60);
    loop.Step(1.0/60,world);
}
Is(loop.Shots==0 && loop.Weapon.Drawn && loop.Weapon.Ammo.Mag==8,"early press on tick 13 ignored during draw");
loop.Frame(true,true,true,false,true,false,true,1.0/60);
Is(loop.Shots==1 && loop.Aiming && loop.Weapon.Ammo.Mag==7,"fresh press on tick 14 fires with aim");
loop.Reset();
Is(!loop.Weapon.Drawn && loop.Simulation.Shots.Count==0 && loop.Weapon.Ammo.Mag==8,"reset during shot restores draw and ammo");
var rig = new Rig();
var game = new D1Loop(new User(), new SystemRandomSource(9), rig);
var lane = new World();
int hits = 0, discharges = 0, knifeHits = 0;
game.Simulation.HitLanded += hit => { hits++; if (hit.Source == "knife") knifeHits++; };
game.Simulation.Discharged += (_, _) => discharges++;
void Play(WeaponSlot? slot = null, bool fire = false, bool hold = false, bool reload = false,
          bool ready = true, bool clear = true, double dt = .4) =>
    game.Frame(ready, fire || hold, false, reload, fire, reload, clear, dt, slot);
void Step(int count)
{
    for (int i = 0; i < count; i++) game.Step(.02, lane);
}

Play(); Play(fire:true); Step(15); Play(hold:true);
Is(rig.Visible && rig.Slot == WeaponSlot.M1911 && rig.Shots == 1 && game.Gun.Ammo.Mag == 7 &&
    hits == 1 && lane.Target.TotalDamage == 25, "one M1911 hit per press through shared target");
Play(reload:true);
Is(rig.Reloads == 1 && !rig.Empty && game.Gun.Ammo.Reloading, "M1911 starts tactical clip");
Play(WeaponSlot.AKX200, hold:true); Play(hold:true);
Is(!game.Weapon.Ammo.Reloading && rig.Slot == WeaponSlot.AKX200 && game.Gun.Ammo.Mag == 30 &&
    rig.Shots == 1, "switch cancels reload and blocks held trigger");
Play(); Play(fire:true); Step(6); Play(hold:true, clear:false);
Is(game.Gun.Ammo.Mag == 29, "held AKX200 checks obstruction on every shot");
Play(hold:true); Step(6);
Is(game.Gun.Ammo.Mag == 28 && rig.Shots == 3 && hits == 3 && lane.Target.TotalDamage == 75,
    "automatic AKX200 shares hit delivery");
Play(reload:true); Play(); Play();
Is(game.Gun.Ammo.Mag == 30 && game.Gun.Ammo.Reserve == 238 && rig.Reloads == 2 && !rig.Empty,
    "AKX200 tactical clip seats only missing rounds");
game.Gun.Ammo.Mag = 0;
Play(reload:true); Play(); Play();
Is(rig.Empty && game.Gun.Ammo.Reloading, "empty reload uses longer rig timing");
Play(); Play();
Is(game.Gun.Ammo.Mag == 30 && game.Gun.Ammo.Reserve == 208, "empty reload completes once");
Play(WeaponSlot.Knife); Play(reload:true, fire:true); Step(51);
Is(game.Gun == null && rig.Swings == 1 && rig.Reloads == 3 && hits == 3 && lane.Observer.Hits == 0,
    "knife cannot reload, hit the player or reach a distant target");
lane.TargetZ = -1;
Play(fire:true); Step(15); Play(fire:true);
Is(knifeHits == 0 && rig.Swings == 2, "knife waits for contact and rejects overlapping swings");
Step(36);
Is(knifeHits == 1 && lane.Target.TotalDamage == 100 && game.Simulation.Shots.Count == 0 &&
    discharges == 3, "one nearby knife hit without a gunshot or projectile");
lane.HasWall = true;
Play(fire:true); Step(51);
Is(lane.Wall.Hits == 1 && lane.Target.Hits == 4, "cover intercepts knife contact");
Play(fire:true); Play(ready:false); Step(51);
Is(!rig.Visible && knifeHits == 2, "losing control cancels a pending strike");
Play(fire:true); Step(51);
Is(rig.Swings == 4 && knifeHits == 2, "held click cannot strike on vehicle exit");
Play(); Play(fire:true); Play(WeaponSlot.M1911); Step(51);
Is(knifeHits == 2 && game.Gun.Ammo.Mag == 7 && game.Gun.Ammo.Reserve == 40,
    "switch cancels a pending strike and restores pistol ammo");
Play(reload:true); Play(); Play();
Is(game.Gun.Ammo.Mag == 8 && game.Gun.Ammo.Reserve == 39, "M1911 reload completes");
Play(WeaponSlot.AKX200); game.Reset();
Is(rig.Slot == WeaponSlot.M1911 && !rig.Visible && game.Gun.Ammo.Reserve == 40, "restart resets selection");
Play(WeaponSlot.AKX200);
Is(game.Gun.Ammo.Reserve == 240, "restart resets rifle ammo");

sealed class Rig : IWeaponRig
{
    public WeaponSlot Slot;
    public int Shots, Reloads, Swings;
    public bool Visible, Empty;
    public WeaponOptions Timings(WeaponSlot slot) => new WeaponOptions { ReloadClipSeconds = 1, ReloadFullClipSeconds = 2 };
    public void Select(WeaponSlot slot) => Slot = slot;
    public void Fire() => Shots++;
    public void Reload(bool empty) { Reloads++; Empty = empty; }
    public float Swing() { Swings++; return 1; }
    public void Show(bool visible) => Visible = visible;
    public void SetBaseFieldOfView(float verticalDegrees) { }
}

sealed class User : IWeaponUser {
 public double Crouch=>0; public double Zoom=>0; public bool Held=>false; public double Pitch{get;set;} public double Yaw{get;set;}
 public Vec3 CamPosition=>Vec3.Zero; public Vec3 CamForward=>new Vec3(0,0,-1);
 public Vec3 CamRight=>new Vec3(1,0,0); public Vec3 CamUp=>new Vec3(0,1,0);
}
sealed class World : IBulletWorld
{
    public readonly Counter Target = new();
    public readonly Counter Wall = new();
    public readonly Counter Observer = new();
    public int Segments;
    public float TargetZ = -3;
    public bool Block = true;
    public bool HasWall;
    public bool TryGetPlayerPosition(out Vec3 position)
    {
        position = default;
        return false;
    }

    public bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit)
    {
        Segments++;
        // Ordered planes simulate a neutral range; the player plane is explicitly filtered.
        if (!excludePlayer && Crosses(-0.2f, Observer, out hit)) return true;
        if (HasWall && Crosses(-0.45f, Wall, out hit)) return true;
        if (Block && Crosses(TargetZ, Target, out hit)) return true;
        hit = default;
        return false;

        bool Crosses(float z, Counter collider, out RayHit result)
        {
            result = new RayHit(new Vec3(0, 0, z), new Vec3(0, 0, 1), collider, 0);
            return from.Z >= z && to.Z < z;
        }
    }
}

sealed class Counter : IBulletCollider, IBulletTarget
{
    public int Hits { get; private set; }
    public double TotalDamage { get; private set; }
    public IBulletTarget Target => this;
    public string SurfaceMeta => SurfaceKinds.Concrete;
    public bool IsVehicle => false;
    public bool BulletHit(BulletHitInfo info)
    {
        Hits++;
        TotalDamage += info.Damage;
        return true;
    }
}
