using System;
using System.Collections.Generic;
using Kvartal.DemoCompare.Host;

sealed class Probe : IDisposable
{
    readonly Action release;
    public Probe(Action release) { this.release = release; }
    public void Dispose() { release(); }
}
static class Program
{
    static int checks;
    static void Check(bool result, string what)
    {
        if (!result) throw new Exception(what);
        ++checks;
    }

    static void Main()
    {
        Check(!RoomLaunch.Requested(null), "null args");
        Check(!RoomLaunch.Requested(Array.Empty<string>()), "ordinary launch");
        Check(!RoomLaunch.Requested(new[] { "-kvDuo" }), "duo");
        Check(!RoomLaunch.Requested(new[] { "-kvDuo", RoomLaunch.Flag }), "duo wins ambiguous launch");
        Check(!RoomLaunch.Requested(new[] { "-kvI13", RoomLaunch.Flag }), "I13 wins ambiguous launch");
        Check(!RoomLaunch.Requested(new[] { "-kvDemoCompareBad" }), "exact flag");
        Check(RoomLaunch.Requested(new[] { "game", RoomLaunch.Flag }), "opt in");

        var calls = new List<string>();
        HostSelection s = null;
        ulong live = 0;
        int cleared = 0;
        bool missing = false;
        s = new HostSelection((choice, token) =>
        {
            calls.Add("open:" + choice); live = token;
            Check(!s.Accepts(token), "reject during init");
            if (missing) throw new DllNotFoundException("SDK absent");
            return new RoomLease(choice, choice + "-test-only", "probe", new Probe(() =>
            {
                Check(!s.Accepts(token), "invalidate before disposal");
                calls.Add("release:" + choice);
            }));
        }, () => { calls.Add("clear"); ++cleared; });
        Check(s.Select(BackendChoice.Arsa), "open A");
        ulong tokenA = live;
        Check(s.Accepts(tokenA) && s.SdkSha == "Arsa-test-only", "A metadata from lease");
        Check(s.Select(BackendChoice.Open), "switch A to B");
        Check(!s.Accepts(tokenA) && s.Accepts(live), "late callback rejected");
        Check(string.Join("/", calls) == "clear/open:Arsa/release:Arsa/clear/open:Open", "strict order");
        ulong tokenB = live;
        Check(s.Restart() && !s.Accepts(tokenB) && s.Accepts(live), "restart same backend = new session");
        Check(s.Selected == BackendChoice.Open && s.SdkSha == "Open-test-only", "restart selection");
        s.Fail(tokenB, "late failure");
        Check(s.Accepts(live), "late failure leaves the new session running");
        s.Fail(live, "read failed");
        Check(!s.Available && s.Reason == "read failed", "current failure retires the active session");
        Check(s.Restart(), "manual reset can retry a runtime failure");
        missing = true;
        Check(!s.Select(BackendChoice.Arsa) && s.Selected == BackendChoice.Arsa && !s.Available, "no fallback");
        Check(s.Reason == "SDK absent" && s.Capabilities == null && s.SdkSha == null, "no invented metadata");
        Check(!s.Accepts(live) && cleared >= 4, "failed init clears views + token");
        s.Dispose();
        int count = cleared; s.Dispose();
        Check(count == cleared && !s.Restart(), "close idempotent");
        int wrongDisposed = 0;
        using (var wrong = new HostSelection((c, t) =>
            new RoomLease(BackendChoice.Open, "fake", "", new Probe(() => wrongDisposed++)), () => {}))
        {
            Check(!wrong.Select(BackendChoice.Arsa) && wrongDisposed == 1 && !wrong.Available, "reject wrong backend");
        }
        int opens = 0;
        using (var unsafeHost = new HostSelection((c, t) =>
        {
            opens++; return new RoomLease(c, "fake", "", new Probe(() => throw new Exception("release")));
        }, () => {}))
        {
            Check(unsafeHost.Select(BackendChoice.Arsa), "initial unsafe probe");
            Check(!unsafeHost.Select(BackendChoice.Open) && !unsafeHost.Available, "release failure");
            Check(!unsafeHost.Restart() && opens == 1 && unsafeHost.Reason.Contains("release"), "fail closed");
        }
        int released = 0;
        HostSelection reentrant = null;
        reentrant = new HostSelection((c, t) =>
        {
            reentrant.Dispose(); return new RoomLease(c, "fake", "", new Probe(() => released++));
        }, () => {});
        Check(!reentrant.Select(BackendChoice.Arsa) && released == 1 && !reentrant.Available, "closed during initialization");
        Console.WriteLine($"PASS: {checks} assertions; two simulated owners only, no SDK/Unity run.");
    }
}
