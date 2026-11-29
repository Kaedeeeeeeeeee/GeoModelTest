using UnityEngine;

/// <summary>
/// Where the field scenery goes. The route is the students' walk on the mountain
/// (arrival → hammer site A → B → C, and B → drill site), taken from the measured walking
/// paths in Tests/PlayMode/FieldSiteTestData.cs and thinned to about one point every 2 m.
/// Heights are not stored: every point is dropped onto the strata at run time.
/// </summary>
public static class FieldSceneryRoute
{
    /// <summary>Guidance ids of hammer sites A, B, C (same as QuestManager's field target sequence).</summary>
    public static readonly string[] HammerTargetIds = { "chapter3.field.sample_site_a", "chapter3.field.sample_site_b", "chapter3.field.sample_site_c" };

    /// <summary>XZ of the hammer anchors in MainScene, used when the guidance targets are not registered.</summary>
    public static readonly Vector2[] HammerTargetFallbacks = { new Vector2(125f, 153f), new Vector2(143f, 160.5f), new Vector2(154.5f, 128f) };

    /// <summary>Points on the cliff faces the students strike (keep these in clear view).</summary>
    public static readonly Vector2[] HammerFacePoints = { new Vector2(124.2963f, 151.3010f), new Vector2(144.4155f, 159.6828f), new Vector2(156.0823f, 127.0865f) };

    public static readonly Vector2[][] Paths =
    {
        new[] { new Vector2(110f, 168.5f), new Vector2(112f, 166.5f), new Vector2(114f, 164.5f), new Vector2(116f, 162.5f), new Vector2(118f, 160.5f), new Vector2(120f, 158.5f), new Vector2(122f, 156.5f), new Vector2(124f, 154.5f), new Vector2(125f, 153f) },
        new[] { new Vector2(125f, 153f), new Vector2(126.5f, 155f), new Vector2(127f, 157f), new Vector2(129f, 157.5f), new Vector2(131f, 158f), new Vector2(133f, 158f), new Vector2(135f, 158f), new Vector2(137f, 158f), new Vector2(139f, 158f), new Vector2(141f, 158.5f), new Vector2(143f, 160.5f) },
        new[] { new Vector2(143f, 160.5f), new Vector2(142.5f, 158.5f), new Vector2(142.5f, 156.5f), new Vector2(143.5f, 154.5f), new Vector2(145f, 152.5f), new Vector2(147f, 150.5f), new Vector2(148f, 148.5f), new Vector2(150f, 146.5f), new Vector2(151f, 144.5f), new Vector2(151f, 142.5f), new Vector2(151f, 140.5f), new Vector2(152f, 138.5f), new Vector2(152f, 136.5f), new Vector2(153.5f, 134.5f), new Vector2(154f, 132.5f), new Vector2(154f, 130.5f), new Vector2(154.5f, 128.5f), new Vector2(154.5f, 128f) },
        new[] { new Vector2(143f, 160.5f), new Vector2(142.5f, 158.5f), new Vector2(142.5f, 156.5f), new Vector2(142.5f, 154.5f), new Vector2(142.5f, 153f) },
    };
}
