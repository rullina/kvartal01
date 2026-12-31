namespace Kvartal.Vehicles.Drive
{
    // One selector per chassis. Inputs are relative to the current gear.
    internal struct DirectionSelector
    {
        private double _held;
        private bool _engaged;

        public void Cancel() => _held = 0;

        public bool TryChange(double dt, double speed, double drive, double brake, bool hand, bool failed)
        {
            // A car starting with a dead engine can preselect once. A stall in use locks direction.
            bool moving = System.Math.Abs(speed) >= 0.16;
            _engaged |= !failed || moving || drive > 0.12;
            if (hand || moving || drive > 0.12 || brake <= 0.12 || (failed && _engaged))
            {
                Cancel();
                return false;
            }

            _held += dt;
            if (_held < 0.36) return false;

            Cancel();
            _engaged = true;
            return true;
        }
    }
}
