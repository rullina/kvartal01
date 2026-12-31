#if KVARTAL_ONE_MAP
using System;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        readonly SchoolInjuryControl injury = new SchoolInjuryControl();
        static readonly bool DetachByDefault = Array.IndexOf(Environment.GetCommandLineArgs(), "-kv-school-detach") >= 0;

        // Policy belongs to the station. A new actor never inherits the old actor's injuries.
        public bool DismembermentEnabled { get; set; } = DetachByDefault;
        public SchoolLimbInjury LimbInjury(SchoolLimb limb) => injury.Limb(limb);
        public bool CanWalk => injury.CanWalk && !UnableToStand && Alive && !Held && !dragging && Pose.OnFeet;
        public bool CanGripLeft => injury.CanGripLeft && Alive;
        public bool CanGripRight => injury.CanGripRight && Alive;

        internal string Reaction { get; private set; }
        internal bool UnableToStand => injury.RecoveryBlocked;
        internal bool Fell { get; private set; }
        internal bool Recovered { get; private set; }
        internal SchoolPose Pose { get; private set; }
        internal int Braces { get; private set; }
        SchoolPose previous;
        float LeftTrauma => injury.Limb(SchoolLimb.LeftLeg).Trauma;
        float RightTrauma => injury.Limb(SchoolLimb.RightLeg).Trauma;
        long bracing, proneSince, uprightSince, lastAssist;
        Vector3 braceDirection;
        bool reacting;
        ISandboxBody Body => (ISandboxBody)backend;

        void ResetReaction()
        {
            shotPanel=null;
            ResetDetachedParts();
            injury.Reset();
            ReactingOff();
            bracing=proneSince=uprightSince=lastAssist=0;
            braceDirection=default;
            Pose=previous=default;
            Fell=Recovered=false;
            CarHand=-1;
            CarGripTime=CarGripStrength=0;
            Braces=0;
            balanceTick=0;
            RoadBalanceSteps=0;
            ResetFire();
        }

        void ReactingOff()
        {
            Reaction=null;
            reacting=false;
        }

        bool UsableHand(int id) => injury.CanGrip(Source,id) && !PartDetached(id) && Alive;

        bool AllowAssist(int id)
        {
            if (!injury.Adult || PartDetached(id)) return false;
            if (id==LeftHand || id==RightHand) return UsableHand(id);
            return true;
        }

        void HideSidearm()
        {
            if (weapon && weapon.activeSelf) weapon.SetActive(false);
            if (plate && plate.activeSelf) plate.SetActive(false);
        }

        // Native damage was already accepted. Do not debit HP a second time.
        void Impact(int id,float damage,Vector3 direction,float impulse,bool weaponHit=false)
        {
            if (!injury.Adult || PartDetached(id)) return;
            if (!weaponHit) { shotPanel=null; response.Cancel(); }
            if (!Alive)
            {
                HideSidearm();
                CarHand=-1;
                Recovered=false;
                return;
            }
            bool couldRise=!UnableToStand;
            var request=injury.Record(Source,id,damage,Life,
                weaponHit && DismembermentEnabled && !Held && !dragging);
            if (request!=null)
            {
                bool detached=false;
                try { detached=TryDetachPart(id,direction,impulse); }
                finally { injury.Complete(request,detached); }
                Debug.Log($"KV-CUT engine={Engine} part={id} accepted={detached}");
            }
            if (CarHand>=0 && !UsableHand(CarHand)) CarHand=-1;
            if (!CanGripRight) HideSidearm();
            if (couldRise && UnableToStand)
            {
                Require(backend is ArsaBackend a ? a.SetRecovery(false) : ((OpenBackend)backend).SetRecovery(false));
                // Trip and vehicle collisions already knock the body down once.
                if (weaponHit && Pose.OnFeet && !injury.CanWalk && !Held && !dragging)
                {
                    var flat=Vector3.ProjectOnPlane(direction,Vector3.up);
                    if (flat.sqrMagnitude<.0001f) flat=Vector3.forward;
                    // The existing leg sweep needs room. At the backstop the feet
                    // slip along the panel instead of driving directly into it.
                    if (shotPanel!=null && flat.z<0 && Mathf.Abs(Pose.Pelvis.Z-shotPanel[0].Center.Z)<.42f &&
                        Mathf.Abs(Pose.Pelvis.X-shotPanel[0].Center.X)<shotPanel[0].Half.X)
                    {
                        flat.z=0;
                        if (flat.sqrMagnitude<.0001f) flat=LeftTrauma>=RightTrauma ? Vector3.left : Vector3.right;
                    }
                    Knock(flat.normalized*5.4f);
                }
            }
            reacting=true;
            Recovered=false;
            uprightSince=0;
            if (!Pose.Grounded)
            {
                Fell=false;
                proneSince=0;
            }
            bracing=native.Tick+Mathf.RoundToInt(Mathf.Clamp(impulse*.25f,10,27));
            braceDirection=-Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
        }

        // Reproducible low sweep on the selected live fighter. No transform or pose writes.
        void Trip(bool severe)
        {
            if (!injury.Adult || !Alive || Held || dragging || !Pose.OnFeet || UnableToStand) return;
            int shin=AimPart(true,false);
            if (PartDetached(shin)) return;
            float damage=severe ? 42 : 12;
            Require(Body.Damage(shin,damage,true));
            Impact(shin,damage,Vector3.forward,100);
            // A sweep across the road can land across a tyre track. Keep the
            // same impulse magnitude as at the backstop, without moving the actor.
            var sweep = RoadUnit ? new Vec3(-1.2f,0,Mathf.Sqrt(5.4f * 5.4f - 1.2f * 1.2f)) : new Vec3(0,0,5.4f);
            Require(Body.Knock(sweep));
            Debug.Log($"KV-TRIP engine={backend.BackendId} severe={severe} leg={shin} hp={Life:F1}");
        }

        void Assist(int id,Vector3 impulse)
        {
            if (!AllowAssist(id)) return;
            var limited=Vector3.ClampMagnitude(impulse,6f);
            Require(Body.Assist(id,Local(Part(id).position),new Vec3(limited.x,limited.y,limited.z)));
        }

        void Brace(SchoolPose pose)
        {
            // As in RoomActor.BraceStep, do not counter the car knock with a stance assist.
            if (vehicle!=null && CarCooldown>0) return;
            if (lastAssist==native.Tick || !CanWalk || pose.TorsoUp<.5f) return;
            lastAssist=native.Tick;
            int foot=mode==1 ? 13 : 3;
            Vector3 left=Part(foot).position,right=Part(foot+3).position;
            Vector3 support=Vector3.Lerp(left,right,Mathf.Clamp(.5f+(LeftTrauma-RightTrauma)*.009f,.15f,.85f));
            Vector3 error=Vector3.ProjectOnPlane(support-Part(0).position,Vector3.up);
            float weight=Mathf.Clamp01((bracing-native.Tick)/10f)*Strength;
            Assist(0,(error*17f+braceDirection*1.2f)*weight);
            Assist(AimPart(false,true),(braceDirection*1.6f-Vector3.up*.7f)*weight);
            var spread=(right-left).normalized*Mathf.Clamp((.34f-Vector3.Distance(left,right))*6f,0,1)*weight;
            Assist(foot,-spread);
            Assist(foot+3,spread);
            Braces++;
        }

        string WoundLabel()
        {
            if (!injury.CanGripLeft && !injury.CanGripRight) return "Не держит оружие";
            if (!injury.CanGripRight) return "Правая рука не действует";
            if (!injury.CanGripLeft) return "Левая рука не действует";
            if (!injury.CanWalk) return "Не может идти";
            if (LeftTrauma+RightTrauma>0) return "Травма ноги";
            if (injury.Limb(SchoolLimb.LeftArm).Trauma+injury.Limb(SchoolLimb.RightArm).Trauma>0) return "Травма руки";
            return null;
        }

        Vector3 roadHip,roadChest;
        long balanceTick;
        internal int RoadBalanceSteps { get; private set; }

        // Dampen lateral sway as ARSA transfers its weight back to a planted foot.
        // Do not lift a body, change the balance state, or overwrite the native pose.
        void SettleOnFoot(SchoolPose pose)
        {
            if (!RoadUnit || !Arsa || !Fell || CarHits==0 || UnableToStand || !Alive || Held || dragging ||
                !injury.CanWalk || !pose.OnFeet || pose.TorsoUp<.68f || CarHand>=0)
            {
                balanceTick=0;
                return;
            }
            Vector3 hip=Part(0).position,chest=Part(PlatePart).position;
            long ticks=pose.Tick-balanceTick;
            if(balanceTick>0 && ticks>0 && ticks<=3)
            {
                var left=Part(13).position;
                var right=Part(16).position;
                var support=Vector3.Lerp(left,right,Mathf.Clamp(.5f+(LeftTrauma-RightTrauma)*.009f,.15f,.85f));
                if(left.y>right.y+.10f) support=right;
                else if(right.y>left.y+.10f) support=left;
                var sway=Vector3.ProjectOnPlane((hip-roadHip)*.65f+(chest-roadChest)*.35f, Vector3.up)*(60f/ticks);
                var lean=Vector3.ProjectOnPlane(support-Vector3.Lerp(hip,chest,.35f),Vector3.up);
                if (sway.sqrMagnitude<4f && (lean.sqrMagnitude>.0036f || sway.sqrMagnitude>.04f))
                {
                    var steady=Vector3.ClampMagnitude(lean*21f-sway*5.2f,5.2f);
                    Assist(0,steady*.65f);
                    Assist(PlatePart,steady*.35f);
                    RoadBalanceSteps++;
                }
            }
            balanceTick=pose.Tick;
            roadHip=hip; roadChest=chest;
        }

        void ReadReaction(NativeSnapshot frame)
        {
            StepDetachedParts();
            if (!SchoolPose.TryMeasure(frame,out var pose)) throw new InvalidOperationException("Invalid school pose");
            response.Observe(frame);
            Pose=pose;
            SettleOnFoot(pose);
            long now=pose.Tick;
            bool rising=pose.GettingUpFrom(previous);
            if (now-previous.Tick>=7) previous=pose;
            bool standingGuard=response.Hand<0 && injury.StandingGuard(pose.Standing,HostileMode,now>=bracing);
            if (!Alive)
            {
                if (weapon) ResetFire();
                CarHand=-1;
                Recovered=false;
                Reaction="Выбыл";
                return;
            }
            if (Held || dragging)
            {
                HideSidearm();
                proneSince=uprightSince=0;
                Reaction=Held ? "Закреплён" : "Захват";
                reacting=true;
                return;
            }
            if (standingGuard)
            {
                if (Fell && uprightSince!=0 && now-uprightSince>=24) Recovered=true;
                if (uprightSince==0) uprightSince=now;
                GroundCombat();
                return;
            }
            if (!pose.Grounded) HideSidearm();
            if (!reacting && !pose.Grounded) return;
            reacting=true;
            if (pose.Grounded)
            {
                if (!Fell) Debug.Log($"KV-FALL engine={backend.BackendId} tick={now} hp={Life:F1}");
                Fell=true;
                uprightSince=0;
                if (proneSince==0) proneSince=now;
                Reaction=UnableToStand ? "Не может встать" : "На земле";
                if (injury.GroundFire(now-proneSince)) GroundCombat();
                else HideSidearm();
                return;
            }
            proneSince=0;
            if (UnableToStand)
            {
                uprightSince=0;
                Recovered=false;
                Reaction=pose.OnFeet ? WoundLabel() ?? "Тяжёлая травма" : Fell ? "Не может встать" : "Падает";
                return;
            }
            if (now<bracing && !Fell && !response.GroupBalance) Brace(pose);
            // Shift the load to the healthier leg while completing a rise.
            if (Fell && CanWalk && LeftTrauma!=RightTrauma && lastAssist!=now)
            {
                int foot=mode==1 ? 13 : 3;
                var healthy=Part(LeftTrauma>RightTrauma ? foot+3 : foot).position;
                Assist(0,Vector3.ProjectOnPlane(healthy-Part(0).position,Vector3.up)*.83f);
                lastAssist=now;
            }
            if (pose.Standing && now>=bracing)
            {
                if (uprightSince==0) uprightSince=now;
                if (now-uprightSince>=24)
                {
                    Recovered=Fell;
                    ReactingOff();
                    Reaction=WoundLabel();
                    return;
                }
            }
            else uprightSince=0;
            Reaction=Fell ? (rising || pose.OnFeet ? "Встаёт" : "На земле") :
                pose.OnFeet ? "Ловит равновесие" : "Падает";
        }
    }
}
#endif
