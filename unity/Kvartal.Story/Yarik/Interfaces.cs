using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Story.Yarik
{
    // Contracts between Yarik's logic (YarikActions, YarikLeader) and the engine. Godot uses fields and methods in
    // yarik.gd, yarik_gun.gd, hatch.gd and school.gd. Unity implements them in a thin adapter.
    // Use Godot world coordinates in meters with +Y up and −Z forward. The adapter flips Z for Unity.

    /// <summary>Yarik's body (yarik.gd). Logic sets only targets and poses. The adapter animates them.</summary>
    public interface IYarikBody
    {
        Vec3 Position { get; set; }
        /// <summary>Target yaw in radians from atan2(x, z). The adapter smooths the turn.</summary>
        float TargetYaw { get; set; }
        /// <summary>Externally set speed that controls running and leaning.</summary>
        float ExtSpeed { get; set; }
        float Crouch { get; set; }
        /// <summary>While true, the look target cannot turn Yarik.</summary>
        bool YawLock { get; set; }
        bool Flying { get; set; }
        /// <summary>Left and right wing Euler angles and pose weights from 0 to 1.</summary>
        Vec3 PoseL { get; set; }
        float PoseLK { get; set; }
        Vec3 PoseR { get; set; }
        float PoseRK { get; set; }
        /// <summary>Seconds of speech remaining (SpeechService.Talking).</summary>
        float Talking { get; }
        /// <summary>Show the subtitle and play the owner's recording if available. Preserve the wording.</summary>
        void Say(string voiceName, string subtitle, float seconds);
        /// <summary>look_target = null.</summary>
        void ClearLookTarget();
    }

    /// <summary>Logic can only enable, disable and configure Yarik's pistol (yarik_gun.gd).</summary>
    public interface IYarikGun
    {
        bool Enabled { get; set; }
        bool BodyTurn { get; set; }
        bool NeedsLos { get; set; }
        float PauseScale { get; set; }
        /// <summary>Whether the gun currently has a target (gun.target != null).</summary>
        bool HasTarget { get; }
        void SetTargetGroups(params string[] groups);
        /// <summary>Lower the pistol.</summary>
        void Lower();
    }

    public interface IPlayerRef
    {
        Vec3 Position { get; }
        /// <summary>Eye position (player.cam.global_position).</summary>
        Vec3 CameraPosition { get; }
    }

    /// <summary>World physics queries using Godot raycasts.</summary>
    public interface IYarikWorld
    {
        /// <summary>Find floor height below the point by casting downward from p + up to p − down on layer 1. Return null if no floor is found.</summary>
        float? GroundY(Vec3 p, float up, float down);
        /// <summary>Check for obstacles along the ray from → from + dir·length on layers 1 and 16. Ignore glass and debris lighter than 6 kg.</summary>
        bool Blocked(Vec3 from, Vec3 dir, float length);
    }

    /// <summary>Roof hatch (hatch.gd) and lid shield (yarik_lid.gd).</summary>
    public interface IHatch
    {
        bool IsOpen { get; }
        Vec3 Center { get; }
        Vec3 TopPoint { get; }
        Vec3 LidPivotPosition { get; }
        float RoofHeight(float x, float z);
        IReadOnlyList<Vec3> DescendPath { get; }
        void Open(float seconds);
        /// <summary>Turn the lid into a shield (YarikLid.install). Bullet impacts produce sparks and make it shudder.</summary>
        void InstallLid();
    }

    /// <summary>Item Yarik carries and hands over, such as a rifle or crate.</summary>
    public interface ICarryProp
    {
        bool Visible { get; set; }
        /// <summary>Item position in world space.</summary>
        Vec3 Position { get; set; }
        /// <summary>Detach the item from its current parent and attach it to the left wing's hand with the local carry transform
        /// (12 values for the origin and basis columns, as in <see cref="YarikActions.CarryTransform"/>).</summary>
        void AttachToLeftHand(float[] carryPose);
    }

    /// <summary>Pushable desk (RigidBody3D).</summary>
    public interface IDesk
    {
        bool IsValid { get; }
        Vec3 Position { get; }
        bool Frozen { get; set; }
        Vec3 LinearVelocity { get; set; }
    }

    /// <summary>Any node that provides cover, such as a desk, crate or wall.</summary>
    public interface ICoverObject
    {
        Vec3 Position { get; }
    }

    // ---------------------------------------------------------------- leader

    /// <summary>School window (school.windows entry).</summary>
    public sealed class WindowInfo
    {
        public Vec3 Pos;
        /// <summary>Outward normal.</summary>
        public Vec3 Out;
        public float SizeX = 1.62f, SizeY = 1.94f;
        /// <summary>Floor height at the window (defaults to pos.y − 1.8 as in find_windows).</summary>
        public float? FloorY;
        public IGlass Glass;
    }

    public interface IGlass
    {
        bool Broken { get; }
        void Shatter(Vec3 impulse);
    }

    /// <summary>Potential target outside the window from the swat, police or heli groups.</summary>
    public interface IThreat
    {
        Vec3 Position { get; }
        bool Alive { get; }
    }

    public interface IThreatSource
    {
        IEnumerable<IThreat> InGroups(params string[] groups);
    }

    /// <summary>Random number source. Tests script the values and the game uses a seeded System.Random.</summary>
    public interface IRandom
    {
        /// <summary>0 ≤ x &lt; 1.</summary>
        float NextFloat();
        /// <summary>0 ≤ x &lt; n.</summary>
        int NextInt(int n);
    }
}
