using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Kvartal.DemoRange.Editor")]

namespace Kvartal.DemoRange
{
    // Created only by the explicit local staging command. Never serialize vendor behaviours.
    internal sealed class LocalCrossbowArt : ScriptableObject
    {
        internal const string Key = "Kvartal/LocalCrossbow";
        [Serializable]
        internal struct Pair
        {
            public AnimationClip weapon, arms;
            public float Seconds => weapon.length;
            public void Sample(GameObject model, GameObject hands, float phase)
            {
                weapon.SampleAnimation(model, phase * weapon.length);
                arms.SampleAnimation(hands, phase * arms.length);
            }
        }

        public GameObject equipment, sleeves;
        public Material finish, fabric;
        public Pair[] clips;
        public Vector3 anchor;
        public Quaternion alignment = Quaternion.identity;
        public float reveal;
        public string boltPath;

        internal static string ClipName(CrossbowPlayback.Take take, bool arms) =>
            (arms ? "Arm_Crossbow_" : "Crossbow_") + take + "_";

        internal bool Valid()
        {
            if (!equipment || !sleeves || !finish || !fabric || string.IsNullOrEmpty(boltPath) ||
                !(reveal > 0 && reveal < 1) || clips == null || clips.Length != (int)CrossbowPlayback.Take.Reload + 1)
                return false;
            for (int i = 0; i < clips.Length; i++)
            {
                var take = (CrossbowPlayback.Take)i;
                if (!Matches(clips[i].weapon, take, false) || !Matches(clips[i].arms, take, true)) return false;
            }
            return Model(equipment, false, boltPath) && Model(sleeves, true, null);
        }

        static bool Matches(AnimationClip clip, CrossbowPlayback.Take take, bool arms) =>
            clip && clip.legacy && clip.length > 0 && clip.name == ClipName(take, arms);

        static bool Model(GameObject model, bool hands, string path)
        {
            // Check before Instantiate so a prefab with callbacks can never run.
            foreach (var c in model.GetComponentsInChildren<Component>(true))
                if (!(c is Transform || c is MeshFilter || c is MeshRenderer ||
                      c is SkinnedMeshRenderer || c is Animator a && !a.runtimeAnimatorController)) return false;
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length != 2) return false;
            foreach (var renderer in renderers)
            {
                var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                    renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh || mesh.vertexCount == 0) return false;
                if (hands && !renderer.name.StartsWith("Arm_Standard", StringComparison.Ordinal)) return false;
            }
            if (hands) return true;
            if (renderers[0].name != "Crossbow" && renderers[1].name != "Crossbow") return false;
            var bolt = model.transform.Find(path);
            return bolt && bolt.name == "Crossbow_Arrow" && bolt.GetComponent<Renderer>();
        }
    }

    internal sealed class LocalCrossbowView
    {
        readonly LocalCrossbowArt art;
        readonly CrossbowPlayback playback = new();
        readonly GameObject equipment, sleeves;
        readonly Transform mount;
        readonly Renderer bolt;
        internal readonly Transform Root;
        internal bool Visible => Root && Root.gameObject.activeInHierarchy;

        internal LocalCrossbowView(Camera camera, LocalCrossbowArt source)
        {
            art = source;
            Root = new GameObject("Local crossbow").transform;
            Root.gameObject.SetActive(false);
            Root.SetParent(camera.transform, false);
            mount = new GameObject("Art pivot").transform;
            mount.SetParent(Root, false);
            equipment = Bind(art.equipment, art.finish);
            sleeves = Bind(art.sleeves, art.fabric);
            bolt = equipment.transform.Find(art.boltPath).GetComponent<Renderer>();
        }

        GameObject Bind(GameObject template, Material material)
        {
            var instance = Object.Instantiate(template, mount, false);
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }
            instance.SetActive(true);
            return instance;
        }

        float Duration(CrossbowPlayback.Take take) => art.clips[(int)take].Seconds;

        internal void Present(float fov, bool aiming, bool loaded, float reload, bool fired, float dt)
        {
            playback.Step(aiming, loaded, reload, fired, dt,
                Duration(CrossbowPlayback.Take.Equip), Duration(CrossbowPlayback.Take.Idle),
                Duration(CrossbowPlayback.Take.Fire), Duration(CrossbowPlayback.Take.AimFire), art.reveal);
            if (!Root.gameObject.activeSelf) Root.gameObject.SetActive(true);
            art.clips[(int)playback.Pose].Sample(equipment, sleeves, playback.Phase);
            bolt.enabled = playback.ShowBolt;
            float xy = .24f * Mathf.Tan(fov * Mathf.Deg2Rad * .5f) / Mathf.Tan(35 * Mathf.Deg2Rad);
            Root.localScale = new Vector3(xy, xy, .24f);
            var aim = playback.Aim;
            var rotation = Quaternion.Euler(0, -8 * (1 - aim), 0) * art.alignment;
            var centre = Vector3.Lerp(new Vector3(.141f,-.164f,.635f), new Vector3(0,-.077f,.554f), aim);
            mount.SetLocalPositionAndRotation(centre - rotation * art.anchor, rotation);
        }

        internal void Hide()
        {
            playback.Reset();
            if (Root && Root.gameObject.activeSelf) Root.gameObject.SetActive(false);
        }
    }
}
