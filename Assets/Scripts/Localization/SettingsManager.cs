using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using GeoModel.AudioSystem;
using System;
using System.Collections.Generic;

/// <summary>
/// 设置管理器 - 管理ESC键触发的设置界面
/// </summary>
[DefaultExecutionOrder(1000)]
public class SettingsManager : MonoBehaviour
{
    #region 单例模式
    private static SettingsManager _instance;
    public static SettingsManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<SettingsManager>();
                
                if (_instance == null)
                {
                    GameObject go = new GameObject("SettingsManager");
                    _instance = go.AddComponent<SettingsManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
    }
    #endregion
    
    [Header("设置界面")]
    public GameObject settingsPanel;
    public Canvas settingsCanvas;
    
    [Header("语言设置")]
    public Button chineseButton;
    public Button englishButton;
    public Button japaneseButton;
    public Button closeButton;
    
    [Header("UI文本组件")]
    public Text titleText;
    public Text languageLabel;
    public Text chineseText;
    public Text englishText;
    public Text japaneseText;
    public Text closeText;

    [Header("音量滑条")]
    public Text audioSectionLabel;
    public Slider masterVolumeSlider;
    public Slider bgmVolumeSlider;
    public Slider sfxVolumeSlider;
    public Slider uiVolumeSlider;
    public Slider voiceVolumeSlider;
    public Text masterVolumeLabel;
    public Text bgmVolumeLabel;
    public Text sfxVolumeLabel;
    public Text uiVolumeLabel;

    [Header("游戏设置")]
    public Text gameplaySectionLabel;
    public Slider lookSensitivitySlider;
    public Slider qualitySlider;
    public Text lookSensitivityLabel;
    public Text qualityLabel;
    public Button autoQualityButton;
    public Text autoQualityText;
    
    [Header("设置")]
    public bool pauseGameWhenOpen = true;
    public bool disablePlayerControlWhenOpen = true;
    
    // 私有成员
    private bool isSettingsOpen = false;
    private Core.GameInputState.Scope inputScope;
    private Button returnTitleButton;
    private bool uiInitialized;
    private FirstPersonController playerController;
    private GamePerformanceSettings performanceSettings;
    private float originalTimeScale = 1f;
    private ModalCanvasLayerGuard.Scope settingsCanvasScope;
    
    #region Unity生命周期
    void Awake()
    {
        // 确保单例
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }
        
