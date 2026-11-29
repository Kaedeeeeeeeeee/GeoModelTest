using UnityEngine;

/// <summary>
/// Shot list of the drilling sequence: where the camera stands and what it looks at while the rig
/// drills, pulls the core and lays it in the core box. Positions are tower-local metres; "side" is
/// the sign of the local Z the player stands on, so every shot is taken from the player's side of
/// the rig. Times are seconds on the same clock as <see cref="BoringRigLayout"/>'s drilling cycle.
/// </summary>
public static class DrillCinematicPlan
{
    public const int ShotCount = 4;
    public const int WideShot = 0;
    public const int HoleShot = 1;
    public const int HoistShot = 2;
    public const int BoxShot = 3;

    /// <summary>The camera leaves the player's eyes and settles into the first shot.</summary>
    public const float BlendInSeconds = 0.6f;
    /// <summary>Length of the opening view of the whole rig.</summary>
    public const float WideSeconds = 1.2f;
    /// <summary>The boxed core stays in view for a moment after it has landed.</summary>
    public const float HoldSeconds = 0.55f;
    /// <summary>The camera travels back to the player's eyes.</summary>
    public const float ReturnSeconds = 0.45f;
    public const float OutroSeconds = HoldSeconds + ReturnSeconds;
    public const float TotalSeconds = BoringRigLayout.CycleSeconds + OutroSeconds;
    public const float BarSeconds = 0.3f;

    /// <summary>Cuttings thrown up at the hole per burst, and their size in metres, while the close-up plays.</summary>
    public const int CloseUpCuttings = 9;
    public const float CloseUpCuttingSize = 0.06f;

    /// <summary>Gap kept between the camera and a slope or rock that blocks its planned position.</summary>
    public const float ObstacleMargin = 0.3f;
    /// <summary>Closest the camera may stand to what it looks at and still show it.</summary>
    public const float MinShotDistance = 0.6f;

    /// <summary>
    /// Screen-space canvases that stay visible during the sequence; every other HUD is hidden.
    /// Toasts are hidden too: <see cref="UISystem.GameToast"/> waits and shows them afterwards.
    /// </summary>
    public const string BarCanvasName = "DrillCinematicCanvas";
    private static readonly string[] KeptCanvases =
    {
        BarCanvasName, "DrillDepthGaugeCanvas", "SubtitleCanvas"
    };

    public struct Shot
    {
        public float Start;
        public float End;
        /// <summary>Seconds over which the camera moves from its first to its last pose; it then rests.</summary>
        public float MoveSeconds;
        /// <summary>Ease in and out (for a move that comes to rest) instead of a steady drift.</summary>
        public bool Ease;
        public Vector3 FromPosition;
        public Vector3 ToPosition;
        public Vector3 FromFocus;
        public Vector3 ToFocus;
    }

    public static float ShotStart(int shot)
    {
        switch (shot)
        {
            case WideShot: return 0f;
            case HoleShot: return WideSeconds;
            case HoistShot: return BoringRigLayout.DrillSeconds;
            default: return BoringRigLayout.DrillSeconds + BoringRigLayout.PullSeconds;
        }
    }

    public static float ShotEnd(int shot)
    {
        return shot >= BoxShot ? TotalSeconds : ShotStart(shot + 1);
    }

    public static int ShotAt(float seconds)
    {
        for (int shot = ShotCount - 1; shot > 0; shot--)
        {
            if (seconds >= ShotStart(shot)) return shot;
        }
        return WideShot;
    }

    /// <summary>Text key of the one-line caption that names the step a shot shows.</summary>
    public static string CaptionKey(int shot)
    {
        switch (shot)
        {
            case HoistShot: return "drill_tower.cinematic.hoist";
            case BoxShot: return "drill_tower.cinematic.box";
            default: return "drill_tower.cinematic.drilling";
        }
    }

    /// <summary>-1 when the player stands on the rig's -Z side (where it is set up from), +1 on the far side.</summary>
    public static float SideOf(float playerLocalZ)
    {
        return playerLocalZ > 0.5f ? 1f : -1f;
    }

