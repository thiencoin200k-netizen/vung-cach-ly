using UnityEditor;

namespace VungCachLy.Editor
{
    /// <summary>
    /// Automatically configures PBR textures imported under Assets/VungCachLy/Textures/PBR/.
    /// *_Normal.png -> NormalMap, *_Mask.png -> linear sRGB=false, Trilinear + Aniso 8.
    /// </summary>
    public sealed class VCLTextureImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/VungCachLy/Textures/PBR/")) return;
            var imp = (TextureImporter)assetImporter;
            imp.anisoLevel = 8;
            imp.filterMode = UnityEngine.FilterMode.Trilinear;
            imp.mipmapEnabled = true;

            if (assetPath.EndsWith("_Normal.png"))
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.sRGBTexture = false;
            }
            else if (assetPath.EndsWith("_Mask.png"))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.alphaIsTransparency = false;
            }
            else
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
            }
        }
    }
}
