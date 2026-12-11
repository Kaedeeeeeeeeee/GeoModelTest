using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Core;

/// <summary>Exclude optional Resources from WebGL packing while preserving their GUIDs for full builds.</summary>
internal sealed class StudyMineralMediaBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    private const string Root = "Assets/Resources/MineralData/";
    private static readonly string[] Folders = { "Models", "Images" };
    private static readonly string[] Guids = { "901eaadbae7ed4496b4797c7fbbd5b97", "110164d67a9d947b1b53f56d629d63d9" };
    public int callbackOrder => -200;

    public void OnPreprocessBuild(BuildReport report)
    {
        Restore();
        if (report.summary.platform != BuildTarget.WebGL || ResearchExperienceSettings.EncyclopediaEnabled ||
            ResearchExperienceSettings.CuttingStationEnabled || ResearchExperienceSettings.MicroscopeEnabled ||
            ResearchExperienceSettings.WarehouseInteractionEnabled) return;
        try
        {
            for (int i = 0; i < Folders.Length; i++)
            {
                string source = Root + Folders[i];
                if (AssetDatabase.AssetPathToGUID(source) != Guids[i])
                    throw new BuildFailedException("Unexpected mineral resource folder: " + source);
                Move(source, Staged(i));
            }
        }
        finally
        {
            ScheduleRecovery();
        }
    }

    public void OnPostprocessBuild(BuildReport report) => Restore();

    private static string Staged(int index) => "Assets/StudyBuildMineral" + Folders[index];

    private static void Move(string source, string destination)
    {
        string error = AssetDatabase.MoveAsset(source, destination);
        if (!string.IsNullOrEmpty(error)) throw new BuildFailedException(error);
    }

    // Postprocess callbacks can be skipped on failure or editor termination.
    [InitializeOnLoadMethod]
    private static void ScheduleRecovery() => EditorApplication.delayCall += RecoverWhenIdle;

    private static void RecoverWhenIdle()
    {
        if (BuildPipeline.isBuildingPlayer) ScheduleRecovery();
        else Restore();
    }

    internal static void Restore()
    {
        for (int i = 0; i < Folders.Length; i++)
        {
            if (AssetDatabase.GUIDToAssetPath(Guids[i]) == Staged(i))
                Move(Staged(i), Root + Folders[i]);
        }
    }
}
