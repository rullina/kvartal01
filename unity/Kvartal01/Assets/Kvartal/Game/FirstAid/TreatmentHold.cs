namespace Kvartal.Game.FirstAid
{
    // A press begins a hold. Time before that input sample never counts.
    internal sealed class TreatmentHold
    {
        internal const float Seconds = 2f;
        double elapsed;
        internal bool Active { get; private set; }
        internal float Progress => (float)(elapsed / Seconds);

        internal void Cancel()
        {
            Active = false;
            elapsed = 0;
        }

        internal bool Step(float delta, bool pressed, bool held, bool blocked)
        {
            if (blocked || !held || !(delta > 0) || float.IsInfinity(delta))
            {
                Cancel();
                return false;
            }

            if (pressed)
            {
                Active = true;
                elapsed = 0;
                return false;
            }

            if (!Active) return false;
            elapsed += delta;
            if (elapsed < Seconds) return false;

            Cancel();
            return true;
        }
    }
}
