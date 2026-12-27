using Kvartal.Weapons;
using UnityEngine;

namespace Kvartal.DemoPistol
{
    public sealed partial class D1Loop
    {
        /// <summary>Magazine weapon in a slot, or null for the knife or a missing rig.</summary>
        public MagazineWeapon GunOf(WeaponSlot slot) =>
            slot == WeaponSlot.M1911 ? (MagazineWeapon)Weapon : slot == WeaponSlot.AKX200 ? rifle : null;

        public void Restore(WeaponSlot slot)
        {
            if (rig == null || slot == Selected) return;
            Gun?.OnHolster();
            swingLeft = 0;
            strikeIn = -1;
            Selected = slot;
            rig.Select(slot);
            if (Enabled) Gun?.OnDraw();
        }
    }

    public sealed partial class D1Session
    {
        public bool TryGetRounds(WeaponSlot slot, out int magazine, out int reserve)
        {
            var gun = loop?.GunOf(slot);
            magazine = gun?.Ammo.Mag ?? 0;
            reserve = gun?.Ammo.Reserve ?? 0;
            return gun != null;
        }

        public void RestoreRounds(WeaponSlot slot, int magazine, int reserve)
        {
            var gun = loop?.GunOf(slot);
            if (gun == null) return;
            gun.Ammo.Cancel();
            gun.Ammo.Mag = Mathf.Clamp(magazine, 0, gun.Ammo.MagSize);
            gun.Ammo.Reserve = Mathf.Max(0, reserve);
        }

        public void RestoreSelected(WeaponSlot slot) => loop?.Restore(slot);
    }
}
