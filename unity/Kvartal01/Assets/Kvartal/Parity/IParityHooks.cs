using System.Collections;

namespace Kvartal.Parity
{
    /// <summary>
    /// The Unity world supplies time of day and per-point setup (school lighting, doors, fire, helicopter).
    /// Implement on a scene MonoBehaviour (U-21 SetTimeOfDay, U-22/U-24/U-25/U-53 Prep). Without hooks,
    /// capture the frame as is and record omissions in metrics.json. Once Kvartal.Contracts (U-00)
    /// is available, move this interface there.
    /// </summary>
    public interface IParityHooks
    {
        /// <summary>Godot sky.set_time(k) uses 0 … 1. Freeze the sky during capture.</summary>
        void SetTimeOfDay(float k);

        /// <summary>Prepare the point by prep.id from points.json. True means ready. The coroutine may wait several frames.</summary>
        IEnumerator Prep(ParityPoint point, System.Action<bool> done);
    }
}
