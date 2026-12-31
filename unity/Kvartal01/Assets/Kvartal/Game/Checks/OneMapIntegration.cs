#if KVARTAL_ONE_MAP
using System.Collections;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        // Bring the seated, dynamic car to the group's approach. Leave the 33 native worlds
        // in their normal positions and use driver input for the entire contact window.
        IEnumerable DriveGroup(KvartalGame game, bool patrol)
        {
            foreach(var key in new[]{Key.F7,Key.T,Key.F7})
                foreach(var step in KeyTap(key,10)) yield return step;
            Expect(!game.RoadActive && game.GroupCount==33,"ordinary crowd fixture");
            foreach(var step in VisitStop(patrol ? 8 : 7)) yield return step;
            foreach(var step in KeyTap(Key.E,35)) yield return step;
            var car=pilot.ActiveCar;
            Expect(pilot.IsDriving && car==(patrol ? guide.Patrol : guide.Niva),"driver seat");
            var body=car.GetComponent<Rigidbody>();
            Vector3 front=game.GroupAt(0).Lane;
            var start=pilot.District.Street(front.x,front.z+8);
            body.position=start+Vector3.up*.08f;
            body.rotation=Quaternion.Euler(0,patrol ? 0 : 180,0);
            body.linearVelocity=body.angularVelocity=Vector3.zero;
            body.WakeUp();
            for(int i=0;i<70;i++) { Type(Key.Space); yield return null; }
            for(int i=0;i<game.GroupCount;i++)
            {
                var a=game.GroupAt(i);
                Expect(a.CarHits==0 && a.Pose.Tick>=30 && a.Life>99,"fresh member "+i);
            }
            Debug.Log($"KV-PASSAGE approach={body.position:F2} target={front:F2} car={car.name} wheels={car.Contacts}");
            Photo("approach");
            bool first=false;
            for(int step=0;step<420 && body.position.z>front.z-5;step++)
            {
                Type(car.Speed<6.3f ? (patrol?Key.S:Key.W) : Key.None);
                yield return null;
                if(!first && game.GroupAt(0).CarHits>0) { Photo("hit");first=true; }
            }
            // Brake just after the bumper passes the last row. The bank beyond the group slopes down.
            for(int i=0;i<360 && (i<60 || car.Speed>.09f);i++) { Type(Key.Space); yield return null; }
            int engines=0, affected=0;
            for(int i=0;i<game.GroupCount;i++)
            {
                var a=game.GroupAt(i);
                if(a.CarHits==0) continue;
                Debug.Log(System.FormattableString.Invariant($"KV-PASSAGE actor={i+7} engine={a.Engine} tick={a.Pose.Tick} kg={a.ConfiguredMass:F2} hits={a.CarHits} motion={a.BodyTravel:F3} fell={a.Fell} hp={a.Life:F1} tyres={a.TyreSteps} peakN={a.MaxTyreLoad:F1}"));
                if(a.CarHits==1 && a.Life<100 && a.BodyTravel>.09f && a.Fell)
                {
                    affected++;
                    engines|=a.GroupArsa ? 1 : 2;
                }
            }
            Debug.Log($"KV-PASSAGE end={body.position:F2} car={car.name} reverse={patrol} affected={affected} engines={engines} road={game.RoadHits} stopped={car.Speed:F3} wheels={car.Contacts}");
            Expect(game.RoadHits==0 && engines==3 && affected>=2 && car.Speed<.15f,"native group fall on each backend");
            Photo("departure");
            foreach(var step in KeyTap(Key.None,12)) yield return step;
        }

        // Place only the two existing cars. Let the school physics scene solve every contact.
        IEnumerable CheckBumpers()
        {
            foreach(var step in VisitStop(7)) yield return step;
            foreach(var step in KeyTap(Key.E,30)) yield return step;
            var niva=guide.Niva;
            var patrol=guide.Patrol;
            var driver=niva.GetComponent<Rigidbody>();
            var target=patrol.GetComponent<Rigidbody>();
            var position=driver.position;
            var heading=Quaternion.Euler(0,driver.rotation.eulerAngles.y,0);
            var forward=heading*Vector3.forward;
            var right=heading*Vector3.right;
            var box=niva.GetComponent<BoxCollider>();
            var other=patrol.GetComponent<BoxCollider>();
            Expect(pilot.ActiveCar==niva && !target.isKinematic && niva.DamageImpacts==0,"fresh parked pair");
            void Place(Vector3 offset,Quaternion angle,Vector3 speed)
            {
                driver.position=position;
                driver.rotation=heading;
                driver.angularVelocity=Vector3.zero;
                target.position=position+offset;
                target.rotation=angle;
                target.linearVelocity=target.angularVelocity=Vector3.zero;
                driver.linearVelocity=speed;
                driver.WakeUp();
                target.WakeUp();
            }
            var witness=driver.gameObject.AddComponent<BumperWitness>();
            witness.Other=target;
            Place(right*((box.size.x+other.size.x)*.5f+.003f),heading,forward*8+right*.55f);
            foreach(var step in KeyTap(Key.None,22)) yield return step;
            Debug.Log(System.FormattableString.Invariant($"KV-BUMP slide={witness.Slide:F3} normalImpulse={witness.NormalImpulse:F2} points={witness.Points} dents={niva.DamageImpacts}"));
            Expect(witness.Points>0 && witness.Slide>4 && niva.DamageImpacts==0 && niva.DamageScore==0,"actual tangential contact");
            Place(forward*6,heading*Quaternion.Euler(0,180,0),Vector3.zero);
            foreach(var step in KeyTap(Key.None,8)) yield return step;
            Place(forward*((box.size.z+other.size.z)*.5f+.25f),heading*Quaternion.Euler(0,180,0),forward*14);
            foreach(var step in KeyTap(Key.None,10)) yield return step;
            Debug.Log(System.FormattableString.Invariant($"KV-BUMP peakNormal={witness.NormalImpulse:F2} headOn={niva.DamageImpacts} damage={niva.DamageScore:F5} after={driver.linearVelocity.magnitude:F3} other={target.linearVelocity.magnitude:F3}"));
            Expect(niva.DamageImpacts>0 && niva.DamageScore>0 && target.linearVelocity.magnitude>1,"normal impulse and transfer");
            Photo("impact");
            for(int i=0;i<260 && (i<30 || niva.Speed>.1f);i++) { Type(Key.Space); yield return null; }
            foreach(var step in KeyTap(Key.R,32)) yield return step;
            Expect(niva.DamageImpacts==0 && niva.DamageScore==0 && niva.EngineLoss==0,"repair clears collision state");
            Debug.Log("KV-BUMP PASS");
        }

        IEnumerable CheckDrivetrain(bool patrol)
        {
            foreach (var step in VisitStop(patrol ? 8 : 7)) yield return step;
            foreach (var step in KeyTap(Key.E,36)) yield return step;
            var car=pilot.ActiveCar;
            Expect(car && (car==guide.Niva)!=patrol && car.Contacts==4,"driver and four wheels");
            Expect(car.HasLowRange!=patrol && car.OpenAxles!=patrol,"vehicle drivetrain");
            Expect(car.HasCenterLock!=patrol && !car.CenterLocked,"transfer availability");
            string surfaces=$"{car.ContactSurface(0)},{car.ContactSurface(1)},{car.ContactSurface(2)},{car.ContactSurface(3)}";
            float outside=Vector3.Distance(view.transform.position,car.transform.position);
            foreach (var step in KeyTap(Key.C,20)) yield return step;
            float inside=Vector3.Distance(view.transform.position,car.transform.position);
            Photo(patrol?"patrol-inside":"niva-inside");
            foreach (var step in KeyTap(Key.C,34)) yield return step;
            Expect(inside<2 && outside>inside+.4f &&
                Vector3.Distance(view.transform.position,car.transform.position)>inside+.4f,"chase and cabin");
            var engine=pilot.transform.Find("05E Emitters/Engine");
            var audio=engine ? engine.GetComponent<AudioSource>() : null;
            bool rendered=!Application.isBatchMode;
            float idle=audio ? audio.pitch : 0, peak=idle, amplitude=0;
            double rpm=car.EngineRpm,steer=0;
            var samples=new float[512];
            for(int i=0;i<54;i++)
            {
                Type(Key.W,i<12 ? Key.D : Key.None);
                yield return null;
                steer=System.Math.Max(steer,System.Math.Abs(car.SteeringRadians));
                rpm=System.Math.Max(rpm,car.EngineRpm);
                if (!audio || !rendered) continue;
                peak=Mathf.Max(peak,audio.pitch);
                audio.GetOutputData(samples,0);
                foreach (float value in samples) amplitude=Mathf.Max(amplitude,Mathf.Abs(value));
            }
            float speed=car.Speed;
            Debug.Log(System.FormattableString.Invariant($"KV-DRIVE patrol={patrol} surface={surfaces} open={car.OpenAxles} steer={steer:F3} speed={speed:F3} exterior={outside:F2} cabin={inside:F2} rpm={rpm:F0} idle={idle:F3} peak={peak:F3} sample={amplitude:F6} rendered={rendered}"));
            Expect(steer>.02 && System.Math.Abs(car.SteeringRadians)<.01 && speed>.5f,"steer, return and drive");
            if(rendered) Expect(audio && audio.isPlaying && audio.clip && peak>idle+.01f && amplitude>0,"engine output");
            var start=car.transform.position;
            for(int i=0;i<180 && car.Speed>.12f;i++) { Type(Key.S); yield return null; }
            float stop=car.Speed, distance=Horizontal(car.transform.position-start);
            Expect(stop<.15f && car.Gear>0,"service brake before reverse");
            for(int i=0;i<55;i++) { Type(Key.W,Key.S); yield return null; }
            Expect(car.Gear>0 && car.Speed<.2f && car.BrakePressure>.99,"both pedals cancel");
            for(int i=0;i<48;i++) { Type(Key.Space,Key.S); yield return null; }
            Expect(car.Gear>0 && car.Speed<.2f,"parking brake cancels");
            for(int i=0;i<140 && (car.Gear>0 || car.Speed<.7f);i++) { Type(Key.S); yield return null; }
            Expect(car.Gear<0 && car.Speed>.5f,"deliberate reverse");
            float reverse=car.Speed;
            for(int i=0;i<240 && (i<25 || car.Speed>.09f);i++) { Type(Key.Space); yield return null; }
            foreach (var step in KeyTap(Key.E,30)) yield return step;
            Expect(!pilot.IsDriving && pilot.CanUseWeapon,"safe stop and exit");
            Debug.Log(System.FormattableString.Invariant($"KV-DRIVE PASS patrol={patrol} stop={stop:F3} brakeMetres={distance:F3} reverse={reverse:F3} exit=True"));
        }

        IEnumerable CheckRange()
        {
            foreach(var step in VisitStop(7)) yield return step;
            foreach(var step in KeyTap(Key.E,35)) yield return step;
            var car = guide.Niva;
            Expect(pilot.IsDriving && pilot.ActiveCar==car && car.HasLowRange && !car.LowRange,"Niva high");
            Expect(car.HasCenterLock && !car.CenterLocked,"free center on entry");
            Type(Key.N, Key.U);
            yield return null;
            foreach (var step in KeyTap(Key.None, 30)) yield return step;
            Expect(!car.CenterLocked && !car.LowRange, "simultaneous transfer commands rejected");
            foreach (var step in KeyTap(Key.U, 2)) yield return step;
            foreach (var step in KeyTap(Key.N, 3)) yield return step;
            Photo("niva-retry");
            foreach (var step in KeyTap(Key.None, 32)) yield return step;
            Expect(car.CenterLocked && !car.LowRange, "no queued range shift");
            foreach (var step in KeyTap(Key.Escape, 10)) yield return step;
            Expect(pilot.MenuPaused && Time.timeScale == 0, "pause in driver seat");
            foreach (var step in KeyTap(Key.U, 4)) yield return step;
            foreach (var step in KeyTap(Key.N, 4)) yield return step;
            foreach (var step in KeyTap(Key.Escape, 25)) yield return step;
            Expect(!pilot.MenuPaused && Time.timeScale == 1 && car.CenterLocked && !car.LowRange, "paused transfer input ignored");
            Debug.Log("KV-TRANSFER simultaneousRejected=True lateShift=False pausedIgnored=True");
            foreach(var step in KeyTap(Key.N,40)) yield return step;
            Expect(car.LowRange && car.CenterLocked,"Niva low selected without unlocking");
            Photo("niva-locked-low");
            for(int i=0;i<60;i++) { Type(Key.W); yield return null; }
            float speed = car.Speed;
            Expect(speed>1,"Niva drives in low");
            foreach(var step in KeyTap(Key.N,5)) yield return step;
            Expect(car.LowRange,"range locked in motion");
            foreach(var step in KeyTap(Key.U,5)) yield return step;
            Expect(car.CenterLocked && car.Speed>.15f,"moving center lock rejected");
            for(int i=0;i<240 && car.Speed>.09f;i++) { Type(Key.Space); yield return null; }
            Expect(car.Speed<.15f,"Niva stopped");
            foreach(var step in KeyTap(Key.N,40)) yield return step;
            Expect(!car.LowRange && car.CenterLocked,"Niva high restored");
            foreach(var step in KeyTap(Key.U,40)) yield return step;
            Expect(!car.CenterLocked && !car.LowRange,"unlock at rest");
            Photo("niva-unlocked");
            foreach (var key in new[] { Key.U, Key.N })
                foreach (var step in KeyTap(key, 40)) yield return step;
            Expect(car.CenterLocked && car.LowRange, "engaged before recovery");
            foreach (var step in KeyTap(Key.R, 45)) yield return step;
            Expect(pilot.IsDriving && car.Gear == 1 && !car.LowRange && !car.CenterLocked &&
                car.Speed < .15f && car.Contacts == 4, "recovery clears the transfer");
            Debug.Log("KV-CENTER lock=True low=True movingRejected=True unlocked=True recovered=True");
            Debug.Log($"KV-RANGE lowSpeed={speed:F2} movingLock=ok stopped={car.Speed:F2} restored=high");
        }

        // Leave the Niva parked in low with the centre locked across a change
        // of driver and a trip to school. Restart must discard both selections.
        IEnumerable CheckParkedTransfer()
        {
            var niva = guide.Niva;
            var patrol = guide.Patrol;
            foreach (var step in VisitStop(7)) yield return step;
            foreach (var key in new[] { Key.E, Key.N, Key.U })
                foreach (var step in KeyTap(key, 40)) yield return step;
            Expect(pilot.IsDriving && pilot.ActiveCar == niva && niva.LowRange && niva.CenterLocked, "dirty transfer");
            foreach (var step in KeyTap(Key.E, 35)) yield return step;
            Expect(!pilot.IsDriving && niva.LowRange && niva.CenterLocked, "park retains transfer");
            foreach (var step in VisitStop(8)) yield return step;
            foreach (var key in new[] { Key.E, Key.N, Key.U })
                foreach (var step in KeyTap(key, 32)) yield return step;
            Expect(pilot.IsDriving && pilot.ActiveCar == patrol && !patrol.LowRange && !patrol.CenterLocked &&
                niva.LowRange && niva.CenterLocked, "independent transfers");
            foreach (var step in KeyTap(Key.E, 35)) yield return step;
            foreach (var step in VisitStop(7)) yield return step;
            foreach (var step in KeyTap(Key.E, 35)) yield return step;
            Expect(pilot.IsDriving && pilot.ActiveCar == niva && niva.LowRange && niva.CenterLocked, "return to Niva");
            foreach (var step in KeyTap(Key.E, 35)) yield return step;
            foreach (var step in KeyTap(Key.F11, 35)) yield return step;
            Expect(guide.AtGate && !pilot.IsDriving && niva.LowRange && niva.CenterLocked, "school with parked Niva");
            Debug.Log("KV-TRANSFER parked=True patrolIndependent=True reentry=True gate=True");
        }

        IEnumerable CheckForward(Vector3[] route, int park)
        {
            Photo("gates");
            foreach (var key in new[]{Key.M,Key.Digit7,Key.Space})
                foreach(var step in KeyTap(key,10)) yield return step;
            Expect(guide.Destination==6,"navigation to Niva");
            for (int i=route.Length-3;i>park;i--)
                foreach (var step in WalkTo(route[i])) yield return step;
            var car=guide.Niva;
            var tr=car.transform;
            foreach (var step in WalkTo(tr.TransformPoint(-1.82f,0,0),.23f)) yield return step;
            Expect(guide.Destination<0,"goal cleared");
            Photo("door");
            Debug.Log($"KV-ONE WALKED frame={testFrame} metres={metres:F2} delta={maxDelta:F2}");
            foreach(var step in KeyTap(Key.E,24)) yield return step;
            Expect(pilot.ActiveCar==car && pilot.IsDriving,"Niva entry");
            foreach(var step in KeyTap(Key.C,25)) yield return step;
            Photo("cabin");
            foreach(var step in KeyTap(Key.C,25)) yield return step;
            Debug.Log($"KV-ONE DRIVE frame={testFrame} cabin=checked");
            long stationStart = stand.Pose.Tick;
            float departure=metres;
            foreach(var step in WheelTo(route,park-1,1,false)) yield return step;
            Expect(city.CellAt(tr.position)=="Q02" && metres-departure>245 && noWheels<16,"Q02 support");
            Photo("park");
            long stationPark = stand.Pose.Tick;
            Expect(stationStart >= 120 && stationStart == stationPark && stand.Pose.Standing,
                "undisturbed distant school fixture should rest during the drive");
            Debug.Log($"KV-DRIVE STATION start={stationStart} parked={stationPark} health={stand.Life} standing={stand.Pose.Standing}");
            Debug.Log($"KV-ONE FORWARD frame={testFrame} distance={metres-departure:F2} p={tr.position:F2} wheels={car.Contacts}");
            foreach(var step in KeyTap(Key.E,35)) yield return step;
            Expect(!pilot.IsDriving && pilot.CanUseWeapon && Horizontal(pilot.PlayerPosition-tr.position)<4,"Niva exit");
            Expect(squad.Count==0,"patrol returned on dismount");
            var parked=tr.position;
            Debug.Log($"KV-ONE EXIT frame={testFrame} metres={metres:F2} officers={squad.Count}");
            foreach(var step in KeyTap(Key.F2,30)) yield return step;
            Expect(stand.NearStand && Horizontal(parked-tr.position)<.2f,"parked car moved");
            Expect(stand.Pose.Tick > stationPark, "school fixture awake on return");
            Debug.Log($"KV-DRIVE WAKE tick={stand.Pose.Tick}");
            foreach(var step in KeyTap(Key.F11,30)) yield return step;
            Expect(guide.AtGate && stand.Visible && Horizontal(parked-tr.position)<.2f,"back to gate");
            foreach(var key in new[]{Key.M,Key.Digit7,Key.Enter,Key.E})
                foreach (var step in KeyTap(key,20)) yield return step;
            Expect(pilot.ActiveCar==car && pilot.IsDriving && city.CellAt(tr.position)=="Q02","find parked car");
            float progress=metres;
            foreach(var step in WheelTo(route,2,park,true,parkOnReturn:true)) yield return step;
            Expect(city.CellAt(tr.position)=="Q01" && metres-progress>238 && car.Contacts==4,"return to Q01");
            Debug.Log($"KV-ONE RETURN frame={testFrame} reverse={metres-progress:F2} p={tr.position:F2} wheels={car.Contacts}");
        }

        IEnumerable CheckCarry()
        {
            foreach (var step in KeyTap(Key.Digit4,32)) yield return step;
            Expect(session.Magazine==12 && session.ActiveShafts==0,"empty district");
            // Shoot down into the street, outside the pickup radius.
            Type(dy:Mathf.DeltaAngle(26,view.transform.eulerAngles.x));
            yield return null;
            for (int i=0;i<90;i++) { Type(fire:true); yield return null; }
            for (int i=0;i<60;i++) { Type(); yield return null; }
            Expect(session.Magazine==11 && session.ActiveShafts==1 && session.HitLandedCount==1,"one shaft left in district");
            var inventory=session.CaptureMissionWeapons();
            foreach (var key in new[]{Key.F2,Key.F4,Key.F4,Key.F11})
            {
                foreach (var step in KeyTap(key,20)) yield return step;
                Expect(session.Magazine==11 && inventory.Equals(session.CaptureMissionWeapons()) &&
                    session.ActiveShafts==1 && session.HitLandedCount==1,"carry through "+key);
                Debug.Log($"KV-ONE CARRY key={key} area={guide.Area} ammo={session.Magazine} active={session.ActiveShafts} engine={stand.Engine} hp={health.Hp}");
            }
            Expect(guide.AtGate && stand.Visible && stand.Engine=="ARSA","return");
        }

        IEnumerable CheckArsenal()
        {
            foreach (var step in KeyTap(Key.F2,20)) yield return step;
            string source=null;
            bool mannequin=false;
            int impacts=0;
            void ObserveContact(BulletHitInfo hit)
            {
                if (hit.Source!="pistol" && hit.Source!="rifle" && hit.Source!="knife") return;
                source=hit.Source;
                mannequin=!stand.Owns(hit.Collider);
                impacts++;
            }
            session.HitLanded+=ObserveContact;
            try
            {
                for(int index=0;index<3;index++)
                {
                    string engine=index==2 ? "Open Delirium++" : "ARSA";
                    if (index>0) foreach (var step in KeyTap(Key.F4,8)) yield return step;
                    stand=FindFirstObjectByType<KvartalGame>().Focus;
                    Expect(stand.Engine==engine && stand.NearStand,"engine");
                    foreach (var item in new[]{(Key.Digit1,"M1911"),(Key.Digit2,"AKX200"),(Key.Digit3,"Knife")})
                    {
                        foreach (var key in new[]{Key.F2,Key.F9,item.Item1})
                            foreach (var step in KeyTap(key,24)) yield return step;
                        if (item.Item1==Key.Digit3)
                        {
                            foreach (var step in WalkTo(stand.Lane+Vector3.forward*1.18f,.07f)) yield return step;
                            Type(dx:Mathf.DeltaAngle(view.transform.eulerAngles.y,180),dy:Mathf.DeltaAngle(14,view.transform.eulerAngles.x));
                            yield return null;
                            for(int i=0;i<6;i++){Type();yield return null;}
                        }
                        source=null;
                        mannequin=false;
                        impacts=0;
                        int score=guide.StandHits;
                        int ammo=session.Magazine;
                        Expect(session.Selected.ToString()==item.Item2,"weapon selection");

                        int native=stand.Hits;
                        Type(fire:true);
                        yield return null;
                        for (int i=0;i<35;i++) { Type(); yield return null; }

                        int external=stand.Hits-native;
                        Debug.Log($"KV-ONE WEAPON engine={engine} slot={session.Selected} source={source} score={guide.StandHits} ammo={ammo}->{session.Magazine} impacts={impacts} native={external} aim={view.transform.eulerAngles:F2} at={pilot.PlayerPosition:F2}");
                        // Both firearm slots share the existing player bullet source "rifle".
                        bool correct=item.Item1==Key.Digit3 ? source=="knife" : source=="rifle" && session.Magazine==ammo-1;
                        if(item.Item1==Key.Digit1) Photo("hit-"+index);
                        Expect(correct && impacts==1 && score+1==guide.StandHits &&
                            !mannequin && external==1,
                            "weapon "+item.Item2+" engine "+engine);
                    }
                }
            }
            finally { session.HitLanded-=ObserveContact; }
        }
    }
}
#endif
