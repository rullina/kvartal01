using System;
using Kvartal.DemoCompare.ActorState;

internal static class StateChecks
{
    static int checks;
    static void Eq<T>(T actual, T expected)
    {
        checks++;
        if (!object.Equals(actual, expected))
            throw new Exception($"Check {checks}: expected {expected}, got {actual}");
    }

    static void Main()
    {
        var a = new ActorIntegrity();
        const string part = "panel-a", other = "panel-b";
        Eq(a.Apply("e0", part, true, IntegrityMode.VisualOnly, false, false, true), IntegrityResult.Disabled);
        Eq(a.Apply("n0", part, true, IntegrityMode.NativeDetachment, true, true, true), IntegrityResult.Disabled);
        a.ConfigureOptions(true, true);
        Eq(a.Apply("e0", part, true, IntegrityMode.VisualOnly, false, false, true), IntegrityResult.Duplicate);
        Eq(a.GetPartState(part).HasVisualVariant, false);
        Eq(a.Apply(null, part, false, IntegrityMode.VisualOnly, false, false, true), IntegrityResult.Rejected);
        Eq(a.Apply(null, part, false, IntegrityMode.NativeDetachment, false, false, true, true), IntegrityResult.Unsupported);
        Eq(a.Apply(" ", part, true, IntegrityMode.VisualOnly, false, false, true), IntegrityResult.InvalidEvent);
        Eq(a.Apply("e1", "", true, IntegrityMode.VisualOnly, false, false, true), IntegrityResult.InvalidEvent);
        Eq(a.Apply("unsupported", part, true, IntegrityMode.NativeDetachment, false, true, true), IntegrityResult.Unsupported);
        Eq(a.Apply("unconfirmed", part, true, IntegrityMode.NativeDetachment, true, false, true), IntegrityResult.NotConfirmed);
        Eq(a.Apply("missing", part, true, IntegrityMode.VisualOnly, true, true, false), IntegrityResult.UnavailableVisual);
        Eq(a.GetPartState(part).HasNativeDetachment, false);
        Eq(a.GetPartState(part).HasVisualVariant, false);
        Eq(a.Apply("e1", part, true, IntegrityMode.VisualOnly, false, false, true), IntegrityResult.VisualApplied);
        Eq(a.Apply("e1", other, true, IntegrityMode.NativeDetachment, true, true, true), IntegrityResult.Duplicate);
        Eq(a.GetPartState(other).HasNativeDetachment, false);
        Eq(a.Apply("e2", part, true, IntegrityMode.VisualOnly, false, false, true), IntegrityResult.Unchanged);
        Eq(a.GetPartState(part).VisualEventId, "e1");
        Eq(a.Apply("n1", part, true, IntegrityMode.NativeDetachment, true, true, false), IntegrityResult.NativeRecorded);
        Eq(a.Apply("n2", part, true, IntegrityMode.NativeDetachment, true, true, false), IntegrityResult.Unchanged);
        Eq(a.GetPartState(part).NativeEventId, "n1");
        Eq(a.GetPartState(part).VisualEventId, "e1");
        Eq(a.Apply("moving", part, true, IntegrityMode.None, false, false, true), IntegrityResult.Disabled);
        Eq(a.GetPartState(part).VisualEventId, "e1");
        Eq(a.GetPartState(part).NativeEventId, "n1");
        a.ConfigureOptions(false, true);
        a.ResetState();
        a.ResetState();
        Eq(a.GetPartState(part).HasVisualVariant, false);
        Eq(a.GetPartState(part).HasNativeDetachment, false);
        Eq(a.Apply("e1", part, true, IntegrityMode.VisualOnly, true, true, true), IntegrityResult.Disabled);
        Eq(a.Apply("n1", part, true, IntegrityMode.NativeDetachment, true, true, false), IntegrityResult.NativeRecorded);
        Console.WriteLine($"ActorIntegrity: {checks} checks passed.");
    }
}
