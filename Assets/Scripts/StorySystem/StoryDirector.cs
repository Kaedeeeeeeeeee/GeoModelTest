using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Core;
using UISystem;
using UnityEngine.SceneManagement;
using GeoModel.AudioSystem;

namespace StorySystem
{
    /// <summary>
    /// 简易剧情导演：监听关键事件并触发内置剧情段落（MVP）。
    /// </summary>
    public class StoryDirector : MonoBehaviour
    {
        private static StoryDirector _instance;
        public static StoryDirector Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("StoryDirector");
                    _instance = go.AddComponent<StoryDirector>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        /// <summary>
        /// 剧情协程已经启动、对话框正在显示，或对话刚关闭的保护帧内，都阻止游戏操作。
        /// 现场的镜头演出（钻探）进行中也一样：工具、轮盘、对话、提示都按剧情播放处理。
        /// </summary>
        public static bool IsStoryPlaybackActive =>
            (_instance != null && _instance._isRunningCinematic) || SubtitleUI.IsPlayerInputBlocked ||
            Core.CinematicState.IsPlaying;

        public static bool HasFinishedLabIntroduction =>
            _instance != null && _instance.HasFlag("story.lab.intro");

        private HashSet<string> _flags;
        [SerializeField] private bool enableDebugLog = true;
        [SerializeField] private string mainRescueSequenceResource = "Story/quest1.1";
        [SerializeField] private string labIntroSequenceResource = "Story/quest1.2";
        [SerializeField] private string phaseShifterSequenceResource = "Story/quest3.2";
        [SerializeField] private string labReturnSequenceResource = "Story/quest3.4";
        [SerializeField] private string chapter4FieldSequenceResource = "Story/quest4.2";
        [SerializeField] private string chapter4ReturnSequenceResource = "Story/quest4.4";
        [SerializeField] private string chapter5FieldSequenceResource = "Story/quest5.2";
        private bool _isRunningCinematic = false;

        private static readonly List<SubtitleUI.SubtitleLine> DefaultMainRescueLines = new List<SubtitleUI.SubtitleLine>
        {
            new SubtitleUI.SubtitleLine("大きな揺れだ。まず机の下で身を守ろう。"),
            new SubtitleUI.SubtitleLine("揺れが強くなり、視界が白い光に包まれた。"),
            new SubtitleUI.SubtitleLine("目を開けると、見たことのない場所にいた。", triggerCameraShake: true)
        };

        private static readonly List<SubtitleUI.SubtitleLine> DefaultLabIntroLines = new List<SubtitleUI.SubtitleLine>
        {
            new SubtitleUI.SubtitleLine("旁白", "已经安全抵达实验室。"),
            new SubtitleUI.SubtitleLine("旁白", "接下来领取基础工具，开始研究。"),
            new SubtitleUI.SubtitleLine("系统", "领取任务：实验室引导")
        };

        private static readonly List<SubtitleUI.SubtitleLine> DefaultPhaseShifterLines = new List<SubtitleUI.SubtitleLine>
        {
            new SubtitleUI.SubtitleLine("Dr.Kaede", "フェーズシフターの調整が完了したわ。転送前に最終チェックをしましょう。"),
            new SubtitleUI.SubtitleLine("ナレーション", "静かな研究室で、淡い光が転送装置を包み込む。")
        };

        private static readonly List<SubtitleUI.SubtitleLine> DefaultLabReturnLines = new List<SubtitleUI.SubtitleLine>
        {
            new SubtitleUI.SubtitleLine("ナレーション", "研究室に戻った。報告と次の準備を進めよう。"),
            new SubtitleUI.SubtitleLine("主人公", "ただいま戻りました。次の段階に進みましょう。")
        };

        private static readonly List<SubtitleUI.SubtitleLine> DefaultChapter4ReturnLines = new List<SubtitleUI.SubtitleLine>
        {
            new SubtitleUI.SubtitleLine("ナレーション", "再びG-Labへ戻った。調査結果を整理しよう。"),
            new SubtitleUI.SubtitleLine("Dr.Kaede", "ボーリングサンプルの解析を始めよう。準備ができたら声をかけてくれ。")
        };

        private static readonly List<SubtitleUI.SubtitleLine> DefaultChapter4FieldLines = new List<SubtitleUI.SubtitleLine>
        {
            new SubtitleUI.SubtitleLine("ナレーション", "目的地点に転送された。空気が張りつめている。"),
            new SubtitleUI.SubtitleLine("Dr.Kaede", "推奨装置かドリルタワーでサンプルを採取して。深さと圧力のログも忘れずに。")
        };

        private static readonly List<SubtitleUI.SubtitleLine> DefaultChapter5FieldLines = new List<SubtitleUI.SubtitleLine>
        {
            new SubtitleUI.SubtitleLine("ナレーション", "野外に到着した。新しい指示を確認しよう。"),
            new SubtitleUI.SubtitleLine("Dr.Kaede", "ドローンを活用して周囲を調べてくれ。異常があればすぐに報告だ。")
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            _ = Instance; // 确保创建
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            _flags = ProgressPersistence.LoadFlags();
            if (enableDebugLog) Debug.Log($"[StoryDirector] 初始化，已载入标记: {_flags.Count}");
            GameEventBus.SceneLoaded += OnSceneLoaded;
            // 兜底：若事件未触发，延迟检查当前场景一次
            StartCoroutine(DelayedCheckCurrentScene());
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                GameEventBus.SceneLoaded -= OnSceneLoaded;
            }
        }

        private void OnSceneLoaded(string sceneName)
        {
            // 强制日志（不受 enableDebugLog 控制），方便 WebGL 用户从 Console 直接定位
            Debug.Log($"[StoryDirector] OnSceneLoaded: {sceneName} | flags={string.Join(",", _flags)} | _isRunningCinematic={_isRunningCinematic}");

            if (InvestigationProgress.IsComplete && sceneName == "Laboratory Scene")
            {
                PlayReport();
                return;
            }

            // 场景1：首次进入 MainScene → 地震演出 + 对白
            if (sceneName == "MainScene")
            {
                bool hasMainRescueFlag = HasFlag("story.main.rescue");
                Debug.Log($"[StoryDirector] MainScene 分支 | story.main.rescue flag={hasMainRescueFlag}");
                if (!hasMainRescueFlag)
                {
                    if (!_isRunningCinematic)
                    {
                        Debug.Log("[StoryDirector] 启动 Run_MainScene_Rescue 协程");
                        StartCoroutine(Run_MainScene_Rescue());
                    }
                    else
                    {
                        Debug.LogWarning("[StoryDirector] MainScene 演出被 _isRunningCinematic=true 阻止");
                    }
                    return;
                }
                Debug.Log("[StoryDirector] story.main.rescue flag 已设置，跳过演出（如要重播：URL 加 ?resetstory=1）");
            }

            // 场景2/3：首次进入 Laboratory Scene → 实验室开场对白 + 解锁地质锤
            if (sceneName == "Laboratory Scene")
            {
                if (!HasFlag("story.lab.intro"))
                {
                    if (!_isRunningCinematic) StartCoroutine(Run_Laboratory_Intro());
                    return;
                }

                var qm = QuestSystem.QuestManager.Instance;
                if (qm != null)
                {
                    if (qm.GetQuestStatus("q.lab.return") == QuestSystem.QuestStatus.InProgress &&
                        !qm.IsObjectiveCompleted("q.lab.return.enter_lab") &&
                        !HasFlag("story.lab.return"))
                    {
                        if (!_isRunningCinematic) StartCoroutine(Run_Laboratory_Return());
                        return;
                    }

                    if (qm.GetQuestStatus("q.chapter4.return") == QuestSystem.QuestStatus.InProgress &&
                        !qm.IsObjectiveCompleted("q.chapter4.return.enter_lab") &&
                        !HasFlag("story.chapter4.return"))
                    {
                        if (!_isRunningCinematic) StartCoroutine(Run_Laboratory_Return_Chapter4());
                        return;
                    }
                    if (qm.GetQuestStatus("q.chapter5.return") == QuestSystem.QuestStatus.InProgress &&
                        !qm.IsObjectiveCompleted("q.chapter5.return.enter_lab") &&
                        !HasFlag("story.chapter5.return"))
                    {
                        qm.CompleteObjective("q.chapter5.return.enter_lab");
                        SetFlag("story.chapter5.return");
                        return;
                    }
                }
            }

            if (sceneName == "MainScene")
            {
                var qm = QuestSystem.QuestManager.Instance;
                if (qm != null)
                {
                    if (qm.GetQuestStatus("q.chapter4.sample") == QuestSystem.QuestStatus.InProgress &&
                        !qm.IsObjectiveCompleted("q.chapter4.sample.collect") &&
                        !HasFlag("story.chapter4.sample_intro"))
                    {
                        if (!_isRunningCinematic) StartCoroutine(Run_Chapter4_FieldSequence());
                        return;
                    }

                    if (qm.GetQuestStatus("q.field.phase") == QuestSystem.QuestStatus.InProgress &&
                        !qm.IsObjectiveCompleted("q.field.phase.enter_field") &&
                        !HasFlag("story.field.phase_intro"))
                    {
                        if (!_isRunningCinematic) StartCoroutine(Run_Field_PhaseShifterIntro());
                        return;
                    }

                    if (qm.GetQuestStatus("q.chapter5.field") == QuestSystem.QuestStatus.InProgress &&
                        !qm.IsObjectiveCompleted("q.chapter5.field.enter_field") &&
                        !HasFlag("story.chapter5.field"))
                    {
                        if (!_isRunningCinematic) StartCoroutine(Run_Chapter5_FieldSequence());
                        return;
                    }
                }
            }
        }

        private IEnumerator DelayedCheckCurrentScene()
        {
            yield return null; // 下一帧，等待场景稳定
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (enableDebugLog) Debug.Log($"[StoryDirector] DelayedCheckCurrentScene: {active}");
            OnSceneLoaded(active);
        }

