using System;
using Kvartal.Contracts;

namespace Kvartal.EnemyBrain
{
    public enum Posture { Standing, Staggering, Kneeling, Down }
    public enum Personality { Brave, Average, Fearful }
    public enum Decision
    {
        Patrol, Investigate, Search, Fight, TakeCover, Peek, Flank,
        Reload, HelpAlly, Retreat, Freeze, Surrender
    }

    [Flags]
    public enum Intent
    {
        None = 0, Move = 1, Step = 2, Brace = 4, GrabSupport = 8, Crouch = 16,
        GetUp = 32, Aim = 64, Fire = 128, HoldWound = 256, Crawl = 512,
        Draw = 1024, Reload = 2048, Help = 4096, Surrender = 8192, Peek = 16384
    }

    public struct BodyState
    {
        public Vec3 Position;
        public Posture Posture;
        public float Balance, Movement, Fatigue, Pain, BloodLoss;
        public float Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg;
        public bool LeftHandWorks, RightHandWorks, LeftLegWorks, RightLegWorks;
        public bool SupportLost, WallInReach, WeaponDrawn, Empty, Incapacitated;
        public bool CanAim => LeftHandWorks || RightHandWorks;
        public bool CanStep => LeftLegWorks || RightLegWorks;
    }

    public struct Request
    {
        public Decision Decision;
        public Intent Actions;
        public Vec3 Destination, AimPoint;
        public float ErrorDegrees;
        public bool Has(Intent action) => (Actions & action) == action;
    }

    public interface IBody
    {
        BodyState Read();
        void Apply(in Request request);
    }

    public interface INavigation
    {
        // false means no legal route. Only the remembered contact can be passed in.
        bool TryPoint(Decision goal, Vec3 origin, Vec3? contact, out Vec3 point);
    }

    public struct Situation
    {
        public bool InCover, AllyNeedsHelp, UnderFire;
        public float Suppression, NearbyLosses, Allies;
    }
}
