#if KVARTAL_ONE_MAP
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        // Keep the nearest school contact. Never shift a shot past a wall, a missing
        // limb or another actor to find the visual part on a different ray.
        HitKind Surface(int id,VisualSlot slot,bool knife,Vec3 a,Vec3 b,Vector3 nativePoint,float skinRange,
            out bool armor,out Vec3? plate,out SkinHit? visual)
        {
            plate=null;
            var part=Category(slot);
            var start=Scene(a);
            var ray=Scene(b)-start;
            float length=ray.magnitude;
            var direction=ray.normalized;
            bool seen=fitted!=null && length>.0001f;
            SkinHit skin=default;
            seen=seen && fitted.TrySkin(start,direction,Mathf.Min(length,skinRange),out skin) &&
                !PartDetached(skin.Part) && (skin.Point-nativePoint).sqrMagnitude<=.16f &&
                (skin.Part==id || NativePoseMap.TrySlot(Source,skin.Part,out var other) && Category(other)==part);
            visual = seen ? skin : (SkinHit?)null;
            if (!seen)
            {
                // No second ray outside the visible segment, including across cover.
                var fallback=Civilian ? part : part==HitKind.Head ? HitKind.Helmet :
                    part==HitKind.Torso ? (slot==VisualSlot.Chest ? HitKind.Plate : HitKind.Vest) : part;
                armor=fallback is HitKind.Plate or HitKind.Helmet or HitKind.Vest;
                return knife ? HitKind.Knife : fallback;
            }
            armor=!Civilian && skin.Zone!=HitZone.Open;
            if (knife) return HitKind.Knife;
            if (!armor) return part;
            if (part==HitKind.Head) return HitKind.Helmet;
            if (id==PlatePart && skin.Distance>.004f && skin.Distance<=Vector3.Distance(nativePoint,start)+.001f &&
                (skin.Point-Part(id).position).sqrMagnitude<=.36f*.36f)
            {
                // Project onto the native segment, avoiding city-coordinate round-off.
                var local=new Vector3(a.X,a.Y,a.Z);
                var delta=new Vector3(b.X,b.Y,b.Z)-local;
                float depth=Vector3.Dot((skin.Point-lane)-local,delta.normalized);
                if (depth>=.004f && depth<=delta.magnitude)
                {
                    var p=local+delta.normalized*depth;
                    var probe=backend.Probe(a,Native(p-delta.normalized*.004f));
                    if (probe.Status==Status.Miss || probe.Ok && probe.Event?.PartId==id)
                        plate=Native(p);
                }
            }
            return skin.Zone==HitZone.Plate ? HitKind.Plate : HitKind.Vest;
        }

        // The Unity panel stops bullets, but the actor lives in a separate flat world.
        // Use its existing native box input for an unpinned gun or knife response.
        CarBox[] shotPanel;
        void SetShotPanel(bool active)
        {
            if (!active || GroupMember || RoadUnit || !wall || !wall.activeSelf || Held || dragging || vehicle!=null)
            {
                shotPanel=null;
                return;
            }
            var panel=wall.transform;
            // The backstop is axis-aligned. ARSA re-places a finite heavy box each tick.
            shotPanel ??= new[] { new CarBox(Local(panel.position),new Rotation(0,0,0,1),
                Native(panel.localScale*.5f),default,1000f) };
        }

        void ApplyArenaResponse(bool car)
        {
            if (Held || dragging || !Alive || UnableToStand || car || CarHand>=0 ||
                (vehicle!=null && CarCooldown>0))
            {
                response.Cancel();
                return;
            }
            bool free=response.Hand>=0 && UsableHand(response.Hand) && !PartDetached(response.Target);
            bool feet=injury.CanWalk && !PartDetached(Arsa ? 13 : 3) && !PartDetached(Arsa ? 16 : 6) &&
                !PartDetached(PlatePart);
            Require(native.Snapshot(out var frame));
            response.Step(frame,Body,Native(Forward),free,feet);
        }
    }

    internal static class ArenaStrike
    {
        // Open ends a rise on contact. Its reply can point to the new center
        // of the same part instead of the surface of its temporary sphere.
        internal static bool MovedToCenter(DemoSession session,int id,Vec3 returned)
        {
            var reply=session.Snapshot(out var frame);
            if (!reply.Ok || frame.BackendId!="open" || !returned.IsFinite) return false;
            foreach (var part in frame.Parts)
            {
                if (part.PartId!=id) continue;
                var p=part.Position;
                return p.X==returned.X && p.Y==returned.Y && p.Z==returned.Z;
            }
            return false;
        }

        // The backend consumes the same monotonically increasing sequence as Contact.
        // ARSA maps Contact to shove, Strike to punch, and a visible plate to a broad hit.
        internal static Reply Apply(IRoomBackend backend,ContactCommand command,int id,Vec3? plate) =>
            backend is ArsaBackend arsa ? arsa.Strike(command,id,plate)
                : ((OpenBackend)backend).Strike(command,id,plate);
    }
}
#endif
