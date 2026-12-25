using System;

namespace Kvartal.DemoCompare.Host
{
    // Arena: both engines at once, side by side.
    public enum BackendChoice { Arsa, Open, Arena }

    // Host-owned resource lifetime only. Command, pose, event and capability semantics belong to B1.
    // The future composition root wraps an already initialized, independently owned B1 session.
    public sealed class RoomLease : IDisposable
    {
        public BackendChoice Backend { get; }
        public string SdkSha { get; }
        public string Capabilities { get; }
        private IDisposable owner;

        public RoomLease(BackendChoice backend, string sdkSha, string capabilities, IDisposable owner)
        {
            Backend = backend;
            SdkSha = sdkSha;
            Capabilities = capabilities;
            this.owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        public void Dispose()
        {
            var release = owner;
            owner = null;
            release?.Dispose();
        }
    }

    // All calls, including acceptance of queued callbacks, are made on the Unity main thread.
    public sealed class HostSelection : IDisposable
    {
        readonly Func<BackendChoice, ulong, RoomLease> open;
        readonly Action clearPresentation;
        RoomLease current;
        ulong generation;
        bool busy, closed, unsafeToOpen;

        public BackendChoice Selected { get; private set; }
        public bool Available => current != null && !busy && !closed;
        public string SdkSha => Available ? current.SdkSha : null;
        public string Capabilities => Available ? current.Capabilities : null;
        public string Reason { get; private set; } = "Not started.";

        public HostSelection(Func<BackendChoice, ulong, RoomLease> open, Action clearPresentation)
        {
            this.open = open ?? throw new ArgumentNullException(nameof(open));
            this.clearPresentation = clearPresentation ?? throw new ArgumentNullException(nameof(clearPresentation));
        }

        public bool Accepts(ulong session) => Available && generation == session;

        public bool Select(BackendChoice choice)
        {
            if (choice != BackendChoice.Arsa && choice != BackendChoice.Open && choice != BackendChoice.Arena)
                throw new ArgumentOutOfRangeException(nameof(choice));
            if (closed || unsafeToOpen || busy) return false;
            busy = true;
            try
            {
                Selected = choice;
                if (!Retire() || closed) return false;
                generation = checked(generation + 1);
                // Factory owns any partially acquired resources until it returns successfully.
                current = open(choice, generation);
                if (closed) throw new ObjectDisposedException(nameof(HostSelection));
                if (current == null) throw new InvalidOperationException("The adapter returned no session.");
                if (current.Backend != choice)
                    throw new InvalidOperationException("The adapter returned the wrong backend. Substitution is forbidden.");
                Reason = null;
                return true;
            }
            catch (Exception ex)
            {
                string error = ex.Message;
                if (Retire()) Reason = error;
                return false;
            }
            finally { busy = false; }
        }

        bool Retire()
        {
            var old = current;
            current = null; // Reject events before touching presentation or calling native disposal.
            string error = null;
            try { old?.Dispose(); }
            catch (Exception ex) { error = "Failed to dispose the backend: " + ex.Message; }
            try { clearPresentation(); }
            catch (Exception ex) { error = (error == null ? "" : error + " ") + "Failed to reset the view: " + ex.Message; }
            if (error == null) return true;
            Reason = error;
            unsafeToOpen = true;
            return false;
        }

        public bool Restart() => Select(Selected);

        public void Fail(ulong session, string reason)
        {
            if (!Accepts(session)) return;
            busy = true;
            try { if (Retire()) Reason = reason; }
            finally { busy = false; }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            if (!busy) Retire();
        }
    }

    public static class RoomLaunch
    {
        public const string Flag = "-kvDemoCompare";
        public static bool Requested(string[] args)
        {
            if (args == null) return false;
            return Array.IndexOf(args, Flag) >= 0 && Array.IndexOf(args, "-kvDuo") < 0 &&
                   Array.IndexOf(args, "-kvI13") < 0;
        }
    }
}
