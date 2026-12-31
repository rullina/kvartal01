using System;

namespace Kvartal.School.Destruction
{
    public enum StationMaterial { Glass, Wood, Brick, Crate }
    public enum StationMaterialStage { Intact, Cracked, Broken }

    public sealed class StationMaterialProfile
    {
        public StationMaterial Material { get; }
        public double CrackEnergyJoules { get; }
        public double BreakEnergyJoules { get; }

        internal StationMaterialProfile(StationMaterial material, double crackEnergyJoules, double breakEnergyJoules)
        {
            Material = material;
            CrackEnergyJoules = crackEnergyJoules;
            BreakEnergyJoules = breakEnergyJoules;
        }

        public StationMaterialStage Evaluate(double energyJoules)
        {
            if (!StationMaterialProfiles.IsPositiveFinite(energyJoules))
                return StationMaterialStage.Intact;
            if (energyJoules >= BreakEnergyJoules)
                return StationMaterialStage.Broken;
            if (energyJoules >= CrackEnergyJoules)
                return StationMaterialStage.Cracked;
            return StationMaterialStage.Intact;
        }
    }

    public static class StationMaterialProfiles
    {
        // School-station tuning values for delivered energy per region.
        // Equal thresholds keep glass a two-state material.
        private static readonly StationMaterialProfile Glass = new StationMaterialProfile(StationMaterial.Glass, 18, 18);
        private static readonly StationMaterialProfile Wood = new StationMaterialProfile(StationMaterial.Wood, 28, 84);
        private static readonly StationMaterialProfile Brick = new StationMaterialProfile(StationMaterial.Brick, 70, 210);
        private static readonly StationMaterialProfile Crate = new StationMaterialProfile(StationMaterial.Crate, 20, 60);

        public static StationMaterialProfile Get(StationMaterial material)
        {
            switch (material)
            {
                case StationMaterial.Glass: return Glass;
                case StationMaterial.Wood: return Wood;
                case StationMaterial.Brick: return Brick;
                case StationMaterial.Crate: return Crate;
                default: throw new ArgumentOutOfRangeException(nameof(material));
            }
        }

        public static double KineticEnergyJoules(double massKg, double speedMetersPerSecond)
        {
            if (!IsPositiveFinite(massKg) || !IsPositiveFinite(speedMetersPerSecond))
                return 0;

            // Group the square to avoid overflowing speed squared before applying mass.
            double scaledSpeed = Math.Sqrt(massKg) * speedMetersPerSecond;
            double energy = (0.5 * scaledSpeed) * scaledSpeed;
            return IsPositiveFinite(energy) ? energy : 0;
        }

        internal static bool IsPositiveFinite(double value) => value > 0 && !double.IsInfinity(value);
    }

    public sealed class StationMaterialState
    {
        public StationMaterialProfile Profile { get; }
        public StationMaterialStage Stage { get; private set; }
        public double AccumulatedEnergyJoules { get; private set; }

        public StationMaterialState(StationMaterialProfile profile)
        {
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
        }

        public bool ApplyImpact(double energyJoules)
        {
            if (Stage == StationMaterialStage.Broken || !StationMaterialProfiles.IsPositiveFinite(energyJoules))
                return false;

            AccumulatedEnergyJoules = Math.Min(Profile.BreakEnergyJoules, AccumulatedEnergyJoules + energyJoules);
            var previous = Stage;
            Stage = Profile.Evaluate(AccumulatedEnergyJoules);
            return Stage != previous;
        }

        public void Reset()
        {
            AccumulatedEnergyJoules = 0;
            Stage = StationMaterialStage.Intact;
        }
    }
}
