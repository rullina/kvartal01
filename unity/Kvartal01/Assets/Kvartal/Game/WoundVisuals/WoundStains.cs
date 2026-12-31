using ReplayWindow = Kvartal.Contracts.ReplayWindow;
using System;
using System.Collections.Generic;
using Kvartal.Game.Injuries;
using UnityEngine;

namespace Kvartal.Game.WoundVisuals
{
    // The authorities for damage and elapsed bleeding time both live in WoundSystem.
    [DefaultExecutionOrder(9000), DisallowMultipleComponent]
    public sealed class WoundStains : MonoBehaviour
    {
        public const int MaxActors = 16, MaxPerActor = 5;
        readonly Dictionary<WoundTarget, List<StainPatch>> bodies = new();
        readonly List<WoundTarget> empty = new();
        WoundSystem wounds;
        Material dye;
        StainSurface surface;
        Texture2D edge;
        float intensity = 1;
        public bool HideFeedback { get; set; }
        public float PlayerStain { get; private set; }
        public int PatchCount { get; private set; }
        public int MissedHits { get; private set; }

        public float Intensity
        {
            get => intensity;
            set
            {
                intensity = float.IsNaN(value) ? 0 : Mathf.Clamp01(value);
                if (intensity == 0) ClearAll();
                else
                    foreach (var patches in bodies.Values)
                    foreach (var patch in patches) patch.Set(0, intensity);
            }
        }

        public void Bind(WoundSystem system)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            if (wounds == system) return;
            Unbind();
            var shader = Resources.Load<Shader>("K01WoundStain");
            if (!shader || (!shader.isSupported &&
                SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null))
                throw new InvalidOperationException("Game needs a supported K01WoundStain shader.");
            dye = new Material(shader) { name = "Game stain dye" };
            useGUILayout = false;
            wounds = system;
            wounds.Changed += Changed;
        }

        public void Unbind()
        {
            if (wounds != null) wounds.Changed -= Changed;
            wounds = null;
            ClearAll();
            Release(dye);
            dye = null;
            MissedHits = 0;
        }

        void OnDestroy() => Unbind();
        void OnDisable()
        {
            foreach (var patches in bodies.Values)
            foreach (var patch in patches) patch.Show(false);
        }

        void Changed(WoundTarget target, WoundChange change)
        {
            if (target.Neutral) return;
            bool player = target.Kind == WoundKind.Player;
            if (change == WoundChange.Reset || change == WoundChange.Removed)
            {
                if (player) PlayerStain = 0;
                else if (bodies.TryGetValue(target, out var prior))
                {
                    foreach (var patch in prior) patch.Release();
                    PatchCount -= prior.Count;
                    bodies.Remove(target);
                }
                return;
            }
            if (intensity <= 0 || (change != WoundChange.Hit && change != WoundChange.Bleed)) return;
            float amount = Mathf.Clamp01(target.Stain01);
            if (player)
            {
                if (change == WoundChange.Hit || PlayerStain > 0)
                    PlayerStain = Mathf.Max(PlayerStain, amount);
                return;
            }

            bodies.TryGetValue(target, out var patches);
            if (change == WoundChange.Hit)
            {
                if (!target.Root || (patches == null && bodies.Count >= MaxActors))
                {
                    ++MissedHits;
                    return;
                }
                surface ??= new StainSurface();
                var mark = surface.Project(target.Root, target.Point, dye, target.HitCount);
                if (mark == null)
                {
                    if (++MissedHits == 1) Debug.LogWarning("No eligible wound surface near impact.", target.Root);
                    return;
                }
                if (patches == null) bodies.Add(target, patches = new List<StainPatch>(MaxPerActor));
                if (patches.Count == MaxPerActor)
                {
                    patches[0].Release();
                    patches.RemoveAt(0);
                    --PatchCount;
                }
                patches.Add(mark);
                ++PatchCount;
                mark.Show(isActiveAndEnabled);
            }
            if (patches == null || patches.Count == 0) return;
            var last = patches[patches.Count - 1];
            // A later off-surface hit must never transfer its bleed to an older wound.
            if (last.HitCount == target.HitCount) last.Set(amount, intensity);
        }

        void LateUpdate()
        {
            if (PatchCount == 0) return;
            foreach (var pair in bodies)
            {
                var patches = pair.Value;
                SkinnedMeshRenderer sampled = null;
                List<Vector3> pose = null;
                for (int i = patches.Count - 1; i >= 0; --i)
                {
                    var mark = patches[i];
                    if (!pair.Key.Root || !mark.Valid)
                    {
                        mark.Release();
                        patches.RemoveAt(i);
                        --PatchCount;
                        continue;
                    }
                    if (!mark.Show(true) || !mark.NeedsSample) continue;
                    if (sampled != mark.Source) pose = surface.Sample(sampled = mark.Source);
                    mark.Follow(pose);
                }
                if (patches.Count == 0) empty.Add(pair.Key);
            }
            foreach (var target in empty) bodies.Remove(target);
            empty.Clear();
        }

        void ClearAll()
        {
            foreach (var patches in bodies.Values)
            foreach (var patch in patches) patch.Release();
            bodies.Clear();
            surface?.Release();
            surface = null;
            Release(edge);
            edge = null;
            PlayerStain = 0;
            PatchCount = 0;
        }

        internal static void Release(UnityEngine.Object item)
        {
            if (!item) return;
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }

        // Narrow side stains remain visible with any weapon, without obscuring the reticle.
        void OnGUI()
        {
            if (PlayerStain <= 0 || HideFeedback || Time.timeScale <= 0 || !ReplayWindow.Focused ||
                Event.current.type != EventType.Repaint) return;
            if (!edge) edge = MakeEdge();
            Color color = GUI.color;
            int depth = GUI.depth;
            GUI.depth = 100;
            GUI.color = new Color(.36f, .016f, .022f, intensity * (.33f + .59f * PlayerStain));
            float width = Mathf.Min(Screen.width * .07f, Screen.height * (.035f + .067f * PlayerStain));
            float height = Screen.height * (.21f + .25f * PlayerStain);
            GUI.DrawTexture(new Rect(0, Screen.height * .57f - height / 2, width, height), edge);
            if (PlayerStain > .25f)
                GUI.DrawTextureWithTexCoords(new Rect(Screen.width - width * .72f, Screen.height * .32f,
                    width * .72f, height * .65f), edge, new Rect(1, 1, -1, -1));
            GUI.color = color;
            GUI.depth = depth;
        }

        static Texture2D MakeEdge()
        {
            var texture = new Texture2D(64, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[64 * 256];
            for (int y = 0; y < 256; ++y)
            for (int x = 0; x < 64; ++x)
            {
                float v = y / 255f;
                float noise = Mathf.PerlinNoise(x * .08f, y * .054f);
                float r = Mathf.Sqrt(Mathf.Pow(x / 64f, 2) + Mathf.Pow(2 * v - 1, 2));
                float alpha = Mathf.SmoothStep(0, 1, (.51f + noise * .48f - r) * 3);
                pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
