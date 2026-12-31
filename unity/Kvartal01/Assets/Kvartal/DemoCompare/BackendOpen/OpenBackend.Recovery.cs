using Kvartal.DemoCompare.Contracts;

namespace Kvartal.DemoCompare.BackendOpen
{
    public sealed partial class OpenBackend
    {
        // Main thread, between steps. This policy belongs to the backend, even across Reset or Tune.
        public Reply SetRecovery(bool enabled)
        {
            if (!Live) return Invalid("No active Open Delirium++ world.");
            recoveryEnabled = enabled;
            if (!enabled)
            {
                // The native body is still lying. FinishRise would replace it with a standing one.
                DiscardPreparation();
                rising = 0;
                still = 0;
            }
            return Reply.Accept();
        }
    }
}
