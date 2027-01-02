namespace Kvartal.EnemyBrain
{
    // SI units, seconds and degrees. All other inputs are fractions.
    public static class Tuning
    {
        public const float Sight = 60, HalfConeCos = .5f, MinLight = .08f;
        public const float Shot = 90, Steps = 12, Car = 45, Touch = 2;
        public const float ForgetPerSecond = .07f, InvestigateSeconds = 1.2f;
        public const float ReactionMin = .15f, ReactionMax = .42f;
        public const float Near = 20, Far = 60, NearHz = 10, MiddleHz = 5, FarHz = 2;
        public const float Brave = .96f, Average = .72f, Fearful = .48f;
        public const float Pain = .32f, Blood = .26f, Suppression = .29f, Loss = .28f;
        public const float Cover = .12f, Allies = .1f, Recovery = .09f, Distress = 1.2f;
        public const float Break = .32f, Yield = .11f, StayBonus = .09f;
        public const float Unstable = .62f, Critical = .32f, StumbleWill = .62f;
        public const float LegBalanceLoss = .60f, HideSeconds = 1f, PeekSeconds = 1.3f;
        public const float FlankSeconds = 4.5f, FlankCooldown = 6;
        public const float Variety = .04f, FlankWill = .6f, FlankSuppression = .5f, HelpRange = 1;
        public const float PatrolScore = .2f, InvestigateScore = .57f, SearchScore = .47f;
        public const float Evidence = .16f, FightScore = .5f, Resolve = .36f;
        public const float HideScore = .82f, CoverScore = .4f, Pressure = .49f;
        public const float Caution = .2f, PeekScore = 1, FlankScore = .96f;
        public const float ReloadScore = 1.06f, HelpScore = .87f, EscapeScore = 1.32f;
        public const float FreezeScore = 1.18f, IdleScore = .1f, YieldScore = 1.6f;
        public const float MinError = .35f, MaxError = 14, Imbalance = 3, Movement = 2;
        public const float Arm = 4, Leg = 1.5f, Torso = 2, Head = 2, Fatigue = 1.2f;
        public const float Fear = 2, PerMetre = .025f, PoorVisibility = 2.5f;
        // Live officer: move to cover before trading shots, unless the player is on top of him.
        public const float ExposedCoverScore = .9f, CloseRange = 4, CloseFight = .3f;
        // A lone officer goes round a contact that stayed out of sight this long.
        public const float FlankAfterUnseen = 2.2f;
        public const float Down = 1, Stagger = 1.5f, SupportLoss = 1;
    }
}
