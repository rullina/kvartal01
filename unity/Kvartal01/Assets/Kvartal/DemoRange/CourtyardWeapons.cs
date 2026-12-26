using System;
using Kvartal.DemoPistol;
using Kvartal.Weapons;
using UnityEngine;
using Rig = Kvartal.FpsViewmodelLab.FpsViewmodelLab;

namespace Kvartal.DemoRange
{
    // The pilot owns the camera. Attach after its Start sets the on-foot FOV.
    public sealed class CourtyardWeapons : IWeaponRig
    {
        readonly Rig rig;
        readonly Camera camera;
        Transform holder;
        float nearClip;

        public CourtyardWeapons(Rig prefab, Camera camera)
        {
            if (!prefab) throw new InvalidOperationException("Courtyard weapon rig missing. Rebuild the game with both FPS packs.");
            this.camera = camera;
            rig = UnityEngine.Object.Instantiate(prefab);
            rig.name = "Courtyard weapons";
            rig.gameObject.SetActive(false);
        }

        public bool Visible => holder && holder.gameObject.activeInHierarchy &&
            rig.GetComponentInChildren<SkinnedMeshRenderer>() != null;

        public WeaponOptions Timings(WeaponSlot slot) => new WeaponOptions
        {
            ReloadClipSeconds = rig.Duration((int)slot, Rig.Action.Secondary),
            ReloadFullClipSeconds = rig.Duration((int)slot, Rig.Action.EmptyReload)
        };

        public void Select(WeaponSlot slot) => rig.SelectItem((int)slot);
        public void Fire() => rig.Play(Rig.Action.Primary);
        public void Reload(bool empty) => rig.Play(empty ? Rig.Action.EmptyReload : Rig.Action.Secondary);
        public float Swing() => rig.Swing();
        public void SetBaseFieldOfView(float verticalDegrees) => rig.SetBaseFieldOfView(verticalDegrees);

        public void Show(bool visible)
        {
            if (!camera || !rig) return;
            if (visible)
            {
                if (!holder)
                {
                    holder = rig.Attach(camera);
                    rig.gameObject.SetActive(true);
                }
                nearClip = camera.nearClipPlane;
                camera.nearClipPlane = .015f;
                holder.gameObject.SetActive(true);
            }
            else if (holder && holder.gameObject.activeSelf)
            {
                rig.CancelMotion();
                holder.gameObject.SetActive(false);
                camera.nearClipPlane = nearClip;
            }
        }
    }
}
