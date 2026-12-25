using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Ballistics facade (IBallisticsService) over BulletSimulator. The simulator handles flight.
    /// GameEvents (ShotFired, HitLanded) replace the discharged and hit_landed signals.
    /// Install in Bootstrap via Services.Install((IBallisticsService)new BallisticsService(simulator)).
    /// </summary>
    public sealed class BallisticsService : IBallisticsService
    {
        readonly BulletSimulator simulator;

        public BallisticsService(BulletSimulator simulator)
        {
            this.simulator = simulator;
            simulator.Discharged += (origin, source) => GameEvents.Publish(new ShotFired(origin, source));
            simulator.HitLanded += info => GameEvents.Publish(new HitLanded(info));
        }

        public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer = false)
            => simulator.Fire(origin, velocity, gravity, drag, damage, source, tracer);

        public void Clear() => simulator.Clear();
    }
}
