namespace Kvartal.Game.Predators
{
    // A fresh warning must follow every interruption. Only active gameplay consumes grace.
    public sealed class PredatorReadiness
    {
        float grace = 3f;
        public bool CanHunt => grace <= 0;

        public void Reset() => grace = 3f;
        public void Suspend() => grace = System.Math.Max(grace, 1f);

        public void Tick(float dt, bool driving)
        {
            if (driving) grace = System.Math.Max(grace, 1.5f);
            else if (dt > 0) grace = System.Math.Max(0, grace - System.Math.Min(.1f, dt));
        }
    }
}
