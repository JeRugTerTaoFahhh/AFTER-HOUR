using UnityEditor;
using UnityEngine;

namespace AfterHours.Editor
{
    // Puzzle close-ups (Resources/Puzzle) are shown one to one on the HUD: full size, no mipmaps, no repeat, high-quality compression.
    sealed class PuzzlePictureImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Game/Resources/Puzzle/")) return;
            var ti = (TextureImporter)assetImporter; bool glass = assetPath.Contains("ScreenGlass");
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 4096; ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.alphaSource = glass ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; ti.alphaIsTransparency = glass;
        }
    }
}
