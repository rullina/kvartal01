using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

namespace Kvartal.FpsViewmodelLab
{
    [DisallowMultipleComponent]
    public sealed class FpsViewmodelLab : MonoBehaviour
    {
        public enum Action { Primary, Secondary, EmptyReload }

        [Serializable]
        public sealed class Motion
        {
            public AnimationClip hands;
            public AnimationClip weapon;
            public AudioClip sound;
            [FormerlySerializedAs("cameraKick")] public float recoilDegrees;
            public float minimumDuration;

            public float Duration => Mathf.Max(minimumDuration,
                Mathf.Max(hands ? hands.length : 0f, weapon ? weapon.length : 0f));
        }

        [Serializable]
        public sealed class Item
        {
            public string label;
            public GameObject weapon;
            public Motion idle;
            public Motion primary;
            public Motion secondary;
            public Motion emptyReload;
            public bool usesKnifeRig;
            public bool automatic;
            public Motion[] attacks;
        }

        [SerializeField] private GameObject hands;
        [SerializeField] private GameObject knifeRig;
        [SerializeField] private Transform knifeSocket;
        [SerializeField] private Transform knifeMount;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private AudioSource playback;
        [SerializeField] private Item[] items;
        // A host room owns input, the camera and the HUD. eye is where the stand camera stood.
        [SerializeField] private bool roomRig;
        [SerializeField] private Vector3 eye;

        private BonePose[] handsRest;
        private BonePose[] knifeRest;
        private BonePose[][] weaponRest;
        private BonePose[] gunRoots;
        private Binding[] bindings;
        private Transform knifeGrip;
        private Transform knifeRing;
        private Quaternion cameraRest;
        private int selected = -1;
        private Motion motion;
        private double startedAt;
        private bool pendingShot;
        private Transform holder;
        private Vector3 holderScale = Vector3.one;
        private float framedFov;
        private int nextAttack;

        // A host room animates in game time, so a pause holds the hands with everything else.
        private double Clock => roomRig ? Time.timeAsDouble : Time.unscaledTimeAsDouble;

        public int SelectedIndex => selected;
        public bool IsPlaying => motion != null;

        public void Configure(GameObject sharedHands, GameObject sourceRig, Transform socket,
            Transform mount, Camera camera, AudioSource audioSource, Item[] choices)
        {
            hands = sharedHands;
            knifeRig = sourceRig;
            knifeSocket = socket;
            knifeMount = mount;
            previewCamera = camera;
            playback = audioSource;
            items = choices;
        }

        public void ConfigureForRoom(Vector3 cameraEye)
        {
            roomRig = true;
            eye = cameraEye;
            previewCamera = null;
        }

        /// <summary>Hang the viewmodel on a host camera. The art is framed for 80 degrees vertical,
        /// so a holder narrows it sideways and upwards to keep the same size on screen.</summary>
        public Transform Attach(Camera camera)
        {
            previewCamera = camera;
            holder = new GameObject("Viewmodel").transform;
            holder.SetParent(camera.transform, false);
            transform.SetParent(holder, false);
            transform.SetLocalPositionAndRotation(-eye, Quaternion.identity);
            framedFov = 0f;
            SetBaseFieldOfView(camera.fieldOfView);
            return holder;
        }

        // Match fresh attachment at the new vertical FOV, without compensating for aim zoom.
        public void SetBaseFieldOfView(float verticalDegrees)
        {
            if (!holder || framedFov == verticalDegrees) return;
            framedFov = verticalDegrees;
            var scale = Mathf.Tan(verticalDegrees * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(40f * Mathf.Deg2Rad);
            holderScale = new Vector3(scale, scale, 1f);
            holder.localScale = holderScale;
        }

        public float Duration(int index, Action action)
        {
            var next = MotionOf(items[index], action);
            return next == null ? 0f : next.Duration;
        }

        /// <summary>Start an action now, cutting the current one short. Automatic fire needs this.</summary>
        public void Play(Action action)
        {
            motion = null;
            TryPlay(action);
        }

        /// <summary>Play the next knife swing and return how long it lasts.</summary>
        public float Swing()
        {
            var item = items[selected];
            var next = item.attacks != null && item.attacks.Length > 0
                ? item.attacks[nextAttack++ % item.attacks.Length]
                : item.primary;
            Begin(item, next, Action.Primary);
            return next.Duration;
        }

        private static Motion MotionOf(Item item, Action action) => action switch
        {
            Action.Primary => item.primary,
            Action.Secondary => item.secondary,
            Action.EmptyReload => item.emptyReload,
            _ => null
        };

        private void Awake()
        {
            if (!hands || !knifeRig || !knifeSocket || !knifeMount || (!roomRig && !previewCamera) || !playback ||
                items == null || items.Length != 3)
            {
                Debug.LogError("The FPS viewmodel lab is missing scene references. Recreate it from the editor menu.", this);
                enabled = false;
                return;
            }

            var sourceByName = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var source in knifeRig.GetComponentsInChildren<Transform>(true))
                sourceByName.TryAdd(source.name, source);

            var matching = new List<Binding>();
            foreach (var target in hands.GetComponentsInChildren<Transform>(true))
            {
                if (target != hands.transform && sourceByName.TryGetValue(target.name, out var source))
                    matching.Add(new Binding(source, target));
                if (target.name == "index_01_r") knifeGrip = target;
            }
            bindings = matching.ToArray();

            knifeRest = Capture(knifeRig);
            weaponRest = new BonePose[items.Length][];
            gunRoots = new BonePose[items.Length];
            for (var i = 0; i < items.Length; i++)
            {
                var item = items[i];
                weaponRest[i] = Capture(item.weapon);
                var weapon = item.weapon.transform;
                if (item.usesKnifeRig)
                {
                    knifeRing = weapon.Find("body/spin");
                    continue;
                }
                // The animated hand socket already orients the weapon in its bind pose.
                weapon.parent.localRotation = Quaternion.identity;
                gunRoots[i] = new BonePose(weapon.Find("Root"));
            }
            handsRest = Capture(hands);

            if (previewCamera) cameraRest = previewCamera.transform.localRotation;
            SelectItem(0);
        }

