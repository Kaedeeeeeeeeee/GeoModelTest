using System.Collections;
using Core;
using UnityEngine;
using UnityEngine.UI;

namespace StorySystem
{
    /// <summary>
    /// Opening transition from the classroom earthquake to the laboratory.
    /// White-out: dark edges close in while a white light swells from the centre until the
    /// screen is pure white. The scene switch happens behind the white screen.
    /// Reveal: once the laboratory has loaded, the white fades away like opening one's eyes.
    /// Everything is drawn on a top-most overlay canvas with procedural textures, so no
    /// camera, post-processing or asset changes are needed.
    /// </summary>
    public class EarthquakeTransitionEffect : MonoBehaviour
    {
        private const string LabSceneName = "Laboratory Scene";
        private const int OverlaySortingOrder = 32767;

        // Kept short: the classroom study has a 25-minute budget for game + questionnaire.
        public const float WhiteOutDuration = 1.4f;
        private const float RevealHoldDuration = 0.25f;
        private const float RevealDuration = 1.1f;
        // If the laboratory never reports as loaded, do not leave the player on a white screen.
        private const float CoverSafetyTimeout = 12f;

        private static readonly Color VignetteDark = new Color(0.05f, 0.03f, 0.02f, 0f);

        private static EarthquakeTransitionEffect _instance;

        private Canvas canvas;
        private Image vignette;
        private Image glow;
        private Image white;
        private Coroutine revealRoutine;
        private float coveredSince;

        /// <summary>True while the screen is fully white, waiting for the laboratory.</summary>
        public static bool IsCovering => _instance != null && _instance.covering;

        /// <summary>True while the white-out or the reveal is still on screen.</summary>
        public static bool IsBusy => _instance != null && (_instance.covering || _instance.revealing || _instance.whitingOut);

        private bool covering;
        private bool revealing;
        private bool whitingOut;

