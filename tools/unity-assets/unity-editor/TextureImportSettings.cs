// U-02: настройки импорта текстур по имени файла (результат channels.py и текстуры assets/env/tex).
// Не проверено в Unity. Кладётся в Assets/Kvartal/**/Editor/.
//   *_normal.*        -> Normal map (в Godot они OpenGL, Y вверх, как в Unity: инвертировать не нужно)
//   *_mask.png        -> Mask Map HDRP: sRGB выключен
//   *_albedo_smooth.* -> URP: альфа несёт гладкость, а не прозрачность
//   *_albedo_rough.*  -> исходник Godot (шероховатость в альфе): помечаем как данные, не прозрачность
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