    public static Shot GetShot(int shot, float side)
    {
        float s = side >= 0f ? 1f : -1f;
        var result = new Shot { Start = ShotStart(shot), End = ShotEnd(shot) };
        result.MoveSeconds = result.End - result.Start;
        switch (shot)
        {
            case WideShot:
                // The whole rig with the core box beside it, drifting slowly closer; high enough to see over nearby slopes.
                result.FromPosition = new Vector3(1.1f, 2.15f, s * 5.0f);
                result.ToPosition = new Vector3(1.0f, 2.1f, s * 4.6f);
                result.FromFocus = result.ToFocus = new Vector3(0.75f, 1.45f, 0f);
                break;
            case HoleShot:
                // Close to the hole, looking down over the skid frame: the turning rod going down and the cuttings of each layer.
                result.FromPosition = new Vector3(0.95f, 1.15f, s * 1.55f);
                result.ToPosition = new Vector3(0.75f, 1.0f, s * 1.3f);
                result.FromFocus = new Vector3(0f, 0.42f, 0f);
                result.ToFocus = new Vector3(0f, 0.35f, 0f);
                break;
            case HoistShot:
                // The core is pulled out of the hole and hangs under the swivel.
                result.FromPosition = new Vector3(1.55f, 1.15f, s * 3.95f);
                result.ToPosition = new Vector3(1.4f, 1.35f, s * 3.7f);
                result.FromFocus = new Vector3(0.25f, 1.1f, 0f);
                result.ToFocus = new Vector3(0.25f, 1.45f, 0f);
                break;
            default:
                // Follows the core from the rig over to the core box and rests on the box.
                result.MoveSeconds = BoringRigLayout.BoxSeconds;
                result.Ease = true;
                result.FromPosition = new Vector3(2.7f, 1.75f, s * 2.7f);
                result.ToPosition = new Vector3(2.4f, 1.4f, s * 2.15f);
                result.FromFocus = new Vector3(1.1f, 0.9f, 0f);
                result.ToFocus = BoxFocus;
                break;
        }
        return result;
    }

    /// <summary>Tower-local point the last shot ends on: the middle of the core box, at core height.</summary>
    public static Vector3 BoxFocus =>
        BoringRigLayout.CoreBoxOffset + new Vector3(0f, BoringRigLayout.BoxFloor + BoringRigLayout.CoreRadius, 0f);

    /// <summary>Camera position and look-at point of a shot at a time on the drilling clock.</summary>
    public static void Pose(Shot shot, float seconds, out Vector3 position, out Vector3 focus)
    {
        float t = shot.MoveSeconds > 0f ? Mathf.Clamp01((seconds - shot.Start) / shot.MoveSeconds) : 1f;
        if (shot.Ease) t = Mathf.SmoothStep(0f, 1f, t);
        position = Vector3.Lerp(shot.FromPosition, shot.ToPosition, t);
        focus = Vector3.Lerp(shot.FromFocus, shot.ToFocus, t);
    }

    /// <summary>
    /// How much of the player's own view is mixed in: 1 at the very start and end, 0 in between,
    /// so the camera pulls back from the player's eyes and returns to them instead of jumping.
    /// </summary>
    public static float EyeWeight(float seconds)
    {
        if (seconds <= 0f || seconds >= TotalSeconds) return 1f;
        if (seconds < BlendInSeconds) return 1f - Mathf.SmoothStep(0f, 1f, seconds / BlendInSeconds);
        float returnStart = TotalSeconds - ReturnSeconds;
        if (seconds > returnStart) return Mathf.SmoothStep(0f, 1f, (seconds - returnStart) / ReturnSeconds);
        return 0f;
    }

    /// <summary>0..1 how far the letterbox bars have slid in.</summary>
    public static float BarAmount(float seconds)
    {
        float amount = Mathf.Min(seconds, TotalSeconds - seconds) / BarSeconds;
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amount));
    }

    /// <summary>Height of one letterbox bar as a share of the screen; thinner on an upright phone.</summary>
    public static float BarHeight(float aspect)
    {
        return aspect < 1f ? 0.045f : 0.075f;
    }

    /// <summary>
    /// A narrow (upright phone) screen sees less to the sides, so the camera stands further back,
    /// most of all in the opening shot, which has the widest subject (rig and core box), then in the
    /// hoist shot (the whole tripod).
    /// </summary>
    public static float DistanceScale(float aspect, int shot)
    {
        float narrow = shot == WideShot ? 1.85f : shot == HoistShot ? 1.6f : 1.3f;
        return Mathf.Lerp(narrow, 1f, Mathf.InverseLerp(0.5f, 1.3f, aspect));
    }

    /// <summary>
    /// How far from its subject the camera stands when something blocks the line of sight
    /// <paramref name="clear"/> metres out from the subject: short of the obstruction, never behind
    /// it. Negative when that leaves too little room for a picture.
    /// </summary>
    public static float ClearedDistance(float planned, float clear)
    {
        if (clear >= planned) return planned;
        float room = clear - ObstacleMargin;
        return room >= MinShotDistance ? room : -1f;
    }

    public static Vector3 ScaleFromFocus(Vector3 position, Vector3 focus, float scale)
    {
        return focus + (position - focus) * scale;
    }

    public static bool KeepsCanvas(string canvasName)
    {
        foreach (string kept in KeptCanvases)
        {
            if (kept == canvasName) return true;
        }
        return false;
    }
}
