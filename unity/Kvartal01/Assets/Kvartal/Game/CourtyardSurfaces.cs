using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Game
{
    // YardArt merges each building by material. Keep those batches, textures and shader variants.
    public sealed class CourtyardSurfaces : IDisposable
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        readonly Dictionary<Material, (Material copy, Color day, Color evening)> finishes = new();
        readonly List<(MeshRenderer renderer, Material[] originals)> bindings = new();
        internal int FinishCount => finishes.Count;

        public CourtyardSurfaces(Transform yard)
        {
            if (!yard) throw new ArgumentNullException(nameof(yard));
            try { BindYard(yard); }
            catch
            {
                Dispose();
                throw;
            }
        }

        void BindYard(Transform yard)
        {
            if (yard.parent) Bind(yard.parent.Find("Courtyard"));
            Bind(yard.Find("Entrance path and driveway"));
            Bind(yard.Find("School/Walls and floor"));
            Bind(yard.Find("School/Door 203/Frame and sign"));
            Bind(yard.Find("School/Door 203/Open door leaf"));
            // The destruction installer splits the wall into matching brick panels.
            // Reuse the shell finish, including hidden infill, without tinting marks or debris.
            Transform sections = yard.Find("School/Marked sections");
            if (sections)
                foreach (var renderer in sections.GetComponentsInChildren<MeshRenderer>(true))
                    if (renderer.name == "Brickwork") Bind(renderer.transform);
            Transform district = yard.Find("District");
            if (district)
                foreach (Transform block in district)
                    Bind(block.Find("Panels, balconies and roof"));
        }

        public void Apply(bool evening)
        {
            foreach (var finish in finishes.Values)
                if (finish.copy) finish.copy.SetColor(BaseColor, evening ? finish.evening : finish.day);
        }

        void Bind(Transform part)
        {
            if (!part || !part.TryGetComponent<MeshRenderer>(out var renderer)) return;
            Material[] originals = renderer.sharedMaterials;
            Material[] replacements = null;
            for (int i = 0; i < originals.Length; i++)
            {
                var source = originals[i];
                if (!source) continue;
                if (!finishes.TryGetValue(source, out var finish))
                {
                    if (!Palette(source.name, out var day, out var evening, out float smoothness) ||
                        !source.HasProperty(BaseColor) || !source.HasProperty(Smoothness) ||
                        source.renderQueue > 2500 || !source.HasProperty("_Surface") ||
                        source.GetFloat("_Surface") != 0 ||
                        (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") != 0)) continue;

                    day.a = evening.a = source.GetColor(BaseColor).a;
                    var copy = new Material(source) { name = source.name, hideFlags = HideFlags.DontSave };
                    copy.SetFloat(Smoothness, smoothness);
                    finish = (copy, day, evening);
                    finishes.Add(source, finish);
                }
                replacements ??= (Material[])originals.Clone();
                replacements[i] = finish.copy;
            }
            if (replacements == null) return;
            bindings.Add((renderer, originals));
            renderer.sharedMaterials = replacements;
        }

        // Keep paving distinct from the cooler road, the cream door from its frame and
        // the warm opaque apartment curtains from the neighbouring dark glass.
        static bool Palette(string name, out Color day, out Color evening, out float smoothness)
        {
            (day, evening, smoothness) = name switch
            {
                "asphalt"         => (new Color(.87f,.90f,.94f), new Color(.92f,.95f,.99f), .49f),
                "Paving"          => (new Color(.92f,.90f,.84f), new Color(.99f,.95f,.86f), .57f),
                "Brick"           => (new Color(.88f,.74f,.64f), new Color(.94f,.79f,.69f), .50f),
                "Old paint"       => (new Color(.80f,.91f,.86f), new Color(.87f,.95f,.88f), .42f),
                "Classroom frame" => (new Color(.32f,.43f,.44f), new Color(.38f,.48f,.49f), .29f),
                "Classroom door"  => (new Color(.94f,.85f,.69f), new Color(.99f,.89f,.71f), .28f),
                "Warm panels"     => (new Color(.91f,.85f,.76f), new Color(.98f,.87f,.72f), .52f),
                "Curtains"        => (new Color(.52f,.49f,.43f), new Color(1f,.72f,.39f), .56f),
                _                 => (default(Color), default(Color), -1f)
            };
            return smoothness >= 0;
        }

        public void Dispose()
        {
            foreach (var (renderer, originals) in bindings)
            {
                if (!renderer) continue;
                // Leave replacements made by other systems intact.
                Material[] current = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < Math.Min(current.Length, originals.Length); i++)
                {
                    var source = originals[i];
                    if (source && finishes.TryGetValue(source, out var finish) && current[i] == finish.copy)
                    {
                        current[i] = source;
                        changed = true;
                    }
                }
                if (changed) renderer.sharedMaterials = current;
            }
            bindings.Clear();
            foreach (var finish in finishes.Values)
            {
                if (!finish.copy) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(finish.copy);
                else UnityEngine.Object.DestroyImmediate(finish.copy);
            }
            finishes.Clear();
        }
    }
}
