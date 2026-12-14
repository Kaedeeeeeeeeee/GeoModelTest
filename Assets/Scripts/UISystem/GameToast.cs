using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// Short confirmation shown above gameplay and dialogue. It never receives pointer input,
    /// so it cannot block the dialogue, tools or virtual controls underneath.
    /// </summary>
    public sealed class GameToast : MonoBehaviour
    {
        private const float Duration = 2.8f;
        private const float FadeOut = 0.4f;
        private static GameToast _instance;
        private GameObject _toast;
        private CanvasGroup _group;
        private Text _message;
        private Text _icon;
        private Outline _outline;
        private bool _touchLayout;
        private Rect _safeArea;
        private Vector2Int _screenSize;
        private float _shownAt;
        private float _duration = Duration;

        public static void Show(string message)
        {
            ShowMessage(message, false);
        }

        public static void ShowWarning(string message)
        {
            ShowMessage(message, true);
        }

        /// <summary>A hint from Dr.Kaede when the player seems stuck; stays a little longer than a confirmation.</summary>
        public static void ShowHint(string message)
        {
            ShowMessage(message, false, "?", 5f);
        }

        /// <summary>Fade the current toast out now, e.g. when a story picture opens where the toast sits.</summary>
        public static void FadeOutNow()
        {
            if (_instance == null || _instance._toast == null || !_instance._toast.activeSelf) return;
            _instance._shownAt = Mathf.Min(_instance._shownAt, Time.unscaledTime - _instance._duration + FadeOut);
        }

        private static void ShowMessage(string message, bool warning, string icon = null, float duration = Duration)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (_instance == null) _instance = Create();
            // 每次显示都重设样式，警告之后的成功提示不会残留图标或颜色。
            _instance._icon.text = icon ?? (warning ? "!" : "✓");
            _instance._duration = duration;
            _instance._icon.color = warning ? InteractionPrompt.Warning : GameUI.Accent;
            _instance._outline.effectColor = _instance._icon.color;
            _instance._message.text = message;
            _instance._shownAt = Time.unscaledTime;
            _instance._group.alpha = 1f;
            _instance._touchLayout = FirstControlGuide.UsesTouch();
            _instance.Layout();
            _instance._toast.SetActive(true);
        }

        private static GameToast Create()
        {
            // Above the dialogue canvas (32766) so the confirmation stays readable when a story line opens.
            var canvas = GameUI.Canvas("GameToastCanvas", 32767);
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(canvas.gameObject);
                Destroy(canvas.GetComponent<GraphicRaycaster>());
            }
            else DestroyImmediate(canvas.GetComponent<GraphicRaycaster>());
            var toast = canvas.gameObject.AddComponent<GameToast>();

            var box = GameUI.Box(canvas.transform, "Toast", GameUI.Surface, new Vector2(0.31f, 0.70f), new Vector2(0.69f, 0.79f));
            box.raycastTarget = false;
            var outline = box.gameObject.AddComponent<Outline>();
            toast._outline = outline;
            outline.effectColor = GameUI.Accent;
            outline.effectDistance = new Vector2(2f, -2f);
            var check = GameUI.Label(box.transform, "Check", "✓", 40, new Vector2(0.02f, 0f), new Vector2(0.16f, 1f), TextAnchor.MiddleCenter);
            check.color = GameUI.Accent;
            toast._icon = check;
            toast._message = GameUI.Label(box.transform, "Message", "", 30, new Vector2(0.15f, 0.05f), new Vector2(0.97f, 0.95f), TextAnchor.MiddleCenter);
            toast._message.resizeTextForBestFit = true;
            toast._message.resizeTextMinSize = 18;
            toast._message.resizeTextMaxSize = 30;
            toast._group = box.gameObject.AddComponent<CanvasGroup>();
            toast._group.blocksRaycasts = false;
            toast._group.interactable = false;
            toast._toast = box.gameObject;
            toast._toast.SetActive(false);
            return toast;
        }

        private void Layout()
        {
            var box = (RectTransform)_toast.transform;
            if (_touchLayout)
            {
                // The left column belongs to the quest and field instructions. Leave the
                // tools above this slot and the interaction prompt below it.
                Rect safe = Screen.safeArea;
                _safeArea = safe;
                _screenSize = new Vector2Int(Screen.width, Screen.height);
                box.anchorMin = new Vector2((safe.xMin + safe.width * 0.47f) / Screen.width,
                    (safe.yMin + safe.height * 0.57f) / Screen.height);
                box.anchorMax = new Vector2((safe.xMin + safe.width * 0.96f) / Screen.width,
                    (safe.yMin + safe.height * 0.66f) / Screen.height);
            }
            else
            {
                box.anchorMin = new Vector2(0.31f, 0.70f);
                box.anchorMax = new Vector2(0.69f, 0.79f);
            }
        }

        private void Update()
        {
            if (_toast == null || !_toast.activeSelf) return;
            if (Core.CinematicState.IsPlaying)
            {
                // The HUD is hidden during a camera sequence; the toast keeps its remaining time for afterwards.
                _shownAt += Time.unscaledDeltaTime;
                return;
            }
            if (_touchLayout && (_safeArea != Screen.safeArea || _screenSize.x != Screen.width || _screenSize.y != Screen.height))
                Layout();
            float age = Time.unscaledTime - _shownAt;
            _group.alpha = Mathf.Clamp01((_duration - age) / FadeOut);
            if (age >= _duration) _toast.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
