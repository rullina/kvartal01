using System;
using System.Collections.Generic;

namespace Kvartal.DemoCompare.ActorState
{
    public enum IntegrityMode { None, VisualOnly, NativeDetachment }

    public enum IntegrityResult
    {
        None, Rejected, InvalidEvent, Disabled, Duplicate, UnavailableVisual,
        Unsupported, NotConfirmed, Unchanged, VisualApplied, NativeRecorded
    }

    // IDs come from the active backend, never from animation, input or a Unity collision.
    public readonly struct PartIntegrity
    {
        public readonly string VisualEventId;
        public readonly string NativeEventId;
        public bool HasVisualVariant => VisualEventId != null;
        public bool HasNativeDetachment => NativeEventId != null;

        internal PartIntegrity(string visual, string native)
        {
            VisualEventId = visual;
            NativeEventId = native;
        }
    }

    // Exactly one ledger per mannequin in the current backend session.
    public sealed class ActorIntegrity
    {
        readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, PartIntegrity> parts =
            new Dictionary<string, PartIntegrity>(StringComparer.Ordinal);

        public bool VisualEnabled { get; private set; }
        public bool NativeEnabled { get; private set; }

        public void ConfigureOptions(bool visualVariant, bool nativeDetachment)
        {
            VisualEnabled = visualVariant;
            NativeEnabled = nativeDetachment;
        }

        public PartIntegrity GetPartState(string partId)
        {
            return partId != null && parts.TryGetValue(partId, out var value) ? value : default;
        }

        // visualAvailable means a licensed/authored appearance is actually bound.
        // sdkConfirmedDetachment must describe THIS event, not just a capability flag.
        public IntegrityResult Apply(string eventId, string partId, bool accepted,
            IntegrityMode requested, bool sdkSupportsDetachment, bool sdkConfirmedDetachment,
            bool visualAvailable, bool backendReportedUnsupported = false)
        {
            if (!accepted)
                return backendReportedUnsupported ? IntegrityResult.Unsupported : IntegrityResult.Rejected;
            if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(partId))
                return IntegrityResult.InvalidEvent;
            if (!seen.Add(eventId)) return IntegrityResult.Duplicate;

            PartIntegrity old = GetPartState(partId);
            switch (requested)
            {
                case IntegrityMode.None:
                    return IntegrityResult.Disabled;
                case IntegrityMode.VisualOnly:
                    if (!VisualEnabled) return IntegrityResult.Disabled;
                    if (!visualAvailable) return IntegrityResult.UnavailableVisual;
                    if (old.HasVisualVariant) return IntegrityResult.Unchanged;
                    parts[partId] = new PartIntegrity(eventId, old.NativeEventId);
                    return IntegrityResult.VisualApplied;
                case IntegrityMode.NativeDetachment:
                    if (!NativeEnabled) return IntegrityResult.Disabled;
                    if (!sdkSupportsDetachment) return IntegrityResult.Unsupported;
                    if (!sdkConfirmedDetachment) return IntegrityResult.NotConfirmed;
                    if (old.HasNativeDetachment) return IntegrityResult.Unchanged;
                    parts[partId] = new PartIntegrity(old.VisualEventId, eventId);
                    return IntegrityResult.NativeRecorded;
                default:
                    return IntegrityResult.Unsupported;
            }
        }

        public void ResetState()
        {
            seen.Clear();
            parts.Clear();
            // The active user preset survives reset. Reset never turns an option on.
        }
    }
}
