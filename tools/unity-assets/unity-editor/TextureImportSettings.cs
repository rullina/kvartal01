// U-02 sets texture import options by filename for channels.py output and assets/env/tex.
// Untested in Unity. Place in Assets/Kvartal/**/Editor/.
//   *_normal.*        -> Normal map (Godot and Unity both use OpenGL, Y up. No inversion needed.)
//   *_mask.png        -> HDRP Mask Map with sRGB off
//   *_albedo_smooth.* -> URP smoothness in alpha. Disable transparency.
//   *_albedo_rough.*  -> Godot source with roughness in alpha. Treat as data and disable transparency.
using System;
using UnityEditor;

namespace Kvartal.Assets.Editor
{
    public class TextureImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var path = assetPath.Replace('\\', '/').ToLowerInvariant();
            var ti = (TextureImporter)assetImporter;
            if (path.Contains("_normal."))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (path.Contains("_mask."))
            {
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
            }
            else if (path.Contains("_albedo_smooth.") || path.Contains("_albedo_rough."))
            {
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
            }
        }
    }
}
