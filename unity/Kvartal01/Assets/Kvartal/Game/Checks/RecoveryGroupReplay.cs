#if KVARTAL_ONE_MAP
using System.Collections;
using System.Linq;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        IEnumerable RecoveryGroup(KvartalGame game)
        {
            SchoolFixtures[] Roster()
            {
                Expect(game.GroupCount==33 && SchoolArenaProfile.Count(game.Arena)==33,
                    $"recovery profile expected 33, got {game.GroupCount}");
                var members=Enumerable.Range(0,game.GroupCount).Select(game.GroupAt).ToArray();
                Expect(members.All(m=>m && m.GroupMember && m.Visible && m.Fitted && m.Alive &&
                    m.Life>99 && m.Hits==0 && !m.Pinned && !m.Dragging),"recovery group not fresh");
                Expect(members.Count(m=>m.GroupArsa && m.Civilian)==6 &&
                    members.Count(m=>m.GroupArsa && !m.Civilian)==10 &&
                    members.Count(m=>!m.GroupArsa && m.Civilian)==9 &&
                    members.Count(m=>!m.GroupArsa && !m.Civilian)==8,"recovery roster 6/10/9/8");
                return members;
            }

            foreach(var step in KeyTap(Key.K,40)) yield return step;
            Expect(game.AtGroup && pilot.CanUseWeapon,"K group visit");
            var group=Roster();
            var target=group[0];
            Debug.Log($"KV-RECOVERY K count={group.Length} source={game.PhysicsProfile.Origin} slot={target.Slot}");
            foreach(var step in WalkTo(target.Lane+Vector3.forward*3.5f)) yield return step;

            // Same mouse correction as AimRound, without firing.
            IEnumerable AimHand()
            {
                var eye=view.transform;
                for(int i=0;i<14;i++)
                {
                    var point=target.Part(target.AimPart(false,true)).position;
                    var q=Quaternion.LookRotation(point-eye.position).eulerAngles;
                    var current=eye.eulerAngles;
                    Type(dx:Mathf.Clamp(Mathf.DeltaAngle(current.y,q.y),-12,12),
                         dy:Mathf.Clamp(Mathf.DeltaAngle(q.x,current.x),-12,12));
                    yield return null;
                }
                Expect(game.AtGroup && ((IBulletWorld)target).Raycast(UnityAxes.ToCore(eye.position),
                    UnityAxes.ToCore(eye.position+eye.forward*6f),true,out var hit) &&
                    target.Owns(hit.Collider),$"hand aim missed slot={target.Slot}");
            }

            foreach(var step in AimHand()) yield return step;
            for(int i=0;i<8;i++)
            {
                Type(Key.H);
                yield return null;
                Expect(target.Dragging && game.HoldingGroup(target) && game.NativeActors.Count(m=>m.Dragging)==1,
                    $"H wrong grip slot={target.Slot} frame={i}");
            }
            foreach(var step in KeyTap(Key.None,8)) yield return step;
            Expect(!game.HoldingGroup(target) && !game.NativeActors.Any(m=>m.Dragging),"H stale grip");
            Debug.Log($"KV-RECOVERY H slot={target.Slot} held=8 released=True");

            foreach(var step in AimHand()) yield return step;
            int pushes=0, aimed=0;
            void ObservePush(string message,string trace,LogType kind)
            {
                if(!message.StartsWith("KV-ARENA PUSH ")) return;
                pushes++;
                if(message.StartsWith($"KV-ARENA PUSH slot={target.Slot} ")) aimed++;
            }
            var chest=target.Part(target.AimPart(false,true));
            var start=chest.position;
            Application.logMessageReceived+=ObservePush;
            try
            {
                foreach(var step in KeyTap(Key.P,22)) yield return step;
            }
            finally { Application.logMessageReceived-=ObservePush; }
            Debug.Log($"KV-RECOVERY P slot={target.Slot} pushes={pushes} aimed={aimed} motion={Vector3.Distance(start,chest.position):F4}");
            Expect(pushes==1 && aimed==1 && group.All(m=>m.Hits==0 && !m.Dragging),"P single aimed push");

            foreach(var step in KeyTap(Key.F9,35)) yield return step;
            var fresh=Roster();
            Expect(game.AtGroup && fresh.Where((m,i)=>ReferenceEquals(m,group[i])).Count()==0,"F9 stale members");
            Debug.Log($"KV-RECOVERY F9 rebuilt={fresh.Length}");

            // Arrange downed witnesses through school hit dispatch. Only the keyboard may restore them.
            void Prepare(SchoolFixtures actor)
            {
                if(!actor.Alive) return;
                var head=actor.Part(actor.AimPart(false,false)).position;
                var delta=Vector3.forward*.45f;
                bool found=((IBulletWorld)actor).Raycast(UnityAxes.ToCore(head+delta),
                    UnityAxes.ToCore(head-delta),true,out var hit);
                Expect(found && actor.Owns(hit.Collider) && hit.ShapeIndex==actor.AimPart(false,false),
                    $"reset setup ray slot={actor.Slot}");
                game.Range.Simulation.Impact(hit,UnityAxes.ToCore(Vector3.back*330),25,"rifle");
                Expect(actor.Hits==1 && !actor.Alive,$"reset setup slot={actor.Slot} hp={actor.Life:F1}");
            }

            var arsa=fresh.First(m=>m.GroupArsa && m.Civilian);
            var open=fresh.First(m=>!m.GroupArsa && m.Civilian);
            foreach(var modifier in new[]{Key.LeftShift,Key.LeftCtrl})
            {
                bool inspect=captureProfile!=null && modifier==Key.LeftShift;
                if (inspect)
                {
                    var above=arsa.Part(arsa.AimPart(false,false)).position+Vector3.up*2;
                    bool found=((IBulletWorld)arsa).Raycast(UnityAxes.ToCore(above),
                        UnityAxes.ToCore(above+Vector3.forward*.5f),true,out var miss);
                    Expect(!found || !game.NativeActors.Any(a=>a && a.Owns(miss.Collider)),"unexpected actor above group");
                    Expect(!game.HitVolumes.instances.Any(o=>o && o.activeInHierarchy),"volume before hits");
                    Photo("blood-before");
                    Type();
                    yield return null;
                }
                Prepare(arsa);
                Prepare(open);
                if (inspect)
                {
                    var volumes=game.HitVolumes.instances.Where(o=>o && o.activeInHierarchy).ToArray();
                    bool enabled=!game.Arena.hideHitBlood;
                    bool pack=enabled && !game.Arena.ownBlood && game.HitVolumes.Available;
                    var drops=FindObjectsByType<LineRenderer>(FindObjectsSortMode.None)
                        .Where(r=>r.enabled && r.name=="Blood Spray" && r.widthMultiplier>0).ToArray();
                    Expect(volumes.Length==(pack ? 2 : 0) && (drops.Length>0)==(enabled && !pack),"blood style");
                    foreach (var volume in volumes)
                    {
                        var mesh=volume.GetComponentInChildren<MeshRenderer>();
                        Expect(mesh && mesh.enabled && mesh.sharedMaterial.shader.isSupported &&
                            mesh.sharedMaterial.shader.name=="KriptoFX/BFX/BFX_Blood" &&
                            (view.cullingMask & (1<<mesh.gameObject.layer))!=0,"blood shader or camera");
                    }
                    Type();
                    yield return null;
                    int visible=volumes.Count(o=>o.GetComponentInChildren<MeshRenderer>().isVisible)+drops.Count(d=>d.isVisible);
                    Debug.Log($"KV-BLOOD enabled={enabled} own={game.Arena.ownBlood} available={game.HitVolumes.Available} volumes={volumes.Length} drops={drops.Length} visible={visible}");
                    Photo("blood-hit");
                    Type();
                    yield return null;
                }
                var selected=modifier==Key.LeftShift ? arsa : open;
                var other=modifier==Key.LeftShift ? open : arsa;
                var anchors=fresh.Select(m=>m.Part(0)).ToArray();
                float otherLife=other.Life;
                Type(Key.F9,modifier);
                yield return null;
                foreach(var step in KeyTap(Key.None,8)) yield return step;
                Expect(game.AtGroup && game.GroupCount==fresh.Length,$"{modifier}+F9 roster");
                for(int i=0;i<fresh.Length;i++)
                {
                    var actor=game.GroupAt(i);
                    Expect(ReferenceEquals(actor,fresh[i]) &&
                        (!ReferenceEquals(anchors[i],actor.Part(0))==(actor==selected)),
                        $"{modifier}+F9 unexpected change or missed reset slot={actor.Slot}");
                }
                Expect(selected.Alive && selected.Life>99 && selected.Hits==0 && selected.Fitted &&
                    !other.Alive && other.Life==otherLife && other.Hits==1,$"{modifier}+F9 isolation");
                Debug.Log($"KV-RECOVERY {modifier}+F9 restored={selected.Engine} slot={selected.Slot} preserved={other.Engine} hp={other.Life:F1} unchanged={fresh.Length-1}");
            }
            foreach(var step in KeyTap(Key.F9,35)) yield return step;
            Roster();
            if (captureProfile!=null)
                Expect(!game.HitVolumes.instances.Any(o=>o && o.activeInHierarchy),"blood after group reset");
            Debug.Log("KV-RECOVERY GROUP PASS count=33 K H P F9 Shift+F9 Ctrl+F9");
        }
    }
}
#endif