        private void Start()
        {
            if (roomRig || Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-kvFpsLabSmoke") < 0)
                return;

            var passed = selected == 0 && Camera.allCamerasCount == 1 &&
                SelectItem(1) && SelectItem(2) && SelectItem(0);
            if (passed) Debug.Log("KV-FPS-LAB Win64 PASS: M1911 -> AKX200 -> Knife -> M1911");
            else Debug.LogError("KV-FPS-LAB Win64: failed to open or switch the isolated preview.");
            Application.Quit(passed ? 0 : 1);
        }

        private void Update()
        {
            FinishMotion(Clock);
            if (roomRig) return;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) SelectItem(0);
                if (keyboard.digit2Key.wasPressedThisFrame) SelectItem(1);
                if (keyboard.digit3Key.wasPressedThisFrame) SelectItem(2);
                if (keyboard.rKey.wasPressedThisFrame) TryPlay(Action.Secondary);
                if (keyboard.tKey.wasPressedThisFrame) TryPlay(Action.EmptyReload);
            }

            var item = items[selected];
            var trigger = Mouse.current?.leftButton;
            if (trigger?.wasPressedThisFrame == true && !item.usesKnifeRig && motion != null && motion == item.primary)
                pendingShot = true;
            if (pendingShot || trigger?.wasPressedThisFrame == true || (item.automatic && trigger?.isPressed == true))
            {
                if (TryPlay(Action.Primary)) pendingShot = false;
            }
        }

        private void LateUpdate()
        {
            var now = Clock;
            ApplyPose((float)(now - startedAt));
        }

        private void FinishMotion(double now)
        {
            if (motion == null || now - startedAt < motion.Duration) return;
            motion = null;
            startedAt = now;
        }

        public void CancelMotion()
        {
            playback.Stop();
            motion = null;
            pendingShot = false;
            startedAt = Clock;
            ApplyPose(0f);
        }

        public bool SelectItem(int index)
        {
            if (bindings == null || index < 0 || index >= items.Length || index == selected)
                return false;

            selected = index;
            for (var i = 0; i < items.Length; i++)
                items[i].weapon.SetActive(i == selected);
            CancelMotion();
            return true;
        }

        public bool TryPlay(Action action)
        {
            if (selected < 0 || motion != null) return false;

            var item = items[selected];
            if (item.usesKnifeRig && action != Action.Primary) return false;
            var next = MotionOf(item, action);
            if (next == null || next.Duration <= 0f) return false;
            Begin(item, next, action);
            return true;
        }

        private void Begin(Item item, Motion next, Action action)
        {
            motion = next;
            startedAt = Clock;
            if (action == Action.Primary && !item.usesKnifeRig)
            {
                if (next.sound) playback.PlayOneShot(next.sound);
            }
            else
            {
                pendingShot = false;
                playback.Stop();
                if (next.sound)
                {
                    playback.clip = next.sound;
                    playback.Play();
                }
            }
            ApplyPose(0f);
        }

        private void ApplyPose(float time)
        {
            // Poses are computed in world space, so compute them unscaled and narrow the result.
            if (holder) holder.localScale = Vector3.one;
            Pose(time);
            if (holder) holder.localScale = holderScale;
        }

