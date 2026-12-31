using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.Weapons;
const double frame = 1.0 / 60;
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
Frame(fire:true);
var token = loop.Simulation.Shots[0];
Is(Math.Abs(token.Vel.Length - 32) < .001 && token.Gravity == 1.4 && token.Drag == .1 &&
    token.Damage == 25 && !token.Tracer, "standalone range keeps slow tokens");
Physics(3);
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
CheckGunFlight(WeaponSlot.M1911, PmWeapon.Speed, PmWeapon.Gravity, PmWeapon.Drag, 25, "pistol");
CheckGunFlight(WeaponSlot.AKX200, AkWeapon.Speed, AkWeapon.Gravity, AkWeapon.Drag, AkWeapon.Damage, "mg");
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
const double gunDamage = 25 + 2 * AkWeapon.Damage;
Is(game.Gun.Ammo.Mag == 28 && rig.Shots == 3 && hits == 3 && lane.Target.TotalDamage == gunDamage,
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
Is(knifeHits == 1 && lane.Target.TotalDamage == gunDamage + D1Loop.TargetDamage &&
    game.Simulation.Shots.Count == 0 && discharges == 3, "one nearby knife hit without a gunshot or projectile");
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

Play(WeaponSlot.Bow); Play(WeaponSlot.Crossbow);
Is(game.Selected == WeaponSlot.AKX200 && !game.Recover(false) && !game.Recover(true),
    "three-slot rigs ignore archery and pickups");
loop.Frame(true, false, false, false, false, false, true, .2, WeaponSlot.Bow);
Is(loop.Selected == WeaponSlot.M1911 && loop.Magazine == 8 && loop.Reserve == 40,
    "standalone range keeps the pistol");

var art = new ArcheryRig();
var loadout = new D1Loop(new User(), new SystemRandomSource(12), art);
int attempts = 0, bullets = 0, gunSounds = 0;
bool accepted = true, lastBolt = false;
float strength = 0;
loadout.LaunchArrow = (bolt, draw) => {
    attempts++;
    lastBolt = bolt;
    strength = draw;
    return accepted;
};
loadout.Simulation.Discharged += (_, _) => bullets++;
loadout.Shot += _ => gunSounds++;
void Tick(double dt = 0, WeaponSlot? slot = null, bool press = false, bool held = false,
          bool aim = false, bool reload = false, bool holdR = false, bool clear = true, bool usable = true) =>
    loadout.Frame(usable, press || held, aim, reload || holdR, press, reload, clear, dt, slot);

Tick(.4, WeaponSlot.AKX200);
Tick(.4, WeaponSlot.Bow, press:true, aim:true); Tick(.8, held:true, aim:true);
Is(loadout.Gun == null && loadout.Magazine == 12 && loadout.Reserve == 0 &&
    !loadout.Aiming && loadout.Draw01 == 0 && !loadout.Recover(false),
    "switching to bow blocks held fire and aim with a full quiver");
Tick(); Tick(.149, press:true); Tick();
Is(attempts == 0 && loadout.Draw01 == 0 && loadout.Magazine == 12, "short draw cancels");
Tick(.4, press:true, aim:true);
Is(loadout.Aiming && art.Aim && art.Draw == .5f && art.Loaded && loadout.Draw01 == .5f,
    "bow aim and half draw reach the rig");
Tick(.4, held:true); Tick(1, held:true);
Is(loadout.Draw01 == 1 && attempts == 0, "holding at full draw never auto-fires");
Tick(clear:false); Tick();
Is(attempts == 0 && loadout.Magazine == 12 && loadout.Draw01 == 0,
    "obstructed release cancels without a delayed shot");
Tick(.8, press:true); Tick(usable:false); Tick(.8, held:true); Tick();
Is(attempts == 0 && loadout.Draw01 == 0, "focus loss cancels draw until a fresh press");
Tick(.8, press:true); Tick(.5, WeaponSlot.AKX200, held:true); Tick(.5, held:true);
Is(attempts == 0 && loadout.Magazine == 30 && bullets == 0,
    "switching mid-draw cancels release and blocks held rifle fire");
Tick(slot:WeaponSlot.Bow);
accepted = false;
Tick(.8, press:true); Tick();
Is(attempts == 1 && strength == 1 && !lastBolt && loadout.Shots == 0 && !art.Fired &&
    loadout.Magazine == 12, "rejected launch spends no arrow or cooldown");
accepted = true;
Tick(.15, press:true); Tick();
Is(attempts == 2 && !lastBolt && strength == .1875f && art.Fired &&
    loadout.Shots == 1 && loadout.Magazine == 11, "minimum draw launches one proportional arrow");
Tick(.34, press:true); Tick(.8, held:true); Tick();
Is(attempts == 2 && !art.Fired, "press during bow cooldown does not queue a draw");
for (int i = 0; i < 11; i++) { Tick(.35); Tick(.8, press:true); Tick(); }
Tick(.35); Tick(.8, press:true); Tick(reload:true);
Is(attempts == 13 && loadout.Shots == 12 && loadout.Magazine == 0 && !art.Loaded &&
    !loadout.IsReloading, "empty quiver rejects draw and reload");

Tick(slot:WeaponSlot.Crossbow, reload:true); Tick(2, holdR:true, press:true); Tick();
Is(!loadout.IsReloading && loadout.Reload01 == -1 && loadout.Magazine == 0 &&
    loadout.Reserve == 8 && attempts == 13, "empty crossbow requires fresh R after switching");
Tick(.75, reload:true);
Is(loadout.IsReloading && loadout.Reload01 == .5f && art.Progress == .5f && !art.Loaded &&
    loadout.Reserve == 8, "half load leaves reserve intact");
Tick(usable:false); Tick(2, reload:true); Tick(2, holdR:true);
Is(loadout.Reserve == 8 && !loadout.IsReloading && !art.Loaded, "focus loss cancels bolt loading");
Tick(); Tick(1, reload:true); Tick(slot:WeaponSlot.Bow);
Is(!loadout.IsReloading && loadout.Magazine == 0, "switch cancels partial bolt load");
Tick(slot:WeaponSlot.Crossbow); Tick(.5, reload:true); Tick(1, press:true); Tick(.5, held:true);
Is(loadout.Magazine == 1 && loadout.Reserve == 7 && !loadout.IsReloading && art.Loaded &&
    !loadout.Recover(true) && attempts == 13, "seating consumes one bolt and ignores held fire");
Tick(slot:WeaponSlot.M1911);
Is(loadout.Recover(false) && loadout.Magazine == 8, "pickup while holstered leaves pistol ammo alone");
Tick(slot:WeaponSlot.Bow);
Is(loadout.Magazine == 1, "recovered arrow returns to the quiver");
loadout.Frame(true, false, false, false, true, true, true, .5, WeaponSlot.Crossbow);
Tick(aim:true, reload:true);
Is(art.Loaded && art.Aim && loadout.Aiming && loadout.Magazine == 1 && loadout.Reserve == 7 &&
    attempts == 13, "loaded bolt survives a switch, transition tap and redundant R");
Tick(press:true, clear:false); Tick(.5, held:true); Tick();
Is(attempts == 13 && art.Loaded, "obstructed crossbow needs a fresh press");
accepted = false;
Tick(press:true); Tick();
Is(attempts == 14 && art.Loaded && loadout.Shots == 12, "rejected bolt remains seated");
accepted = true;
Tick(press:true, aim:true);
Is(attempts == 15 && lastBolt && strength == 1 && art.Fired && !art.Loaded &&
    loadout.Shots == 13 && loadout.Magazine == 0, "fresh press launches a full-strength bolt");
Tick(.44, reload:true); Tick(.5, holdR:true); Tick();
Is(!loadout.IsReloading && loadout.Reserve == 7 && loadout.Recover(true) &&
    !loadout.Recover(true), "crossbow cooldown rejects early R and bolt recovery respects capacity");
for (int i = 0; i < 8; i++) { Tick(.45); Tick(1.5, reload:true); Tick(press:true); }
Tick(.45); Tick(2, reload:true); Tick(press:true);
Is(loadout.Reserve == 0 && loadout.Magazine == 0 && !loadout.IsReloading &&
    loadout.Shots == 21 && attempts == 23, "spent bolts cannot reload or fire");
Is(bullets == 0 && gunSounds == 0 && loadout.Simulation.Shots.Count == 0 &&
    art.Shots == 0 && art.Reloads == 0 && art.Swings == 0, "archery never fires or animates a gun or knife");
Tick(.45); loadout.Recover(true); Tick(1.5, reload:true); Tick(slot:WeaponSlot.Bow); Tick(.4, press:true);
loadout.Reset();
Is(!art.Visible && loadout.Selected == WeaponSlot.M1911 && !loadout.Enabled && loadout.Shots == 0 &&
    loadout.Draw01 == 0, "reset clears draw and restores hidden pistol");
Tick(slot:WeaponSlot.Crossbow);
Is(loadout.Reserve == 8 && !art.Loaded && !loadout.IsReloading, "reset clears seated bolt and restores reserve");
Tick(slot:WeaponSlot.Bow); Tick(.8, press:true); Tick();
Is(loadout.Magazine == 11 && loadout.Shots == 1 && loadout.Recover(false) && !loadout.Recover(false),
    "reset restores arrows, launch binding and pickup cap");

for (int i = 1; i < 21; i++) Tick(frame);
Tick(frame, press:true);
for (int i = 1; i < 48; i++) Tick(frame, held:true);
Tick(frame);
Is(loadout.Shots == 2 && strength == 1 && !lastBolt, "60 Hz bow redraw starts on frame 21 and peaks after 48 frames");
Tick(frame, WeaponSlot.Crossbow);
Tick(frame, reload:true);
for (int i = 1; i < 89; i++) Tick(frame);
Is(loadout.IsReloading && loadout.Reserve == 8, "60 Hz bolt still loading on frame 89");
Tick(frame);
Is(art.Loaded && loadout.Reserve == 7, "60 Hz bolt seats on frame 90");
Tick(frame, press:true);
for (int i = 1; i < 27; i++) Tick(frame);
Tick(frame, reload:true);
Is(loadout.Shots == 3 && loadout.IsReloading, "60 Hz crossbow can reload on frame 27 after firing");

CheckInterruptedInput();

void CheckGunFlight(WeaponSlot slot, double speed, double gravity, double drag, double damage, string sound)
{
    var observer = new User();
    var model = new ArcheryRig();
    var weapon = new D1Loop(observer, new SystemRandomSource(42), model);
    var cover = new World { HasWall = true };
    int fired = 0, heard = 0, landed = 0;
    weapon.Simulation.Discharged += (origin, source) => {
        if (origin == observer.CamPosition && source == "rifle") fired++;
    };
    weapon.Shot += kind => { if (kind == sound && model.Shots == fired) heard++; };
    weapon.Simulation.HitLanded += h => {
        if (h.Source == "rifle" && h.Collider == cover.Wall && h.Damage == damage) landed++;
    };
    weapon.Frame(true, false, false, false, false, false, true, .4, slot);
    for (int n = 1; n <= 4; n++)
    {
        weapon.Frame(true, true, false, false, true, false, true, frame);
        var shot = weapon.Simulation.Shots[0];
        Is(weapon.Shots == n && fired == n && heard == n && landed == n - 1 &&
            weapon.Simulation.Shots.Count == 1 && shot.FromPlayer && shot.Pos == observer.CamPosition &&
            Math.Abs(shot.Vel.Length - speed) < .001 && shot.Vel.Z < 0 && shot.Gravity == gravity &&
            shot.Drag == drag && shot.Damage == damage && shot.Tracer == (slot == WeaponSlot.AKX200 && n == 4),
            $"{slot} shot {n} carries the gun profile and fires once before physics");
        weapon.Step(frame, cover); // Both wall and target lie within the first 60 Hz segment.
        Is(landed == n && cover.Wall.Hits == n && cover.Target.Hits == 0 && cover.Observer.Hits == 0 &&
            weapon.Simulation.Shots.Count == 0, $"{slot} sweeps to the nearest wall and stops");
        weapon.Frame(true, false, false, false, false, false, true, .2);
        weapon.Step(.2, cover);
    }

    // Changing the held weapon must not relabel a shot still in flight.
    var far = new World { TargetZ = -7 };
    string sourceAtHit = null;
    weapon.Simulation.HitLanded += h => sourceAtHit = h.Source;
    weapon.Frame(true, true, false, false, true, false, true, frame);
    weapon.Step(frame, far);
    weapon.Frame(true, false, false, false, false, false, true, frame, WeaponSlot.Knife);
    weapon.Step(frame, far);
    Is(sourceAtHit == "rifle" && far.Segments == 2 && far.Target.Hits == 1 && far.Target.TotalDamage == damage &&
        weapon.Simulation.Shots.Count == 0 && fired == 5 && heard == 5,
        $"{slot} reaches a distant target after switching to the knife");
}

void CheckInterruptedInput()
{
    foreach (WeaponSlot slot in Enum.GetValues<WeaponSlot>())
    {
        var model = new ArcheryRig();
        var weapon = new D1Loop(new User(), new SystemRandomSource(42), model);
        var close = new World { TargetZ = -1 };
        int launches = 0, gunshots = 0;
        weapon.LaunchArrow = (_, _) => { launches++; return true; };
        weapon.Simulation.Discharged += (_, _) => gunshots++;
        void Input(bool left = false, bool edge = false, bool aim = false, bool r = false,
                   bool reload = false, double dt = .02, bool active = true, WeaponSlot? select = null) =>
            weapon.Frame(active, left, aim, r, edge, reload, true, dt, select);
        Input(select:slot, dt:.4);
        if (slot == WeaponSlot.Crossbow) Input(reload:true, dt:1.5);
        if (slot == WeaponSlot.Bow) Input(left:true, edge:true, aim:true, dt:.8);
        int before = weapon.Magazine;
        // ViewReady skips the menu and the cursor capture frame. Resume with no press edge.
        weapon.InterruptInput();
        for (int i = 0; i < 40; i++)
        {
            Input(left:true, aim:true, r:true);
            weapon.Step(.02, close);
        }
        Is(weapon.Magazine == before && gunshots == 0 && launches == 0 && model.Swings == 0 &&
           !weapon.Held && !weapon.Aiming && !weapon.IsReloading && weapon.Draw01 == 0,
           $"{slot} ignores held menu buttons through 40 frames");
        Input();
        Is(weapon.Shots == 0 && model.Swings == 0, $"{slot} menu release is inert");

        // The first resumed sample can contain a whole tap with both buttons already up.
        weapon.InterruptInput();
        Input(edge:true, reload:true);
        Is(weapon.Shots == 0 && model.Swings == 0 && !weapon.IsReloading,
           $"{slot} ignores a transition-frame tap");
        Input(left:true, edge:true, aim:true, dt:.8);
        Is(weapon.Aiming == (slot != WeaponSlot.Knife), $"{slot} fresh aim after pause");
        if (slot == WeaponSlot.Bow) Input();
        Is(weapon.Shots + model.Swings == 1 && gunshots + launches + model.Swings == 1,
           $"{slot} fresh attack after pause happens once");

        // Focus loss can arrive before the pilot sends its first blocked view.
        weapon.InterruptInput();
        Input(active:false);
        Input(left:true, edge:true, aim:true, r:true, reload:true);
        Input(left:true, aim:true, r:true, dt:2);
        Input();
        weapon.Step(1, close);
        Is(!weapon.Held && !weapon.Aiming && !weapon.IsReloading && weapon.Shots + model.Swings == 1 &&
           close.Target.Hits == gunshots, $"{slot} held buttons on focus regain and release cannot attack or reload");

        if (weapon.Gun != null)
        {
            weapon.InterruptInput();
            Input(r:true, reload:true);
            Input(r:true);
            Is(!weapon.IsReloading && model.Reloads == 0, $"{slot} held R cannot reload a partial magazine");
            Input();
            Input(r:true, reload:true, dt:.1);
            float progress = weapon.Reload01;
            weapon.InterruptInput();
            Input(left:true, edge:true, aim:true, r:true, reload:true, dt:0);
            Is(progress > 0 && weapon.Reload01 == progress && model.Reloads == 1 && !weapon.Aiming,
               $"{slot} pause preserves a running reload and blocks input");
            Input(left:true, r:true, dt:2);
            Input(left:true, r:true);
            Is(weapon.Magazine == before && !weapon.IsReloading && gunshots == 1 && model.Reloads == 1,
               $"{slot} reload completes once without firing");
            Input();
            Input(left:true, edge:true);
            Is(gunshots == 2, $"{slot} fresh press after focus regain");
            weapon.InterruptInput();
            Input(select:WeaponSlot.Knife, left:true, edge:true);
            Input(left:true);
            Is(weapon.Selected == WeaponSlot.Knife && model.Swings == 0 && !weapon.Held,
               $"{slot} accepts a switch on resume but suppresses the held attack");
        }
        else if (slot == WeaponSlot.Bow)
        {
            Input(left:true, edge:true, dt:.8);
            weapon.InterruptInput();
            Input(); // Released in pause.
            Is(launches == 1 && weapon.Draw01 == 0 && weapon.Magazine == before - 1,
               "bow released during pause spends nothing");
            Input(left:true, edge:true, dt:.8);
            weapon.InterruptInput();
            Input(left:true, edge:true, dt:.8); // Mouse state resynchronized on focus regain.
            Input();
            Is(launches == 1 && weapon.Magazine == before - 1, "bow release after focus regain is inert");
        }
        else if (slot == WeaponSlot.Crossbow)
        {
            Input(r:true, reload:true, dt:.5);
            weapon.InterruptInput();
            Input(r:true, reload:true, dt:2);
            Is(!weapon.IsReloading && weapon.Magazine == 0 && weapon.Reserve == 7,
               "pause cancels partial bolt loading and blocks held R");
        }
    }
}

sealed class ArcheryRig : Rig, IArcheryRig
{
    public bool Aim, Loaded, Fired;
    public float Draw, Progress;
    public void PresentArchery(bool aiming, float draw01, bool loaded, float reload01, bool fired) =>
        (Aim, Draw, Loaded, Progress, Fired) = (aiming, draw01, loaded, reload01, fired);
    public void Dispose() { }
}

class Rig : IWeaponRig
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
