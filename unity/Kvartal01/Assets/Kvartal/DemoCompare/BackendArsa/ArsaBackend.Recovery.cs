using System;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendArsa
{
    public sealed partial class ArsaBackend
    {
        // Call between steps. A later Tune or Reset restores the configured policy.
        public Reply SetRecovery(bool enabled)
        {
            if (!Live) return Invalid("No active ARSA world.");
            if (!appliedBody.HasValue)
            {
                // Lab::new and Tuning::new initialize the standard profile to these exact values.
                if (tuning == null) appliedBody = (1.78f,75f,1f,auto != 0);
                else return Reject(Status.Unsupported, "Changing ARSA recovery requires a successful body tune.");
            }

            var body = appliedBody.Value;
            if (body.autoGetUp == enabled) return Reply.Accept();
            try
            {
                if (Sandbox.kda_tune_body(world, body.height, body.mass, body.muscle, (byte)(enabled ? 1 : 0)) != 1)
                {
                    appliedBody = null;
                    return Reject(Status.Failed, "ARSA rejected the recovery change.");
                }
            }
            catch (Exception e) when (LoadError(e)) { return Unavailable(e); }

            body.autoGetUp = enabled;
            appliedBody = body;
            return Reply.Accept();
        }
    }
}
