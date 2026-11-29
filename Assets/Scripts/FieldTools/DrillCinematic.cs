using System.Collections;
using System.Collections.Generic;
using Core;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows one drilling cycle as a short film: the player's camera leaves the player, watches the rig
/// from the shots in <see cref="DrillCinematicPlan"/> and comes back. While it plays, gameplay
/// input is locked (<see cref="CinematicState"/>) and every HUD except the depth gauge is hidden
/// behind thin letterbox bars. Everything it changed is put back when it ends, when a modal opens,
/// or when the rig is destroyed or switched off.
/// </summary>
public class DrillCinematic : MonoBehaviour
{
    /// <summary>Switch for tests and tools: when off, drilling plays in the player's own view as before.</summary>
    public static bool Enabled = true;

    private const float GroundClearance = 0.45f;
    /// <summary>Lowest the camera may come to the ground while it travels between the two ends of a shot.</summary>
    private const float MovingClearance = 0.25f;
    private const float HudSweepSeconds = 0.25f;

    private readonly DrillCinematicPlan.Shot[] shots = new DrillCinematicPlan.Shot[DrillCinematicPlan.ShotCount];
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private readonly List<Canvas> screenCanvases = new List<Canvas>();
    private Camera viewCamera;
    private Transform cameraParent;
    private Vector3 cameraLocalPosition;
    private Quaternion cameraLocalRotation;
    private Vector3 eyePosition;
    private Quaternion eyeRotation;
    private GameObject barCanvas;
    private RectTransform topBar;
    private RectTransform bottomBar;
    private Text caption;
    private int captionShot = -1;
    private float seconds;
    private float nextHudSweep;
    private bool active;
    private bool quitting;

    public bool IsActive => active;
    public float Seconds => seconds;
    public int CurrentShot => DrillCinematicPlan.ShotAt(seconds);

    /// <summary>
    /// Starts the sequence for a drilling cycle on this rig, seen through the camera of the player
    /// who operates it. Returns null, leaving the game exactly as it is, when the shots cannot be
    /// taken (no player camera, a vehicle or story owns the view).
    /// </summary>
    public static DrillCinematic TryBegin(DrillTower tower, CoreBox box, FirstPersonController player)
    {
        if (!Enabled || tower == null || !Application.isPlaying) return null;
        if (CinematicState.IsPlaying || GameInputState.IsModalOpen || VehicleController.Active != null ||
            StorySystem.StoryDirector.IsStoryPlaybackActive) return null;

        if (player == null || !player.isActiveAndEnabled) return null;
        Camera camera = player.GetComponentInChildren<Camera>();
        // The camera is moved on its own, so it has to be a child of the player, not the player itself.
        if (camera == null || !camera.isActiveAndEnabled || camera.transform == player.transform ||
            camera.transform.parent == null) return null;

        DrillCinematic cinematic = tower.GetComponent<DrillCinematic>();
        if (cinematic == null) cinematic = tower.gameObject.AddComponent<DrillCinematic>();
        if (cinematic.active || !CinematicState.Begin(cinematic)) return null;
        cinematic.Begin(player, camera, box);
        return cinematic;
    }

    private void Begin(FirstPersonController player, Camera camera, CoreBox box)
    {
        active = true;
        seconds = 0f;
        viewCamera = camera;
        cameraParent = camera.transform.parent;
        cameraLocalPosition = camera.transform.localPosition;
        cameraLocalRotation = camera.transform.localRotation;
        eyePosition = camera.transform.position;
        eyeRotation = camera.transform.rotation;

        // The hands and the tool they hold travel with the camera, so they are put out of sight.
        hiddenRenderers.Clear();
        foreach (Renderer held in camera.GetComponentsInChildren<Renderer>())
        {
            if (!held.enabled) continue;
            held.enabled = false;
            hiddenRenderers.Add(held);
        }
        camera.transform.SetParent(null, true);

        PlanShots(player.transform.position, camera.aspect, box);
        CreateBars(camera.aspect);
        hiddenCanvases.Clear();
        HideHud();
        nextHudSweep = Time.unscaledTime + HudSweepSeconds;
        ApplyPose();
    }

    /// <summary>Moves the sequence to a time on the drilling clock (seconds since drilling began).</summary>
    public void SetTime(float drillingSeconds)
    {
        if (active) seconds = Mathf.Clamp(drillingSeconds, 0f, DrillCinematicPlan.TotalSeconds);
    }

