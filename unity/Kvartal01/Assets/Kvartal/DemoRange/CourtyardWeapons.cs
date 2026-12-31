using System;
using Kvartal.Contracts;
using Kvartal.DemoAudio;
using Kvartal.DemoPistol;
using Kvartal.Weapons;
using UnityEngine;
using Rig = Kvartal.FpsViewmodelLab.FpsViewmodelLab;

namespace Kvartal.DemoRange
{
    // The pilot owns the camera. Attach after its Start sets the on-foot FOV.
    public sealed class CourtyardWeapons : IArcheryRig, IGunFlashRig
    {
        readonly Rig rig;
        Transform IGunFlashRig.GunRigRoot => rig.transform;
        readonly Camera camera;
        readonly ArcheryView archery;
        Transform holder;
        WeaponSlot selected;
        bool shown, cocking;
        ISoundHandle pull;
        float nearClip;

        public CourtyardWeapons(Rig prefab, Camera camera)
        {
            if (!prefab) throw new InvalidOperationException("Courtyard weapon rig missing. Rebuild the game with both FPS packs.");
            this.camera = camera;
            rig = UnityEngine.Object.Instantiate(prefab);
            rig.name = "Courtyard weapons";
            rig.gameObject.SetActive(false);
            archery = new ArcheryView(camera);
        }

        bool IsArchery => selected == WeaponSlot.Bow || selected == WeaponSlot.Crossbow;
        public bool Visible => shown && (IsArchery ? archery.Visible :
            holder && holder.gameObject.activeInHierarchy && rig.GetComponentInChildren<SkinnedMeshRenderer>() != null);

        public WeaponOptions Timings(WeaponSlot slot) => new WeaponOptions
        {
            ReloadClipSeconds = rig.Duration((int)slot, Rig.Action.Secondary),
            ReloadFullClipSeconds = rig.Duration((int)slot, Rig.Action.EmptyReload)
        };

        public void Select(WeaponSlot slot)
        {
            if (selected == slot) return;
            StopPull();
            if (IsArchery) archery.Hide();
            selected = slot;
            if (!shown) return;
            if (IsArchery) HideRig();
            else ShowRig();
        }

        public void PresentArchery(bool aiming, float draw01, bool loaded, float reload01, bool fired)
        {
            if (!shown || !IsArchery) return;
            bool bolt = selected == WeaponSlot.Crossbow;
            archery.Present(bolt, aiming, draw01, loaded, reload01, fired);
            bool loading = !fired && (bolt ? reload01 >= 0 : draw01 > 0 && draw01 < 1);
            if (cocking && !loading) StopPull();
            if (Services.Sfx is CombatAudio audio)
            {
                if (fired) audio.PlayArchery(bolt, true);
                else if (loading && !cocking) pull = audio.PlayArchery(bolt, false);
            }
            cocking = loading;
        }

        void StopPull()
        {
            pull?.Stop();
            pull = null;
            cocking = false;
        }

        public void Fire() => rig.Play(Rig.Action.Primary);
        public void Reload(bool empty) => rig.Play(empty ? Rig.Action.EmptyReload : Rig.Action.Secondary);
        public float Swing() => rig.Swing();
        public void SetBaseFieldOfView(float verticalDegrees) => rig.SetBaseFieldOfView(verticalDegrees);

        public void Show(bool visible)
        {
            if (shown == visible) return;
            shown = visible;
            if (visible)
            {
                nearClip = camera.nearClipPlane;
                camera.nearClipPlane = .015f;
                if (!IsArchery) ShowRig();
            }
            else
            {
                StopPull();
                HideRig();
                archery.Hide();
                if (camera) camera.nearClipPlane = nearClip;
            }
        }

        void ShowRig()
        {
            if (!holder)
            {
                holder = rig.Attach(camera);
                rig.gameObject.SetActive(true);
            }
            holder.gameObject.SetActive(true);
            rig.SelectItem((int)selected);
        }

        void HideRig()
        {
            if (!holder || !holder.gameObject.activeSelf) return;
            if (rig) rig.CancelMotion();
            holder.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            Show(false);
            archery.Dispose();
            if (holder) UnityEngine.Object.Destroy(holder.gameObject);
            else if (rig) UnityEngine.Object.Destroy(rig.gameObject);
        }
    }
}
