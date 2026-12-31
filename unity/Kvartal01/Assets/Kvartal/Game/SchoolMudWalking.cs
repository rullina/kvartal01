#if KVARTAL_ONE_MAP
using Kvartal.DemoRange;
using UnityEngine;

namespace Kvartal.Game
{
    internal sealed partial class SchoolMud
    {
        // Distance phase advances on dry ground too. Crossing the waterline cannot
        // manufacture a pair of closely spaced prints or swap feet on reversal.
        sealed class Gait
        {
            public Vector3 Previous;
            public bool Valid, Right;
            public float Phase=.5f, Sink;
            public Transform Visual, LeftFoot, RightFoot;
            public Vector3 Rest;

            public void Reset()
            {
                if (Visual && Sink>0) Visual.localPosition=Rest;
                Valid=Right=false;
                Phase=.5f;
                Sink=0;
            }

            public void Bind(Transform visual)
            {
                Reset();
                Visual=visual;
                Rest=visual.localPosition;
                var rig=visual.GetComponentInChildren<Animator>();
                LeftFoot=rig && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
                RightFoot=rig && rig.isHuman ? rig.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            }
        }

        readonly Gait playerGait=new();
        Gait[] streetGaits;
        SchoolParticipants pedestrians;
        internal float WalkSink => playerGait.Sink;
        internal float PeakWalkSink { get; private set; }
        internal int VisibleSteps { get; private set; }

        void InstallWalking(KvartalGame game)
        {
            pedestrians=game.Pedestrians;
            streetGaits=new Gait[pedestrians ? pedestrians.WalkerCount : 0];
            for (int i=0;i<streetGaits.Length;i++) streetGaits[i]=new Gait();
            pilot.Footing+=PlayerFooting;
        }

        void ClearWalking()
        {
            playerGait.Reset();
            if (pilot) pilot.FootSink=0;
            if (streetGaits!=null)
                foreach (var gait in streetGaits) gait.Reset();
            PeakWalkSink=0;
            VisibleSteps=0;
        }

        void DisposeWalking()
        {
            if (pilot) pilot.Footing-=PlayerFooting;
            ClearWalking();
        }

        void PlayerFooting(Vector3 start,Vector3 end,float yaw,float dt,bool supported,bool walking)
        {
            if (!Active || !isActiveAndEnabled || !pilot || pilot.MenuPaused || dt<=0) return;
            var gait=playerGait;
            if (!supported || pilot.IsDriving || !Near(end)) gait.Reset();
            else
            {
                if (gait.Valid && (start-gait.Previous).sqrMagnitude>.001f) gait.Reset();
                var facing=Quaternion.Euler(0,yaw,0)*Vector3.forward;
                AdvanceGait(gait,walking ? start : end,end,facing,dt);
                PeakWalkSink=Mathf.Max(PeakWalkSink,gait.Sink);
            }
            pilot.FootSink=gait.Sink;
        }

        void TickWalking(float dt)
        {
            if (dt<=0) return;
            if (pilot && (pilot.IsDriving || !pilot.WalkingController || !pilot.WalkingController.enabled ||
                !pilot.WalkingController.gameObject.activeInHierarchy))
            {
                playerGait.Reset();
                pilot.FootSink=0;
            }
            if (streetGaits==null) return;
            for (int i=0;i<streetGaits.Length;i++)
            {
                var gait=streetGaits[i];
                if (!pedestrians || !pedestrians.TryWalkingVisual(i,out var actor,out var visual) ||
                    !Near(actor.position))
                {
                    if (gait.Valid) gait.Reset();
                    continue;
                }
                if (gait.Visual!=visual) gait.Bind(visual);
                var end=actor.position;
                var start=gait.Valid ? gait.Previous : end;
                var facing=Vector3.ProjectOnPlane(actor.forward,Vector3.up).normalized;
                bool sunk=gait.Sink>0;
                AdvanceGait(gait,start,end,facing,dt);
                // CivilianVisual is an unscaled presentation child. Leave navigation,
                // physics, hitboxes and the animation's bone positions untouched.
                if (gait.Sink>0) visual.localPosition=gait.Rest-Vector3.up*gait.Sink;
                else if (sunk) visual.localPosition=gait.Rest;
            }
        }

        void AdvanceGait(Gait gait,Vector3 start,Vector3 end,Vector3 facing,float dt)
        {
            var delta=Vector3.ProjectOnPlane(end-start,Vector3.up);
            float distance=delta.magnitude;
            // Reject warps and height discontinuities. The player's top speed is 6 m/s.
            if (distance>Mathf.Min(2.5f,7f*dt+.005f) || Mathf.Abs(end.y-start.y)>.18f)
            {
                gait.Reset();
                return;
            }
            gait.Previous=end;
            gait.Valid=true;
            float wet=Wet(end);
            float target=Mathf.Min(.019f,.014f*DepthScale*wet);
            gait.Sink=Mathf.MoveTowards(gait.Sink,target,.10f*dt);
            if (distance<=.075f*dt) return;

            var direction=delta/distance;
            float speed=distance/dt;
            // rb_m_walk_neutral travels 1.496 m per cycle. CivilianVisual caps
            // playback at 1.5x. First-person steps lengthen from crouch to sprint.
            float stride=gait.Visual ? .748f*Mathf.Max(1f,speed/2.10356f)
                : Mathf.Clamp(.405f+.092f*speed,.47f,.965f);
            float advance=distance/stride;
            float next=1f-gait.Phase;
            while (next<=advance)
            {
                var middle=Vector3.Lerp(start,end,next/advance);
                var side=Vector3.Cross(Vector3.up,facing);
                var point=middle+side*(gait.Right ? .097f : -.097f);
                var ankle=gait.Right ? gait.RightFoot : gait.LeftFoot;
                if (ankle)
                {
                    // Interpolate the actor path, and project the animated boot
                    // onto the ground. Fall back to stance width for culled poses.
                    var offset=Vector3.ProjectOnPlane(ankle.position-end,Vector3.up);
                    if (offset.sqrMagnitude<.25f && Vector3.Dot(offset,side)*(gait.Right ? 1 : -1)>.02f)
                        point=middle+offset+facing*.052f;
                }
                float underFoot=Wet(point);
                if (underFoot>.02f)
                {
                    Footprint(gait.Visual,point,direction,facing,speed,underFoot,gait.Right);
                    if (gait.Visual) VisibleSteps++;
                }
                gait.Right=!gait.Right;
                next+=1f;
            }
            gait.Phase=1f+advance-next;
        }
    }
}
#endif
