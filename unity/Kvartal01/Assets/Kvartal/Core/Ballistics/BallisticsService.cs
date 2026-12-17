using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Фасад Ballistics (IBallisticsService) поверх BulletSimulator: пули летят в симуляторе,
    /// выстрелы и попадания уходят в шину GameEvents (ShotFired, HitLanded) вместо сигналов discharged и hit_landed.
    /// Ставится в Bootstrap: Services.Install((IBallisticsService)new BallisticsService(simulator)).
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
