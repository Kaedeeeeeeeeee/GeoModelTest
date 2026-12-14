using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>采样、钻塔和对话共用的交互提示；同一时间只显示优先级最高的一个。</summary>
    public sealed class InteractionPrompt : MonoBehaviour
    {
        public const int ActionFontSize = 30;
        public const float PanelHeight = 160f;
        public static readonly Color Warning = new Color(1f, 0.79f, 0.38f);
        private static readonly List<InteractionPrompt> Prompts = new List<InteractionPrompt>();
        private GameObject _key;
        private Text _keyLabel;
        private bool _requested;
        private bool _touch;
        public static InteractionPrompt Visible { get; private set; }
        public string MobileVerbKey { get; set; }
        public bool Actionable { get; private set; }
        public bool UsesSecondary { get; private set; }
        private Rect _touchSafeArea;
        private Vector2Int _touchScreen;
        private float _touchScale;
        private bool _phone;
        private int _priority;
        private float _distance;
        public Canvas Canvas { get; private set; }
        public RectTransform Panel { get; private set; }
        public Text Action { get; private set; }
        public MobileControlHint TouchControl { get; private set; }
        public Text TouchInstruction { get; private set; }

        public static InteractionPrompt Create(string canvasName, string panelName, int order,
            MobileControlHint.Control touchControl = MobileControlHint.Control.Interact)
        {
            var canvas = GameUI.Canvas(canvasName, order);
            var prompt = canvas.gameObject.AddComponent<InteractionPrompt>();
            prompt.Canvas = canvas;
            var background = GameUI.Box(canvas.transform, panelName, GameUI.Surface, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            background.raycastTarget = false;
            prompt.Panel = background.rectTransform;
            prompt.Panel.pivot = new Vector2(0.5f, 0f);
            prompt.Panel.anchoredPosition = new Vector2(0f, 180f);
            var outline = background.gameObject.AddComponent<Outline>();
            outline.effectColor = GameUI.Accent;
            outline.effectDistance = new Vector2(1f, -1f);
            var key = GameUI.Box(prompt.Panel, "KeyCap", ReadingText.KeyFace, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            key.rectTransform.sizeDelta = new Vector2(64f, 64f);
            key.rectTransform.anchoredPosition = new Vector2(56f, 3f);
            key.raycastTarget = false;
            var keyOutline = key.gameObject.AddComponent<Shadow>();   // the cap's lower edge, like the inline keycaps
            keyOutline.effectColor = ReadingText.KeyEdge;
            keyOutline.effectDistance = new Vector2(0f, -6f);
            prompt._key = key.gameObject;
            prompt._keyLabel = GameUI.Label(key.transform, "Label", "", 30, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            prompt._keyLabel.color = ReadingText.KeyInk;
            prompt._keyLabel.fontStyle = FontStyle.Bold;
            prompt.Action = GameUI.Label(prompt.Panel, "PromptText", "", ActionFontSize, Vector2.zero, Vector2.one);
            prompt.TouchControl = MobileControlHint.CreateIcon(prompt.Panel, "TouchControl", touchControl);
            prompt.TouchControl.RectTransform.anchorMin = prompt.TouchControl.RectTransform.anchorMax = new Vector2(0f, 0.5f);
            prompt.TouchControl.RectTransform.anchoredPosition = new Vector2(34f, 0f);
            prompt.TouchControl.RectTransform.sizeDelta = Vector2.one * 50f;
            prompt.TouchInstruction = GameUI.Label(prompt.Panel, "TouchInstruction", "", ActionFontSize,
                new Vector2(0f, 0.1f), new Vector2(1f, 0.46f));
            prompt.TouchInstruction.color = Warning;
            prompt.SetContent("", "E", false);
            prompt.Panel.gameObject.SetActive(false);
            Prompts.Add(prompt);
            return prompt;
        }

        public void SetContent(string text, string key, bool touch, bool warning = false, bool actionable = true)
        {
            bool changed = !_touch || Action.text != text || Actionable != actionable;
            _touch = touch;
            Actionable = actionable;
            UsesSecondary = key == "F";
            int lineBreak = text.IndexOf('\n');
            Action.text = warning && lineBreak >= 0
                ? "<color=#FFCA61>" + text.Substring(0, lineBreak) + "</color>" + text.Substring(lineBreak)
                : text;
            Action.color = touch && warning ? Warning : GameUI.Ink;
            _keyLabel.text = key;
            _key.SetActive(!touch && actionable);
            bool touchHint = touch && actionable && TouchControl != null;
            TouchControl.gameObject.SetActive(touchHint);
            TouchInstruction.gameObject.SetActive(false);
            if (touchHint) TouchControl.Refresh();
            float left = touchHint ? 66f : !touch && actionable ? 110f : 24f;
            if (!touch)
            {
                Action.fontSize = ActionFontSize;
                Action.horizontalOverflow = HorizontalWrapMode.Wrap;
                Panel.sizeDelta = new Vector2(Mathf.Clamp(Action.preferredWidth + left + 28f, 420f, 1040f), PanelHeight);
            }
            Action.alignment = TextAnchor.MiddleLeft;
            Action.rectTransform.anchorMin = Vector2.zero;
            Action.rectTransform.anchorMax = Vector2.one;
            Action.rectTransform.offsetMin = new Vector2(left, touch ? 0f : 18f);
            Action.rectTransform.offsetMax = new Vector2(-24f, touch ? 0f : -18f);
            if (touch) LayoutTouch(changed);
        }

        public void SetVisible(bool visible, int priority = 0, float distance = 0f)
        {
            _requested = visible;
            _priority = priority;
            _distance = distance;
            RefreshVisibility();
        }

        private void LayoutTouch(bool contentChanged = false)
        {
            Rect safe = Screen.safeArea;
            float scale = Mathf.Max(0.01f, Canvas.scaleFactor);
            var screen = new Vector2Int(Screen.width, Screen.height);
            bool phone = MobileControlsUI.IsPhoneSize;
            if (!contentChanged && _touchSafeArea == safe && _touchScreen == screen && _touchScale == scale && _phone == phone) return;
            _phone = phone;
            _touchSafeArea = safe;
            _touchScreen = screen;
            _touchScale = scale;

            Action.fontSize = phone ? 36 : ActionFontSize;
            Action.horizontalOverflow = HorizontalWrapMode.Overflow;
            float padding = Action.rectTransform.offsetMin.x + 32f;
            float maxWidth = safe.width / scale * 0.63f;
            float textWidth = Action.preferredWidth;
            if (textWidth > maxWidth - padding && textWidth > 0f)
            {
                Action.fontSize = Mathf.Max(1, Mathf.FloorToInt(Action.fontSize * (maxWidth - padding) / textWidth));
                textWidth = Action.preferredWidth;
            }
            Panel.sizeDelta = new Vector2(Mathf.Min(Mathf.Max(240f, textWidth + padding), maxWidth), 84f);
            Panel.anchoredPosition = new Vector2((safe.center.x - Screen.width * 0.5f) / scale,
                (safe.yMin + safe.height * 0.22f) / scale);
        }

        private void LateUpdate()
        {
            RefreshVisibility();
            if (!Panel.gameObject.activeSelf) return;
            if (_touch) LayoutTouch();
            else Panel.anchoredPosition = new Vector2(0f, 180f);
        }

        private static void RefreshVisibility()
        {
            InteractionPrompt winner = null;
            foreach (var prompt in Prompts)
            {
                if (prompt == null || !prompt._requested || !prompt.gameObject.activeInHierarchy) continue;
                if (winner == null || prompt._priority > winner._priority ||
                    (prompt._priority == winner._priority && prompt._distance < winner._distance)) winner = prompt;
            }
            Visible = winner;
            foreach (var prompt in Prompts)
                if (prompt != null && prompt.Panel != null) prompt.Panel.gameObject.SetActive(prompt == winner);
        }

        private void OnDestroy()
        {
            Prompts.Remove(this);
            RefreshVisibility();
        }
    }
}
