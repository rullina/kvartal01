#if KVARTAL_ONE_MAP
using System.IO;
using UnityEngine;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        internal void VerifyFrame()
        {
            var skins=fitted.Renderers;
            if (skins.Length==0) throw new InvalidDataException("Missing clothing");
            int maps=0;
            foreach(var skin in skins)
            {
                if (!skin.enabled || !skin.gameObject.activeInHierarchy)
                    throw new InvalidDataException("Inactive actor");
                foreach(var material in skin.sharedMaterials)
                {
                    if (!material || !material.shader || !material.shader.isSupported ||
                        material.shader.name.Contains("Error")) throw new InvalidDataException("Missing material");
                    if (material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap")) maps++;
                }
            }
            if (maps==0) throw new InvalidDataException("No albedo maps on "+Engine);
            if (mode!=0)
                foreach(var pose in markers)
                {
                    var t=Part(pose.NativeId);
                    if ((pose.Position-t.position).sqrMagnitude>1e-9f ||
                        Mathf.Abs(Quaternion.Dot(t.rotation,pose.Rotation.normalized))<.999999f ||
                        t.lossyScale!=Vector3.one || t.GetComponentInChildren<Renderer>())
                        throw new InvalidDataException("Non-native pivot or visible proxy");
                }
            Debug.Log($"KV-CAMPUS SKIN {Engine} textures={maps}");
        }
    }
}
#endif