        private bool HasFlag(string key) => _flags != null && _flags.Contains(key);
        private void SetFlag(string key)
        {
            if (_flags == null) _flags = new HashSet<string>();
            if (_flags.Add(key))
            {
                ProgressPersistence.SaveFlags(_flags);
            }
        }

        /// <summary>
        /// 强制从 PlayerPrefs 重新载入剧情 flags。给 ProgressResetService.ResetAll() 用：
        /// StoryDirector 是 DontDestroyOnLoad 单例，启动时已 load 过 flags 到 _flags HashSet；
        /// 即便外部清掉 PlayerPrefs key，内存里的 _flags 也不变 → HasFlag 仍返回 true → 跳过演出。
        /// 调这个方法可以让 _flags 重新跟 PlayerPrefs 对齐（如果 key 不存在，结果是空 HashSet）。
        /// </summary>
        public void ReloadFlags()
        {
            _flags = ProgressPersistence.LoadFlags();
            _isRunningCinematic = false; // 顺便重置正在演出的标志，防止某种残留
            Debug.Log($"[StoryDirector] ReloadFlags 完成，当前 flags 数量: {_flags.Count}");
        }

        private List<SubtitleUI.SubtitleLine> LoadStoryLines(string resourcePath, IReadOnlyList<SubtitleUI.SubtitleLine> fallback)
        {
            var sequence = StorySequenceLoader.LoadFromResources(resourcePath, enableDebugLog);
            if (sequence != null)
            {
                var loadedLines = sequence.ToSubtitleLines();
                for (int i = 0; i < loadedLines.Count; i++)
                {
                    var line = loadedLines[i];
                    line.ContentId = resourcePath + "#" + i;
                    loadedLines[i] = line;
                }
                if (loadedLines.Count > 0) return loadedLines;
            }

            return fallback != null ? new List<SubtitleUI.SubtitleLine>(fallback) : new List<SubtitleUI.SubtitleLine>();
        }

        private IEnumerator Run_MainScene_Rescue()
        {
            _isRunningCinematic = true;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_MainScene_Rescue 开始");

            // 进入场景即切第三人称，正面朝向角色，并在期间保持震动与字幕推进
            var lines = LoadStoryLines(mainRescueSequenceResource, DefaultMainRescueLines);
            // 最后一句（「目の前が、まっ白な光につつまれた」）之后：镜头继续震动，同时画面被白光吞没；
            // 白屏期间切换到实验室，由 EarthquakeTransitionEffect 在实验室加载完成后淡出白屏。
            yield return StartCoroutine(ThirdPersonCinematicAction.ExecuteWithShakeFacingFront(
                lines, 0.6f, () => EarthquakeTransitionEffect.Instance.PlayWhiteOut()));

            SetFlag("story.main.rescue");
            // 演出结束后，自动切换到实验室，触发第二段剧情。
            // 白屏保持一小段再切：主摄像机此时才还原，先让它在白屏下稳定一帧以上；
            // PlayMode 测试也依赖这段间隔，在教室被隐藏前确认新游戏的教室入口。
            yield return new WaitForSeconds(0.35f);
            if (enableDebugLog) Debug.Log("[StoryDirector] 切换到 Laboratory Scene 以进入第二段剧情");
            SwitchToLaboratoryScene();

            _isRunningCinematic = false;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_MainScene_Rescue 结束");
        }

        private static void SwitchToLaboratoryScene()
        {
            var gsm = GameSceneManager.Instance;
            if (gsm != null)
            {
                gsm.SwitchToScene("Laboratory Scene");
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("Laboratory Scene");
            }
        }

        private IEnumerator Run_Laboratory_Intro()
        {
            _isRunningCinematic = true;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Laboratory_Intro 开始");

            FirstPersonController controller = null;
            bool previousControllerState = false;
            controller = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
            if (controller != null)
            {
                previousControllerState = controller.enabled;
                controller.enabled = false;
            }

            // 等开场白光淡出后再开始对白（白屏超时也会自行淡出，这里再加一层上限防止卡住）
            float waitTransition = 0f;
            while (EarthquakeTransitionEffect.IsBusy && waitTransition < 15f)
            {
                waitTransition += Time.unscaledDeltaTime;
                yield return null;
            }

            // 简易对白（可复用字幕UI）
            var lines = LoadStoryLines(labIntroSequenceResource, DefaultLabIntroLines);
            yield return PlayLinesWithCameraShake(lines);

            // 发起/推进首个任务（奖励在任务完成时发放）
            QuestSystem.QuestManager.Instance.StartQuest("q.lab.intro");
            QuestSystem.QuestManager.Instance.CompleteObjective("q.lab.intro.intro_done");

            if (controller != null)
            {
                controller.enabled = previousControllerState;
            }

            SetFlag("story.lab.intro");
            _isRunningCinematic = false;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Laboratory_Intro 结束");
        }

