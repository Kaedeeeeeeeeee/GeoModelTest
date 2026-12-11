using System;
using UnityEditor;
using UnityEngine;

// WebGL's S3TC importer falls back to RGB(A)32/24 when either dimension
// is not a multiple of four. Preserve the imported pixels and pad only the edge.
internal sealed class StudyStoryTextureImport : AssetPostprocessor
{
    private const string Illustrations = "Assets/Resources/Story/Illustrations/";

    private void OnPostprocessTexture(Texture2D texture)
    {
        if (context.selectedBuildTarget != BuildTarget.WebGL ||
            !assetPath.StartsWith(Illustrations, StringComparison.Ordinal))
            return;

        int width = texture.width;
        int height = texture.height;
        int blockWidth = (width + 3) & ~3;
        int blockHeight = (height + 3) & ~3;
        if (width == blockWidth && height == blockHeight)
            return;

        var format = texture.format;
        if (format != TextureFormat.RGB24 && format != TextureFormat.RGBA32)
            return;

        var source = texture.GetPixels32();
        var padded = new Color32[blockWidth * blockHeight];
        for (int y = 0; y < blockHeight; y++)
        {
            int src = Math.Min(y, height - 1) * width;
            int dst = y * blockWidth;
            Array.Copy(source, src, padded, dst, width);
            for (int x = width; x < blockWidth; x++)
                padded[dst + x] = source[src + width - 1];
        }

        bool mipmaps = texture.mipmapCount > 1;
        if (!texture.Reinitialize(blockWidth, blockHeight, format, mipmaps))
            throw new InvalidOperationException("Could not align WebGL texture: " + assetPath);

        texture.SetPixels32(padded);
        texture.Apply(mipmaps, false);
        var compressed = format == TextureFormat.RGB24 ? TextureFormat.DXT1 : TextureFormat.DXT5;
        EditorUtility.CompressTexture(texture, compressed, TextureCompressionQuality.Normal);
    }
}