        // 查找玩家控制器
        FindPlayerController();
    }
    
    void Start()
    {
        EnsureUI();
    }

    void OnEnable()
    {
        GamePerformanceSettings.QualityChanged += OnQualityChanged;
    }

    void OnDisable()
    {
        GamePerformanceSettings.QualityChanged -= OnQualityChanged;
    }

    private void OnQualityChanged(int qualityLevel, bool manual)
    {
        if (!uiInitialized) return;
        RefreshQualitySlider();
        UpdateGameplaySettingsLabels();
    }

    private void EnsureUI()
    {
        if (uiInitialized) return;
        performanceSettings = GamePerformanceSettings.Instance;
        if (settingsPanel == null) CreateSettingsUI();
        SetupButtonEvents();
        uiInitialized = true;
        settingsPanel.SetActive(false);
        settingsCanvas.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!Core.GameInputState.IsModalOpen && Core.GameInputState.TryConsumeEscape()) OpenSettings();
    }
    #endregion
    
    #region 设置界面控制
    /// <summary>
    /// 切换设置界面显示/隐藏
    /// </summary>
    public void ToggleSettings()
    {
        if (isSettingsOpen)
        {
            CloseSettings();
        }
        else
        {
            OpenSettings();
        }
    }
    
    /// <summary>
    /// 打开设置界面
    /// </summary>
    public void OpenSettings()
    {
        if (isSettingsOpen)
            return;
        
        EnsureUI();
        Debug.Log("打开设置界面");
        FindPlayerController();
        RefreshSettingsControlValues();

        if (settingsCanvas != null)
        {
            settingsCanvas.overrideSorting = true;
            settingsCanvas.sortingOrder = 31000;
        }
        settingsCanvasScope = ModalCanvasLayerGuard.Activate(settingsCanvas);
        
        // 显示设置面板
        if (settingsPanel != null)
            settingsPanel.SetActive(true);
        
        if (settingsCanvas != null)
            settingsCanvas.gameObject.SetActive(true);
        
        inputScope = Core.GameInputState.Acquire(CloseSettings);
        if (returnTitleButton != null)
            returnTitleButton.gameObject.SetActive(SceneSystem.GameSession.IsGameplayScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name));
        isSettingsOpen = true;
    }

    public void CloseSettings()
    {
        if (!isSettingsOpen) return;
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (settingsCanvas != null) settingsCanvas.gameObject.SetActive(false);
        settingsCanvasScope?.Dispose();
        settingsCanvasScope = null;
        inputScope?.Dispose();
        inputScope = null;
        isSettingsOpen = false;
    }
    #endregion
    
    #region UI创建
    /// <summary>
    /// 创建设置UI界面
    /// </summary>
    private void CreateSettingsUI()
    {
        Debug.Log("创建设置UI界面");
        
        // 创建Canvas
        CreateSettingsCanvas();
        
        // 创建主面板
        CreateMainPanel();
        
        // 创建UI元素
        CreateUIElements();
        
        Debug.Log("设置UI界面创建完成");
    }
    
    /// <summary>
    /// 创建设置Canvas
    /// </summary>
    private void CreateSettingsCanvas()
    {
        GameObject canvasObj = new GameObject("SettingsCanvas");
        canvasObj.transform.SetParent(transform);
        
        settingsCanvas = canvasObj.AddComponent<Canvas>();
        settingsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        UISystem.GameUI.RegisterScreenCanvas(settingsCanvas);
        settingsCanvas.overrideSorting = true;
        settingsCanvas.sortingOrder = 31000; // 高于剧情、背包等运行时Canvas
        
        // 添加CanvasScaler
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        
        // 添加GraphicRaycaster
        canvasObj.AddComponent<GraphicRaycaster>();
    }
    
    /// <summary>
    /// 创建主面板
    /// </summary>
    private void CreateMainPanel()
    {
        GameObject panelObj = new GameObject("SettingsPanel");
        panelObj.transform.SetParent(settingsCanvas.transform, false);
        
        // 设置RectTransform
        RectTransform panelRect = panelObj.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        
        // 添加半透明背景
        Image backgroundImage = panelObj.AddComponent<Image>();
        backgroundImage.color = new Color(0, 0, 0, 0.88f);
        
        settingsPanel = panelObj;
    }
    
    /// <summary>
    /// 创建UI元素
    /// </summary>
    private void CreateUIElements()
    {
        // 创建内容区域
        GameObject contentObj = new GameObject("Content");
        contentObj.transform.SetParent(settingsPanel.transform, false);
        
        RectTransform contentRect = contentObj.AddComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0.14f, 0.06f);
        contentRect.anchorMax = new Vector2(0.86f, 0.94f);
        contentRect.offsetMin = Vector2.zero;
        contentRect.offsetMax = Vector2.zero;
        
        // 添加内容背景
        Image contentBg = contentObj.AddComponent<Image>();
        contentBg.color = UISystem.GameUI.Surface;
        contentObj.AddComponent<RectMask2D>();
        
        // 创建标题
        CreateTitle(contentObj);

        // 创建语言标签
        CreateLanguageLabel(contentObj);

        // 创建语言按钮
        CreateLanguageButtons(contentObj);

        // 创建音频设置区
        CreateAudioSection(contentObj);

        // 创建游戏设置区
        CreateGameplaySection(contentObj);

        // 创建关闭按钮
        CreateCloseButton(contentObj);
        closeButton.GetComponent<RectTransform>().anchorMin = new Vector2(0.39f, 0.04f);
        closeButton.GetComponent<RectTransform>().anchorMax = new Vector2(0.64f, 0.10f);
        returnTitleButton = UISystem.GameUI.Button(contentObj.transform, "ReturnToTitle", UISystem.GameUI.L("ui.session.return_title"),
            new Vector2(0.67f, 0.04f), new Vector2(0.95f, 0.10f), () => SceneSystem.GameSession.Instance.ConfirmReturnToTitle());
        var returnLoc = returnTitleButton.GetComponentInChildren<Text>().gameObject.AddComponent<LocalizedText>();
        returnLoc.TextKey = "ui.session.return_title";
        var history = UISystem.GameUI.Button(contentObj.transform, "StoryHistory", UISystem.GameUI.L("ui.history.title"),
            new Vector2(0.70f, 0.91f), new Vector2(0.95f, 0.97f), StorySystem.StoryHistoryUI.Show);
        history.GetComponentInChildren<Text>().gameObject.AddComponent<LocalizedText>().TextKey = "ui.history.title";
    }
    
    /// <summary>
    /// 创建标题
    /// </summary>
    private void CreateTitle(GameObject parent)
    {
        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(parent.transform, false);
        
        RectTransform titleRect = titleObj.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.1f, 0.92f);
        titleRect.anchorMax = new Vector2(0.9f, 0.99f);
        titleRect.offsetMin = Vector2.zero;
        titleRect.offsetMax = Vector2.zero;
        
        titleText = titleObj.AddComponent<Text>();
        titleText.text = "設定";
        titleText.font = UIFontResolver.GetUIFont();
        titleText.fontSize = 36;
        titleText.color = Color.white;
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.fontStyle = FontStyle.Bold;
        
        // 添加本地化组件
        LocalizedText localizedTitle = titleObj.AddComponent<LocalizedText>();
        localizedTitle.TextKey = "ui.settings.title";
    }
    
    /// <summary>
    /// 创建语言标签
    /// </summary>
    private void CreateLanguageLabel(GameObject parent)
    {
        GameObject labelObj = new GameObject("LanguageLabel");
        labelObj.transform.SetParent(parent.transform, false);
        
        RectTransform labelRect = labelObj.AddComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.1f, 0.85f);
        labelRect.anchorMax = new Vector2(0.9f, 0.90f);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        
        languageLabel = labelObj.AddComponent<Text>();
        languageLabel.text = "言語";
        languageLabel.font = UIFontResolver.GetUIFont();
        languageLabel.fontSize = 24;
        languageLabel.color = Color.white;
        languageLabel.alignment = TextAnchor.MiddleCenter;
        
        // 添加本地化组件
        LocalizedText localizedLabel = labelObj.AddComponent<LocalizedText>();
        localizedLabel.TextKey = "ui.settings.language";
    }
    
    /// <summary>
    /// 创建语言按钮
    /// </summary>
    private void CreateLanguageButtons(GameObject parent)
    {
        // 中文按钮
        chineseButton = CreateLanguageButton(parent, "ChineseButton", "中文",
            new Vector2(0.1f, 0.77f), new Vector2(0.35f, 0.83f));
        chineseText = chineseButton.GetComponentInChildren<Text>();

        // 英文按钮
        englishButton = CreateLanguageButton(parent, "EnglishButton", "English",
            new Vector2(0.375f, 0.77f), new Vector2(0.625f, 0.83f));
        englishText = englishButton.GetComponentInChildren<Text>();

        // 日文按钮
        japaneseButton = CreateLanguageButton(parent, "JapaneseButton", "日本語",
            new Vector2(0.65f, 0.77f), new Vector2(0.9f, 0.83f));
        japaneseText = japaneseButton.GetComponentInChildren<Text>();
    }
    
    /// <summary>
    /// 创建语言按钮
    /// </summary>
    private Button CreateLanguageButton(GameObject parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject buttonObj = new GameObject(name);
        buttonObj.transform.SetParent(parent.transform, false);
        
        RectTransform buttonRect = buttonObj.AddComponent<RectTransform>();
        buttonRect.anchorMin = anchorMin;
        buttonRect.anchorMax = anchorMax;
        buttonRect.offsetMin = Vector2.zero;
        buttonRect.offsetMax = Vector2.zero;
        
        // 添加按钮组件
        Button button = buttonObj.AddComponent<Button>();
        
        // 添加背景图片
        Image buttonImage = buttonObj.AddComponent<Image>();
        buttonImage.color = new Color(0.3f, 0.3f, 0.3f, 0.8f);
        
        // 设置按钮颜色
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.3f, 0.3f, 0.3f, 0.8f);
        colors.highlightedColor = new Color(0.4f, 0.4f, 0.4f, 0.9f);
        colors.pressedColor = new Color(0.2f, 0.2f, 0.2f, 1f);
        colors.selectedColor = new Color(0.5f, 0.7f, 0.9f, 1f);
        button.colors = colors;
        
        // 创建按钮文本
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(buttonObj.transform, false);
        
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        
        Text buttonText = textObj.AddComponent<Text>();
        buttonText.text = text;
        buttonText.font = UIFontResolver.GetUIFont();
        buttonText.fontSize = 20;
        buttonText.resizeTextForBestFit = true;
        buttonText.resizeTextMinSize = 12;
        buttonText.resizeTextMaxSize = 20;
        buttonText.color = Color.white;
        buttonText.alignment = TextAnchor.MiddleCenter;
        
        return button;
    }
    
    /// <summary>
    /// 创建音频设置区（标题 + 4 个音量滑条）
    /// </summary>
    private void CreateAudioSection(GameObject parent)
    {
        // 音频区标题
        GameObject headerObj = new GameObject("AudioSectionLabel");
        headerObj.transform.SetParent(parent.transform, false);
        RectTransform headerRect = headerObj.AddComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0.1f, 0.68f);
        headerRect.anchorMax = new Vector2(0.9f, 0.72f);
        headerRect.offsetMin = Vector2.zero;
        headerRect.offsetMax = Vector2.zero;

        audioSectionLabel = headerObj.AddComponent<Text>();
        audioSectionLabel.text = "音量";
        audioSectionLabel.font = UIFontResolver.GetUIFont();
        audioSectionLabel.fontSize = 22;
        audioSectionLabel.color = new Color(0.85f, 0.85f, 0.85f, 1f);
        audioSectionLabel.alignment = TextAnchor.MiddleCenter;
        audioSectionLabel.fontStyle = FontStyle.Bold;

        LocalizedText loc = headerObj.AddComponent<LocalizedText>();
        loc.TextKey = "ui.settings.audio";

        // 4 个滑条（顶部到底部）
        masterVolumeSlider = CreateVolumeSliderRow(parent, "MasterVolume",
            "ui.settings.master_volume", "全体の音量",
            0.62f, 0.67f, out masterVolumeLabel);
        bgmVolumeSlider = CreateVolumeSliderRow(parent, "BGMVolume",
            "ui.settings.bgm_volume", "音楽の音量",
            0.555f, 0.605f, out bgmVolumeLabel);
        sfxVolumeSlider = CreateVolumeSliderRow(parent, "SFXVolume",
            "ui.settings.sfx_volume", "効果音の音量",
            0.49f, 0.54f, out sfxVolumeLabel);
        uiVolumeSlider = CreateVolumeSliderRow(parent, "UIVolume",
            "ui.settings.ui_volume", "ボタン・メニューの音量",
            0.425f, 0.475f, out uiVolumeLabel);
        voiceVolumeSlider = CreateVolumeSliderRow(parent, "VoiceVolume",
            "ui.settings.voice_volume", "キャラクターの声の音量",
            0.36f, 0.41f, out _);
    }

    /// <summary>
    /// 创建一行音量滑条（左侧标签 + 右侧滑条）
    /// </summary>
    private Slider CreateVolumeSliderRow(GameObject parent, string name, string labelKey, string fallbackText,
                                         float yMin, float yMax, out Text labelText)
    {
        // 标签
        GameObject labelObj = new GameObject($"{name}_Label");
        labelObj.transform.SetParent(parent.transform, false);
        RectTransform labelRect = labelObj.AddComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.05f, yMin);
        labelRect.anchorMax = new Vector2(0.38f, yMax);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        labelText = labelObj.AddComponent<Text>();
        labelText.text = fallbackText;
        labelText.font = UIFontResolver.GetUIFont();
        labelText.fontSize = 24;
        labelText.resizeTextForBestFit = true;
        labelText.resizeTextMinSize = 20;
        labelText.resizeTextMaxSize = 24;
        labelText.color = Color.white;
        labelText.alignment = TextAnchor.MiddleLeft;

        LocalizedText loc = labelObj.AddComponent<LocalizedText>();
        loc.TextKey = labelKey;

        // 滑条容器
        GameObject sliderObj = new GameObject($"{name}_Slider");
        sliderObj.transform.SetParent(parent.transform, false);
        RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.40f, yMin);
        sliderRect.anchorMax = new Vector2(0.95f, yMax);
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;

        // Background
        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(sliderObj.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.3f);
        bgRect.anchorMax = new Vector2(1f, 0.7f);
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.15f, 0.15f, 0.15f, 1f);

        // Fill Area + Fill
        GameObject fillAreaObj = new GameObject("Fill Area");
        fillAreaObj.transform.SetParent(sliderObj.transform, false);
        RectTransform fillAreaRect = fillAreaObj.AddComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.3f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.7f);
        fillAreaRect.offsetMin = new Vector2(5f, 0f);
        fillAreaRect.offsetMax = new Vector2(-15f, 0f);

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(fillAreaObj.transform, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = UISystem.GameUI.Accent;

        // Handle Slide Area + Handle
        GameObject handleAreaObj = new GameObject("Handle Slide Area");
        handleAreaObj.transform.SetParent(sliderObj.transform, false);
        RectTransform handleAreaRect = handleAreaObj.AddComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = new Vector2(10f, 0f);
        handleAreaRect.offsetMax = new Vector2(-10f, 0f);

        GameObject handleObj = new GameObject("Handle");
        handleObj.transform.SetParent(handleAreaObj.transform, false);
        RectTransform handleRect = handleObj.AddComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0.5f, 0f);
        handleRect.anchorMax = new Vector2(0.5f, 1f);
        handleRect.anchoredPosition = Vector2.zero;
        handleRect.sizeDelta = new Vector2(18f, 0f);
        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = Color.white;

        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImg;

        return slider;
    }

    /// <summary>
    /// 创建游戏设置区（镜头灵敏度 + 画质）。
    /// </summary>
    private void CreateGameplaySection(GameObject parent)
    {
        GameObject headerObj = new GameObject("GameplaySectionLabel");
        headerObj.transform.SetParent(parent.transform, false);
        RectTransform headerRect = headerObj.AddComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0.1f, 0.28f);
        headerRect.anchorMax = new Vector2(0.9f, 0.32f);
        headerRect.offsetMin = Vector2.zero;
        headerRect.offsetMax = Vector2.zero;

        gameplaySectionLabel = headerObj.AddComponent<Text>();
        gameplaySectionLabel.text = "ゲーム";
        gameplaySectionLabel.font = UIFontResolver.GetUIFont();
        gameplaySectionLabel.fontSize = 22;
        gameplaySectionLabel.color = new Color(0.85f, 0.85f, 0.85f, 1f);
        gameplaySectionLabel.alignment = TextAnchor.MiddleCenter;
        gameplaySectionLabel.fontStyle = FontStyle.Bold;

        LocalizedText loc = headerObj.AddComponent<LocalizedText>();
        loc.TextKey = "ui.settings.gameplay";

        lookSensitivitySlider = CreateSettingsSliderRow(parent, "LookSensitivity", "カメラの動く速さ",
            0.21f, 0.27f, GamePerformanceSettings.MinLookSensitivity, GamePerformanceSettings.MaxLookSensitivity,
            false, out lookSensitivityLabel);

        int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
        qualitySlider = CreateSettingsSliderRow(parent, "Quality", "画質",
            0.13f, 0.19f, 0f, maxQuality,
            true, out qualityLabel);

        autoQualityButton = CreateLanguageButton(parent, "AutoQualityButton", "画質を自動で調整",
            new Vector2(0.08f, 0.04f), new Vector2(0.34f, 0.10f));
        autoQualityText = autoQualityButton.GetComponentInChildren<Text>();
    }

    private Slider CreateSettingsSliderRow(GameObject parent, string name, string fallbackText,
                                           float yMin, float yMax, float minValue, float maxValue,
                                           bool wholeNumbers, out Text labelText)
    {
        GameObject labelObj = new GameObject($"{name}_Label");
        labelObj.transform.SetParent(parent.transform, false);
        RectTransform labelRect = labelObj.AddComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0.05f, yMin);
        labelRect.anchorMax = new Vector2(0.38f, yMax);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        labelText = labelObj.AddComponent<Text>();
        labelText.text = fallbackText;
        labelText.font = UIFontResolver.GetUIFont();
        labelText.fontSize = 24;
        labelText.resizeTextForBestFit = true;
        labelText.resizeTextMinSize = 20;
        labelText.resizeTextMaxSize = 24;
        labelText.color = Color.white;
        labelText.alignment = TextAnchor.MiddleLeft;

        GameObject sliderObj = new GameObject($"{name}_Slider");
        sliderObj.transform.SetParent(parent.transform, false);
        RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.40f, yMin);
        sliderRect.anchorMax = new Vector2(0.95f, yMax);
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = minValue;
        slider.maxValue = maxValue;
        slider.wholeNumbers = wholeNumbers;

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(sliderObj.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.3f);
        bgRect.anchorMax = new Vector2(1f, 0.7f);
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.15f, 0.15f, 0.15f, 1f);

        GameObject fillAreaObj = new GameObject("Fill Area");
        fillAreaObj.transform.SetParent(sliderObj.transform, false);
        RectTransform fillAreaRect = fillAreaObj.AddComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.3f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.7f);
        fillAreaRect.offsetMin = new Vector2(5f, 0f);
        fillAreaRect.offsetMax = new Vector2(-15f, 0f);

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(fillAreaObj.transform, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = UISystem.GameUI.Accent;

        GameObject handleAreaObj = new GameObject("Handle Slide Area");
        handleAreaObj.transform.SetParent(sliderObj.transform, false);
        RectTransform handleAreaRect = handleAreaObj.AddComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = new Vector2(10f, 0f);
        handleAreaRect.offsetMax = new Vector2(-10f, 0f);

        GameObject handleObj = new GameObject("Handle");
        handleObj.transform.SetParent(handleAreaObj.transform, false);
        RectTransform handleRect = handleObj.AddComponent<RectTransform>();
        handleRect.anchorMin = new Vector2(0.5f, 0f);
        handleRect.anchorMax = new Vector2(0.5f, 1f);
        handleRect.anchoredPosition = Vector2.zero;
        handleRect.sizeDelta = new Vector2(18f, 0f);
        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = Color.white;

        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImg;

        return slider;
    }

    /// <summary>
    /// 创建关闭按钮
    /// </summary>
    private void CreateCloseButton(GameObject parent)
    {
        GameObject buttonObj = new GameObject("CloseButton");
        buttonObj.transform.SetParent(parent.transform, false);
        
        RectTransform buttonRect = buttonObj.AddComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.38f, 0.04f);
        buttonRect.anchorMax = new Vector2(0.66f, 0.10f);
        buttonRect.offsetMin = Vector2.zero;
        buttonRect.offsetMax = Vector2.zero;

        closeButton = buttonObj.AddComponent<Button>();
        
        // 添加背景图片
        Image buttonImage = buttonObj.AddComponent<Image>();
        buttonImage.color = new Color(0.6f, 0.2f, 0.2f, 0.8f);
        
        // 设置按钮颜色
        ColorBlock colors = closeButton.colors;
        colors.normalColor = new Color(0.6f, 0.2f, 0.2f, 0.8f);
        colors.highlightedColor = new Color(0.7f, 0.3f, 0.3f, 0.9f);
        colors.pressedColor = new Color(0.5f, 0.1f, 0.1f, 1f);
        closeButton.colors = colors;
        
        // 创建按钮文本
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(buttonObj.transform, false);
        
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        
        closeText = textObj.AddComponent<Text>();
        closeText.text = "閉じる";
        closeText.font = UIFontResolver.GetUIFont();
        closeText.fontSize = 24;
        closeText.resizeTextForBestFit = true;
        closeText.resizeTextMinSize = 12;
        closeText.resizeTextMaxSize = 24;
        closeText.color = Color.white;
        closeText.alignment = TextAnchor.MiddleCenter;
        
        // 添加本地化组件
        LocalizedText localizedClose = textObj.AddComponent<LocalizedText>();
        localizedClose.TextKey = "ui.button.close";
    }
    #endregion
    
    #region 事件设置
    /// <summary>
    /// 设置按钮事件
    /// </summary>
    private void SetupButtonEvents()
    {
        if (chineseButton != null)
        {
            chineseButton.onClick.AddListener(() => SwitchLanguage(LanguageSettings.Language.ChineseSimplified));
        }
        
        if (englishButton != null)
        {
            englishButton.onClick.AddListener(() => SwitchLanguage(LanguageSettings.Language.English));
        }
        
        if (japaneseButton != null)
        {
            japaneseButton.onClick.AddListener(() => SwitchLanguage(LanguageSettings.Language.Japanese));
        }
        
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseSettings);
        }

        if (lookSensitivitySlider != null)
        {
            float fallbackSensitivity = playerController != null ? playerController.mouseSensitivity : GamePerformanceSettings.DefaultLookSensitivity;
            lookSensitivitySlider.SetValueWithoutNotify(GamePerformanceSettings.LoadLookSensitivity(fallbackSensitivity));
            lookSensitivitySlider.onValueChanged.AddListener(value =>
            {
                GamePerformanceSettings.SaveLookSensitivity(value);
                UpdateGameplaySettingsLabels();
            });
        }

        if (qualitySlider != null)
        {
            qualitySlider.minValue = 0f;
            qualitySlider.maxValue = Mathf.Max(0, QualitySettings.names.Length - 1);
            qualitySlider.wholeNumbers = true;
            qualitySlider.SetValueWithoutNotify(GetDisplayedQualityLevel());
            qualitySlider.onValueChanged.AddListener(value =>
            {
                GamePerformanceSettings.Instance.SetManualQualityLevel(Mathf.RoundToInt(value));
                UpdateGameplaySettingsLabels();
            });
        }

        if (autoQualityButton != null)
        {
            autoQualityButton.onClick.AddListener(() =>
            {
                GamePerformanceSettings.Instance.SetAutoQuality();
                RefreshQualitySlider();
                UpdateGameplaySettingsLabels();
            });
        }

        UpdateGameplaySettingsLabels();

        // 音量滑条
        var am = AudioManager.Instance;
        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.SetValueWithoutNotify(am.GetVolume(AudioChannel.Master));
            masterVolumeSlider.onValueChanged.AddListener(v => am.SetVolume(AudioChannel.Master, v));
        }
        if (bgmVolumeSlider != null)
        {
            bgmVolumeSlider.SetValueWithoutNotify(am.GetVolume(AudioChannel.BGM));
            bgmVolumeSlider.onValueChanged.AddListener(v => am.SetVolume(AudioChannel.BGM, v));
        }
        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.SetValueWithoutNotify(am.GetVolume(AudioChannel.SFX));
            sfxVolumeSlider.onValueChanged.AddListener(v =>
            {
                am.SetVolume(AudioChannel.SFX, v);
                am.PlayUI(AudioKeys.UI.Click); // 拖动时小反馈
            });
        }
        if (voiceVolumeSlider != null)
        {
            voiceVolumeSlider.SetValueWithoutNotify(am.GetVolume(AudioChannel.Voice));
            voiceVolumeSlider.onValueChanged.AddListener(v => am.SetVolume(AudioChannel.Voice, v));
        }
        if (uiVolumeSlider != null)
        {
            uiVolumeSlider.SetValueWithoutNotify(am.GetVolume(AudioChannel.UI));
            uiVolumeSlider.onValueChanged.AddListener(v =>
            {
                am.SetVolume(AudioChannel.UI, v);
                am.PlayUI(AudioKeys.UI.Click);
            });
        }
    }

    private void RefreshSettingsControlValues()
    {
        if (performanceSettings == null)
        {
            performanceSettings = GamePerformanceSettings.Instance;
        }

        if (lookSensitivitySlider != null)
        {
            float fallbackSensitivity = playerController != null ? playerController.mouseSensitivity : GamePerformanceSettings.DefaultLookSensitivity;
            lookSensitivitySlider.SetValueWithoutNotify(GamePerformanceSettings.LoadLookSensitivity(fallbackSensitivity));
        }

        RefreshQualitySlider();
        UpdateGameplaySettingsLabels();
    }

    private void RefreshQualitySlider()
    {
        if (qualitySlider == null)
        {
            return;
        }

        qualitySlider.minValue = 0f;
        qualitySlider.maxValue = Mathf.Max(0, QualitySettings.names.Length - 1);
        qualitySlider.SetValueWithoutNotify(GetDisplayedQualityLevel());
    }

    private int GetDisplayedQualityLevel()
    {
        if (performanceSettings == null)
        {
            performanceSettings = GamePerformanceSettings.Instance;
        }

        return performanceSettings.CurrentQualityLevel;
    }

    private void UpdateGameplaySettingsLabels()
    {
        if (performanceSettings == null)
        {
            performanceSettings = GamePerformanceSettings.Instance;
        }

        if (lookSensitivityLabel != null)
        {
            float value = lookSensitivitySlider != null
                ? lookSensitivitySlider.value
                : GamePerformanceSettings.LoadLookSensitivity(GamePerformanceSettings.DefaultLookSensitivity);
            lookSensitivityLabel.text = $"{GetLocalizedText("ui.settings.look_sensitivity", "カメラの動く速さ")}: {value:0.0}";
        }

        if (qualityLabel != null)
        {
            int qualityLevel = qualitySlider != null ? Mathf.RoundToInt(qualitySlider.value) : GetDisplayedQualityLevel();
            string modeLabel = performanceSettings.IsManualQualityEnabled
                ? GetLocalizedText("ui.settings.manual", "手動")
                : GetLocalizedText("ui.settings.auto", "自動");
            qualityLabel.text = $"{GetLocalizedText("ui.settings.quality", "画質")}: {performanceSettings.GetQualityDisplayName(qualityLevel)} ({modeLabel})";
        }

        if (autoQualityText != null)
        {
            autoQualityText.text = GetLocalizedText("ui.settings.auto_quality", "画質を自動で調整");
        }

        if (autoQualityButton != null)
        {
            autoQualityButton.interactable = performanceSettings.IsManualQualityEnabled;
        }
    }

    private string GetLocalizedText(string key, string fallback)
    {
        if (LocalizationManager.Instance == null)
        {
            return fallback;
        }

        string text = LocalizationManager.Instance.GetText(key);
        return string.IsNullOrEmpty(text) || text.StartsWith("[") ? fallback : text;
    }
    
    /// <summary>
    /// 切换语言
    /// </summary>
    private void SwitchLanguage(LanguageSettings.Language language)
    {
        Debug.Log($"切换语言: {language}");
        
        if (LocalizationManager.Instance != null)
        {
            LocalizationManager.Instance.SwitchLanguage(language);
            UpdateButtonStates(language);
            UpdateGameplaySettingsLabels();
        }
    }
    
    /// <summary>
    /// 更新按钮状态
    /// </summary>
    private void UpdateButtonStates(LanguageSettings.Language currentLanguage)
    {
        // 重置所有按钮颜色
        ResetButtonColor(chineseButton);
        ResetButtonColor(englishButton);
        ResetButtonColor(japaneseButton);
        
        // 高亮当前语言按钮
        Button activeButton = null;
        switch (currentLanguage)
        {
            case LanguageSettings.Language.ChineseSimplified:
                activeButton = chineseButton;
                break;
            case LanguageSettings.Language.English:
                activeButton = englishButton;
                break;
            case LanguageSettings.Language.Japanese:
                activeButton = japaneseButton;
                break;
        }
        
        if (activeButton != null)
        {
            HighlightButton(activeButton);
        }
    }
    
    /// <summary>
    /// 重置按钮颜色
    /// </summary>
    private void ResetButtonColor(Button button)
    {
        if (button != null)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.3f, 0.3f, 0.3f, 0.8f);
            button.colors = colors;
        }
    }
    
    /// <summary>
    /// 高亮按钮
    /// </summary>
    private void HighlightButton(Button button)
    {
        if (button != null)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.5f, 0.7f, 0.9f, 1f);
            button.colors = colors;
        }
    }
    #endregion
    
    #region 工具方法
    /// <summary>
    /// 查找玩家控制器
    /// </summary>
    private void FindPlayerController()
    {
        if (playerController == null)
        {
            playerController = FindFirstObjectByType<FirstPersonController>();
            
            if (playerController == null)
            {
                Debug.LogWarning("未找到FirstPersonController，设置界面将无法控制玩家移动");
            }
        }
    }
    
    /// <summary>
    /// 设置界面是否打开
    /// </summary>
    public bool IsSettingsOpen => isSettingsOpen;
    #endregion
}