    /// <summary>After the core is boxed: rests on the core box, travels back to the player and ends.</summary>
    public IEnumerator PlayOutro()
    {
        float elapsed = 0f;
        while (active && elapsed < DrillCinematicPlan.OutroSeconds)
        {
            SetTime(BoringRigLayout.CycleSeconds + elapsed);
            elapsed += Time.deltaTime;
            yield return null;
        }
        End();
    }

    /// <summary>Gives the camera, the HUD and the controls back. Safe to call more than once.</summary>
    public void End()
    {
        if (!active) return;
        active = false;

        if (viewCamera != null)
        {
            if (cameraParent != null)
            {
                viewCamera.transform.SetParent(cameraParent, false);
                viewCamera.transform.localPosition = cameraLocalPosition;
                viewCamera.transform.localRotation = cameraLocalRotation;
            }
            else
            {
                // The player it belonged to is gone; a stray camera must not stay behind.
                Destroy(viewCamera.gameObject);
            }
        }
        foreach (Renderer held in hiddenRenderers)
        {
            if (held != null) held.enabled = true;
        }
        hiddenRenderers.Clear();
        RestoreHud();
        if (barCanvas != null) Destroy(barCanvas);
        barCanvas = null;
        viewCamera = null;
        cameraParent = null;
        CinematicState.End(this);
    }

    private void LateUpdate()
    {
        if (!active) return;
        if (viewCamera == null || cameraParent == null || GameInputState.IsModalOpen || !CinematicState.IsPlaying)
        {
            End();
            return;
        }

        if (Time.unscaledTime >= nextHudSweep)
        {
            // HUD created or switched back on while the sequence plays is hidden as well.
            nextHudSweep = Time.unscaledTime + HudSweepSeconds;
            HideHud();
        }
        ApplyPose();
        ApplyBars();
    }

    private void PlanShots(Vector3 playerPosition, float aspect, CoreBox box)
    {
        float side = DrillCinematicPlan.SideOf(transform.InverseTransformPoint(playerPosition).z);
        for (int i = 0; i < shots.Length; i++)
        {
            float scale = DrillCinematicPlan.DistanceScale(aspect, i);
            DrillCinematicPlan.Shot local = DrillCinematicPlan.GetShot(i, side);
            DrillCinematicPlan.Shot world = local;
            // The core box sits on its own patch of ground, which can be higher or lower than the rig.
            Vector3 lift = Vector3.zero;
            if (i == DrillCinematicPlan.BoxShot && box != null)
            {
                lift = box.transform.TransformPoint(DrillCinematicPlan.BoxFocus - BoringRigLayout.CoreBoxOffset) -
                    transform.TransformPoint(DrillCinematicPlan.BoxFocus);
            }
            world.FromFocus = transform.TransformPoint(local.FromFocus) + lift * 0.5f;
            world.ToFocus = transform.TransformPoint(local.ToFocus) + lift;
            world.FromPosition = ClearPosition(world.FromFocus, DrillCinematicPlan.ScaleFromFocus(
                transform.TransformPoint(local.FromPosition) + lift, world.FromFocus, scale));
            world.ToPosition = ClearPosition(world.ToFocus, DrillCinematicPlan.ScaleFromFocus(
                transform.TransformPoint(local.ToPosition) + lift, world.ToFocus, scale));
            shots[i] = world;
        }
    }

    /// <summary>
    /// Keeps a planned camera position usable on real terrain: above the ground, and in front of
    /// any slope or rock that would stand between the camera and what it looks at.
    /// </summary>
    private Vector3 ClearPosition(Vector3 focus, Vector3 wanted)
    {
        Vector3 position = LiftAboveGround(wanted, GroundClearance);
        Vector3 offset = position - focus;
        float distance = offset.magnitude;
        if (distance < 0.01f) return position;

        Vector3 direction = offset / distance;
        float clear = distance;
        foreach (RaycastHit hit in Physics.RaycastAll(focus, direction, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance > 0.05f && hit.distance < clear && IsScenery(hit.collider)) clear = hit.distance;
        }
        if (clear >= distance) return position;
        // Something stands in the way: the camera stops short of it. With too little room left
        // for a picture, this end of the shot is taken from where the player stands instead.
        float room = DrillCinematicPlan.ClearedDistance(distance, clear);
        if (room < 0f) return eyePosition;
        return LiftAboveGround(focus + direction * room, GroundClearance);
    }

