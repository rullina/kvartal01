using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kvartal.DemoCompare.ImpactView
{
    public enum ImpactSurface { Environment, Actor }

    [Flags]
    public enum ImpactCues { None = 0, Pulse = 1, Decal = 2, All = Pulse | Decal }

    /// <summary>Presentation only. Own one instance per comparison session, not per backend.</summary>
    // Detached presentation objects also need the disable/destroy callbacks in Edit Mode.
    // No callback creates cues; only an explicit TryPresent call can create one.
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class ImpactView : MonoBehaviour
    {
        [SerializeField] private ImpactCues profile = ImpactCues.All;
        [SerializeField, Range(1, 256)] private int maxVisible = 48;
        [SerializeField, Min(0.02f)] private float pulseSeconds = 0.22f;
        [SerializeField, Min(0.02f)] private float decalSeconds = 6f;

        // Never evict a seen ID while a run is live: a very late replay must stay a replay.
        // Stop accepting new IDs when full rather than leak indefinitely or display a duplicate.
        public const int MaxIdsPerRun = 65536;
        private const int Sides = 16;
        private const string ShaderResource = "KvartalDemoCompare/ImpactCue";

        private sealed class Mark
        {
            public GameObject Root;
            public LineRenderer Pulse, Decal;
            public double Born, PulseEnd, DecalEnd;
        }

        private readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<Mark> marks = new List<Mark>();
        private Material cueMaterial;
        public int VisibleCount => marks.Count;
        public ImpactCues Profile
        {
            get => profile;
            set { profile = value & ImpactCues.All; Refresh(Time.unscaledTimeAsDouble); }
        }

        /// <summary>True only when a new cue group was drawn. World data is in Unity metres.</summary>
        public bool TryPresent(string eventId, bool confirmed, ImpactSurface surface, Vector3 worldPoint,
            Vector3 worldNormal, Transform actorAnchor, out Transform cue)
        {
            cue = null;
            if (!isActiveAndEnabled || !confirmed || string.IsNullOrWhiteSpace(eventId) ||
                eventId.Length > 256 || !Finite(worldPoint) || !Finite(worldNormal)) return false;
            var length = worldNormal.magnitude;
            if (!Finite(length) || length < 0.0001f) return false;
            if (surface != ImpactSurface.Environment && surface != ImpactSurface.Actor) return false;
            if (surface == ImpactSurface.Actor && (!actorAnchor || !actorAnchor.gameObject.activeInHierarchy ||
                actorAnchor.gameObject.scene != gameObject.scene)) return false;

            if (seen.Count >= MaxIdsPerRun || seen.Contains(eventId)) return false;
            if ((profile & ImpactCues.All) == 0) { seen.Add(eventId); return false; }
            if (!cueMaterial)
            {
                var shader = Resources.Load<Shader>(ShaderResource);
                if (!shader || (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && !shader.isSupported)) return false;
                cueMaterial = new Material(shader) { name = "DemoCompare cue (runtime)", hideFlags = HideFlags.DontSave };
            }

            var now = Time.unscaledTimeAsDouble;
            Refresh(now);
            while (marks.Count >= Mathf.Clamp(maxVisible, 1, 256)) RemoveAt(0);
            var normal = worldNormal / length;
            var mark = new Mark {
                Root = new GameObject("DemoCompare impact cue"), Born = now,
                PulseEnd = now + Mathf.Max(0.02f, pulseSeconds),
                DecalEnd = now + Mathf.Max(0.02f, decalSeconds)
            };
            cue = mark.Root.transform;
            if (mark.Root.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(mark.Root, gameObject.scene);
            if (surface == ImpactSurface.Actor) cue.SetParent(actorAnchor, false);
            // Environment cues intentionally have no parent, even when the presenter moves.
            cue.SetPositionAndRotation(worldPoint + normal * 0.002f, Quaternion.FromToRotation(Vector3.forward, normal));
            if ((profile & ImpactCues.Decal) != 0)
                mark.Decal = Ring(cue, "Surface ring", 0.032f, 0.005f, new Color(0.26f, 0.76f, 0.90f));
            if ((profile & ImpactCues.Pulse) != 0)
                mark.Pulse = Ring(cue, "Contact pulse", 0.054f, 0.008f, new Color(1.00f, 0.82f, 0.32f));
            marks.Add(mark);
            seen.Add(eventId);
            return true;
        }

        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

        private LineRenderer Ring(Transform parent, string label, float radius, float width, Color tint)
        {
            var child = new GameObject(label);
            child.transform.SetParent(parent, false);
            var line = child.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.loop = true;
            line.widthMultiplier = width;
            line.startColor = line.endColor = tint;
            line.sharedMaterial = cueMaterial;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = Sides;
            for (int i = 0; i < Sides; i++)
            {
                float a = i * (2f * Mathf.PI / Sides);
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0));
            }
            return line;
        }

        private void LateUpdate() => Refresh(Time.unscaledTimeAsDouble);

        // Explicit clock for repeatable lifetime checks without sleeping or running a physics solver.
        internal void Refresh(double now)
        {
            for (int i = marks.Count - 1; i >= 0; --i)
            {
                var m = marks[i];
                if (!m.Root || !m.Root.activeInHierarchy) { RemoveAt(i); continue; }
                if (m.Pulse && ((profile & ImpactCues.Pulse) == 0 || now >= m.PulseEnd)) Retire(ref m.Pulse);
                if (m.Decal && ((profile & ImpactCues.Decal) == 0 || now >= m.DecalEnd)) Retire(ref m.Decal);
                if (!m.Pulse && !m.Decal) { RemoveAt(i); continue; }
                if (m.Pulse)
                {
                    float t = Mathf.Clamp01((float)((now - m.Born) / (m.PulseEnd - m.Born)));
                    m.Pulse.transform.localScale = Vector3.one * (1f + t);
                }
            }
        }

        public void ResetPresentation()
        {
            for (int i = marks.Count - 1; i >= 0; --i) RemoveAt(i);
            seen.Clear();
        }

        private void OnDisable() => ResetPresentation();
        private void OnDestroy() { ResetPresentation(); DisposeOwned(cueMaterial); }

        private void RemoveAt(int index)
        {
            var go = marks[index].Root;
            marks.RemoveAt(index);
            if (go) { go.SetActive(false); DisposeOwned(go); }
        }

        private static void Retire(ref LineRenderer line)
        {
            var go = line.gameObject;
            line = null;
            go.SetActive(false);
            DisposeOwned(go);
        }

        private static void DisposeOwned(UnityEngine.Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
