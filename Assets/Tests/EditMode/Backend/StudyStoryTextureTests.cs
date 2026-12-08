using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class StudyStoryTextureTests
{
    [TestCase("Illustrations")]
    [TestCase("Slides")]
    public void WebGLStudyArtwork_ShouldUseBlockCompression(string folder)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            Assert.Ignore("Texture formats are specific to the active WebGL import target.");

        var paths = Directory.GetFiles("Assets/Resources/Story/" + folder, "*.png", SearchOption.AllDirectories);
        Assert.IsNotEmpty(paths);
        foreach (var path in paths)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.That(texture.format, Is.EqualTo(TextureFormat.DXT1).Or.EqualTo(TextureFormat.DXT5), path);
            Assert.AreEqual(0, texture.width % 4, path);
            Assert.AreEqual(0, texture.height % 4, path);
        }
    }
}