        public static EarthquakeTransitionEffect Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("EarthquakeTransitionEffect");
                    _instance = go.AddComponent<EarthquakeTransitionEffect>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            GameEventBus.SceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                GameEventBus.SceneLoaded -= HandleSceneLoaded;
                _instance = null;
            }
        }

        private void Update()
        {
            if (covering && revealRoutine == null && Time.unscaledTime - coveredSince > CoverSafetyTimeout)
            {
                Debug.LogWarning("[EarthquakeTransitionEffect] 未收到研究室加载完成事件，超时后自动淡出白屏");
                BeginReveal();
            }
        }

        /// <summary>
        /// Plays the white-out and leaves the screen white until the laboratory loads.
        /// </summary>
        public IEnumerator PlayWhiteOut()
        {
            EnsureOverlay();
            if (revealRoutine != null) { StopCoroutine(revealRoutine); revealRoutine = null; }
            revealing = false;
            whitingOut = true;
            vignette.color = VignetteDark;
            canvas.gameObject.SetActive(true);

            float t = 0f;
            while (t < WhiteOutDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / WhiteOutDuration);

                // Dark edges close in first, then get washed out by the light.
                float vignetteIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.45f));
                float vignetteWash = 1f - Mathf.Clamp01((p - 0.55f) / 0.45f);
                SetAlpha(vignette, 0.85f * vignetteIn * vignetteWash);

                // A pulsing light swells from the centre of the screen.
                float swell = p * p;
                float pulse = 1f + 0.06f * Mathf.Sin(t * 22f) * (1f - p);
                glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.15f, 3.2f, swell) * pulse;
                SetAlpha(glow, Mathf.Clamp01(p * 2.2f));

                // The whole screen turns white over the last part.
                SetAlpha(white, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.5f) / 0.5f)));
                yield return null;
            }

            SetAlpha(vignette, 0f);
            SetAlpha(white, 1f);
            whitingOut = false;
            covering = true;
            coveredSince = Time.unscaledTime;
        }

        /// <summary>
        /// Hides the overlay and resets its state, e.g. when story playback is cancelled
        /// (return to title) while the white-out coroutine was interrupted.
        /// </summary>
        public static void CancelAll()
        {
            if (_instance == null) return;
            _instance.StopAllCoroutines();
            _instance.revealRoutine = null;
            _instance.covering = false;
            _instance.revealing = false;
            _instance.whitingOut = false;
            _instance.HideOverlay();
        }

        private void HandleSceneLoaded(string sceneName)
        {
            if (sceneName == LabSceneName && covering)
            {
                BeginReveal();
            }
        }

        private void BeginReveal()
        {
            if (revealRoutine != null) return;
            revealRoutine = StartCoroutine(RevealRoutine());
        }

        private IEnumerator RevealRoutine()
        {
            EnsureOverlay();
            covering = false;
            revealing = true;
            SetAlpha(glow, 0f);
            vignette.color = new Color(1f, 0.98f, 0.92f, 1f);

            float hold = 0f;
            while (hold < RevealHoldDuration)
            {
                hold += Time.unscaledDeltaTime;
                yield return null;
            }

            float t = 0f;
            while (t < RevealDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / RevealDuration);
                float ease = 1f - (1f - p) * (1f - p);

                // Like opening one's eyes: the white clears from the centre outwards,
                // leaving a soft bright rim (the vignette, tinted white) that fades last.
                SetAlpha(white, 1f - Mathf.Clamp01(ease * 1.8f));
                SetAlpha(vignette, 1f - ease);
                yield return null;
            }

            HideOverlay();
            revealing = false;
            revealRoutine = null;
        }

        private void HideOverlay()
        {
            if (canvas == null) return;
            SetAlpha(white, 0f);
            SetAlpha(glow, 0f);
            SetAlpha(vignette, 0f);
            canvas.gameObject.SetActive(false);
        }

        private void EnsureOverlay()
        {
            if (canvas != null) return;

            var canvasGo = new GameObject("EarthquakeTransitionCanvas");
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            UISystem.GameUI.RegisterScreenCanvas(canvas);
            canvas.overrideSorting = true;
            canvas.sortingOrder = OverlaySortingOrder;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            // Blocks clicks on whatever is underneath while the screen is covered.
            canvasGo.AddComponent<GraphicRaycaster>();

            vignette = CreateFullScreenImage(canvasGo.transform, "Vignette",
                CreateRadialSprite(128, inner: 0.35f, outer: 1.0f, invert: true), VignetteDark);
            white = CreateFullScreenImage(canvasGo.transform, "WhiteOut", null, new Color(1f, 1f, 1f, 0f));

            var glowGo = new GameObject("Glow", typeof(RectTransform));
            glowGo.transform.SetParent(canvasGo.transform, false);
            glow = glowGo.AddComponent<Image>();
            glow.sprite = CreateRadialSprite(128, inner: 0.0f, outer: 1.0f, invert: false);
            glow.color = new Color(1f, 0.98f, 0.9f, 0f);
            glow.raycastTarget = false;
            var glowRect = glow.rectTransform;
            glowRect.anchorMin = glowRect.anchorMax = new Vector2(0.5f, 0.5f);
            glowRect.pivot = new Vector2(0.5f, 0.5f);
            glowRect.sizeDelta = new Vector2(1080f, 1080f);
            glowRect.localScale = Vector3.one * 0.15f;
            // Keep the glow below the white layer: its warm tint and gradient banding must not show
            // on the covered screen, or pop to pure white when the reveal clears the glow.
            glowGo.transform.SetSiblingIndex(white.transform.GetSiblingIndex());

            canvasGo.SetActive(false);
        }

        private static Image CreateFullScreenImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = true;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return image;
        }

        /// <summary>
        /// Soft radial gradient. invert=false: opaque centre fading out (light);
        /// invert=true: clear centre with opaque edges (vignette).
        /// </summary>
        private static Sprite CreateRadialSprite(int size, float inner, float outer, bool invert)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = invert ? "EarthquakeVignette" : "EarthquakeGlow"
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(inner, outer, d));
                    if (!invert) a = 1f - a;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void SetAlpha(Image image, float alpha)
        {
            if (image == null) return;
            var c = image.color;
            c.a = alpha;
            image.color = c;
        }
    }
}
