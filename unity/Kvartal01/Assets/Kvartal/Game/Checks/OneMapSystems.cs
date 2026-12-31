#if KVARTAL_ONE_MAP
using System.Collections;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoRange;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        IEnumerable VisitStop(int number)
        {
            foreach(var key in new[]{Key.M, (Key)((int)Key.Digit1 + number - 1), Key.Enter})
                foreach(var step in KeyTap(key,10)) yield return step;
            Expect(!guide.Open && !pilot.IsDriving && pilot.CanUseWeapon,"visit "+number);
        }

        // Point probes only exercise the shared live simulation and the real collider hit receivers.
        // Normal inputs and magazines are measured independently by CheckArsenal.
        IEnumerable ProbeImpact(KvartalGame game, Transform target,Vector3 origin,Vector3 direction)
        {
            var world=new UnityBulletWorld {mask=DemoReactions.D2Encounter.BulletMask,playerRoot=game.Range.Feet,
                ignoredCollider=pilot.WalkingController};
            Expect(world.Raycast(UnityAxes.ToCore(origin),UnityAxes.ToCore(origin+direction*.80f),true,out var expected),
                "clear path to "+target.name);
            var surface=(expected.Collider as UnityBulletCollider)?.Collider;
            Expect(surface && surface.transform.IsChildOf(target) && expected.Collider.Target!=null,"wrong surface "+target.name);
            int found=0;
            void Observe(BulletHitInfo hit)
            {
                if (hit.Source=="rifle" && hit.Collider is UnityBulletCollider actual && actual.Collider==surface) found++;
            }
            var simulation=game.Range.Simulation;
            simulation.HitLanded+=Observe;
            try
            {
                simulation.Fire(UnityAxes.ToCore(origin),UnityAxes.ToCore(direction*330),9.8,.12,25,"rifle");
                for(int f=0;f<45 && found==0;f++){Type();yield return null;}
                Expect(found==1,"probe delivery "+target.name);
                Type();yield return null;
            }
            finally { simulation.HitLanded-=Observe; }
        }

        IEnumerable CheckDamage(KvartalGame game)
        {
            foreach(var frame in VisitStop(4)) yield return frame;
            var site=game.Destruction;
            Expect(game.Station==3 && site.isActiveAndEnabled && game.Team.isActiveAndEnabled && stand.Visible,"materials");
            var wall=site.Walls[1];
            for(int i=1;i<=5;i++)
            {
                var d=-wall.transform.right;
                var from=wall.transform.position+Vector3.up*(i<4 ? 1.59f:.55f)-d*.35f;
                foreach(var tick in ProbeImpact(game,wall.transform,from,d)) yield return tick;
                Expect(wall.Health==125-25*i && wall.IsAlive==(i<5),"brick breach "+i);
            }
            var pane=site.Windows[1];
            var dir=pane.transform.forward;
            foreach(var tick in ProbeImpact(game,pane.transform,pane.Center-dir*.35f,dir)) yield return tick;
            Expect(pane.Broken && pane.ActiveShards>0 && !site.Windows[0].Broken && site.Walls[0].Health==125,"adjacent panel");
            Debug.Log($"KV-ONE BREACH wall={wall.Health} other={site.Walls[0].Health} shards={pane.ActiveShards}");
            var crate=site.Props[1];
            for(int i=0;i<3;i++)
            {
                // A prior hit may have opened a hole. Strike the highest solid cell still on the box.
                var cell = crate.GetComponents<BoxCollider>().Where(c=>c.enabled)
                    .OrderByDescending(c=>c.bounds.max.y).FirstOrDefault();
                Expect(cell && crate.IsAlive,"surviving crate cell "+i);
                var from = cell.bounds.center + Vector3.up*(cell.bounds.extents.y+.12f);
                foreach(var tick in ProbeImpact(game,crate.transform,from,Vector3.down)) yield return tick;
                if(i!=0) continue;
                for(int j=0;j<180 && (game.Fire.ParticleCount==0 || crate.Health>=50);j++) {Type();yield return null;}
                Expect(game.Fire.BurningCount>0 && game.Fire.ParticleCount>0 && crate.IsAlive && crate.Health<50,"burning crate");
                Debug.Log($"KV-ONE FIRE particles={game.Fire.ParticleCount} crates={game.Fire.BurningCount} health={crate.Health:F2}");
                Photo("fire");
            }
            Expect(!crate.IsAlive && !crate.gameObject.activeInHierarchy,"crate still present");
            foreach(var frame in KeyTap(Key.F9,15)) yield return frame;
            Expect(!pane.Broken && wall.Health==125 && crate.IsAlive && crate.Health==75 && game.Fire.BurningCount==0,"reset");
            foreach(var frame in KeyTap(Key.F11,15)) yield return frame;
            Expect(game.Station==-1 && site.isActiveAndEnabled && guide.AtGate,"persist samples");
            Debug.Log("KV-ONE MATERIALS reset=True persistent=True");
        }

        IEnumerable CheckCars(KvartalGame game)
        {
            foreach(var frame in VisitStop(7)) yield return frame;
            foreach(var car in new[]{guide.Niva,guide.Patrol})
            {
                var t=car.transform;
                Expect(car.ShotCount==0 && car.FlatMask==0 && car.EngineLoss==0,"fresh vehicle");
                foreach(int sign in new[]{-1,1})
                {
                    var at=t.TransformPoint(1.3f*sign,.44f,-1.15f*sign);
                    foreach(var tick in ProbeImpact(game,t,at,-sign*t.right)) yield return tick;
                    Expect(car.FlatMask==(sign<0 ? 1:9) && car.EngineLoss==0,"tyre");
                }
                for (int i=1;i<=4;i++)
                {
                    foreach(var tick in ProbeImpact(game,t,t.TransformPoint(0,.78f,2.42f),-t.forward)) yield return tick;
                    Expect(car.EngineLoss==i*.25 && car.ShotCount==i+2,"engine "+i);
                }
                Debug.Log($"KV-ONE CAR DAMAGE name={car.name} mask={car.FlatMask} shots={car.ShotCount} stalled={car.EngineFailed}");
                if (car==guide.Niva) Expect(guide.Patrol.FlatMask==0 && guide.Patrol.EngineLoss==0,"damage leak");
            }
            foreach(var frame in KeyTap(Key.E,24)) yield return frame;
            Expect(pilot.IsDriving && pilot.ActiveCar==guide.Niva,"damaged vehicle door");
            foreach(var frame in KeyTap(Key.R,36)) yield return frame;
            Expect(guide.Niva.EngineLoss==0 && guide.Niva.FlatMask==0 && guide.Patrol.EngineFailed,"separate repair");
            Debug.Log("KV-ONE REPAIR niva=True patrol=False");
        }

        IEnumerable CheckResidents(KvartalGame game)
        {
            foreach(var frame in VisitStop(3)) yield return frame;
            var residents=game.Pedestrians;
            var actor=residents.transform.Find("In passage");
            var start=actor.position;
            Type(dx:Mathf.DeltaAngle(view.transform.eulerAngles.y,Bearing(residents.transform.position-pilot.PlayerPosition)));
            yield return null;
            foreach(var frame in KeyTap(Key.None,86)) yield return frame;
            var gap=Horizontal(actor.position-start);
            Photo("people");
            Expect(residents.Trace(pilot.PlayerPosition).Contains("adults=3") && gap>.45f,"street patrol");
            Debug.Log($"KV-ONE PEOPLE delta={gap:F2}"+residents.Trace(pilot.PlayerPosition));
            foreach(var step in KeyTap(Key.F11,24)) yield return step;
            var friend=game.Companion;
            var begin=friend.StreetPosition;
            foreach(var step in KeyTap(Key.G,55)) yield return step;
            var moved=Horizontal(friend.StreetPosition-begin);
            Expect(moved>.2f && friend.Leading,"Yarik walking");
            foreach(var step in KeyTap(Key.T,25)) yield return step;
            Expect(!friend.Leading && friend.Following,"follow");
            foreach(var step in KeyTap(Key.T,15)) yield return step;
            Expect(!friend.Following,"wait");
            Debug.Log($"KV-ONE FRIEND delta={moved:F2} follow=True wait=True");
        }
        // Aim through normal mouse input, fire one live round.
        IEnumerable AimRound(System.Func<Vector3> aim)
        {
            for(int i=0;i<14;i++)
            {
                var q=Quaternion.LookRotation(aim()-view.transform.position).eulerAngles;
                var current=view.transform.eulerAngles;
                Type(dx:Mathf.Clamp(Mathf.DeltaAngle(current.y,q.y),-12,12),
                     dy:Mathf.Clamp(Mathf.DeltaAngle(q.x,current.x),-12,12));
                yield return null;
            }
            Type(fire:true);
            yield return null;
            foreach(var frame in KeyTap(Key.None,20)) yield return frame;
        }

        void CheckSchoolRoster(KvartalGame game)
        {
            var rigs=FindObjectsByType<DemoReactions.SwatActor>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            Expect(squad.Count==0 && game.Team.Officers.Count==0 && !game.Team.Officer &&
                rigs.Length==3 && rigs.All(a=>a.transform.IsChildOf(game.Pedestrians.transform) &&
                    !a.Rig.Rifle.gameObject.activeSelf && a.Rig.Skins.All(s=>!s.enabled)),"field patrol or exposed civilian rig");
            Expect(game.NativeActors.Length==7+SchoolArenaProfile.Count(game.Arena),"native roster");
        }

        IEnumerable CheckTeam(KvartalGame game)
        {
            foreach(var frame in VisitStop(6)) yield return frame;
            var glass=game.Team.Window;
            Expect(game.Station==5 && glass.isActiveAndEnabled && !glass.Broken,"field props");
            CheckSchoolRoster(game);
            Photo("field");
            foreach(var frame in KeyTap(Key.Digit1,48)) yield return frame;
            var start=session.Shots;
            foreach(var frame in AimRound(()=>glass.Center)) yield return frame;
            Expect(glass.Broken && session.Shots==start+1,"field glass hit");
            foreach(var frame in KeyTap(Key.F9,25)) yield return frame;
            Expect(!glass.Broken,"field reset");
            CheckSchoolRoster(game);
            foreach(var frame in SwitchModule(Key.Digit4)) yield return frame;
            Expect(!glass.isActiveAndEnabled && game.Station==-1,"field disabled");
            foreach(var frame in SwitchModule(Key.Y)) yield return frame;
            foreach(var frame in SwitchModule(Key.Digit4)) yield return frame;
            foreach(var frame in SwitchModule(Key.Digit9)) yield return frame;
            foreach(var frame in KeyTap(Key.None,60)) yield return frame;
            Expect(game.GroundReturn && !game.ReturnFire && glass.isActiveAndEnabled,"field restored");
            CheckSchoolRoster(game);
            foreach(var frame in SwitchModule(Key.Y)) yield return frame;
            foreach(var frame in KeyTap(Key.F11,28)) yield return frame;
            Expect(guide.AtGate && !game.GroundReturn && game.Station==-1 && health.Hp==100,"field exit");
            Debug.Log($"KV-ONE FIELD officers={game.Team.Officers.Count} civilianRigs=3 glass=reset group={game.GroupCount}");
        }

        IEnumerable CheckAnimals(KvartalGame game)
        {
            foreach(var frame in VisitStop(5)) yield return frame;
            var wildlife=game.Fauna;
            Expect(game.Station==4 && wildlife.isActiveAndEnabled && wildlife.Dog.Active && wildlife.Wolf.Active,
                "animal pair");
            var from=wildlife.Dog.transform.position;
            Photo("animals");
            foreach(var frame in WalkTo(from-Vector3.forward*5.9f,.28f)) yield return frame;
            foreach(var frame in KeyTap(Key.None,240)) yield return frame;
            Expect(!game.GroundReturn && health.Hp==100 && Horizontal(wildlife.Dog.transform.position-from)<1,"passive dog");
            foreach(var step in KeyTap(Key.Digit1,32)) yield return step;
            var startHp=wildlife.Dog.Hp;
            foreach(var step in AimRound(()=>wildlife.Dog.Torso.GetComponentInChildren<Collider>().bounds.center)) yield return step;
            foreach(var step in KeyTap(Key.None,140)) yield return step;
            Debug.Log($"KV-PASSIVE animals hp={health.Hp} dog={wildlife.Dog.Hp} wolf={wildlife.Wolf.Hp}");
            Expect(wildlife.Dog.Hp<startHp && health.Hp==100 && Horizontal(wildlife.Dog.transform.position-from)<1,"dog countered while passive");
            foreach(var step in KeyTap(Key.F9,140)) yield return step;
            foreach(var key in new[]{Key.F7,Key.Y,Key.F7}) foreach(var frame in KeyTap(key,12)) yield return frame;
            foreach(var step in KeyTap(Key.None,80)) yield return step;
            var initial=wildlife.Dog.Hp;
            Expect(health.Hp==100 && Horizontal(wildlife.Dog.transform.position-from)<1,"unprovoked dog");
            var body=wildlife.Dog.Torso.GetComponentInChildren<Collider>();
            foreach(var step in AimRound(()=>body.bounds.center)) yield return step;
            Debug.Log($"KV-DOG PROBE before={initial} after={wildlife.Dog.Hp} wolf={wildlife.Wolf.Hp}");
            Expect(wildlife.Dog.Hp<initial && wildlife.Dog.IsAlive,"actual dog hit");
            for (int i=0; i<540 && health.Hp==100;i++){Type();yield return null;}
            Debug.Log($"KV-ONE APPROACH phase={wildlife.DogPhase} delta={Horizontal(wildlife.Dog.transform.position-from):F2} hp={health.Hp} bleed={game.Wounds.Player.IsBleeding}");
            Expect(Horizontal(wildlife.Dog.transform.position-from)>3 && health.Hp<100 &&
                game.Wounds.Player.IsBleeding,"bite and wound");
            Expect(wildlife.WolfPhase==Predators.PredatorPhase.Idle,"untouched wolf");
            Photo("approach");
            foreach(var frame in KeyTap(Key.F11,12)) yield return frame;
            Expect(wildlife.isActiveAndEnabled && guide.AtGate && game.Wounds.Player.IsBleeding,"wound continuity");
            for (int i=0; i<140;i++){Type(Key.J);yield return null;}
            var after=health.Hp;
            foreach(var frame in KeyTap(Key.None,80)) yield return frame;
            Expect(!game.Wounds.Player.IsBleeding && after<100 && health.Hp==after,"treatment");
            Debug.Log($"KV-ONE TREAT stopped=True hp={after:F2}");
        }
    }
}
#endif
