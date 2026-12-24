using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.FpsViewmodelLab
{
    public sealed class FpsViewmodelLab : MonoBehaviour
    {
        [Serializable]
        public sealed class Motion
        {
            public AnimationClip hands;
            public AnimationClip weapon;
            public AudioClip sound;

            public float Duration => Mathf.Max(hands ? hands.length : 0f, weapon ? weapon.length : 0f);
        }

        [Serializable]
        public sealed class Item
        {
            public string label;
            public GameObject weapon;
            public Motion idle;
            public Motion primary;
            public Motion secondary;
            public bool usesKnifeRig;
        }

        [SerializeField] private GameObject hands;
        [SerializeField] private GameObject knifeRig;
        [SerializeField] private Transform knifeSocket;
        [SerializeField] private AudioSource playback;
        [SerializeField] private Item[] items;

        private Binding[] bindings;
        private int selected;
        private Motion motion;
        private float startedAt;

        public void Configure(GameObject sharedHands, GameObject sourceRig, Transform socket,
            AudioSource audioSource, Item[] choices)
        {
            hands = sharedHands;
            knifeRig = sourceRig;
            knifeSocket = socket;
            playback = audioSource;
            items = choices;
        }

        private void Awake()
        {
            var sourceByName = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var joint in knifeRig.GetComponentsInChildren<Transform>(true))
                sourceByName.TryAdd(joint.name, joint);

            var matching = new List<Binding>();
            foreach (var joint in hands.GetComponentsInChildren<Transform>(true))
            {
                if (joint != hands.transform && sourceByName.TryGetValue(joint.name, out var source))
                    matching.Add(new Binding(source, joint));
            }

            bindings = matching.ToArray();
            if (bindings.Length == 0)
            {
                Debug.LogError("The FPS preview could not match the two hand rigs.", this);
                enabled = false;
                return;
            }
            Select(0);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) Select(0);
                if (keyboard.digit2Key.wasPressedThisFrame) Select(1);
                if (keyboard.digit3Key.wasPressedThisFrame) Select(2);
                if (keyboard.rKey.wasPressedThisFrame) Play(items[selected].secondary);
            }

            if (Mouse.current?.leftButton.wasPressedThisFrame == true && motion == null)
                Play(items[selected].primary);
        }

        private void LateUpdate()
        {
            var item = items[selected];
            var time = Time.unscaledTime - startedAt;
            if (motion != null && time >= motion.Duration)
            {
                motion = null;
                startedAt = Time.unscaledTime;
                time = 0f;
            }

            var clip = motion ?? item.idle;
            var sampleTime = motion == null && clip.Duration > 0f ? Mathf.Repeat(time, clip.Duration) : time;
            var source = item.usesKnifeRig ? knifeRig : hands;
            if (motion != null)
            {
                Sample(item.idle.hands, source, 0f);
                Sample(item.idle.weapon, item.weapon, 0f);
            }

            Sample(clip.hands, source, sampleTime);
            Sample(clip.weapon, item.weapon, sampleTime);

            if (!item.usesKnifeRig) return;
            foreach (var binding in bindings) binding.Copy();
            item.weapon.transform.SetPositionAndRotation(knifeSocket.position, knifeSocket.rotation);
        }

        private void Select(int index)
        {
            if (index == selected && items[index].weapon.activeSelf) return;
            playback.Stop();
            foreach (var binding in bindings) binding.Reset();
            selected = index;
            for (var i = 0; i < items.Length; i++)
                items[i].weapon.SetActive(i == selected);
            motion = null;
            startedAt = Time.unscaledTime;
        }

        private void Play(Motion next)
        {
            if (next == null || next.Duration <= 0f) return;
            motion = next;
            startedAt = Time.unscaledTime;
            playback.Stop();
            if (next.sound)
            {
                playback.clip = next.sound;
                playback.Play();
            }
        }

        private static void Sample(AnimationClip clip, GameObject target, float time)
        {
            if (clip) clip.SampleAnimation(target, Mathf.Min(time, clip.length));
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(18, 18, 440, 68), GUI.skin.box);
            GUILayout.Label(items[selected].label);
            GUILayout.Label("1 — M1911   2 — AKX200   3 — нож");
            GUILayout.Label("ЛКМ — выстрел / достать нож   R — перезарядка / осмотр");
            GUILayout.EndArea();
        }

        private readonly struct Binding
        {
            private readonly Transform source;
            private readonly Transform target;
            private readonly Quaternion restOffset;
            private readonly Vector3 localPosition;
            private readonly Quaternion localRotation;
            private readonly Vector3 localScale;

            public Binding(Transform source, Transform target)
            {
                this.source = source;
                this.target = target;
                restOffset = Quaternion.Inverse(source.rotation) * target.rotation;
                localPosition = target.localPosition;
                localRotation = target.localRotation;
                localScale = target.localScale;
            }

            public void Reset()
            {
                target.SetLocalPositionAndRotation(localPosition, localRotation);
                target.localScale = localScale;
            }

            public void Copy()
            {
                target.SetPositionAndRotation(source.position, source.rotation * restOffset);
            }
        }
    }
}
