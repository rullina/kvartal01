#if KVARTAL_SCHOOL
using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoPistol;
using UnityEngine;
using CorePoint = Kvartal.Contracts.Vec3;
using NativePoint = Kvartal.DemoCompare.Contracts.Vec3;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures : IActorBulletWorld
    {
        IRoomBackend backend;
        PoseSource Source => mode == 1 ? PoseSource.Arsa : PoseSource.Open;
        internal int Hits { get; private set; }
        internal int LastId { get; private set; }
        internal bool Held { get; private set; }
        internal Vector3 Lane => lane;
        internal Vector3 Entry { get; private set; }
#if KVARTAL_ONE_MAP
        internal Vector3 Tracked => ContactAnchor(LastId).TransformPoint(localEntry);
#else
        internal Vector3 Tracked => Part(LastId).TransformPoint(localEntry);
#endif
        Vector3 localEntry;

        internal Transform Part(int id) => display.TryAnchor(Source, id, out var part)
            ? part : throw new InvalidOperationException("Missing native pose " + id);

        internal int AimPart(bool shin, bool chest) => mode == 1
            ? (shin ? 12 : chest ? 2 : 4) : (shin ? 2 : chest ? 10 : 12);

        internal Transform FreePart(int intended)
        {
            int chest = AimPart(false, true);
            int rightShin = mode == 1 ? 15 : 5;
            return Part(intended == chest ? rightShin : chest);
        }

        NativePoint Local(Vector3 p)
        {
            p -= lane;
            return new NativePoint(p.x, p.y, p.z);
        }

        Vector3 Scene(NativePoint p) => lane + new Vector3(p.X, p.Y, p.Z);

        bool IBulletWorld.TryGetPlayerPosition(out CorePoint p) =>
            range.Session.Scenery.TryGetPlayerPosition(out p);

        // No PhysX hitboxes on the native mannequin. Compare its bounded probe to
        // the first scenery hit before applying any impulse. Pickup uses the same occlusion.
        bool IBulletWorld.Raycast(CorePoint from, CorePoint to, bool excludePlayer, out RayHit hit) =>
            RaycastExcept(null,from,to,excludePlayer,out hit);

        public bool RaycastExcept(object shooter, CorePoint from, CorePoint to, bool excludePlayer, out RayHit hit)
        {
            bool scenery = range.Session.Scenery.Raycast(from, to, excludePlayer, out hit);
#if KVARTAL_ONE_MAP
            if (world)
            {
                foreach (var actor in owner.NativeActors)
                    if (actor && !ReferenceEquals(actor,shooter) && actor.Visible && actor.backend!=null)
                        scenery=actor.ProbeContact(from,to,scenery,ref hit);
                return scenery;
            }
#endif
            return ProbeContact(from,to,scenery,ref hit);
        }

        bool ProbeContact(CorePoint from, CorePoint to, bool scenery, ref RayHit hit)
        {
            var start = UnityAxes.ToUnity(from);
            var end = UnityAxes.ToUnity(to);
            if ((start - end).sqrMagnitude < 1e-10f) return scenery;
            // The native world contains only the mannequin. Reject distant city segments before marshalling.
            if (world && !new Bounds(Part(0).position, Vector3.one * 40f).Intersects(
                new Bounds((start + end) * .5f, new Vector3(Mathf.Abs(start.x - end.x), Mathf.Abs(start.y - end.y), Mathf.Abs(start.z - end.z)))))
                return scenery;
            var a = Local(start);
            var b = Local(end);
#if KVARTAL_ONE_MAP
            var probe = ProbeAttached(ref a, b);
#else
            var probe = backend.Probe(a, b);
#endif
            if (probe.Status == Status.Miss) return scenery;
            Require(probe);
            var contact = probe.Event.Value;
            var position = UnityAxes.ToCore(Scene(contact.Point.Value));
            if (scenery && from.DistanceTo(hit.Position) <= from.DistanceTo(position)) return true;
            float skinRange=scenery ? (float)from.DistanceTo(hit.Position) : (end-start).magnitude;
            var part = new NativeHit(this, a, b, contact.PartId, position,skinRange);
            hit = new RayHit(position, (from - to).Normalized(), part, contact.PartId);
            return true;
        }

        sealed partial class NativeHit : ISchoolContact, IBulletTarget
        {
            readonly SchoolFixtures lane;
            readonly NativePoint from, to;
            readonly int id;
            readonly float skinRange;
            public SchoolFixtures Owner => lane;
            // A shaft belongs to the actor that was hit, even when a reset has
            // already destroyed that actor or the station has spawned its successor.
            public Transform Root { get; }
#if KVARTAL_ONE_MAP
            public Transform Anchor => lane.ContactAnchor(id);
#else
            public Transform Anchor => lane.Part(id);
#endif
            public IBulletTarget Target => this;
            public string SurfaceMeta => null;
            public bool IsVehicle => false;

            public NativeHit(SchoolFixtures owner, NativePoint a, NativePoint b, int part, CorePoint position,float skinRange)
            {
                lane = owner;
                session = owner.native;
                epoch = session.Epoch;
                tick = session.Tick;
                probed = position;
                this.skinRange=skinRange;
                Root = owner.dots.transform;
                from = a;
                to = b;
                id = part;
            }

            public bool BulletHit(BulletHitInfo info)
            {
                if (!Current) return false;
                bool shaft = info.Source is "arrow" or "bolt";
                if (shaft && !BeginShaft(info.Position)) return false;
                // A single local strike approximates the total fall impulse. The
                // Unity rig distributes 32 + 13 over the trunk plus the segment impulse.
                NativePoseMap.TrySlot(lane.Source, id, out var slot);
                bool shin = slot == VisualSlot.LeftShin || slot == VisualSlot.RightShin;
                float impulse = shin && info.Damage < 45 ? 7.6f :
                    45f + (shin ? 7.6f : slot == VisualSlot.Head ? 9.5f : 12f);
                // The stand uses a bounded impulse per class. The firearm/knife path does not create pins.
                if (!shaft)
                    impulse = info.Source == "knife" ? 8f : Mathf.Clamp((float)info.Damage * .5f, 7f, 32f);
#if KVARTAL_ONE_MAP
                var direction=UnityAxes.ToUnity(info.Velocity).normalized;
                NativePoint? platePoint=null;
                SkinHit? visual=null;
                bool armor=false;
                var kind=HitKind.Torso;
                if (lane.world && shaft)
                {
                    kind=lane.Classify(slot,false,UnityAxes.ToUnity(info.Position),direction);
                    armor=kind is HitKind.Plate or HitKind.Helmet or HitKind.Vest;
                }
                else if (lane.world)
                    kind=lane.Surface(id,slot,info.Source=="knife",from,to,UnityAxes.ToUnity(info.Position),skinRange,
                        out armor,out platePoint,out visual);
                if (lane.world && !shaft)
                {
                    impulse=lane.owner.Arena.Push(kind);
                    if (kind!=HitKind.Knife && (lane.Arsa || kind==HitKind.Leg)) impulse*=.48f;
                }
#endif
                var sim = lane.native;
                Reply r;
                var expected=UnityAxes.ToUnity(info.Position);
                if (impulse<=0f) r=lane.backend.Probe(from,to);
                else
                {
                    var command=new ContactCommand(sim.Epoch,sim.Tick,++lane.command,from,to,impulse);
#if KVARTAL_ONE_MAP
                    if (lane.world && !shaft)
                    {
                        if (platePoint.HasValue) expected=lane.Scene(platePoint.Value);
                        r=ArenaStrike.Apply(lane.backend,command,id,platePoint);
                    }
                    else
#endif
                        r=sim.Contact(command);
                }
                Require(r);
                var e = r.Event.Value;
                var entry = lane.Scene(e.Point.Value);
                bool moved=(entry-expected).sqrMagnitude>1e-6f;
                if (e.PartId!=id) throw new InvalidOperationException("Native strike changed part");
                if (moved)
                {
#if KVARTAL_ONE_MAP
                    if (!lane.world || lane.Arsa || !ArenaStrike.MovedToCenter(sim,id,e.Point.Value))
#endif
                        throw new InvalidOperationException("Native strike disagrees with probe");
                }
#if KVARTAL_ONE_MAP
                if (lane.world && lane.backend is ISandboxBody live && !live.Down)
                {
                    float amount=Mathf.Clamp((float)info.Damage*.32f,1,70);
                    if (slot==VisualSlot.Head) amount*=2;
                    else if (shin) amount*=.65f;
                    else if (slot==VisualSlot.Chest && !lane.Civilian) amount*=.75f;
                    if (!shaft) amount=lane.owner.Arena.Damage(kind);
                    bool wound=shaft ? !armor : lane.response.Wound(Category(slot),armor,amount,live.Health);
                    if (amount>0) Require(live.Damage(id,amount,wound));
                    if (amount>0)
                    {
                        // Open can report the new part center. Keep the original probe for the splash.
                        var contact=UnityAxes.ToUnity(info.Position);
                        if (shaft && !armor) visual=lane.ShaftSkin(id,from,to,contact,skinRange);
                        lane.NativeFeedback(contact,id,direction,armor,!shaft && kind!=HitKind.Knife,visual);
                    }
                    if (amount>0 && !live.Down && !lane.UnableToStand && wound)
                    {
                        var v=UnityAxes.ToUnity(info.Velocity).normalized;
                        Require(live.React(id,amount,new NativePoint(v.x,v.y,v.z)));
                    }
                    lane.SetShotPanel(!shaft && (amount>0 || impulse>0));
                    if (shaft) lane.response.Cancel();
                    if (amount>0 || impulse>0) lane.Impact(id,amount,direction,impulse,weaponHit:true);
                    if (!shaft)
                    {
                        // The crowd and wall use the same range policy for guns and knives.
                        if (live.Down || lane.UnableToStand || lane.Held || lane.dragging || lane.PartDetached(id))
                            lane.response.Cancel();
                        else if (amount>0 || impulse>0)
                            lane.response.Begin(id,wound,kind!=HitKind.Knife,
                                lane.Pose.OnFeet,Native(direction),!lane.RoadUnit && lane.injury.CanWalk);
                        Debug.Log($"KV-ARENA HIT kind={kind} push={impulse:F3} damage={amount:F3} wound={wound} broad={platePoint.HasValue}");
                    }
                    if (lane.owner.GroundReturn && !live.Down && !lane.Civilian &&
                        info.Source is "rifle" or "mg" or "knife" or "arrow" or "bolt")
                        lane.Provoked=true;
                    info.Killed=live.Down;
                    Debug.Log($"KV-CAMPUS HURT engine={lane.Engine} hp={live.Health:F1} alive={lane.Alive}");
                }
#endif
                lane.Hits++;
                lane.LastId = id;
                lane.Entry = entry;
                lane.localEntry = Anchor.InverseTransformPoint(entry);
                if (shaft && !moved) strikeImpulse = impulse;
                info.IsTarget = true;
                Debug.Log(FormattableString.Invariant(
                    $"KV-SHOT engine={lane.backend.BackendId} source={info.Source} part={id} slot={slot} tick={sim.Tick} impulse={impulse:F2} speed={info.Velocity.Length:F2} point={entry:F4}"));
                return true;
            }
        }
    }
}
#endif
