using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Kvartal.DemoCompare.Host.Editor
{
    // The licensed soldier model keeps the shirt's texture coordinates only in its second UV set,
    // so the sleeves and collar drew as one black colour. Copy them into the first set on import.
    // The model file itself stays as supplied.
    sealed class SoldierShirtUv : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.EndsWith("/DemoCompareModels/Tactical.fbx", System.StringComparison.Ordinal)) return;
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                var first = new List<Vector2>();
                var second = new List<Vector2>();
                mesh.GetUVs(0, first);
                mesh.GetUVs(1, second);
                if (first.Count == 0 || second.Count != first.Count) continue;
                bool changed = false;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var used = mesh.GetTriangles(sub);
                    // Only a part with nothing in the first set and something in the second.
                    if (used.Any(i => first[i] != Vector2.zero) || used.All(i => second[i] == Vector2.zero)) continue;
                    foreach (int i in used) first[i] = second[i];
                    changed = true;
                }
                if (changed) mesh.SetUVs(0, first);
            }
        }
    }
}