        public void PlaySequence(string resourcePath, Action onComplete = null, bool disablePlayerControl = true)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                onComplete?.Invoke();
                return;
            }

            StartCoroutine(PlaySequenceRoutine(resourcePath, onComplete, disablePlayerControl));
        }

        /// <summary>
        /// 显示结尾调查报告（A/B/C 评级 + 正解数），用于最终 beat 结束时。
        /// </summary>
        public void PlayReminder(string speaker, string text, Action onComplete = null)
        {
            StartCoroutine(PlayReminderRoutine(speaker, text, onComplete));
        }

        private IEnumerator PlayReminderRoutine(string speaker, string text, Action onComplete)
        {
            while (_isRunningCinematic) yield return null;
            _isRunningCinematic = true;
            yield return SubtitleUI.ShowSequence(new[] { new SubtitleUI.SubtitleLine(speaker, text) });
            _isRunningCinematic = false;
            onComplete?.Invoke();
        }

        public void CancelPlayback()
        {
            StopAllCoroutines();
            StoryDirectorRunner.Instance.StopAllCoroutines();
            _isRunningCinematic = false;
            SubtitleUI.CancelAll();
            // 白光过场的协程由上面的 Runner 驱动，被停掉后要手动收起遮罩，否则会盖住标题画面
            EarthquakeTransitionEffect.CancelAll();
            StoryVoice.Stop();
            // 序列中途被取消（回标题）时不会走到 ShowSequence 末尾的清理，环境音要在这里停
            AudioManager.Instance?.StopAmbience(0f);
        }

        public void PlayReport(Action onComplete = null)
        {
            StartCoroutine(SubtitleUI.ShowReport(onComplete));
        }

        private IEnumerator PlaySequenceRoutine(string resourcePath, Action onComplete, bool disablePlayerControl)
        {
            while (_isRunningCinematic)
            {
                yield return null;
            }

            _isRunningCinematic = true;

            FirstPersonController controller = null;
            bool previousControllerState = false;
            if (disablePlayerControl)
            {
                controller = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
                if (controller != null)
                {
                    previousControllerState = controller.enabled;
                    controller.enabled = false;
                }
            }

            var lines = LoadStoryLines(resourcePath, null);
            yield return PlayLinesWithCameraShake(lines);

            if (controller != null)
            {
                controller.enabled = previousControllerState;
            }

            _isRunningCinematic = false;
            onComplete?.Invoke();
        }

        private IEnumerator PlayLinesWithCameraShake(IReadOnlyList<SubtitleUI.SubtitleLine> lines)
        {
            yield return SubtitleUI.ShowSequence(
                lines,
                null,
                (line, _) =>
                {
                    if (!line.TriggerCameraShake) return;
                    float amplitude = line.ShakeAmplitudeOverride > 0f ? line.ShakeAmplitudeOverride : 0.6f;
                    StoryDirectorRunner.Instance.Run(CameraShakeAction.Execute(0.9f, amplitude));
                    float volumeScale = Mathf.Clamp01(amplitude);
                    PersistentEarthquakeController.Instance?.PlayEarthquakeSfxOneShot(volumeScale);
                });
        }

        private IEnumerator Run_Field_PhaseShifterIntro()
        {
            _isRunningCinematic = true;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Field_PhaseShifterIntro 开始");

            var lines = LoadStoryLines(phaseShifterSequenceResource, DefaultPhaseShifterLines);
            yield return PlayLinesWithCameraShake(lines);

            var qm = QuestSystem.QuestManager.Instance;
            if (qm != null)
            {
                qm.CompleteObjective("q.field.phase.enter_field");
            }

            SetFlag("story.field.phase_intro");
            _isRunningCinematic = false;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Field_PhaseShifterIntro 结束");
        }

        private IEnumerator Run_Chapter4_FieldSequence()
        {
            _isRunningCinematic = true;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Chapter4_FieldSequence 开始");

            var lines = LoadStoryLines(chapter4FieldSequenceResource, DefaultChapter4FieldLines);
            yield return PlayLinesWithCameraShake(lines);

            QuestSystem.QuestManager.Instance?.MarkChapter4SampleIntroPlayed();
            SetFlag("story.chapter4.sample_intro");
            _isRunningCinematic = false;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Chapter4_FieldSequence 结束");
        }

        public void MarkChapter4FieldIntroPlayed()
        {
            SetFlag("story.chapter4.sample_intro");
        }

        private IEnumerator Run_Chapter5_FieldSequence()
        {
            _isRunningCinematic = true;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Chapter5_FieldSequence 开始");

            var lines = LoadStoryLines(chapter5FieldSequenceResource, DefaultChapter5FieldLines);
            yield return PlayLinesWithCameraShake(lines);

            var qm = QuestSystem.QuestManager.Instance;
            if (qm != null)
            {
                qm.CompleteObjective("q.chapter5.field.enter_field");
            }

            SetFlag("story.chapter5.field");
            _isRunningCinematic = false;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Chapter5_FieldSequence 结束");
        }

        private IEnumerator Run_Laboratory_Return()
        {
            _isRunningCinematic = true;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Laboratory_Return 开始");

            var lines = LoadStoryLines(labReturnSequenceResource, DefaultLabReturnLines);
            yield return PlayLinesWithCameraShake(lines);

            var qm = QuestSystem.QuestManager.Instance;
            if (qm != null)
            {
                qm.CompleteObjective("q.lab.return.enter_lab");
            }

            SetFlag("story.lab.return");
            _isRunningCinematic = false;
            if (enableDebugLog) Debug.Log("[StoryDirector] Run_Laboratory_Return 结束");
        }

        private IEnumerator Run_Laboratory_Return_Chapter4()
        {
            _isRunningCinematic = true;
            var controller = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
            bool wasEnabled = controller != null && controller.enabled;
            if (controller != null) controller.enabled = false;
            var lines = LoadStoryLines("Story/beat3", null);
            yield return PlayLinesWithCameraShake(lines);
            InvestigationProgress.MarkLabAnalysis();
            yield return PlayLinesWithCameraShake(LoadStoryLines("Story/beat4", null));
            InvestigationProgress.MarkComplete();
            QuestSystem.QuestManager.Instance.CompleteObjective("q.chapter4.return.enter_lab");
            SetFlag("story.chapter4.return");
            SceneSystem.GameSession.SaveCheckpoint();
            _isRunningCinematic = false;
            if (controller != null) controller.enabled = wasEnabled;
            yield return SubtitleUI.ShowReport();
        }

    /// <summary>
    /// 简易屏幕震动效果（对主摄像机的位置施加噪声）。
    /// </summary>
    public static class CameraShakeAction
    {
        public static IEnumerator Execute(float duration, float amplitude)
        {
            var cam = Camera.main;
            if (cam == null) yield break;

            var t = 0f;
            var original = cam.transform.localPosition;
            var seed = UnityEngine.Random.value * 1000f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float x = (Mathf.PerlinNoise(seed, Time.time * 10f) - 0.5f) * 2f * amplitude;
                float y = (Mathf.PerlinNoise(Time.time * 10f, seed) - 0.5f) * 2f * amplitude * 0.6f;
                cam.transform.localPosition = original + new Vector3(x, y, 0f);
                yield return null;
            }
            cam.transform.localPosition = original;
        }
    }

    /// <summary>
    /// 简易第三人称镜头+字幕演出（临时镜头，结束后还原）。
    /// </summary>
    public static class ThirdPersonCinematicAction
    {
        /// <summary>
        /// 立即切至第三人称，镜头位于角色前方对脸，并在期间对镜头加入震动与字幕推进。
        /// outro（可选）：字幕结束后、还原主摄像机之前播放的收尾演出，期间镜头保持并加强震动。
        /// </summary>
        public static IEnumerator ExecuteWithShakeFacingFront(IReadOnlyList<SubtitleUI.SubtitleLine> lines, float shakeAmplitude,
            Func<IEnumerator> outro = null)
        {
            var player = GameObject.Find("Lily");
            var mainCam = Camera.main;
            const float cameraDistance = 1.8f;
            const float cameraHeight = 1.6f;
            const float focusHeight = 1.1f; // chest-level focus so the shot tilts slightly downward

            // 禁用玩家控制（有则禁用）
            var fpc = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
            bool fpcPrev = fpc != null && fpc.enabled;
            if (fpc != null) fpc.enabled = false;

            if (player == null || mainCam == null)
            {
                // 兜底：仅播放字幕
                yield return SubtitleUI.ShowSequence(lines);
                if (outro != null) yield return outro();
                if (fpc != null) fpc.enabled = fpcPrev;
                yield break;
            }

            // 关闭主摄像机
            var mainCamGO = mainCam.gameObject;
            mainCamGO.SetActive(false);

            // 创建临时镜头
            var cine = new GameObject("CinematicCamera");
            var cam = cine.AddComponent<Camera>();
            var target = player.transform;

            // 同步字幕
            bool subtitlesFinished = lines == null || lines.Count == 0;
            bool shakeActive = false;
            float activeShakeAmplitude = shakeAmplitude;
            var subtitleRoutine = SubtitleUI.ShowSequence(
                lines,
                () => subtitlesFinished = true,
                (line, index) =>
                {
                    if (!shakeActive && line.TriggerCameraShake)
                    {
                        float volumeScale = Mathf.Clamp01(
                            line.ShakeAmplitudeOverride > 0f ? line.ShakeAmplitudeOverride : shakeAmplitude);
                        PersistentEarthquakeController.Instance?.PlayEarthquakeSfxOneShot(volumeScale);
                        shakeActive = true;
                        if (line.ShakeAmplitudeOverride > 0f)
                        {
                            activeShakeAmplitude = line.ShakeAmplitudeOverride;
                        }
                    }
                });
            var subtitleRunner = StoryDirectorRunner.Instance; // 用于驱动并行协程
            subtitleRunner.Run(subtitleRoutine);

            // 抖动噪声种子
            float seed = UnityEngine.Random.value * 1000f;
            Vector3 desiredPos = target.position;
            // 初始化镜头位置避免第一帧跳变
            var initialFocus = target.position + Vector3.up * focusHeight;
            cam.transform.position = target.position + Vector3.up * cameraHeight + target.forward * cameraDistance;
            cam.transform.LookAt(initialFocus);

            bool outroStarted = false;
            bool outroFinished = outro == null;
            float outroBaseAmplitude = 0f;
            float outroElapsed = 0f;
            while (!subtitlesFinished || !outroFinished)
            {
                if (subtitlesFinished && !outroStarted)
                {
                    outroStarted = true;
                    shakeActive = true;
                    outroBaseAmplitude = Mathf.Max(activeShakeAmplitude, shakeAmplitude);
                    subtitleRunner.Run(RunThenFlag(outro(), () => outroFinished = true));
                }
                if (outroStarted)
                {
                    // 收尾期间震动逐渐加强
                    outroElapsed += Time.unscaledDeltaTime;
                    activeShakeAmplitude = outroBaseAmplitude * (1f + Mathf.Clamp01(outroElapsed / 1.2f) * 0.5f);
                }

                // 角色正面：在角色前方一定距离，看向头部
                var focus = target.position + Vector3.up * focusHeight;
                var inFront = target.position + Vector3.up * cameraHeight + target.forward * cameraDistance;
                desiredPos = inFront;

                // 叠加震动（对当前镜头生效）
                Vector3 shake = Vector3.zero;
                if (shakeActive && activeShakeAmplitude > 0f)
                {
                    float x = (Mathf.PerlinNoise(seed, Time.time * 10f) - 0.5f) * 2f * activeShakeAmplitude * 0.6f;
                    float y = (Mathf.PerlinNoise(Time.time * 10f, seed) - 0.5f) * 2f * activeShakeAmplitude;
                    shake = new Vector3(x, y, 0f);
                }

                var currentPos = cam.transform.position == Vector3.zero ? desiredPos : cam.transform.position;
                cam.transform.position = Vector3.Lerp(currentPos, desiredPos, 0.35f) + shake;
                cam.transform.LookAt(focus);
                yield return null;
            }

            // 清理
            UnityEngine.Object.Destroy(cine);
            mainCamGO.SetActive(true);

            // 恢复玩家控制
            if (fpc != null) fpc.enabled = fpcPrev;
        }

        private static IEnumerator RunThenFlag(IEnumerator routine, Action onDone)
        {
            if (routine != null) yield return routine;
            onDone?.Invoke();
        }
    }

    /// <summary>
    /// 极简字幕 UI（叠加一个最高层 Canvas + Text）。
    /// </summary>
    public static class SubtitleUI
    {
        private static int activeSequenceCount;
        private static int inputBlockReleaseFrame = -1;

        /// <summary>
        /// 是否有剧情对话框正在显示。
        /// </summary>
        public static bool IsDialogOpen => activeSequenceCount > 0;

        public static void CancelAll()
        {
            foreach (var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.name == "SubtitleCanvas" || canvas.name == "ReportCanvas") UnityEngine.Object.Destroy(canvas.gameObject);
            activeSequenceCount = 0;
            inputBlockReleaseFrame = Time.frameCount + 1;
        }

        /// <summary>
        /// 玩家输入是否应该被阻止（对话进行中或刚关闭的下一帧）。
        /// </summary>
        public static bool IsPlayerInputBlocked =>
            IsDialogOpen || Time.frameCount <= inputBlockReleaseFrame;

        // 对话/报告期间临时解锁鼠标供 UI 点击。
        // 强制写放在 StoryDirectorRunner.LateUpdate 里，保证在所有 Update 之后跑，
        // 任何在 Update 里偷偷把鼠标锁回去的脚本（FPC / MobileCursorManager 等）都被一帧内覆盖掉。
        private static CursorLockMode _prevCursorLock;
        private static bool _prevCursorVisible;

        private static void MarkDialogOpened()
        {
            if (activeSequenceCount == 0)
            {
                _prevCursorLock = Cursor.lockState;
                _prevCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                // 确保 Runner 已实例化（其 LateUpdate 将每帧强制 Cursor）
                _ = StoryDirectorRunner.Instance;
            }
            activeSequenceCount++;
        }

        private static void MarkDialogClosed()
        {
            activeSequenceCount = Mathf.Max(0, activeSequenceCount - 1);
            if (activeSequenceCount == 0)
            {
                Cursor.lockState = _prevCursorLock;
                Cursor.visible = _prevCursorVisible;
            }
            inputBlockReleaseFrame = Time.frameCount + 1;
        }

        /// <summary>
        /// 运行时已解析的选择题选项（文本已本地化）。
        /// </summary>
        public class SubtitleChoice
        {
            public string ChoiceId;
            public string Text;
            public bool IsCorrect;
            public string Feedback;
            public string FeedbackKey; // 配音ファイル名
        }

        public struct SubtitleLine
        {
            public string Speaker;
            public string ContentId;
            public string Text;
            public bool TriggerCameraShake;
            public float ShakeAmplitudeOverride;

            // 选择题支持（可选）：QuestionId 用于计分/报告，Choices 为 null/空表示普通线性台词。
            public string QuestionId;
            public string QuestionVersion;
            public System.Collections.Generic.List<SubtitleChoice> Choices;
            public string Hint; // 选择题"ヒント"按钮显示的提示文本（可选）

            // 知识讲解插画 banner 资源键（可选）。Resources/Story/Illustrations/<key>，"-" 收起，空/缺省保持不变。
            public string IllustrationKey;

            // 环境音与音效（可选），见 StoryDialogueLine.ambience / sfx。
            public string Ambience;
            public string Sfx;

            // 配音のキー（= textKey）。StreamingAssets/Voice/<lang>/<key>.mp3
            public string VoiceKey;
            public string HintKey;

            // 知識インタラクションカード（可選）。null なら普通の台詞。
            public KnowledgeCard Card;

            // 証拠カード（可選）：この行で手に入れる証拠の名前（ローカライズ済み）と分析用 id。
            public string Evidence;
            public string EvidenceId;

            public bool HasCard => Card != null;
            public bool HasChoices => Choices != null && Choices.Count > 0;
            public bool HasHint => !string.IsNullOrEmpty(Hint);

            public SubtitleLine(string speaker, string text, bool triggerCameraShake = false, float shakeAmplitudeOverride = 0f)
            {
                Speaker = speaker;
                ContentId = null;
                Text = text ?? string.Empty;
                TriggerCameraShake = triggerCameraShake;
                ShakeAmplitudeOverride = shakeAmplitudeOverride;
                QuestionId = null;
                QuestionVersion = QuizScoreManager.DefaultQuestionVersion;
                Choices = null;
                Hint = null;
                IllustrationKey = null;
                Ambience = null;
                Sfx = null;
                VoiceKey = null;
                HintKey = null;
                Card = null;
                Evidence = null;
                EvidenceId = null;
            }

            public SubtitleLine(string text, bool triggerCameraShake = false, float shakeAmplitudeOverride = 0f)
                : this(string.Empty, text, triggerCameraShake, shakeAmplitudeOverride)
            {
            }
        }

        public static IEnumerator ShowSequence(
            IReadOnlyList<SubtitleLine> lines,
            System.Action onComplete = null,
            System.Action<SubtitleLine, int> onLineDisplayed = null)
        {
            if (lines == null || lines.Count == 0)
            {
                onComplete?.Invoke();
                yield break;
            }

            MarkDialogOpened();

            var canvasGO = new GameObject("SubtitleCanvas");
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            UISystem.GameUI.RegisterScreenCanvas(canvas);
            canvas.sortingOrder = 32766;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGO.AddComponent<GraphicRaycaster>();

            EnsureEventSystem(canvasGO.transform);

            // 全屏点击捕获：在 bg 以外的屏幕区域也能点击推进对话。
            // 放在 canvas 最底层（先于立绘和 bg 添加 → 渲染顺序最靠后），
            // 选择题/选项按钮在更高层级，自然抢先消费 click。
            var clickCatcher = new GameObject("ClickCatcher");
            clickCatcher.transform.SetParent(canvasGO.transform, false);
            var ccRt = clickCatcher.AddComponent<RectTransform>();
            ccRt.anchorMin = Vector2.zero; ccRt.anchorMax = Vector2.one;
            ccRt.offsetMin = Vector2.zero; ccRt.offsetMax = Vector2.zero;
            var ccImg = clickCatcher.AddComponent<Image>();
            ccImg.color = new Color(0f, 0f, 0f, 0f); // 完全透明但 raycastTarget 默认 true
            var ccBtn = clickCatcher.AddComponent<Button>();
            ccBtn.transition = Selectable.Transition.None;
            ccBtn.targetGraphic = ccImg;
            var ccNav = ccBtn.navigation; ccNav.mode = Navigation.Mode.None; ccBtn.navigation = ccNav;

            // 立绘槽（要在 bg 之前创建，让对话框渲染在立绘之上）
            LoadPortraits();
            bool phone = SceneManager.GetActiveScene().name == "MainScene";
            Sprite leftSprite = phone ? LoadPortraitVariant("player-phone", _spritePlayer) : _spritePlayer;
            Sprite rightSprite = phone ? LoadPortraitVariant("kaede-phone", _spriteKaede) : _spriteKaede;
            Image portraitLeft = leftSprite != null ? CreatePortrait(canvasGO.transform, leftSprite, false) : null;
            Image portraitRight = rightSprite != null ? CreatePortrait(canvasGO.transform, rightSprite, true) : null;
            bool leftAppeared = false;
            bool rightAppeared = false;

            // 知识讲解插画 banner（顶部，对话框上方 / 选项面板上沿之上 / 两条立绘之间居中）
            // 点击 banner → 全屏看大图（预览较小也能看清注音）
            Image illustration = CreateIllustrationBanner(canvasGO.transform);
            string currentIllustrationKey = null;
            string lastTeachingIllustrationKey = null; // 直前に見せた教える図（まちがえたら見せ直す）
            {
                var illBtn = illustration.gameObject.AddComponent<Button>();
                illBtn.transition = Selectable.Transition.None;
                illBtn.targetGraphic = illustration;
                var illNav = illBtn.navigation; illNav.mode = Navigation.Mode.None; illBtn.navigation = illNav;
                illBtn.onClick.AddListener(() =>
                {
                    if (illustration != null && illustration.sprite != null && illustration.raycastTarget)
                        ShowIllustrationFullscreen(canvasGO.transform, illustration.sprite);
                });
            }

            var bg = new GameObject("BG");
            bg.transform.SetParent(canvasGO.transform, false);
            var bgRt = bg.AddComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0.08f, StoryLayout.DialogBottom);
            bgRt.anchorMax = new Vector2(0.92f, StoryLayout.DialogTop);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bg.AddComponent<Image>();
            bgImg.color = GameUI.Surface;

            var button = bg.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = bgImg;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            var textGO = new GameObject("Text");
            textGO.transform.SetParent(bg.transform, false);
            var tr = textGO.AddComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            var txt = textGO.AddComponent<TextMeshProUGUI>();
            ApplyTmpFont(txt);
            txt.fontSize = 34;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.TopLeft;
            txt.lineSpacing = RubyLineSpacing;
            txt.raycastTarget = false;
            var pager = new DialoguePager(txt); // 给头顶注音留行距
            tr.offsetMin = new Vector2(36f, 48f);
            tr.offsetMax = new Vector2(-36f, -68f);

            var speakerGO = new GameObject("Speaker");
            speakerGO.transform.SetParent(bg.transform, false);
            var speakerRt = speakerGO.AddComponent<RectTransform>();
            speakerRt.anchorMin = new Vector2(0f, 1f);
            speakerRt.anchorMax = new Vector2(1f, 1f);
            speakerRt.pivot = new Vector2(0.5f, 1f);
            speakerRt.anchoredPosition = new Vector2(0f, 0f);
            speakerRt.offsetMin = new Vector2(24f, -40f);
            speakerRt.offsetMax = new Vector2(-24f, -12f);
            var speakerTxt = speakerGO.AddComponent<TextMeshProUGUI>();
            ApplyTmpFont(speakerTxt);
            speakerTxt.fontSize = 24;
            speakerTxt.color = GameUI.Accent;
            speakerTxt.raycastTarget = false;
            speakerTxt.alignment = TextAlignmentOptions.TopLeft;
            void ShowSpeaker(string speaker, string kind = "dialogue")
            {
                string fallback = kind == "dialogue"
                    ? LocalizedOr("story.speaker.narration", "ナレーション")
                    : LocalizedOr("ui.history." + kind, kind == "hint" ? "ヒント" : "フィードバック");
                speakerTxt.text = FuriganaProcessor.Process(string.IsNullOrWhiteSpace(speaker) ? fallback : speaker);
                speakerGO.SetActive(true);
            }

            var hintGO = new GameObject("Hint");
            hintGO.transform.SetParent(bg.transform, false);
            var hintRt = hintGO.AddComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(0.5f, 0f);
            hintRt.anchoredPosition = new Vector2(0f, 6f);
            hintRt.sizeDelta = new Vector2(0f, 24f);
            var hintTxt = hintGO.AddComponent<TextMeshProUGUI>();
            ApplyTmpFont(hintTxt);
            hintTxt.fontSize = 20;
            hintTxt.color = new Color(1f, 1f, 1f, 0.7f);
            hintTxt.alignment = TextAlignmentOptions.Center;
            string hintContinue = FuriganaProcessor.Process(LocalizedOr(UISystem.FirstControlGuide.UsesTouch() ? "ui.dialog.continue.touch" : "ui.dialog.continue", "次へ"));
            string hintFinish = FuriganaProcessor.Process(LocalizedOr(UISystem.FirstControlGuide.UsesTouch() ? "ui.dialog.finish.touch" : "ui.dialog.finish", "話を終える"));
            bool finalLine = false;
            bool canFinish = false;
            void RefreshAdvanceHint()
            {
                hintTxt.text = canFinish && finalLine && pager.Page >= pager.PageCount ? hintFinish : hintContinue;
                if (pager.PageCount > 1) hintTxt.text += $"  {pager.Page}/{pager.PageCount}";
            }
            hintTxt.text = hintContinue;
            hintTxt.raycastTarget = false;
            GameUI.Button(bg.transform, "History", GameUI.L("ui.history.title"),
                new Vector2(0.82f, 0.80f), new Vector2(0.98f, 0.96f), StoryHistoryUI.Show);

            bool advanceRequested = false;
            void RequestAdvance()
            {
                if (GameInputState.IsModalOpen) return;
                advanceRequested = pager.Advance();
                RefreshAdvanceHint();
            }
            void SetDialogAdvanceEnabled(bool enabled)
            {
                button.interactable = enabled;
                ccBtn.interactable = enabled;
            }
            button.onClick.AddListener(RequestAdvance);
            ccBtn.onClick.AddListener(RequestAdvance);

            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (StoryCheckpoint.IsPassed(line.ContentId)) continue;
                if (line.HasChoices && QuizScoreManager.Instance.HasMastered(line.QuestionId))
                {
                    StoryCheckpoint.Acknowledge(line.ContentId);
                    continue;
                }
                onLineDisplayed?.Invoke(line, i);
                // 研究1では長い台詞の途中で離脱が多かった。行ごとの表示時刻で、どこで止まったかを見る。
                Backend.TelemetryClient.Instance?.Track("story_line_shown", new Dictionary<string, object>
                {
                    ["contentId"] = line.ContentId,
                    ["kind"] = line.HasChoices ? "question" : line.HasCard ? "card" : "line"
                });
                StoryHistory.Append(line.Speaker, line.Text, "dialogue", line.ContentId ?? line.QuestionId);

                // 立绘 alpha 渐变：当前说话者全显示，已露过脸但不在说话则半透明
                var spKind = ClassifySpeaker(line.Speaker);
                if (portraitLeft != null)
                {
                    if (spKind == SpeakerKind.Player) leftAppeared = true;
                    float targetL = leftAppeared ? (spKind == SpeakerKind.Player ? 1f : 0.55f) : 0f;
                    if (_fadeLeft != null) StoryDirectorRunner.Instance.StopCoroutine(_fadeLeft);
                    _fadeLeft = StoryDirectorRunner.Instance.StartCoroutine(FadeAlpha(portraitLeft, targetL, PortraitFadeSec));
                }
                if (portraitRight != null)
                {
                    if (spKind == SpeakerKind.Kaede) rightAppeared = true;
                    float targetR = rightAppeared ? (spKind == SpeakerKind.Kaede ? 1f : 0.55f) : 0f;
                    if (_fadeRight != null) StoryDirectorRunner.Instance.StopCoroutine(_fadeRight);
                    _fadeRight = StoryDirectorRunner.Instance.StartCoroutine(FadeAlpha(portraitRight, targetR, PortraitFadeSec));
                }

                // 知识讲解插画 banner：带 key 即切换并持续显示；"-" 收起；空/缺省保持不变。
                // 选择题阶段不显示教学插图，避免图片直接留在真正作答画面里。
                if (line.HasChoices || line.HasCard)
                {
                    // カード行の図は出さずに覚えておき、確認問題でまちがえたときに見せ直す。
                    if (line.HasCard && !string.IsNullOrWhiteSpace(line.IllustrationKey) && line.IllustrationKey.Trim() != "-")
                        lastTeachingIllustrationKey = line.IllustrationKey.Trim();
                    currentIllustrationKey = null;
                    HideIllustrationNow(illustration);
                }
                else if (illustration != null && !string.IsNullOrEmpty(line.IllustrationKey))
                {
                    string want = line.IllustrationKey.Trim();
                    bool hide = want == "-" || want.Equals("none", System.StringComparison.OrdinalIgnoreCase);
                    if (hide) lastTeachingIllustrationKey = null;
                    else lastTeachingIllustrationKey = want;
                    if (hide && currentIllustrationKey != null)
                    {
                        currentIllustrationKey = null;
                        if (_fadeIllustration != null) StoryDirectorRunner.Instance.StopCoroutine(_fadeIllustration);
                        _fadeIllustration = StoryDirectorRunner.Instance.StartCoroutine(SwapIllustration(illustration, null, IllustrationFadeSec));
                    }
                    else if (!hide && want != currentIllustrationKey)
                    {
                        currentIllustrationKey = want;
                        if (_fadeIllustration != null) StoryDirectorRunner.Instance.StopCoroutine(_fadeIllustration);
                        _fadeIllustration = StoryDirectorRunner.Instance.StartCoroutine(SwapIllustration(illustration, LoadIllustration(want), IllustrationFadeSec));
                    }
                }

                ApplyLineAudio(line);
                if (!string.IsNullOrEmpty(line.Evidence)) ShowEvidenceToast(canvasGO.transform, line);

                finalLine = IsLastUnreadLine(lines, i);
                canFinish = !line.HasChoices;
                ShowSpeaker(line.Speaker);
                pager.SetText(line.Text);
                StoryVoice.Play(line.VoiceKey);
                for (int ahead = i + 1; ahead < lines.Count && ahead <= i + 2; ahead++) StoryVoice.Prefetch(lines[ahead].VoiceKey);
                RefreshAdvanceHint();
                advanceRequested = false;
                yield return null; // 避免前一次点击连带跳过

                // 知識スライド：図は変えずに、タップするたびに一歩ずつ変わる。Kaede が一歩ごとに一言。正解はない。
                if (line.HasCard && line.Card.Type == KnowledgeCard.TypeSlides)
                {
                    var toast = canvasGO.transform.Find("EvidenceToast");
                    if (toast != null) UnityEngine.Object.Destroy(toast.gameObject);
                    bool backRequested = false;
                    var slides = KnowledgeSlideSession.Build(canvasGO.transform, line.Card, ApplyTmpFont, RequestAdvance, () => backRequested = true);
                    if (slides != null)
                    {
                        double slidesShownAt = GameInputState.ActiveTime;
                        int backCount = 0;
                        Backend.TelemetryClient.Instance?.Track("knowledge_card_shown", new Dictionary<string, object>
                        {
                            ["cardId"] = line.Card.Id,
                            ["cardType"] = line.Card.Type
                        });
                        hintTxt.text = FuriganaProcessor.Process(LocalizedOr("ui.dialog.slides", "図（ず）をタップして、すすもう"));
                        // 最初の一言（土台の図だけ）を読み終わるまで待つ
                        SetDialogAdvanceEnabled(true);
                        while (!advanceRequested)
                        {
                            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) RequestAdvance();
                            yield return null;
                        }
                        int step = 0;
                        while (step < slides.StepCount)
                        {
                            var slideStep = line.Card.Steps[step];
                            slides.ShowStep(step);
                            ShowSpeaker(line.Speaker);
                            pager.SetText(slideStep.Text);
                            StoryVoice.Play(slideStep.Key);
                            if (step + 1 < slides.StepCount) StoryVoice.Prefetch(line.Card.Steps[step + 1].Key);
                            else StoryVoice.Prefetch(line.Card.DoneKey);
                            StoryHistory.Append(line.Speaker, slideStep.Text, "dialogue", line.ContentId);
                            advanceRequested = false;
                            backRequested = false;
                            yield return null;
                            while (!advanceRequested && !backRequested)
                            {
                                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) RequestAdvance();
                                yield return null;
                            }
                            if (backRequested && step > 0) { step--; backCount++; }
                            else if (advanceRequested) step++;
                        }
                        Backend.TelemetryClient.Instance?.Track("knowledge_card_done", new Dictionary<string, object>
                        {
                            ["cardId"] = line.Card.Id,
                            ["cardType"] = line.Card.Type,
                            ["wrongCount"] = 0,
                            ["backCount"] = backCount,
                            ["durationMs"] = Math.Max(0L, (long)Math.Round((GameInputState.ActiveTime - slidesShownAt) * 1000d))
                        });
                        if (!string.IsNullOrEmpty(line.Card.Done))
                        {
                            ShowSpeaker(line.Speaker);
                            pager.SetText(line.Card.Done);
                            StoryVoice.Play(line.Card.DoneKey);
                            StoryHistory.Append(line.Speaker, line.Card.Done, "dialogue", line.ContentId);
                            canFinish = true;
                            RefreshAdvanceHint();
                            advanceRequested = false;
                            yield return null;
                            while (!advanceRequested)
                            {
                                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) RequestAdvance();
                                yield return null;
                            }
                        }
                        slides.Destroy();
                        StoryCheckpoint.Acknowledge(line.ContentId);
                        continue;
                    }
                }

                // 知識カード：指示を読んだら自分で並べる・分ける・タップする。終わったら done の一言。
                if (line.HasCard && line.Card.Type != KnowledgeCard.TypeSlides)
                {
                    canFinish = false;
                    SetDialogAdvanceEnabled(true);
                    advanceRequested = false;
                    while (pager.Page < pager.PageCount)
                    {
                        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) RequestAdvance();
                        yield return null;
                    }
                    SetDialogAdvanceEnabled(false);

                    var toast = canvasGO.transform.Find("EvidenceToast"); // カードのタイトルと重ならないように
                    if (toast != null) UnityEngine.Object.Destroy(toast.gameObject);
                    var cardSession = KnowledgeCardSession.Build(canvasGO.transform, line.Card, ApplyTmpFont);
                    if (cardSession != null)
                    {
                        double cardShownAt = GameInputState.ActiveTime;
                        Backend.TelemetryClient.Instance?.Track("knowledge_card_shown", new Dictionary<string, object>
                        {
                            ["cardId"] = line.Card.Id,
                            ["cardType"] = line.Card.Type
                        });
                        hintTxt.text = FuriganaProcessor.Process(LocalizedOr("ui.dialog.card", "上（うえ）のカードをさわってみよう"));
                        while (!cardSession.Done) yield return null;
                        Backend.TelemetryClient.Instance?.Track("knowledge_card_done", new Dictionary<string, object>
                        {
                            ["cardId"] = line.Card.Id,
                            ["cardType"] = line.Card.Type,
                            ["wrongCount"] = cardSession.WrongCount,
                            ["durationMs"] = Math.Max(0L, (long)Math.Round((GameInputState.ActiveTime - cardShownAt) * 1000d))
                        });

                        if (!string.IsNullOrEmpty(line.Card.Done))
                        {
                            ShowSpeaker(line.Speaker);
                            pager.SetText(line.Card.Done);
                            StoryVoice.Play(line.Card.DoneKey);
                            StoryHistory.Append(line.Speaker, line.Card.Done, "dialogue", line.ContentId);
                        }
                        canFinish = true;
                        RefreshAdvanceHint();
                        SetDialogAdvanceEnabled(true);
                        advanceRequested = false;
                        yield return null;
                        while (!advanceRequested)
                        {
                            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) RequestAdvance();
                            yield return null;
                        }
                        cardSession.Destroy();
                        StoryCheckpoint.Acknowledge(line.ContentId);
                        continue;
                    }
                    SetDialogAdvanceEnabled(true);
                    canFinish = true;
                    RefreshAdvanceHint();
                }

                // 选择题分支：显示答案按钮，记录得分，再播放反馈
                if (line.HasChoices)
                {
                    // E: 答错可重答。已错过的选项灰掉禁用；最终必须答对才推进。
                    var disabledIdx = new HashSet<int>();
                    bool correctlyAnswered = false;
                    bool usedHint = false;
                    double questionShownAt = GameInputState.ActiveTime;
                    SetDialogAdvanceEnabled(false); // 选择期间屏蔽背景点击推进

                    Backend.TelemetryClient.Instance?.Track("quiz_question_shown", new Dictionary<string, object>
                    {
                        ["questionId"] = line.QuestionId,
                        ["questionVersion"] = line.QuestionVersion
                    });

                    while (!correctlyAnswered)
                    {
                        SetDialogAdvanceEnabled(false);
                        HideIllustrationNow(illustration); // まちがい後に見せ直した図は、選ぶ画面では消す

                        // 每次循环（含重答）恢复 speaker + prompt
                        canFinish = false;
                        ShowSpeaker(line.Speaker);
                        pager.SetText(line.Text);
                        if (disabledIdx.Count > 0 || usedHint) StoryVoice.Play(line.VoiceKey); // 答え直し・ヒントの後は問いをもう一度読む
                        RefreshAdvanceHint();

                        // Read every prompt page before exposing the answer choices.
                        SetDialogAdvanceEnabled(true);
                        advanceRequested = false;
                        while (pager.Page < pager.PageCount)
                        {
                            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) RequestAdvance();
                            yield return null;
                        }
                        SetDialogAdvanceEnabled(false);

                        int picked = -1;
                        bool showHintRequested = false;
                        var choicePanel = BuildChoicePanel(
                            canvasGO.transform, line.Choices, disabledIdx,
                            idx => { if (!GameInputState.IsModalOpen) picked = idx; },
                            line.HasHint ? () => { if (!GameInputState.IsModalOpen) showHintRequested = true; } : (System.Action)null);
                        hintTxt.text = FuriganaProcessor.Process(LocalizedOr("ui.dialog.choose", "答えをえらんでね"));

                        while (picked < 0 && !showHintRequested)
                        {
                            if (GameInputState.IsModalOpen) { yield return null; continue; }
                            if (Input.GetKeyDown(KeyCode.Alpha1) && line.Choices.Count >= 1 && !disabledIdx.Contains(0)) picked = 0;
                            else if (Input.GetKeyDown(KeyCode.Alpha2) && line.Choices.Count >= 2 && !disabledIdx.Contains(1)) picked = 1;
                            else if (Input.GetKeyDown(KeyCode.Alpha3) && line.Choices.Count >= 3 && !disabledIdx.Contains(2)) picked = 2;
                            else if (Input.GetKeyDown(KeyCode.Alpha4) && line.Choices.Count >= 4 && !disabledIdx.Contains(3)) picked = 3;
                            yield return null;
                        }

                        if (choicePanel != null) UnityEngine.Object.Destroy(choicePanel);

                        // D: 点了 ヒント → 显示提示，按推进键后重建选择面板（不计分、不算尝试）
                        if (showHintRequested)
                        {
                            usedHint = true;
                            Backend.TelemetryClient.Instance?.Track("quiz_hint_viewed", new Dictionary<string, object>
                            {
                                ["questionId"] = line.QuestionId,
                                ["questionVersion"] = line.QuestionVersion
                            });
                            SetDialogAdvanceEnabled(true);
                            ShowSpeaker(line.Speaker, "hint");
                            pager.SetText(line.Hint);
                            StoryVoice.Play(line.HintKey);
                            StoryHistory.Append(line.Speaker, line.Hint, "hint", line.QuestionId);
                            hintTxt.text = hintContinue;
                            advanceRequested = false;
                            yield return null;
                            while (!advanceRequested)
                            {
                                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                                {
                                    RequestAdvance();
                                }
                                yield return null;
                            }
                            SetDialogAdvanceEnabled(false);
                            continue;
                        }

                        var chosen = line.Choices[Mathf.Clamp(picked, 0, line.Choices.Count - 1)];
                        long responseTimeMs = Math.Max(0L, (long)Math.Round(
                            (GameInputState.ActiveTime - questionShownAt) * 1000d));
                        QuizAttempt attempt = QuizScoreManager.Instance.Record(
                            line.QuestionId,
                            line.QuestionVersion,
                            chosen.ChoiceId,
                            chosen.IsCorrect,
                            usedHint,
                            responseTimeMs);
                        Backend.TelemetryClient.Instance?.RecordQuizAttempt(attempt);
                        if (chosen.IsCorrect)
                            AudioManager.Instance?.PlaySFX(AudioKeys.SFX.SamplePickup);
                        else
                            AudioManager.Instance?.PlayUI(AudioKeys.UI.PanelClose);

                        string feedback = !string.IsNullOrEmpty(chosen.Feedback)
                            ? chosen.Feedback
                            : LocalizedOr(chosen.IsCorrect ? "quiz.correct" : "quiz.incorrect",
                                          chosen.IsCorrect ? "正解（せいかい）！" : "ざんねん、もう一度（いちど）かんがえてみよう。");

                        if (!chosen.IsCorrect && illustration != null && !string.IsNullOrEmpty(lastTeachingIllustrationKey))
                        {
                            var teachSprite = LoadIllustration(lastTeachingIllustrationKey);
                            if (teachSprite != null)
                            {
                                if (_fadeIllustration != null) StoryDirectorRunner.Instance.StopCoroutine(_fadeIllustration);
                                _fadeIllustration = StoryDirectorRunner.Instance.StartCoroutine(SwapIllustration(illustration, teachSprite, IllustrationFadeSec));
                            }
                        }

                        ShowSpeaker(line.Speaker, "feedback");
                        pager.SetText(feedback);
                        StoryVoice.Play(chosen.FeedbackKey);
                        StoryHistory.Append(line.Speaker, chosen.Text, "choice", chosen.ChoiceId);
                        StoryHistory.Append(line.Speaker, feedback, "feedback", line.QuestionId);
                        canFinish = chosen.IsCorrect;
                        RefreshAdvanceHint();
                        SetDialogAdvanceEnabled(true);
                        advanceRequested = false;
                        yield return null;
                        while (!advanceRequested)
                        {
                            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                            {
                                RequestAdvance();
                            }
                            yield return null;
                        }

                        if (chosen.IsCorrect)
                            correctlyAnswered = true;
                        else
                            disabledIdx.Add(picked);
                    }

                    SetDialogAdvanceEnabled(true);
                    StoryCheckpoint.Acknowledge(line.ContentId);
                    continue;
                }

                while (!advanceRequested)
                {
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
                    {
                        RequestAdvance();
                    }
                    yield return null;
                }
                StoryCheckpoint.Acknowledge(line.ContentId);
            }

            button.onClick.RemoveListener(RequestAdvance);
            MarkDialogClosed();
            AudioManager.Instance?.StopAmbience();
            StoryVoice.Stop();

            // 停掉挂着的立绘/插画渐变协程，避免 Canvas/Image 销毁后悬挂
            if (_fadeLeft != null) { StoryDirectorRunner.Instance.StopCoroutine(_fadeLeft); _fadeLeft = null; }
            if (_fadeRight != null) { StoryDirectorRunner.Instance.StopCoroutine(_fadeRight); _fadeRight = null; }
            if (_fadeIllustration != null) { StoryDirectorRunner.Instance.StopCoroutine(_fadeIllustration); _fadeIllustration = null; }

            // Delay destruction to next frame to avoid Assertion failed errors in ProcessEvent
            StoryDirectorRunner.Instance.Run(DestroyCanvasNextFrame(canvasGO));

            onComplete?.Invoke();
        }

        /// <summary>「証拠カード ゲット」を上に 3 秒出す。謎ときの最後に、集めた証拠をならべて結論をえらぶ。</summary>
        private static void ShowEvidenceToast(Transform canvas, SubtitleLine line)
        {
            var old = canvas.Find("EvidenceToast");
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);
            var box = GameUI.Box(canvas, "EvidenceToast", new Color(0.85f, 0.72f, 0.30f, 0.96f),
                new Vector2(0.30f, 0.885f), new Vector2(0.70f, 0.975f));
            box.raycastTarget = false;
            var label = GameUI.Rect(box.transform, "Label", new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f))
                .gameObject.AddComponent<TextMeshProUGUI>();
            ApplyTmpFont(label);
            label.raycastTarget = false;
            label.enableAutoSizing = true;
            label.fontSizeMax = 30;
            label.fontSizeMin = 18;
            label.lineSpacing = 18f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = GameUI.Surface;
            string format = LocalizedOr("story.evidence.got", "証拠（しょうこ）カード ゲット：{0}");
            string text;
            try { text = string.Format(format, line.Evidence); }
            catch (FormatException) { text = format + " " + line.Evidence; }
            label.text = FuriganaProcessor.Process(text);
            AudioManager.Instance?.PlaySFX(AudioKeys.SFX.SamplePickup);
            Backend.TelemetryClient.Instance?.Track("evidence_got", new Dictionary<string, object>
            {
                ["evidenceId"] = line.EvidenceId
            });
            UnityEngine.Object.Destroy(box.gameObject, 3.5f);
        }

        /// <summary>Plays the line's one-shot sound and switches its looping ambience, so sound can carry
        /// the place and mood instead of extra words.</summary>
        private static void ApplyLineAudio(SubtitleLine line)
        {
            var audio = AudioManager.Instance;
            if (audio == null) return;
            if (!string.IsNullOrWhiteSpace(line.Ambience))
            {
                string key = line.Ambience.Trim();
                if (key == "-" || key.Equals("none", System.StringComparison.OrdinalIgnoreCase)) audio.StopAmbience();
                else audio.PlayAmbience(key);
            }
            if (!string.IsNullOrWhiteSpace(line.Sfx)) audio.PlaySFX(line.Sfx.Trim());
        }

        private static bool IsLastUnreadLine(IReadOnlyList<SubtitleLine> lines, int index)
        {
            for (int i = index + 1; i < lines.Count; i++)
            {
                if (StoryCheckpoint.IsPassed(lines[i].ContentId)) continue;
                if (lines[i].HasChoices && QuizScoreManager.Instance.HasMastered(lines[i].QuestionId)) continue;
                return false;
            }
            return true;
        }

        private static IEnumerator DestroyCanvasNextFrame(GameObject canvasGO)
        {
            yield return null;
            if (canvasGO != null)
            {
                UnityEngine.Object.Destroy(canvasGO);
            }
        }

        private static void EnsureEventSystem(Transform parent)
        {
            if (EventSystem.current != null) return;

            var es = new GameObject("EventSystem");
            if (parent != null)
            {
                es.transform.SetParent(parent, false);
            }
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // 头顶注音(ruby)需要额外的行距留白；看到效果后可微调。
        private const float RubyLineSpacing = 24f;

        private static TMP_FontAsset _tmpFont;
        private static bool _tmpFontTried;

        /// <summary>
        /// 运行时从内嵌的 NotoSansCJKjp 动态生成 TMP 字体资源（Dynamic SDF），
        /// 这样无需在编辑器里手动烘焙字体资源。失败则回退到 TMP 默认字体。
        /// </summary>
        private static TMP_FontAsset GetTmpFont()
        {
            if (_tmpFont != null) return _tmpFont;
            if (_tmpFontTried) return _tmpFont;
            _tmpFontTried = true;

            try
            {
                var src = UIFontResolver.GetUIFont();
                if (src != null)
                {
                    _tmpFont = TMP_FontAsset.CreateFontAsset(src);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SubtitleUI] 运行时创建 TMP 字体失败，回退默认字体: {e.Message}");
            }

            if (_tmpFont == null && TMP_Settings.defaultFontAsset != null)
            {
                _tmpFont = TMP_Settings.defaultFontAsset;
            }
            return _tmpFont;
        }

        internal static void ApplyTmpFont(TMP_Text t)
        {
            var f = GetTmpFont();
            if (f != null) t.font = f;
            t.richText = true;
        }

        // ===== 立绘 =====

        private static Sprite _spritePlayer;
        private static Sprite _spriteKaede;
        private static bool _portraitsTried;

        private enum SpeakerKind { Other, Player, Kaede }

        /// <summary>
        /// 从 Assets/Resources/Tachie/ 加载立绘。优先 Sprite 导入；若以 Texture2D 导入则运行时包成 Sprite。
        /// </summary>
        private static void LoadPortraits()
        {
            if (_portraitsTried) return;
            _portraitsTried = true;
            try
            {
                _spritePlayer = Resources.Load<Sprite>("Tachie/player");
                if (_spritePlayer == null)
                {
                    var tex = Resources.Load<Texture2D>("Tachie/player");
                    if (tex != null) _spritePlayer = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
                _spriteKaede = Resources.Load<Sprite>("Tachie/kaede");
                if (_spriteKaede == null)
                {
                    var tex = Resources.Load<Texture2D>("Tachie/kaede");
                    if (tex != null) _spriteKaede = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SubtitleUI] 立绘加载失败: {e.Message}");
            }
        }

        private static readonly Dictionary<string, Sprite> PortraitVariants = new Dictionary<string, Sprite>();
        private static Sprite LoadPortraitVariant(string name, Sprite fallback)
        {
            if (PortraitVariants.TryGetValue(name, out var cached)) return cached;
            var texture = Resources.Load<Texture2D>("Tachie/" + name);
            if (texture == null) return fallback;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            PortraitVariants[name] = sprite;
            return sprite;
        }

        private static SpeakerKind ClassifySpeaker(string speaker)
        {
            if (string.IsNullOrEmpty(speaker)) return SpeakerKind.Other;
            if (speaker.IndexOf("Kaede", System.StringComparison.OrdinalIgnoreCase) >= 0
                || speaker.IndexOf("カエデ", System.StringComparison.Ordinal) >= 0
                || speaker == "枫")
            {
                return SpeakerKind.Kaede;
            }
            if (speaker == "主人公" || speaker == "Lily" || speaker == "みなと"
                || speaker.IndexOf("Player", System.StringComparison.OrdinalIgnoreCase) >= 0
                || speaker.IndexOf("プレイヤー", System.StringComparison.Ordinal) >= 0)
            {
                return SpeakerKind.Player;
            }
            return SpeakerKind.Other;
        }

        /// <summary>
        /// 创建一个立绘槽：外层 RectMask2D 限定可见区，内层 Image 比容器高，向下溢出被遮住 → 只露上半身。
        /// </summary>
        private static Image CreatePortrait(Transform parent, Sprite sprite, bool right)
        {
            var go = new GameObject(right ? "PortraitRight" : "PortraitLeft");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(right ? 1f : 0f, 0f);
            rt.anchorMax = new Vector2(right ? 1f : 0f, 0f);
            rt.pivot = new Vector2(right ? 1f : 0f, 0f);
            rt.anchoredPosition = new Vector2(right ? -40f : 40f, 370f);
            rt.sizeDelta = new Vector2(390f, 490f);
            go.AddComponent<RectMask2D>();

            var inner = new GameObject("Image");
            inner.transform.SetParent(go.transform, false);
            var irt = inner.AddComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 1f);
            irt.anchorMax = new Vector2(1f, 1f);
            irt.pivot = new Vector2(0.5f, 1f);
            irt.anchoredPosition = Vector2.zero;
            irt.sizeDelta = new Vector2(0f, 600f);
            var img = inner.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var c = img.color; c.a = 0f; img.color = c;
            // 右侧立绘水平镜像 → 让 Kaede 面朝左(主人公)，形成对视感
            if (right) inner.transform.localScale = new Vector3(-1f, 1f, 1f);
            return img;
        }

        // ===== 立绘 alpha 渐变 =====

        private const float PortraitFadeSec = 0.25f;
        private static Coroutine _fadeLeft, _fadeRight;

        /// <summary>
        /// 缓动立绘 alpha 到目标值；img 为 null（Canvas 已销毁）则安全退出。
        /// </summary>
        private static IEnumerator FadeAlpha(Image img, float target, float duration)
        {
            if (img == null) yield break;
            float start = img.color.a;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                if (img == null) yield break;
                var c = img.color;
                c.a = Mathf.Lerp(start, target, t / duration);
                img.color = c;
                yield return null;
            }
            if (img != null)
            {
                var fc = img.color; fc.a = target; img.color = fc;
            }
        }

        // ===== 知识讲解插画 banner =====

        private const float IllustrationFadeSec = 0.3f;
        private static Coroutine _fadeIllustration;
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> _illustrationCache
            = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>
        /// 从 Assets/Resources/Story/Illustrations/ 加载知识插画。命中/未命中都缓存，避免每行重复 Resources.Load。
        /// 图片尚未生成时返回 null —— banner 自然保持隐藏，不影响现有对话流程。
        /// </summary>
        private static Sprite LoadIllustration(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_illustrationCache.TryGetValue(key, out var cached)) return cached;
            Sprite sprite = null;
            try
            {
                string path = "Story/Illustrations/" + key;
                sprite = Resources.Load<Sprite>(path);
                if (sprite == null)
                {
                    var tex = Resources.Load<Texture2D>(path);
                    if (tex != null) sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SubtitleUI] 插画加载失败 {key}: {e.Message}");
            }
            _illustrationCache[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// 顶部插画 banner：对话框上方、选项面板(0.26–0.64)之上、两条立绘之间居中。
        /// 初始透明；preserveAspect 保持比例不变形；raycastTarget 随显隐切换（显示时可点击放大）。
        /// </summary>
        private static Image CreateIllustrationBanner(Transform parent)
        {
            var go = new GameObject("IllustrationBanner");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.31f, 0.645f);
            rt.anchorMax = new Vector2(0.69f, 0.99f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var c = img.color; c.a = 0f; img.color = c;
            var zoom = GameUI.Box(go.transform, "ZoomHint", GameUI.Surface,
                new Vector2(0.43f, 0f), new Vector2(0.88f, 0.14f));
            zoom.raycastTarget = false;
            var icon = GameUI.Rect(zoom.transform, "Magnifier", new Vector2(0.03f, 0.15f), new Vector2(0.14f, 0.85f))
                .gameObject.AddComponent<UISystem.MagnifierIcon>();
            icon.raycastTarget = false;
            icon.color = GameUI.Accent;
            var label = GameUI.Rect(zoom.transform, "Label", new Vector2(0.17f, 0f), new Vector2(0.98f, 1f))
                .gameObject.AddComponent<TextMeshProUGUI>();
            ApplyTmpFont(label);
            label.fontSize = 22;
            label.enableAutoSizing = true;
            label.fontSizeMin = 16;
            label.fontSizeMax = 22;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.text = LocalizedOr(UISystem.FirstControlGuide.UsesTouch() ? "ui.dialog.zoom.touch" : "ui.dialog.zoom.desktop", "クリックで拡大");
            zoom.gameObject.SetActive(false);
            return img;
        }

        /// <summary>
        /// 切换 banner 图：当前可见且要换图/收起时先淡出，再换 sprite 淡入。next 为 null 表示收起。
        /// </summary>
        private static IEnumerator SwapIllustration(Image img, Sprite next, float duration)
        {
            if (img == null) yield break;
            SetZoomHintVisible(img, false);
            if (img.sprite != next && img.color.a > 0.01f)
            {
                yield return FadeAlpha(img, 0f, duration * 0.5f);
            }
            if (img == null) yield break;
            if (next == null)
            {
                var c = img.color; c.a = 0f; img.color = c;
                img.sprite = null;
                img.raycastTarget = false; // 隐藏时不挡背景点击推进
                yield break;
            }
            img.sprite = next;
            img.raycastTarget = true;      // 显示时可点击 → 全屏放大
            yield return FadeAlpha(img, 1f, duration * 0.5f);
            SetZoomHintVisible(img, true);
        }

        private static void SetZoomHintVisible(Image img, bool visible)
        {
            if (img == null) return;
            var hint = img.transform.Find("ZoomHint");
            if (hint != null) hint.gameObject.SetActive(visible && img.sprite != null);
        }

        private static void HideIllustrationNow(Image img)
        {
            if (_fadeIllustration != null)
            {
                StoryDirectorRunner.Instance.StopCoroutine(_fadeIllustration);
                _fadeIllustration = null;
            }

            if (img == null) return;

            var c = img.color;
            c.a = 0f;
            img.color = c;
            img.sprite = null;
            img.raycastTarget = false;
            SetZoomHintVisible(img, false);
        }

        /// <summary>
        /// 全屏查看插画：暗背景 + 近全屏大图，点击任意处关闭。
        /// </summary>
        private static void ShowIllustrationFullscreen(Transform canvas, Sprite sprite)
        {
            if (canvas == null || sprite == null || GameInputState.IsModalOpen) return;
            var overlay = new GameObject("IllustrationFullscreen");
            overlay.transform.SetParent(canvas, false);
            overlay.transform.SetAsLastSibling();
            var oRt = overlay.AddComponent<RectTransform>();
            oRt.anchorMin = Vector2.zero; oRt.anchorMax = Vector2.one;
            oRt.offsetMin = Vector2.zero; oRt.offsetMax = Vector2.zero;
            var dim = overlay.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.85f);
            var btn = overlay.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = dim;
            var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
            var modal = overlay.AddComponent<UISystem.IllustrationPreviewModal>();
            btn.onClick.AddListener(modal.Close);

            var bigGO = new GameObject("BigImage");
            bigGO.transform.SetParent(overlay.transform, false);
            var bRt = bigGO.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.04f, 0.09f);
            bRt.anchorMax = new Vector2(0.96f, 0.91f);
            bRt.offsetMin = bRt.offsetMax = Vector2.zero;
            var big = bigGO.AddComponent<Image>();
            big.sprite = sprite;
            big.preserveAspect = true;
            big.raycastTarget = false; // 点击穿透到背景 → 关闭

            var hintGO = new GameObject("CloseHint");
            hintGO.transform.SetParent(overlay.transform, false);
            var hRt = hintGO.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0f); hRt.anchorMax = new Vector2(0.5f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.anchoredPosition = new Vector2(0f, 32f);
            hRt.sizeDelta = new Vector2(900f, 36f);
            var hTxt = hintGO.AddComponent<TextMeshProUGUI>();
            ApplyTmpFont(hTxt);
            hTxt.fontSize = 26;
            hTxt.color = new Color(1f, 1f, 1f, 0.8f);
            hTxt.alignment = TextAlignmentOptions.Center;
            hTxt.raycastTarget = false;
            hTxt.text = FuriganaProcessor.Process(LocalizedOr("ui.dialog.tap_close", "タップで閉（と）じる"));
            GameUI.Button(overlay.transform, "CloseButton", LocalizedOr("ui.dialog.zoom.close", "閉じる ×"),
                new Vector2(0.81f, 0.92f), new Vector2(0.96f, 0.985f), modal.Close);
        }

        private static string LocalizedOr(string key, string fallback)
        {
            var lm = LocalizationManager.Instance;
            if (lm != null && lm.IsInitialized && !string.IsNullOrEmpty(key) && lm.HasText(key))
            {
                return lm.GetText(key);
            }
            return fallback;
        }

        /// <summary>
        /// 动态生成选择题答案按钮（垂直排列，叠在对话框上方）。点击或数字键 1-4 选择。
        /// </summary>
        /// <summary>選択肢の左右の余白（画面幅の割合）。立絵の幅 (40+390)/1920 ≈ 0.224 に少し足す。</summary>
        internal const float ChoiceSideMargin = 0.235f;

        private static GameObject BuildChoicePanel(Transform parent, List<SubtitleChoice> choices, HashSet<int> disabledIndices, System.Action<int> onPick, System.Action onHintClicked)
        {
            var panel = new GameObject("ChoicePanel");
            panel.transform.SetParent(parent, false);
            var rt = panel.AddComponent<RectTransform>();
            // 左右の立絵（端から 40+390 px、1920 基準）にかからない幅にする
            rt.anchorMin = new Vector2(ChoiceSideMargin, 0.37f);
            rt.anchorMax = new Vector2(1f - ChoiceSideMargin, 0.83f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            for (int i = 0; i < choices.Count; i++)
            {
                int idx = i;
                var btnGO = new GameObject($"Choice{i}");
                btnGO.transform.SetParent(panel.transform, false);
                var img = btnGO.AddComponent<Image>();
                img.color = new Color(0.12f, 0.16f, 0.22f, 0.92f);

                var le = btnGO.AddComponent<LayoutElement>();
                le.minHeight = 68f;
                le.preferredHeight = 74f;

                bool isDisabled = disabledIndices != null && disabledIndices.Contains(idx);
                var btn = btnGO.AddComponent<Button>();
                btn.targetGraphic = img;
                var colors = btn.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(0.6f, 0.8f, 1f, 1f);
                colors.pressedColor = new Color(0.4f, 0.65f, 0.95f, 1f);
                btn.colors = colors;
                if (isDisabled)
                {
                    btn.interactable = false;
                    img.color = new Color(0.08f, 0.10f, 0.14f, 0.55f);
                }
                btn.onClick.AddListener(() => { AudioManager.Instance?.PlayUI(AudioKeys.UI.Click); onPick(idx); });

                var labelGO = new GameObject("Label");
                labelGO.transform.SetParent(btnGO.transform, false);
                var ltr = labelGO.AddComponent<RectTransform>();
                ltr.anchorMin = Vector2.zero;
                ltr.anchorMax = Vector2.one;
                ltr.offsetMin = new Vector2(18f, 4f);
                ltr.offsetMax = new Vector2(-18f, -4f);
                var label = labelGO.AddComponent<TextMeshProUGUI>();
                ApplyTmpFont(label);
                label.fontSize = 30;
                label.color = isDisabled ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                label.alignment = TextAlignmentOptions.Center;
                label.lineSpacing = RubyLineSpacing;
                label.text = FuriganaProcessor.Process($"{idx + 1}. {choices[idx].Text}");
                label.textWrappingMode = TextWrappingModes.Normal;
                float availableWidth = ((RectTransform)parent).rect.width * 0.70f - 36f;
                le.preferredHeight = Mathf.Max(74f, label.GetPreferredValues(label.text, availableWidth, 0).y + 28f);
            }

            // D: 可选「ヒント」按钮 (黄色, 小字号) — 仅当传入 onHintClicked
            if (onHintClicked != null)
            {
                var hintBtnGO = new GameObject("HintBtn");
                hintBtnGO.transform.SetParent(panel.transform, false);
                var hintImg = hintBtnGO.AddComponent<Image>();
                hintImg.color = new Color(0.85f, 0.72f, 0.30f, 0.92f);
                var hintLE = hintBtnGO.AddComponent<LayoutElement>();
                hintLE.minHeight = 42f;
                hintLE.preferredHeight = 46f;
                var hintBtn = hintBtnGO.AddComponent<Button>();
                hintBtn.targetGraphic = hintImg;
                var hintColors = hintBtn.colors;
                hintColors.normalColor = Color.white;
                hintColors.highlightedColor = new Color(0.95f, 0.85f, 0.50f, 1f);
                hintColors.pressedColor = new Color(0.70f, 0.58f, 0.22f, 1f);
                hintBtn.colors = hintColors;
                hintBtn.onClick.AddListener(() => { AudioManager.Instance?.PlayUI(AudioKeys.UI.Click); onHintClicked(); });

                var hintLabelGO = new GameObject("Label");
                hintLabelGO.transform.SetParent(hintBtnGO.transform, false);
                var hintLrt = hintLabelGO.AddComponent<RectTransform>();
                hintLrt.anchorMin = Vector2.zero;
                hintLrt.anchorMax = Vector2.one;
                hintLrt.offsetMin = new Vector2(14f, 2f);
                hintLrt.offsetMax = new Vector2(-14f, -2f);
                var hintLabel = hintLabelGO.AddComponent<TextMeshProUGUI>();
                ApplyTmpFont(hintLabel);
                hintLabel.fontSize = 22;
                hintLabel.color = new Color(0.20f, 0.15f, 0.05f, 1f);
                hintLabel.alignment = TextAlignmentOptions.Center;
                hintLabel.text = LocalizedOr("ui.dialog.hint", "ヒント") + " (?)";
            }

            return panel;
        }

        /// <summary>
        /// 结尾调查报告界面：显示 A/B/C 评级与正解数。点击或空格/回车继续。
        /// </summary>
        public static IEnumerator ShowReport(System.Action onComplete = null)
        {
            return InvestigationReport.Show(onComplete);
        }

        private static void CreateReportText(Transform parent, string content, int fontSize, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject("ReportText");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(24f, 0f);
            rt.offsetMax = new Vector2(-24f, 0f);
            var t = go.AddComponent<TextMeshProUGUI>();
            ApplyTmpFont(t);
            t.fontSize = fontSize;
            t.color = Color.white;
            t.alignment = TextAlignmentOptions.Center;
            t.lineSpacing = RubyLineSpacing;
            t.text = FuriganaProcessor.Process(content);
        }

        private static string AsPercent(float value)
        {
            return $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
        }
    }

    }

    /// <summary>
    /// 辅助：用于从非 Mono 的静态方法里启动并行协程。
    /// </summary>
    internal class StoryDirectorRunner : MonoBehaviour
    {
        private static StoryDirectorRunner _instance;
        public static StoryDirectorRunner Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("StoryDirectorRunner");
                    _instance = go.AddComponent<StoryDirectorRunner>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        public void Run(IEnumerator routine)
        {
            if (routine != null) StartCoroutine(routine);
        }

        // 每帧（在所有 Update 之后）强制鼠标解锁可见——只要有对话/报告在播。
        // 用 LateUpdate 而不是 Update 或协程，确保最后一个写入 Cursor 的就是这里。
        private void LateUpdate()
        {
            if (StoryDirector.SubtitleUI.IsDialogOpen)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible) Cursor.visible = true;
            }
        }
    }
}
