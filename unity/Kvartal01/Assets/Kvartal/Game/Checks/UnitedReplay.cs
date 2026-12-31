#if KVARTAL_ONE_MAP
using System.Collections;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Game.Predators;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        IEnumerable SwitchModule(Key key)
        {
            foreach (var action in new[]{ Key.F7, key, Key.F7 })
                foreach(var step in KeyTap(action,9)) yield return step;
        }

        IEnumerable Wheels(KvartalGame game, Vector3[] route, int park, bool patrol)
        {
            foreach(var step in VisitStop(patrol ? 8 : 7)) yield return step;
            foreach(var step in SwitchModule(Key.L)) yield return step;
            foreach(var step in KeyTap(Key.None,220)) yield return step;
            foreach(var a in game.Road)
                Debug.Log($"KV-LOW pose={a.Pose.Grounded} injury={a.UnableToStand} hp={a.Life} at={a.Part(0).position:F2}");
            Expect(game.Road.All(a=>a.UnableToStand && a.Alive && a.Pose.Grounded && a.TyreSteps==0),"low road poses");
            foreach(var step in KeyTap(Key.E,35)) yield return step;
            Expect(pilot.IsDriving && pilot.ActiveCar==(patrol ? guide.Patrol : guide.Niva),"driver before pass");
            var start=game.Road.Select(a=>Enumerable.Range(0,a.PartCount)
                .Select(i=>a.Part(i).position).ToArray()).ToArray();
            var peak=new float[start.Length];
            int loaded=0;
            foreach(var step in WheelTo(route,park-1,park-3,false))
            {
                for(int i=0;i<game.Road.Length;i++)
                {
                    var a=game.Road[i];
                    for(int part=0;part<a.PartCount;part++)
                        if ((a.LoadedParts & (1<<part))!=0)
                            peak[i]=Mathf.Max(peak[i],Vector3.Distance(start[i][part],a.Part(part).position));
                }
                int next=game.Road.Count(a=>a.TyreSteps>0);
                Expect(next==game.RoadTyreActors,"wheel counter");
                if(next>loaded){Photo("wheel"+next);loaded=next;}
                yield return step;
            }
            for(int i=0;i<game.Road.Length;i++)
            {
                var a=game.Road[i];
                Debug.Log(System.FormattableString.Invariant($"KV-TYRE backend={a.Engine} steps={a.TyreSteps} wheels={a.LoadedWheels} peak={a.MaxTyreLoad:F2} rise={a.MaxTyreRise:F4} hipDelta={Vector3.Distance(start[i][0],a.Part(0).position):F4} partPeak={peak[i]:F4} mask={a.LoadedParts} hits={a.CarHits}"));
            }
            Expect(game.Road.Where(a=>a.TyreSteps>0).Select(a=>a.Engine).Distinct().Count()==2 && game.RoadHits==0,"wheel load or repeated hull damage");
            foreach(var step in KeyTap(Key.F9,28)) yield return step;
            Expect(game.RoadTyreActors==0 && game.Road.All(a=>a.TyreSteps==0 && a.Life>99 && !a.UnableToStand),"road state after reset");
        }

        IEnumerable AnimalChecks(KvartalGame game)
        {
            foreach(var step in VisitStop(5)) yield return step;
            var fauna=game.Fauna;
            for(int i=0;i<2;i++)
            {
                if(i==1) foreach(var step in SwitchModule(Key.B)) yield return step;
                Expect(fauna.DogBody.Backend!=fauna.WolfBody.Backend &&
                    (fauna.DogBody.Backend==QuadrupedBackend.Arsa)==(i==0),"engine switch");
                foreach(var wolf in new[]{false,true})
                {
                    var animal=wolf ? fauna.Wolf : fauna.Dog;
                    var body=wolf ? fauna.WolfBody : fauna.DogBody;
                    var torso=animal.Torso.GetComponentInChildren<Collider>();
                    var at=torso.bounds.center;
                    var dir=Vector3.right;
                    foreach(var step in ProbeImpact(game,animal.transform,at-.39f*dir,dir)) yield return step;
                    foreach(var step in KeyTap(Key.None,12)) yield return step;
                    Expect(body.Impacts==1 && body.Steps>0 && !body.Provoked && body.Failure==null,
                        "native response "+body.Backend+" "+body.Failure);
                    Debug.Log($"KV-BODIES wolf={wolf} backend={body.Backend} steps={body.Steps} phase={body.Phase} aggro={body.Provoked}");
                    if(!wolf) Photo("dog"+i);
                    int before=body.Steps;
                    double hp=animal.Hp;
                    foreach(var step in SwitchModule(Key.Y)) yield return step;
                    Expect(game.GroundReturn && !body.Provoked,"retrospective animal retaliation");
                    foreach(var step in SwitchModule(Key.Y)) yield return step;
                    Expect(!game.GroundReturn && !body.Provoked && body.Steps>before &&
                        body.Impacts==1 && animal.Hp==hp,"lost animal reaction on mode switch");
                    Debug.Log($"KV-ANIMAL-MODE backend={body.Backend} steps={before}->{body.Steps} hp={hp}");
                }
                foreach(var step in KeyTap(Key.F9,45)) yield return step;
                Expect(fauna.WolfBody.Steps==0 && fauna.DogBody.Steps==0 &&
                     !fauna.DogBody.HasBody && !fauna.WolfBody.HasBody,"animal reset");
            }
        }

        IEnumerable LimbChecks(KvartalGame game)
        {
            foreach(var step in SwitchModule(Key.X)) yield return step;
            foreach(var step in KeyTap(Key.F2,28)) yield return step;
            foreach(int index in new[]{0,1,2})
            {
                while(game.Focus.Slot!=index)
                    foreach(var step in KeyTap(Key.F4,26)) yield return step;
                var a=game.Focus;
                Expect(a.DismembermentEnabled,"limb mode");
                // Existing trip deals 42. Five 25-point rifle probes to the same shin
                // must accumulate additional trauma and trigger exactly one separation.
                foreach(var step in KeyTap(Key.F8,15)) yield return step;
                foreach(var step in KeyTap(Key.O,200)) yield return step;
                Expect(a.UnableToStand && a.Pose.Grounded && a.LooseCount==0,"intact before targeted probes");
                for(int n=0;n<5;n++)
                {
                    var shin=a.Part(a.AimPart(true,false)).position;
                    game.Range.Simulation.Fire(UnityAxes.ToCore(shin+Vector3.up*.28f),
                        UnityAxes.ToCore(Vector3.down*330),9.8,.12,25,"rifle");
                    foreach(var step in KeyTap(Key.None,5)) yield return step;
                }
                foreach(var step in KeyTap(Key.None,35)) yield return step;
                var injury=a.LimbInjury(SchoolLimb.LeftLeg);
                Debug.Log($"KV-LIMBS engine={a.Engine} id={a.LastId} trauma={injury.Trauma} cut={injury.Severed} canWalk={a.CanWalk}");
                Expect(injury.Severed && !a.CanWalk && a.LooseCount==1,"limb separation "+a.Engine);
                foreach(var step in KeyTap(Key.F9,20)) yield return step;
                Expect(a.LooseCount==0 && a.LimbInjury(SchoolLimb.LeftLeg).Trauma==0 && a.Life>99,"limb reset");
            }
        }

        // Retain live state across the whole route. No fixture injection, scene reload or save restore.
        IEnumerable United(KvartalGame game, Vector3[] route, int park)
        {
            var projectile = game.Lanes[0];
            var wounded = game.Lanes[1];
            var pane = game.Destruction.Windows[1];
            var dog = game.Fauna.Dog;
            var wolf = game.Fauna.Wolf;
            var field = game.Team.Window;
            var previousHp = dog.Hp;
            var otherHp = wolf.Hp;
            var simulation = game.Range.Simulation;
            Expect(game.NativeActors.Length==7+SchoolArenaProfile.Count(game.Arena) && game.NativeActors.All(x=>x && x.Visible) &&
                !field.Broken && dog.Active && wolf.Active && !pane.Broken && !game.GroundReturn,
                "all modules at spawn");
            foreach (var step in KeyTap(Key.Digit4,36)) yield return step;
            foreach (var step in KeyTap(Key.F2,20)) yield return step;
            for(int j=0;j<88;j++) {Type(fire:true);yield return null;}
            foreach (var step in KeyTap(Key.None,52)) yield return step;
            Expect(projectile.Pinned && projectile.Alive && session.ActiveShafts==1,"live shaft");
            foreach (var step in KeyTap(Key.F4,24)) yield return step;
            Expect(game.Focus==wounded && !wounded.Civilian,"second fighter");
            foreach (var step in KeyTap(Key.F8,20)) yield return step;
            foreach (var step in KeyTap(Key.O,225)) yield return step;
            Expect(wounded.UnableToStand && wounded.Pose.Grounded && projectile.Pinned,"injury while held");
            Photo("lanes");
            foreach (var step in KeyTap(Key.Digit1,55)) yield return step;
            foreach (var step in VisitStop(6)) yield return step;
            foreach (var step in AimRound(()=>field.Center)) yield return step;
            Expect(field.Broken && !pane.Broken,"independent field glass");
            foreach (var step in VisitStop(5)) yield return step;
            foreach (var step in WalkTo(dog.transform.position-Vector3.forward*5.9f,.28f)) yield return step;
            foreach (var step in AimRound(()=>dog.Torso.GetComponentInChildren<Collider>().bounds.center)) yield return step;
            Expect(dog.Hp<previousHp && wolf.Hp==otherHp && game.Fauna.DogBody.Impacts==1 &&
                game.Fauna.DogBody.Steps>0 && !game.Fauna.DogBody.Provoked,"independent animal hit");
            foreach (var step in VisitStop(4)) yield return step;
            foreach (var step in AimRound(()=>pane.Center)) yield return step;
            Expect(pane.Broken,"shared window shot");
            Photo("window");
            foreach (var step in DriveContacts(game,route,park,false)) yield return step;
            Expect(game.Range.Simulation==simulation && session.Shots==4 && session.ActiveShafts==1 &&
                projectile.Alive && projectile.Pinned && wounded.UnableToStand && wounded.Pose.Grounded &&
                field.Broken && game.Team.Officers.Count==0 && dog.Hp<previousHp &&
                wolf.Hp==otherHp && pane.Broken && health.Hp==100,"lost persistent state");
            Debug.Log($"KV-UNITED scene={sceneHandle} pilot={pilot.GetInstanceID()} shots={session.Shots} held=1 injured=1 squad={game.Team.Officers.Count} fieldBroken=1 dog={dog.Hp} wolf={wolf.Hp} broken=1 roadReset=1");
        }
    }
}
#endif