        private void Pose(float time)
        {
            var item = items[selected];
            Restore(handsRest);
            Restore(weaponRest[selected]);

            var source = hands;
            if (item.usesKnifeRig)
            {
                Restore(knifeRest);
                source = knifeRig;
            }

            if (motion == null)
            {
                SampleLoop(item.idle.hands, source, time);
                SampleLoop(item.idle.weapon, item.weapon, time);
            }
            else
            {
                // Some action clips only key moving parts. Fill the other channels from idle.
                Sample(item.idle.hands, source, 0f);
                Sample(item.idle.weapon, item.weapon, 0f);
                Sample(motion.hands, source, time);
                Sample(motion.weapon, item.weapon, time);
            }

            if (item.usesKnifeRig)
            {
                foreach (var binding in bindings) binding.Copy();
                knifeMount.SetPositionAndRotation(knifeSocket.position, knifeSocket.rotation);
                // The blade's spin pivot sits in the grip ring. Keep it on the visible index finger.
                if (knifeGrip && knifeRing) knifeMount.position += knifeGrip.position - knifeRing.position;
            }
            else
            {
                // All gun clips carry a static export-axis offset on Root. The hand socket
                // controls the gun pose, while the weapon clips move its individual parts.
                gunRoots[selected].Restore();
            }

            var kick = 0f;
            if (motion != null && motion.recoilDegrees > 0f && previewCamera)
            {
                var remaining = 1f - Mathf.Clamp01(time / motion.Duration);
                var recoil = remaining * remaining;
                kick = motion.recoilDegrees * recoil;
                var pivot = item.weapon.transform.position;
                var camera = previewCamera.transform;
                var rotation = Quaternion.AngleAxis(-kick, camera.right);
                var handsTransform = hands.transform;
                handsTransform.SetPositionAndRotation(
                    pivot + rotation * (handsTransform.position - pivot) - camera.forward * (0.025f * recoil),
                    rotation * handsTransform.rotation);
            }
            if (!roomRig) previewCamera.transform.localRotation = cameraRest * Quaternion.Euler(-kick * 0.15f, 0f, 0f);
        }

        private static void SampleLoop(AnimationClip clip, GameObject target, float time)
        {
            if (clip) clip.SampleAnimation(target, Mathf.Repeat(time, clip.length));
        }

        private static void Sample(AnimationClip clip, GameObject target, float time)
        {
            if (clip) clip.SampleAnimation(target, Mathf.Min(time, clip.length));
        }

        private static BonePose[] Capture(GameObject model)
        {
            var transforms = model.GetComponentsInChildren<Transform>(true);
            var result = new BonePose[transforms.Length];
            for (var i = 0; i < transforms.Length; i++)
                result[i] = new BonePose(transforms[i]);
            return result;
        }

        private static void Restore(BonePose[] poses)
        {
            foreach (var pose in poses) pose.Restore();
        }

        private void OnGUI()
        {
            if (selected < 0 || roomRig) return;

            var item = items[selected];
            GUILayout.BeginArea(new Rect(18, 18, 370, item.usesKnifeRig ? 58 : 105), GUI.skin.box);
            GUILayout.Label($"1  M1911     2  AKX200     3  Нож  •  {item.label}");
            if (item.usesKnifeRig)
                GUILayout.Label("ЛКМ — достать нож");
            else
            {
                GUILayout.Label(item.automatic ? "ЛКМ — выстрел  •  Удерживать — очередь" : "ЛКМ — одиночный выстрел");
                GUILayout.Label("R — обычная: патрон уже в патроннике");
                GUILayout.Label("T — пустая: патронник пуст, нужен досыл");
            }
            GUILayout.EndArea();
        }

        private readonly struct BonePose
        {
            private readonly Transform transform;
            private readonly Vector3 position;
            private readonly Quaternion rotation;
            private readonly Vector3 scale;

            public BonePose(Transform transform)
            {
                this.transform = transform;
                position = transform.localPosition;
                rotation = transform.localRotation;
                scale = transform.localScale;
            }

            public void Restore()
            {
                transform.SetLocalPositionAndRotation(position, rotation);
                transform.localScale = scale;
            }
        }

        private readonly struct Binding
        {
            private readonly Transform source;
            private readonly Transform target;
            private readonly Quaternion restOffset;
            private readonly bool copyPosition;

            public Binding(Transform source, Transform target)
            {
                this.source = source;
                this.target = target;
                restOffset = Quaternion.Inverse(source.rotation) * target.rotation;
                // The finger hierarchy differs. Keep the KINEMATION finger lengths.
                copyPosition = target.name.StartsWith("clavicle_", StringComparison.Ordinal) ||
                    target.name.StartsWith("upperarm_", StringComparison.Ordinal) ||
                    target.name.StartsWith("lowerarm_", StringComparison.Ordinal) ||
                    target.name.StartsWith("hand_", StringComparison.Ordinal);
            }

            public void Copy()
            {
                if (copyPosition) target.position = source.position;
                target.rotation = source.rotation * restOffset;
            }
        }
    }
}
