using Kvartal.Core.Ballistics;

namespace Kvartal.Weapons.Sandbox
{
    // One session owns its simulator. The same world/contract path is used by the scene and tests.
    public sealed class SandboxPistolSession
    {
        public BulletSimulator Simulator { get; } = new BulletSimulator();
        public PmWeapon Weapon { get; }

        public SandboxPistolSession(IWeaponUser user, IRandom random)
        {
            Weapon = new PmWeapon(user, new SimulatorSink(Simulator), random,
                new WeaponOptions { HasViewModel = false });
            Weapon.OnDraw();
        }

        public void Frame(bool triggerDown, bool reloadDown, double dt)
        {
            if (reloadDown) Weapon.Reload();
            if (triggerDown) Weapon.Trigger();
            Weapon.Process(dt);
        }

        public void Physics(double dt, IBulletWorld world)
        {
            Weapon.PhysicsStep(dt);
            Simulator.Step(dt, world);
        }
    }
}
