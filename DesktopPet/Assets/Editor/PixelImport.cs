using UnityEditor;
using UnityEngine;

/// <summary>Resources/Ayayo 底下的點陣圖：最近鄰、不壓縮、沒有 mipmap，可讀取（滑鼠點擊判定用）。</summary>
public class PixelImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/Ayayo")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.filterMode = FilterMode.Point;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.isReadable = true;
    }

    void OnPreprocessAsset()
    {
        if (assetPath.EndsWith(".ttf") && assetImporter is TrueTypeFontImporter fi)
            fi.fontRenderingMode = FontRenderingMode.HintedRaster;   // 點陣字不要糊
    }
}
