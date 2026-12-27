using System;
using System.IO;
using Kvartal.DemoCompare.Contracts;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // Everything the arena panel changes. Saved as JSON next to the player's other data.
    [Serializable]
    internal sealed class ArenaSettings
    {
        public const int Kinds = 9, MaxPerKind = 20;
        public const float MaxPush = 190f; // both engines refuse more

        public int arsaCivilians = 6, arsaArmored = 2, openCivilians = 6, openArmored = 2;
        public float civilianMass = 75f, armoredMass = 110f;
        // Indexed by HitKind. HandPush uses the two hand fields, because the engines scale it differently.
        public float[] push = { 70f, 50f, 35f, 44f, 44f, 44f, 44f, 40f, 0f };
        public float[] damage = { 4f, 8f, 15f, 100f, 20f, 10f, 12f, 35f, 0f };
        public float handPushArsa = 190f, handPushOpen = 42f;
        public float carMass = 1210f, carDent = 2f, carRamSpeed = 40f, carDamage = 1f;
        // Keep the original toggle for existing saves.
        public bool fpsMode;
        public bool hivemind;
        public float hiveSize = .5f, hiveAmount = 1f, hiveSpeed = 1f, hiveLifetime = 1f;
        public int BloodOption
        {
            get => hivemind ? 2 : ownBlood ? 1 : 0;
            set { hivemind = value == 2; ownBlood = value == 1; }
        }
        public static readonly string[] BloodNames =
            { "1  Volumetric Blood Fluids (edited)", "2  My own effect", "3  Realistic Blood VFX (Hivemind)" };
        public bool ownBlood;
        public float bloodSize = BloodStyle.DefaultSize, bloodSpeed = 1.6f;
        public ArsaTuning arsa = new ArsaTuning();
        public OpenTuning open = new OpenTuning();

        public float Push(HitKind kind) => push[(int)kind];
        public float Damage(HitKind kind) => damage[(int)kind];

        public BodyTuning Body(bool armored) =>
            new BodyTuning { mass = armored ? armoredMass : civilianMass, arsa = arsa, open = open };

        static string FilePath => Path.Combine(Application.persistentDataPath, "demo-arena-settings.json");

        public static ArenaSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new ArenaSettings();
                var loaded = JsonUtility.FromJson<ArenaSettings>(File.ReadAllText(FilePath));
                if (loaded != null && loaded.Sound())
                {
                    if (loaded.hiveSize <= 0f) loaded.hiveSize = .5f;
                    if (loaded.hiveAmount <= 0f) loaded.hiveAmount = 1f;
                    if (loaded.hiveSpeed <= 0f) loaded.hiveSpeed = 1f;
                    if (loaded.hiveLifetime <= 0f) loaded.hiveLifetime = 1f;
                    return loaded;
                }
                Debug.LogWarning("DemoCompare: saved arena settings are unusable, using the defaults.");
            }
            catch (Exception error) { Debug.LogWarning("DemoCompare: arena settings not read: " + error.Message); }
            return new ArenaSettings();
        }

        public void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(this, true)); }
            catch (Exception error) { Debug.LogWarning("DemoCompare: arena settings not saved: " + error.Message); }
        }

        bool Sound() =>
            push?.Length == Kinds && damage?.Length == Kinds && arsa != null && open != null &&
            arsa.partMass?.Length == ArsaTuning.Parts && arsa.partFriction?.Length == ArsaTuning.Parts &&
            arsa.partBounce?.Length == ArsaTuning.Parts && arsa.jointDamping?.Length == ArsaTuning.Joints &&
            arsa.jointSwing?.Length == ArsaTuning.Joints && arsa.jointTwist?.Length == ArsaTuning.Joints &&
            open.partRadius?.Length == OpenTuning.Parts && open.partLength?.Length == OpenTuning.Parts &&
            open.behaviour?.Length == OpenTuning.Behaviour().Length;
    }
}
