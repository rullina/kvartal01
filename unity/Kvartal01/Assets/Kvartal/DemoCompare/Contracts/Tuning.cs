using System;

// Sandbox tuning for the combat room. Plain fields: Unity's JsonUtility saves them.
namespace Kvartal.DemoCompare.Contracts
{
    public enum HitKind { Plate, Vest, Helmet, Head, Torso, Arm, Leg, Knife, HandPush }

    [Serializable]
    public sealed class ArsaTuning
    {
        public const int Parts = 17, Joints = 16;
        public float gravity = 9.81f, floorFriction = .75f, substeps = 10f, iterations = 4f;
        public float height = 1.78f, muscle = 1f;
        public bool autoGetUp = true;
        // Engine values: friction .75 (feet 1.15), bounce .02. Mass and joint values are multipliers.
        public float[] partMass = Fill(Parts, 1f);
        public float[] partFriction = Friction();
        public float[] partBounce = Fill(Parts, .02f);
        public float[] jointDamping = Fill(Joints, 1f);
        public float[] jointSwing = Fill(Joints, 1f);
        public float[] jointTwist = Fill(Joints, 1f);

        public static readonly string[] PartNames =
        {
            "Pelvis", "Lower spine", "Chest", "Neck", "Head", "Left upper arm", "Left forearm", "Left hand",
            "Right upper arm", "Right forearm", "Right hand", "Left thigh", "Left shin", "Left foot",
            "Right thigh", "Right shin", "Right foot"
        };

        public static readonly string[] JointNames =
        {
            "Lower spine", "Chest", "Neck", "Head", "Left shoulder", "Left elbow", "Left wrist", "Right shoulder",
            "Right elbow", "Right wrist", "Left hip", "Left knee", "Left ankle", "Right hip", "Right knee", "Right ankle"
        };

        static float[] Friction()
        {
            var values = Fill(Parts, .75f);
            values[13] = values[16] = 1.15f;
            return values;
        }

        internal static float[] Fill(int count, float value)
        {
            var values = new float[count];
            for (int i = 0; i < count; i++) values[i] = value;
            return values;
        }
    }

    // One behaviour parameter of Open Delirium++. Untouched entries leave the engine's own value.
    [Serializable]
    public sealed class OpenParam
    {
        public string message, name, label;
        public float min, max, start, value;
        public bool toggle, set;

        public OpenParam(string message, string name, string label, float start, float min, float max, bool toggle = false)
        {
            this.message = message;
            this.name = name;
            this.label = label;
            this.start = value = start;
            this.min = min;
            this.max = max;
            this.toggle = toggle;
        }
    }

    [Serializable]
    public sealed class OpenTuning
    {
        public const int Parts = 21;
        public float strength = 1f;
        public float floorFriction = 1f, floorBounce = .1f;
        public float holdStiffness = 0f, holdDamping = 1f, holdGravity = 0f;
        public float[] partRadius = ArsaTuning.Fill(Parts, 1f);
        public float[] partLength = ArsaTuning.Fill(Parts, 1f);
        public OpenParam[] behaviour = Behaviour();

        public static readonly string[] PartNames =
        {
            "Pelvis", "Left thigh", "Left shin", "Left foot", "Right thigh", "Right shin", "Right foot",
            "Spine 0", "Spine 1", "Spine 2", "Chest", "Neck", "Head", "Left clavicle", "Left upper arm",
            "Left forearm", "Left hand", "Right clavicle", "Right upper arm", "Right forearm", "Right hand"
        };

        // Only parameters that changed the reaction to a push in a headless test of the pinned SDK.
        public static OpenParam[] Behaviour() => new[]
        {
            new OpenParam("configureBalance", "legStiffness", "Leg stiffness", 12f, 1f, 30f),
            new OpenParam("configureBalance", "balanceAbortThreshold", "Give up balance at (rad)", .6f, .05f, 2.5f),
            new OpenParam("configureBalance", "stepClampScale", "Step length limit", 1f, .1f, 4f),
            new OpenParam("configureBalance", "stepHeight", "Step height (m)", .1f, 0f, .5f),
            new OpenParam("bodyBalance", "bodyStiffness", "Body stiffness", 9f, 1f, 20f),
            new OpenParam("bodyBalance", "damping", "Balance damping", .7f, 0f, 3f),
            new OpenParam("bodyBalance", "headLookAlwaysTimeout", "Upper body stiffness", 10f, 1f, 20f),
            new OpenParam("bodyBalance", "bodyTurnTimeout", "Upper body damping", 1f, 0f, 3f),
            new OpenParam("bodyBalance", "shoulder", "Arm swing: shoulder", 1f, -2f, 4f),
            new OpenParam("bodyBalance", "elbow", "Arm swing: elbow", 1.75f, 0f, 5f),
            new OpenParam("bodyBalance", "armsOutOnPush", "Arms out when pushed", 0f, 0f, 1f, true),
            new OpenParam("bodyBalance", "useBodyTurn", "Turns the body", 0f, 0f, 1f, true)
        };
    }

    // Everything one fighter's physics is built from.
    [Serializable]
    public sealed class BodyTuning
    {
        public float mass = 75f;
        public float recoveryDelay;
        public ArsaTuning arsa = new ArsaTuning();
        public OpenTuning open = new OpenTuning();
    }

    // The car as a moving box in the fighter's own coordinates (Unity axes).
    public readonly struct CarBox
    {
        public readonly Vec3 Center, Half, Velocity;
        public readonly Rotation Rotation;
        public readonly float Mass;

        public CarBox(Vec3 center, Rotation rotation, Vec3 half, Vec3 velocity, float mass)
        {
            Center = center;
            Rotation = rotation;
            Half = half;
            Velocity = velocity;
            Mass = mass;
        }
    }

    // Optional engine features of the sandbox, beside the common IDemoBackend contract.
    public interface ISandboxBody
    {
        // A fighter goes down for good at this health; ARSA's own rule, used for both engines.
        float Health { get; }
        bool Down { get; }
        Reply Tune(BodyTuning tuning);
        // wound: an unarmored hit that the engine may react to as an injury.
        Reply Damage(int part, float amount, bool wound);
        // Car before each step: its boxes, or null to take it away. CarHit after the step keeps the
        // engine's own reaction but not its damage: the room hurts once per contact, the same on both.
        Reply Car(CarBox[] boxes);
        Reply CarHit();
        // After each step, on the main thread: what the engine leaves to its host, such as getting up.
        Reply AfterStep();
        // The car ran into this fighter at this velocity (m/s, the car's against the body's).
        Reply Knock(Vec3 velocity);
        // A bullet or blade went into an unprotected part: flinch and hold it, beside Damage.
        Reply React(int part, float damage, Vec3 direction);
        // Bounded force at a part's center, shared by arena contact and balance assists.
        Reply Assist(int part, Vec3 center, Vec3 impulse);
    }

    public static class SandboxRules
    {
        public const float FullHealth = 100f, DownHealth = 10f;
        public const float HarmlessCarSpeed = 1.5f;

        // Damage of one car contact at this closing speed (m/s); ARSA's formula, capped at full health.
        public static float CarDamage(float speed, float carMass, float scale) =>
            speed < HarmlessCarSpeed ? 0f : Math.Min(FullHealth, (10f + carMass * speed * speed / 4000f) * Math.Max(0f, scale));
    }
}
