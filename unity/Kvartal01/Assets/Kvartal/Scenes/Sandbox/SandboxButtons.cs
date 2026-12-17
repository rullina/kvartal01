namespace Kvartal.Sandbox
{
    // Between two physics ticks there can be zero or several input frames.
    internal struct SandboxButtons
    {
        int jumpTicks;
        bool pronePending;

        public void Sample(bool jumpDown, bool proneDown)
        {
            if (jumpDown) jumpTicks = 5; // up to 83 ms at 60 Hz to acquire floor contact
            pronePending |= proneDown;
        }

        public void Tick(bool grounded, out bool jump, out bool prone)
        {
            jump = jumpTicks > 0;
            if (jump) jumpTicks = grounded ? 0 : jumpTicks - 1;
            prone = pronePending;
            pronePending = false;
        }
    }
}
