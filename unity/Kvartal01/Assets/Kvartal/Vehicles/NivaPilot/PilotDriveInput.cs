namespace Kvartal.Vehicles.Pilot
{
    // Update can run several times before physics, or once before a batch of steps.
    // Keep at most one unconsumed press per axis. Never replay a queue of old commands.
    internal struct PilotDriveInput
    {
        internal readonly struct Axis
        {
            public readonly float Held, Press;
            public readonly bool Cancel;

            public Axis(bool positive, bool negative, bool downPositive, bool downNegative)
            {
                Held = (positive ? 1 : 0) - (negative ? 1 : 0);
                Cancel = positive && negative || Held == 0 && downPositive && downNegative;
                Press = Cancel ? 0 : (downPositive ? 1 : 0) - (downNegative ? 1 : 0);
            }

            public Axis(float held)
            {
                Held = held;
                Press = 0;
                Cancel = false;
            }

            public float Sample => Held != 0 ? Held : Press;
        }

        struct Channel
        {
            float held, pending;
            int origin;

            public void Read(Axis axis, int frame)
            {
                if (axis.Cancel) pending = 0;
                else if (axis.Sample != 0 && (axis.Held != held || axis.Press != 0))
                {
                    pending = axis.Sample;
                    origin = frame;
                }
                held = axis.Held;
            }

            public float Value => pending != 0 ? pending : held;
            public int Source(int frame) => pending != 0 ? origin : frame;
            public void Consume() => pending = 0;
        }

        Channel steer, pedal, brake;
        int latest;
        public bool Ready { get; private set; }
        public float Steering => steer.Value;
        public bool Brake => brake.Value != 0;
        public bool BothPedals { get; private set; }
        public float Pedal => Brake ? 0 : pedal.Value;
        public int SteerFrame => steer.Source(latest);
        public int PedalFrame => Brake ? BrakeFrame : pedal.Source(latest);
        public int BrakeFrame => brake.Source(latest);
        public int SourceFrame => System.Math.Min(SteerFrame, System.Math.Min(PedalFrame, BrakeFrame));

        public void Sample(int frame, Axis horizontal, Axis vertical, bool braking, bool brakePressed)
        {
            latest = frame;
            Ready = true;
            steer.Read(horizontal, frame);
            pedal.Read(vertical, frame);
            BothPedals = vertical.Cancel;
            brake.Read(new Axis(braking, false, brakePressed, false), frame);
            if (Brake) pedal.Consume();
        }

        public void Consume()
        {
            steer.Consume();
            pedal.Consume();
            brake.Consume();
        }
    }
}