internal static class ModalCanvasLayerGuard
{
    private const int ModalSortingOrder = 32767;
    private const int DemotionThreshold = 30000;
    private const int DemotedSortingOrder = 29999;

    internal sealed class Scope : IDisposable
    {
        private readonly Canvas modalCanvas;
        private readonly int originalModalSortingOrder;
        private readonly bool originalOverrideSorting;
        private readonly List<CanvasState> demotedCanvases;
        private bool isDisposed;

        internal Scope(Canvas modalCanvas, List<CanvasState> demotedCanvases)
        {
            this.modalCanvas = modalCanvas;
            originalModalSortingOrder = modalCanvas.sortingOrder;
            originalOverrideSorting = modalCanvas.overrideSorting;
            this.demotedCanvases = demotedCanvases;
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            for (int i = 0; i < demotedCanvases.Count; i++)
            {
                CanvasState state = demotedCanvases[i];
                if (state.Canvas != null)
                {
                    state.Canvas.sortingOrder = state.SortingOrder;
                }
            }

            if (modalCanvas != null)
            {
                modalCanvas.sortingOrder = originalModalSortingOrder;
                modalCanvas.overrideSorting = originalOverrideSorting;
            }

            isDisposed = true;
        }
    }

    internal readonly struct CanvasState
    {
        internal CanvasState(Canvas canvas)
        {
            Canvas = canvas;
            SortingOrder = canvas.sortingOrder;
        }

        internal Canvas Canvas { get; }
        internal int SortingOrder { get; }
    }

    internal static Scope Activate(Canvas modalCanvas)
    {
        if (modalCanvas == null)
        {
            return null;
        }

        List<CanvasState> demotedCanvases = new List<CanvasState>();
        Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null || canvas == modalCanvas || !canvas.isActiveAndEnabled)
            {
                continue;
            }

            if (canvas.sortingOrder >= DemotionThreshold)
            {
                demotedCanvases.Add(new CanvasState(canvas));
                canvas.sortingOrder = DemotedSortingOrder;
            }
        }

        Scope scope = new Scope(modalCanvas, demotedCanvases);
        modalCanvas.overrideSorting = true;
        modalCanvas.sortingOrder = ModalSortingOrder;
        return scope;
    }
}
