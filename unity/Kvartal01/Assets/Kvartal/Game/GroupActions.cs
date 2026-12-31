#if KVARTAL_ONE_MAP
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoPistol;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game
{
    public sealed partial class KvartalGame
    {
        SchoolFixtures groupGrip;
        int gripFrame=-10;

        internal bool AtGroup => Station<3 && InGroup && !Range.Pilot.IsDriving;
        internal bool GroupResetKey(Keyboard k) => AtGroup && Range.Pilot.CanUseWeapon &&
            k.f9Key.wasPressedThisFrame;

        internal bool HoldingGroup(SchoolFixtures actor) =>
            groupGrip==actor && Time.frameCount-gripFrame<=1 && Station<3 && InGroup &&
            ReplayWindow.Focused && !Range.Pilot.IsDriving && !Range.Pilot.MenuPaused &&
            Keyboard.current?.hKey.isPressed==true;

        float nextGroupRead;
        string groupCaption;
        internal string GroupSummary()
        {
            if (Time.unscaledTime<nextGroupRead && groupCaption!=null) return groupCaption;
            nextGroupRead=Time.unscaledTime+.16f;
            int a=0,b=0,na=0,nb=0;
            for(int i=0;i<GroupCount;i++)
            {
                var actor=GroupAt(i);
                if (actor.GroupArsa) { na++; if (actor.GroupStanding) a++; }
                else { nb++; if (actor.GroupStanding) b++; }
            }
            var view=Range.View.transform;
            string selected="P  Толчок    H  Захват    F9  Сброс    Esc  Настройки";
            if (GroupCount>0 && ((IBulletWorld)GroupAt(0)).Raycast(UnityAxes.ToCore(view.position),
                UnityAxes.ToCore(view.position+view.forward*30),true,out var hit) &&
                hit.Collider is ISchoolContact contact)
            {
                var target=SchoolFixtures.HitOwner(contact);
                if (target && target.GroupMember) selected=target.GroupLabel;
            }
            return groupCaption=$"На ногах    ARSA  {a}/{na}      Open Delirium++  {b}/{nb}\n{selected}";
        }

        internal void ReleaseGroup()
        {
            var prior=groupGrip;
            groupGrip=null;
            if (prior) prior.ReleaseHand();
        }

        void GroupInput(Keyboard k)
        {
            if (Station>=3 || !InGroup || !Range.Pilot.CanUseWeapon || Range.Pilot.IsDriving ||
                k.mKey.wasPressedThisFrame || k.f11Key.wasPressedThisFrame ||
                k.f2Key.wasPressedThisFrame || k.kKey.wasPressedThisFrame || MoveToGroup)
            {
                ReleaseGroup();
                return;
            }
            if (GroupResetKey(k))
            {
                bool arsa=k.shiftKey.isPressed,open=k.ctrlKey.isPressed;
                if (arsa && open) return;
                if (!arsa && !open) { BuildGroup(); return; }
                int restored=0;
                for (int i=0;i<GroupCount;i++)
                    if (GroupAt(i).RestoreFallen(arsa)) restored++;
                Debug.Log($"KV-ARENA RESTORE engine={(arsa?"arsa":"open")} count={restored}");
                return;
            }

            bool push=k.pKey.wasPressedThisFrame;
            if (!k.hKey.isPressed || push) ReleaseGroup();
            if (groupGrip)
            {
                if (!groupGrip.Dragging) { ReleaseGroup(); return; }
                gripFrame=Time.frameCount;
                return;
            }
            if (!push && !k.hKey.wasPressedThisFrame) return;
            // Query the same occlusion and attached-part path used by school shots.
            // A nearer ineligible actor blocks the ray, even if another actor is eligible.
            var view=Range.View.transform;
            float reach=push ? 6f : 99.999f;
            if (Physics.Raycast(view.position,view.forward,out var stop,reach,
                NivaPilotCar.RoadMask,QueryTriggerInteraction.Ignore)) reach=stop.distance;
            if (reach<=.001f) return;
            var from=UnityAxes.ToCore(view.position);
            var to=UnityAxes.ToCore(view.position+view.forward*reach);
            if (!((IBulletWorld)GroupAt(0)).Raycast(from,to,true,out var hit) ||
                !(hit.Collider is ISchoolContact contact)) return;
            var target=SchoolFixtures.HitOwner(contact);
            if (!target || !target.GroupMember || target.Pinned) return;
            if (target.HandContact(hit,view.position,view.position+view.forward*reach,push))
            {
                groupGrip=target;
                gripFrame=Time.frameCount;
            }
        }
    }

    public sealed partial class SchoolFixtures
    {
        internal static SchoolFixtures HitOwner(ISchoolContact contact) => (contact as NativeHit)?.Owner;

        internal bool GroupStanding => native!=null && !Down && Part(AimPart(false,false)).position.y-lane.y>1;
        internal bool GroupArsa => Arsa;
        internal string GroupLabel
        {
            get
            {
                int start=Civilian ? (Arsa ? owner.Arena.arsaArmored : owner.Arena.openArmored) : 0;
                return (Arsa ? "ARSA" : "Open")+(Civilian ? " · гражданский " : " · броня ")+
                    (arenaNumber-start+1)+(Alive ? $" · {Life:F0} HP" : " · выбыл");
            }
        }

        internal bool RestoreFallen(bool requestedArsa)
        {
            bool broken=native==null || native.State!=DemoSession.Phase.Running;
            if (!ArenaResponse.ResetRequired(requestedArsa,Arsa,broken,!broken && Body.Down,
                broken ? 0 : Part(0).position.y-lane.y,Held,dragging)) return false;
            try { ResetLane(); return true; }
            catch (System.Exception e) { Fault(e); return false; }
        }

        internal void ReleaseHand()
        {
            if (!dragging) return;
            dragging=false;
            if (backend==null) return;
            try { Require(backend.EndGrab()); }
            catch (System.Exception e) { Fault(e); }
        }

        internal bool HandContact(RayHit hit,Vector3 start,Vector3 end,bool push)
        {
            if (native==null || Held || dragging || !injury.Adult || !Visible ||
                !(hit.Collider is NativeHit target) || target.Owner!=this) return false;
            try
            {
                var a=Local(start);
                var b=Local(end);
                var probe=ProbeAttached(ref a,b);
                if (!probe.Ok || !probe.Event.HasValue || probe.Event.Value.PartId!=hit.ShapeIndex ||
                    PartDetached(hit.ShapeIndex)) return false;
                if (push)
                {
                    float strength=Arsa ? owner.Arena.handPushArsa : owner.Arena.handPushOpen;
                    if (strength<=0) return false;
                    var reply=native.Contact(new ContactCommand(native.Epoch,native.Tick,++command,a,b,strength));
                    Require(reply);
                    if (reply.Event.Value.PartId!=hit.ShapeIndex) throw new System.InvalidOperationException("Shove changed part");
                    sleeping=false;
                    Impact(hit.ShapeIndex,0,(end-start).normalized,strength);
                    // A room push has no gunfire brace. Keep the school fall/injury observer.
                    bracing=native.Tick;
                    Debug.Log($"KV-ARENA PUSH slot={Slot} id={hit.ShapeIndex} push={strength:F2}");
                    return false;
                }
                var grab=backend.BeginGrab(a,b);
                if (!grab.Ok) return false;
                if (!grab.Event.HasValue || grab.Event.Value.PartId!=hit.ShapeIndex)
                {
                    Require(backend.EndGrab());
                    return false;
                }
                distance=Vector3.Distance(start,Scene(grab.Event.Value.Point.Value));
                dragging=true;
                sleeping=false;
                Debug.Log($"KV-ARENA GRAB slot={Slot} id={hit.ShapeIndex}");
                return true;
            }
            catch (System.Exception e) { Fault(e); return false; }
        }
    }
}
#endif
