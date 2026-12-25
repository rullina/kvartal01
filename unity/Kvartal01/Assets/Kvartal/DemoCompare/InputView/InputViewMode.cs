using System;

namespace Kvartal.DemoCompare.InputView
{
    // View-local values, not the (separately versioned) backend schema.
    public enum ViewItem { Marker, Probe, Shot }

    public struct ViewFrame
    {
        public float Side, Forward, LookX, LookY, Seconds;
        public ViewItem? Select;
        public bool Pressed, Held, Blocked;
    }

    public struct ViewPose
    {
        public float X, Y, Z, Yaw, Pitch, VerticalFov;
    }

    public readonly struct ViewIntent
    {
        public readonly ulong Serial;
        public readonly ViewItem Item;
        public readonly ViewPose Pose;
        internal ViewIntent(ulong serial, ViewItem item, ViewPose pose)
        {
            Serial = serial;
            Item = item;
            Pose = pose;
        }
    }

    /// <summary>One per explicit DemoCompare session. No Unity, device or backend state.</summary>
    public sealed class InputViewMode
    {
        // Vertical FOV recorded in the A1-GRAB reference run (Phoria PC 3.8.2, PR 329).
        public const float ReferenceVerticalFov = 55f;
        private readonly float speed, degreesPerPixel, roomLimit;
        private bool needRelease = true;
        private ulong serial;
        public ViewPose Pose { get; private set; }
        public ViewItem Item { get; private set; }

        public InputViewMode(ViewPose start, float speed, float degreesPerPixel,
            ViewItem initialItem = ViewItem.Marker, float roomLimit = float.PositiveInfinity)
        {
            if (!Finite(start.X) || !Finite(start.Y) || !Finite(start.Z) ||
                !Finite(start.Yaw) || !Finite(start.Pitch) || !Finite(start.VerticalFov) ||
                !Finite(speed) || !Finite(degreesPerPixel) || start.VerticalFov < 1f ||
                start.VerticalFov > 179f || speed < 0f || degreesPerPixel < 0f ||
                !(roomLimit > 0f) || !Enum.IsDefined(typeof(ViewItem), initialItem))
                throw new ArgumentOutOfRangeException(nameof(start), "Invalid camera or movement settings");
            this.speed = speed;
            this.degreesPerPixel = degreesPerPixel;
            start.Pitch = Clamp(start.Pitch, -85f, 85f);
            start.Yaw %= 360f;
            Pose = start;
            Item = initialItem;
            this.roomLimit = roomLimit;
        }

        // Suppress even a press delivered on the frame returning from menu/pause/focus loss.
        public void Disarm() => needRelease = true;

        public ViewIntent? Sample(ViewFrame frame)
        {
            if (frame.Blocked)
            {
                Disarm();
                return null;
            }

            var pose = Pose;
            pose.Yaw = (pose.Yaw + Safe(frame.LookX) * degreesPerPixel) % 360f;
            pose.Pitch = Clamp(pose.Pitch - Safe(frame.LookY) * degreesPerPixel, -85f, 85f);
            double side = Clamp(Safe(frame.Side), -1f, 1f);
            double forward = Clamp(Safe(frame.Forward), -1f, 1f);
            double length = Math.Max(1d, Math.Sqrt(side * side + forward * forward));
            double distance = Clamp(Safe(frame.Seconds), 0f, 0.1f) * speed / length;
            double yaw = pose.Yaw * Math.PI / 180d;
            pose.X += (float)((side * Math.Cos(yaw) + forward * Math.Sin(yaw)) * distance);
            pose.Z += (float)((forward * Math.Cos(yaw) - side * Math.Sin(yaw)) * distance);
            pose.X = Clamp(pose.X, -roomLimit, roomLimit);
            pose.Z = Clamp(pose.Z, -roomLimit, roomLimit);
            Pose = pose;

            if (frame.Select is ViewItem.Marker or ViewItem.Probe or ViewItem.Shot)
                Item = frame.Select.Value;

            // Pressed is the device edge, not the held level: a down/up between frames still counts once.
            bool emit = !needRelease && frame.Pressed;
            needRelease = frame.Held;
            return emit ? new ViewIntent(checked(++serial), Item, pose) : (ViewIntent?)null;
        }

        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static float Safe(float v) => Finite(v) ? v : 0f;
        private static float Clamp(float v, float low, float high) => Math.Max(low, Math.Min(high, v));
    }
}
