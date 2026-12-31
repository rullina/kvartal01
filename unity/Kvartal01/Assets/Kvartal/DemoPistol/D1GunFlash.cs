using ReplayWindow = Kvartal.Contracts.ReplayWindow;
using System;
using System.Runtime.CompilerServices;
using Kvartal.Core.Ballistics;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: InternalsVisibleTo("Kvartal.DemoPistol.EditMode")]

namespace Kvartal.DemoPistol
{
    public interface IGunFlashRig
    {
        Transform GunRigRoot { get; }
    }

    // NivaPilot samples the shot at -10, then the FPS rig poses the gun at 0.
    [DefaultExecutionOrder(20), DisallowMultipleComponent]
    internal sealed class D1GunFlash : MonoBehaviour
    {
        readonly GunFlashPulse pulse = new GunFlashPulse();
        readonly Collider[] contacts = new Collider[16];
        D1Session session;
        UnityBulletWorld world;
        Muzzle pistol, carbine;
        MeshRenderer flash;
        Mesh quad;
        Material material;
        float roll;

        internal void Bind(D1Session owner, UnityBulletWorld collision, Transform rig)
        {
            session = owner;
            world = collision;
            Transform mount = null;
            foreach (var node in rig.GetComponentsInChildren<Transform>(true))
                if (node.name == "Gun Mount") { mount = node; break; }
            if (!mount) throw new InvalidOperationException("Courtyard weapons require Gun Mount.");
            pistol = new Muzzle(mount.Find("M1911"));
            carbine = new Muzzle(mount.Find("AKX200"));

            var shader = Resources.Load<Shader>("D1GunFlash");
            if (!shader || (Application.isPlaying && !shader.isSupported))
                throw new InvalidOperationException("D1GunFlash requires URP.");
            material = new Material(shader);
            quad = new Mesh
            {
                name = "Muzzle flash",
                vertices = new[] { new Vector3(-1,-1), new Vector3(-1,1), new Vector3(1,1), new Vector3(1,-1) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var obj = new GameObject("Courtyard muzzle flash");
            obj.AddComponent<MeshFilter>().sharedMesh = quad;
            flash = obj.AddComponent<MeshRenderer>();
            flash.enabled = false;
            flash.sharedMaterial = material;
            flash.shadowCastingMode = ShadowCastingMode.Off;
            flash.receiveShadows = false;
        }

        internal void Fire(WeaponSlot slot)
        {
            pulse.Fire(slot, Time.timeAsDouble);
            roll = (roll + 137.5f) % 360f;
        }

        void LateUpdate()
        {
            if (!session || !session.FlashViewReady)
            {
                if (pulse.Active) Hide();
                return;
            }
            // Prepare each skin on its first visible frame, normally during draw.
            var muzzle = session.Selected == WeaponSlot.M1911 ? pistol : carbine;
            if (session.Selected == WeaponSlot.M1911 || session.Selected == WeaponSlot.AKX200)
                muzzle.Prepare();
            if (!pulse.Active) return;
            float strength = pulse.Sample(session.Selected, Time.timeAsDouble,
                Time.timeScale > 0f && ReplayWindow.Focused);
            if (strength <= 0 || !muzzle.Visible)
            {
                Hide();
                return;
            }

            var camera = session.FlashCamera.transform;
            var center = muzzle.Center;
            if (!Clear(world, contacts, camera.position, center, pulse.Radius))
            {
                Hide();
                return;
            }
            flash.gameObject.layer = muzzle.Layer;
            flash.transform.SetPositionAndRotation(center, camera.rotation * Quaternion.AngleAxis(roll, Vector3.forward));
            flash.transform.localScale = Vector3.one * (pulse.Radius * (.65f + .35f * strength));
            material.SetFloat("_Intensity", strength);
            flash.enabled = true;
        }

        // Include thin triggers and both endpoints. Cover only hides the effect, never changes a shot.
        internal static bool Clear(UnityBulletWorld world, Collider[] contacts, Vector3 eye, Vector3 center, float radius)
        {
            int count = Physics.OverlapCapsuleNonAlloc(eye, center, radius, contacts, world.mask,
                QueryTriggerInteraction.Collide);
            if (count == contacts.Length) return false;
            for (int i = 0; i < count; i++)
                if (contacts[i] != world.ignoredCollider && !contacts[i].transform.IsChildOf(world.playerRoot))
                    return false;
            return true;
        }

        internal void Hide()
        {
            pulse.Cancel();
            if (flash) flash.enabled = false;
        }

        void OnDisable() => Hide();

        void OnDestroy()
        {
            if (flash) ArrowArt.Release(flash.gameObject);
            ArrowArt.Release(quad);
            ArrowArt.Release(material);
        }

        // The imported guns have no muzzle socket. Sample the front rim once, before the first shot.
        // Keep the anchor in root-bone space so recoil, camera motion and FOV scaling move it together.
        sealed class Muzzle
        {
            readonly SkinnedMeshRenderer skin;
            readonly Transform bone;
            Vector3 tip;
            bool prepared;
            public int Layer => skin.gameObject.layer;
            public bool Visible => skin && skin.enabled && skin.gameObject.activeInHierarchy && bone;
            public Vector3 Center => bone.TransformPoint(tip);

            public Muzzle(Transform gun)
            {
                skin = gun ? gun.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
                if (!skin || !skin.rootBone || !skin.sharedMesh)
                    throw new InvalidOperationException("Missing skinned courtyard gun.");
                bone = skin.rootBone;
            }

            public void Prepare()
            {
                if (prepared || !Visible) return;
                // Both gun meshes point along -Y in renderer space (FpsViewmodelLabChecks).
                // The imported meshes are not CPU-readable in the player.
                var snapshot = new Mesh();
                try
                {
                    skin.BakeMesh(snapshot, false);
                    snapshot.RecalculateBounds();
                    Vector3 rim = FrontRim(snapshot.vertices, snapshot.bounds);
                    tip = bone.InverseTransformPoint(skin.transform.TransformPoint(rim));
                    prepared = true;
                }
                finally { ArrowArt.Release(snapshot); }
            }
        }

        internal static Vector3 FrontRim(Vector3[] vertices, Bounds bounds)
        {
            float front = bounds.min.y;
            float limit = front + bounds.size.y * .01f;
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            foreach (var point in vertices)
            {
                if (point.y > limit) continue;
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            if (min.y > max.y || !(bounds.size.y > 0))
                throw new InvalidOperationException("Empty courtyard gun skin.");
            var center = (min + max) * .5f;
            center.y = front;
            return center;
        }
    }
}
