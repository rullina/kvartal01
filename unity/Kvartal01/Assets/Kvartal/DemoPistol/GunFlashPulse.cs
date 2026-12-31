namespace Kvartal.DemoPistol
{
    // Age starts at the discharge, including on slow frames. Never resume a hidden pulse.
    internal sealed class GunFlashPulse
    {
        public WeaponSlot Slot { get; private set; }
        public bool Active { get; private set; }
        public float Radius => Slot == WeaponSlot.M1911 ? .055f : .08f;
        double started;

        public void Fire(WeaponSlot slot, double now)
        {
            Active = slot == WeaponSlot.M1911 || slot == WeaponSlot.AKX200;
            Slot = slot;
            started = now;
        }

        public void Cancel() => Active = false;

        public float Sample(WeaponSlot selected, double now, bool ready)
        {
            double age = now - started;
            double duration = Slot == WeaponSlot.M1911 ? .037 : .046;
            if (!Active || !ready || Slot != selected || age < 0 || age >= duration)
            {
                Cancel();
                return 0;
            }
            return (float)(1 - age / duration);
        }
    }
}
