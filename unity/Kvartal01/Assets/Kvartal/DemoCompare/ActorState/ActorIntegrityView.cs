using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.DemoCompare.ActorState
{
    // No startup hook. The isolated DemoCompare host owns the lifetime of this component.
    [DisallowMultipleComponent]
    public sealed class ActorIntegrityView : MonoBehaviour
    {
        sealed class Appearance
        {
            public Renderer Intact;
            public Renderer Variant;
            public bool Valid => Intact != null && Variant != null;
            public bool Applied;

            public void ShowVariant()
            {
                Intact.enabled = false;
                Variant.enabled = true;
                Applied = true;
            }

            public void Restore()
            {
                if (!Applied) return;
                if (Intact != null) Intact.enabled = true;
                if (Variant != null) Variant.enabled = false;
                Applied = false;
            }
        }

        readonly Dictionary<string, Appearance> appearances =
            new Dictionary<string, Appearance>(StringComparer.Ordinal);
        readonly ActorIntegrity ledger = new ActorIntegrity();

        public IntegrityResult LastResult { get; private set; }
        public void ConfigureOptions(bool visualVariant, bool nativeDetachment) =>
            ledger.ConfigureOptions(visualVariant, nativeDetachment);
        public PartIntegrity GetPartState(string partId) => ledger.GetPartState(partId);

        // The scene supplies two dedicated renderers; no material or physics component is changed.
        public bool BindVisual(string partId, Renderer intact, Renderer variant)
        {
            if (string.IsNullOrWhiteSpace(partId) || intact == null || variant == null ||
                intact == variant || appearances.ContainsKey(partId) || !intact.enabled || variant.enabled)
                return false;
            foreach (var pair in appearances.Values)
                if (intact == pair.Intact || intact == pair.Variant ||
                    variant == pair.Intact || variant == pair.Variant) return false;
            appearances.Add(partId, new Appearance { Intact = intact, Variant = variant });
            return true;
        }

        public IntegrityResult Apply(string eventId, string partId, bool accepted,
            IntegrityMode requested, bool sdkSupportsDetachment, bool sdkConfirmedDetachment,
            bool backendReportedUnsupported = false)
        {
            Appearance appearance = null;
            if (partId != null) appearances.TryGetValue(partId, out appearance);
            LastResult = ledger.Apply(eventId, partId, accepted, requested,
                sdkSupportsDetachment, sdkConfirmedDetachment, appearance != null && appearance.Valid,
                backendReportedUnsupported);
            if (LastResult == IntegrityResult.VisualApplied)
                appearance.ShowVariant();
            else if (LastResult == IntegrityResult.Unsupported ||
                     LastResult == IntegrityResult.NotConfirmed ||
                     LastResult == IntegrityResult.UnavailableVisual)
                Debug.LogWarning($"[DemoCompare/ActorState] {LastResult}: event={eventId}, part={partId}, mode={requested}", this);
            // NativeRecorded means the active SDK ALREADY detached this part. Do not hide it,
            // add a Rigidbody, move a Transform, or make the visual variant stand in for it.
            return LastResult;
        }

        public void ResetState()
        {
            foreach (var pair in appearances.Values) pair.Restore();
            ledger.ResetState();
            LastResult = IntegrityResult.None;
        }

        void OnDestroy() => ResetState();
    }
}