    private Vector3 LiftAboveGround(Vector3 position, float clearance)
    {
        // Only surfaces the camera could be standing in or just under count as ground here.
        float ground = float.NegativeInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(position + Vector3.up * 3f, Vector3.down, 9f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.point.y > ground && IsScenery(hit.collider)) ground = hit.point.y;
        }
        if (position.y < ground + clearance) position.y = ground + clearance;
        return position;
    }

    private bool IsScenery(Collider other)
    {
        if (other.attachedRigidbody != null || other.transform.IsChildOf(transform)) return false;
        return other.GetComponentInParent<SampleCollector>() == null &&
            other.GetComponentInParent<FirstPersonController>() == null &&
            other.GetComponentInParent<DrillTower>() == null &&
            other.GetComponentInParent<CoreBox>() == null;
    }

    private void ApplyPose()
    {
        if (viewCamera == null) return;
        DrillCinematicPlan.Pose(shots[DrillCinematicPlan.ShotAt(seconds)], seconds, out Vector3 position, out Vector3 focus);
        // Only the two ends of a shot were cleared; a rise in the ground between them must not swallow the camera.
        position = LiftAboveGround(position, MovingClearance);
        Vector3 look = focus - position;
        Quaternion rotation = look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look, Vector3.up) : eyeRotation;
        float eye = DrillCinematicPlan.EyeWeight(seconds);
        if (eye > 0f)
        {
            position = Vector3.Lerp(position, eyePosition, eye);
            rotation = Quaternion.Slerp(rotation, eyeRotation, eye);
        }
        viewCamera.transform.SetPositionAndRotation(position, rotation);
    }

    private void CreateBars(float aspect)
    {
        Canvas canvas = UISystem.GameUI.Canvas(DrillCinematicPlan.BarCanvasName, 20);
        Destroy(canvas.GetComponent<GraphicRaycaster>());
        barCanvas = canvas.gameObject;
        float height = DrillCinematicPlan.BarHeight(aspect);
        Image top = UISystem.GameUI.Box(canvas.transform, "Top", Color.black, new Vector2(0f, 1f - height), Vector2.one);
        Image bottom = UISystem.GameUI.Box(canvas.transform, "Bottom", Color.black, Vector2.zero, new Vector2(1f, height));
        top.raycastTarget = bottom.raycastTarget = false;
        topBar = top.rectTransform;
        bottomBar = bottom.rectTransform;
        // Each bar is pivoted on its screen edge and slides in from outside it.
        topBar.pivot = new Vector2(0.5f, 1f);
        bottomBar.pivot = new Vector2(0.5f, 0f);
        // One line in the lower bar names the step on screen, now that the guidance card is hidden.
        caption = UISystem.GameUI.Label(canvas.transform, "Caption", "", 26, new Vector2(0.04f, 0f), new Vector2(0.96f, height),
            TextAnchor.MiddleCenter);
        caption.resizeTextForBestFit = true;
        caption.resizeTextMinSize = 12;
        caption.resizeTextMaxSize = 26;
        captionShot = -1;
        ApplyBars();
    }

    private void ApplyBars()
    {
        if (topBar == null || bottomBar == null) return;
        float amount = DrillCinematicPlan.BarAmount(seconds);
        topBar.localScale = bottomBar.localScale = new Vector3(1f, amount, 1f);
        if (caption == null) return;
        int shot = DrillCinematicPlan.ShotAt(seconds);
        if (shot != captionShot)
        {
            captionShot = shot;
            caption.text = UISystem.GameUI.L(DrillCinematicPlan.CaptionKey(shot));
        }
        Color ink = UISystem.GameUI.Ink;
        ink.a = amount;
        caption.color = ink;
    }

    private void HideHud()
    {
        screenCanvases.Clear();
        UISystem.GameUI.GetScreenCanvases(screenCanvases);
        foreach (Canvas canvas in screenCanvases)
        {
            if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
            if (DrillCinematicPlan.KeepsCanvas(canvas.name)) continue;
            canvas.enabled = false;
            hiddenCanvases.Add(canvas);
        }
    }

    private void RestoreHud()
    {
        foreach (Canvas canvas in hiddenCanvases)
        {
            if (canvas != null) canvas.enabled = true;
        }
        hiddenCanvases.Clear();
    }

    private void OnApplicationQuit()
    {
        quitting = true;
    }

    private void OnDisable()
    {
        // Covers the rig being destroyed or switched off in the middle of its sequence.
        if (!active) return;
        // When the scene (and the player with it) is being torn down there is nothing to hand back to.
        bool closing = quitting || !gameObject.scene.isLoaded;
        if (closing && (cameraParent == null || cameraParent.gameObject.scene == gameObject.scene))
        {
            active = false;
            RestoreHud();
            if (barCanvas != null) Destroy(barCanvas);
            CinematicState.End(this);
            return;
        }
        End();
    }
}
