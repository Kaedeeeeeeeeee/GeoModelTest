# 地学实证版评审修改报告

以 `cc10f56` 为基线，Unity 6000.0.51f1，交付分支 `claude/project-thread-jdtqae`。标题、三处采样点、三道岩石题、钻探、五步证据卡和调查报告的验收结果见测试和浏览器实测章节。构建产物保存在评审工作目录的忽略目录中。

## 操作与日文显示

| 项目 | 学生能看到或做到的事 | 实现位置 |
|---|---|---|
| 触控板、鼠标和触屏转向 | 同样的总位移产生同样的转角。公式为位移 × 已保存灵敏度 ÷ 30，与原版 30 fps 的手感相同。触屏继续使用原有的 0.55 系数，无须迁移 PlayerPrefs。 | `FirstPersonController.HandleLook`、`LookDegrees` |
| 纯键盘 | WASD 移动，方向键以每秒 90° 转视角，Tab 打开轮盘，1～4 选道具。Enter 敲锤、进入或确认放塔，E 拾取和对话，F 使用传送器或操作塔。对话与弹窗继续使用各自的输入锁。 | `FirstPersonController`、`CollectionTool`、`PlaceableTool`、`InventoryUISystem`、`GameSceneManager`、`GameUI` |
| 操作说明 | H 页同时给出鼠标与方向键操作。首次打开、确认和目的地菜单都有键盘焦点。 | `FirstControlGuide`、`ControlGuideDiagram`，三语本地化 |
| 触屏 | 右侧只有一个情境操作键。接近 Kaede 显示交谈，掉落物显示拾取，塔边显示取芯或收塔，手持道具显示对应动作，空手且无目标时变暗。保留跳跃、奔跑、道具和菜单；实证版隐藏图鉴与背包。沿用程序绘制的小图标。 | `MobileControlsUI`、`MobileControlHint`、`InteractionPrompt`、`QuestNpcInteraction`、`SampleCollector`、`DrillTowerInteractionUI` |
| 日文 | 标题副标题改为「地層を読み解くフィールドワーク」，页脚改为「約15分の地学調査体験」。开场 1/9 使用独立目标文案；九步计数继续由 InvestigationProgress 决定。进度、操作说明、道具、提示和报告使用日文注音。 | `QuestUI`、`GameUI.Label`、`ReadingText`，两套 `Localization/Data/{ja-JP,en-US,zh-CN}.json` |

触屏 E/F 同时可用时，按钮跟随屏幕正在显示的提示条。岩样或岩芯的拾取优先级为 3，Kaede 为 2，钻塔为 1。同级取离玩家最近的对象。拾取物掉在塔边或 Kaede 身旁时，先拾取，再恢复下一个动作。一次按压锁定当时的目标，按住时提示切换也不会把动作转交给另一对象。

日文剧情的 TMP 文本沿用 `FuriganaProcessor`。调查报告及其他 uGUI 标签用 `ReadingText` 画入标签本身的字体图集与网格。它只在文本或布局重建时定位注音，不为每个词创建 Canvas 或 GameObject。任务数据中的旧标题 `quest.chapter4.kaede.title` 保留；学生进度栏按 `quest.step.*` 取文案。

## 学习内容与配音

- `quest3.4.json` 把粒度卡及泥岩题称为 A 样本，盐酸题称为 B 样本，硬度题称为 C 样本。野外采集顺序是 A → B → C。石灰岩反馈点明温暖浅海属于另一个地层形成的时期。这是教学情境的对应关系，现有采样系统没有增加矿物判定或改写采集记录。
- `beat3.json` 的菊石反馈只说明中生代及古生代对照，给下一题保留「示準化石」的判断。
- `beat4.json` 在两道原题之后加入 `slide.summary`，五步连接露头、三块岩石、化石与火山灰、键层与褶曲，最后整理受挤压弯曲和东侧下沉的证据。四张已有插图部件与文字标签组合，新增图片 0 张。仍使用 `knowledge_card_shown` 和 `knowledge_card_done`。
- 柱状图卡采用「まん中のBの近く」。B 的实际脚点为 (143.0, 23.4441, 160.5)，钻探引导点为 (142.5, 23.0950, 155.0)，平面相距 5.52 个 Unity 单位。证据支持 A 西、C 东和键层东深。
- 对比基线中 11 道题的出现顺序、questionId、questionVersion、每个选项的 id、文字、顺序和正确性，逐项相同。新旧文案在剧情、运行时与源本地化文件之间核对，15 条新录文案均与日语剧情回退文字相同。

使用本机原配音工程 `~/geo-voice` 和同一套 Kaede 参考音色，每条先生成四个候选。转写复核后又为石灰岩反馈生成五个候选，为菊石反馈生成三个候选并替换两段成品。选出的录音写入 `Assets/StreamingAssets/Voice/ja-JP/`，字幕索引同步到 `tools/voice/voice_lines.json`。9 条重录，6 条新增，15 条均有 mp3 和 manifest 项。对导出的 15 个 mp3 做了日语自动转写对照。转写会把「中生代」等词写成同音字，该检查不能代替母语听审。

| 用途 | textKey |
|---|---|
| A、B/C 样本介绍 | `slide.grain.intro`、`slide.lime.intro` |
| 三道岩石题 | `story.beat2.q1.prompt`、`story.beat2.q2.prompt`、`story.beat2.q3.prompt` |
| 石灰岩、菊石正确反馈 | `story.beat2.q2.fb_ok`、`story.beat3.q3.fb_ok` |
| 柱状图钻点与最终结论 | `slide.keybed.s1`、`story.s9.c3` |
| 收尾卡引言与五步 | `slide.summary.intro`、`slide.summary.s1`、`slide.summary.s2`、`slide.summary.s3`、`slide.summary.s4`、`slide.summary.s5` |

## 实证构建与可恢复性

检查了 StoryDirector、QuestManager、InvestigationProgress 和教学路线。必经交互使用 Kaede、野外采样与钻塔，两个实验台都没有主线前置条件。`ResearchExperienceSettings` 新增切割台与显微镜开关，资产默认均关。保留机关、模型和存储逻辑；进入实证版研究室时，初始化器和输入入口都检查开关。严格路线把玩家移到两个装置旁并发送 F/E，分别检查提示与界面状态。

`StudyMineralMediaBuild` 通过 Unity AssetDatabase 在打包前把 Models 和 Images 暂存到 Resources 外，保持 GUID。打包后、构建异常以及编辑器恢复时按原 GUID 归位。`WebGLBuildSetup` 在 finally 中恢复。任一图鉴、仓库、切割台、显微镜开关打开，就保留完整媒体目录；`MineralData/Data` 始终留在 Resources。检查了图鉴、显微镜、切片、地层映射和矿物读取路径，缺图或模型时沿用空预览或后备显示；收集记录、岩芯、岩屑和卡片继续从原路径加载。

## 遥测

`session_started` 的 `props` 新增 `logicalProcessors`、`memoryMb`、`webglRenderer`、`renderWidth`、`renderHeight` 和 `quality`。探测不到内存时记 null，渲染器不可读时记空字符串。浏览器桥位于 `GamePerformance.jslib`，CPU、内存和画质沿用现有页面信息。

`session_heartbeat` 新增 `averageFps`、`minimumOneSecondFps`、`quality`、`sceneName`。区间用未缩放时间累计帧数和秒数，每帧没有集合分配。最低值统计已经结束的一秒窗口；不足一秒为 null，跨越一个完全停顿的整秒记 0。每个心跳后清零。

服务端 `supabase/functions/game-ingest-v2/index.ts` 以白名单检查事件名，对 props 检查对象类型和8 KiB 字节上限，不逐字段或逐卡 ID 过滤。`20260911001619_research_entry_release.sql` 的入库 SQL 将 props 整个写入 `event_props`（JSONB）。沿用现有事件名与接口，未修改服务端、同意页、钻探演出、野外装饰、研究室场景或开场过场。

B 组的主要文件为 `Assets/Resources/ResearchExperienceSettings.asset`、`ResearchExperienceSettings.cs`、`CuttingStationInteraction.cs`、两个切割系统初始化器、`MicroscopeController.cs`、`WorkbenchController.cs`、`SampleCuttingDataStructures.cs`、`MineralInfoDisplay.cs`，以及编辑器的 `StudyMineralMediaBuild.cs`、`WebGLBuildSetup.cs`。B3 只改 11 张插画的导入元数据。E 组的客户端实现位于 `Assets/Scripts/Backend/TelemetryClient.cs` 与 `Assets/Plugins/WebGL/GamePerformance.jslib`。

最终构建后复核 Models、Images、Data 的源文件与元数据清单，三处目录均已原位恢复。编辑器在基线与改后构建中都记录了旧 unity-mcp 辅助服务下载安装返回 404；改后并行验收时辅助端口 6400 也已有占用。两次发布构建均返回 Succeeded。

## WebGL release 包体实测

两次使用相同的 Unity 版本、场景集、版本字符串、gzip 和 BuildOptions.None。以下为磁盘字节数。三个文件合计不含 loader、模板和按需下载的语音。

| 构建文件 | 改前（B） | 改后（B） | 减少（B） |
|---|---|---|---|
| WebGL.data.unityweb | 126,215,644 | 113,571,039 | 12,644,605 |
| WebGL.framework.js.unityweb | 97,412 | 97,634 | -222 |
| WebGL.wasm.unityweb | 12,201,942 | 12,207,119 | -5,177 |
| 三文件合计 | 138,514,998 | 125,875,792 | 12,639,206 |

### 资源类别前 20

BuildReport.packedAssets 按来源路径汇总，同一资源包中的字节归入同一目录类别。Story 与 MineralData 再按用途细分。每列独立排名，数值是打包资源的字节数，不能与 gzip 下载量相加。

| 名次 | 改前类别 | 改前（B） | 改后类别 | 改后（B） |
|---|---|---|---|---|
| 1 | `Assets/Resources/Story/Slides` | 28,084,700 | `Assets/Resources/Story/Slides` | 28,084,700 |
| 2 | `Assets/Resources/Fonts` | 16,468,150 | `Assets/Resources/Story/Illustrations` | 23,081,344 |
| 3 | `Assets/Resources/Tachie` | 15,742,784 | `Assets/Resources/Fonts` | 16,468,150 |
| 4 | `Assets/Resources/MineralData/Models` | 14,560,042 | `Assets/Resources/Tachie` | 15,742,784 |
| 5 | `Assets/Resources/MineralData/Images` | 14,510,248 | `Assets/Model/Terrier` | 14,379,812 |
| 6 | `Assets/Model/Terrier` | 14,379,812 | `Assets/3D Laboratory Environment with Appratus/Textures` | 13,283,764 |
| 7 | `Assets/3D Laboratory Environment with Appratus/Textures` | 13,283,764 | `Assets/AllSkyFree/Epic_BlueSunset` | 12,584,596 |
| 8 | `Assets/AllSkyFree/Epic_BlueSunset` | 12,584,596 | `Assets/HairPack/Art` | 12,182,412 |
| 9 | `Assets/Resources/Story/Illustrations` | 12,581,248 | `Assets/Model/Microscope` | 11,114,520 |
| 10 | `Assets/HairPack/Art` | 12,182,412 | `Assets/Resources/Audio` | 10,910,862 |
| 11 | `Assets/Model/Microscope` | 11,114,520 | `Assets/Resources/UI` | 10,313,160 |
| 12 | `Assets/Resources/Audio` | 10,910,862 | `Assets/HairPack/Hair` | 8,911,584 |
| 13 | `Assets/Resources/UI` | 10,313,160 | `Assets/TerrainSampleAssets/Textures` | 8,391,336 |
| 14 | `Assets/HairPack/Hair` | 8,911,584 | `Assets/Model/SceneSwitcher` | 5,108,276 |
| 15 | `Assets/TerrainSampleAssets/Textures` | 8,391,336 | `Assets/Model/Drone` | 5,085,288 |
| 16 | `Assets/Model/Drone` | 5,759,452 | `Assets/Model/Drill` | 4,206,560 |
| 17 | `Assets/Model/SceneSwitcher` | 5,367,832 | `Assets/Model/Hammer` | 3,304,412 |
| 18 | `Assets/Model/Drill` | 4,737,548 | `Built-in Texture2D: Splash Screen Unity Logo` | 2,796,376 |
| 19 | `Assets/Model/Hammer` | 3,304,412 | `Resources/unity_builtin_extra` | 1,612,288 |
| 20 | `Built-in Texture2D: Splash Screen Unity Logo` | 2,796,376 | `Assets/3D Laboratory Environment with Appratus/Scenes` | 1,460,449 |

### 可选资源是否入包

- `MineralData/Models` 由 66 条、14,560,042 B 变为 0 条、0 B。
- `MineralData/Images` 由 34 条、14,510,248 B 变为 0 条、0 B。
- `MineralData/Data` 由 3 条、75,708 B 变为 3 条、75,708 B。

### 基线最大的 30 项，逐项审查

| # | 资源路径 | 改前（B） | 处理依据 |
|---|---|---|---|
| 1 | `Assets/Resources/Fonts/NotoSansCJKjp-Regular.otf` | 16,468,150 | 日文正文与注音，保留 |
| 2 | `Assets/Model/Terrier/0629final.fbx` | 14,379,812 | 野外地形与地层材质，保留 |
| 3 | `Assets/Model/Microscope/Microscope_on_Transpa_1203043229_texture.fbx` | 10,414,368 | 实验室场景引用的实体模型；关闭交互，保留外观 |
| 4 | `Assets/Resources/Tachie/player.png` | 6,299,440 | 剧情立绘，保留 |
| 5 | `Assets/Resources/Tachie/player-phone.png` | 6,289,528 | 剧情立绘，保留 |
| 6 | `Assets/HairPack/Art/Lily/Textures/LilyBody.psd` | 5,592,552 | 角色外观，保留 |
| 7 | `Assets/HairPack/Hair/Hair 1/Texure/H1.psd` | 5,592,548 | 角色外观，保留 |
| 8 | `Assets/HairPack/Art/Lily/Textures/Face.png` | 5,592,548 | 角色外观，保留 |
| 9 | `Assets/Model/Drone/Drone.fbx` | 5,059,300 | 既有场景/可加载载具预制体共用，不属于四个关闭入口专用 |
| 10 | `Assets/Resources/UI/TitleLandscape.png` | 4,720,184 | 标题背景，保留 |
| 11 | `Assets/Resources/Story/Illustrations/05_coral_env.png` | 4,715,644 | 主线教学反馈图，WebGL 限长边 1024 |
| 12 | `Assets/Resources/Audio/BGM/bgm_story.mp3` | 4,275,671 | 主线背景音乐，保留 |
| 13 | `Assets/Model/Drill/Retro_Drill_Bot_0628054134_texture.fbx` | 4,037,404 | 钻探演出和道具，保留 |
| 14 | `Assets/Resources/Audio/BGM/bgm_lab.mp3` | 3,146,491 | 主线背景音乐，保留 |
| 15 | `Built-in Texture2D: Splash Screen Unity Logo` | 2,796,376 | Unity 内置启动画面，保留 |
| 16 | `Assets/Model/SceneSwitcher/SceneSwitcher.png` | 2,796,344 | 任务传送器，保留 |
| 17 | `Assets/Resources/MineralData/Images/Minerals/quartz_001.jpeg` | 2,796,340 | 仅可选媒体，实证打包排除 |
| 18 | `Assets/HairPack/Hair/Hair 3/Textures/Hair_3.psd` | 2,796,336 | 角色外观，保留 |
| 19 | `Assets/Model/Hammer/Geometric_Hammer_0714042033_texture.fbx` | 2,604,268 | 野外采集工具，保留 |
| 20 | `Assets/Model/SceneSwitcher/SceneSwitcher.fbx` | 2,570,576 | 任务传送器，保留 |
| 21 | `Assets/Resources/Story/Slides/05_coral_env/base.png` | 2,098,752 | 交互卡底图，保留 |
| 22 | `Assets/Resources/Story/Slides/03_lime_chert/base.png` | 2,098,752 | 交互卡底图，保留 |
| 23 | `Assets/Resources/Story/Slides/01_rock_to_strata/base.png` | 2,098,752 | 交互卡底图，保留 |
| 24 | `Assets/Resources/Story/Slides/06_facies/base.png` | 2,098,752 | 交互卡底图，保留 |
| 25 | `Assets/Resources/Story/Slides/09_tuff/base.png` | 2,098,752 | 交互卡底图，保留 |
| 26 | `Assets/Resources/Story/Slides/02_grain_size/base.png` | 2,098,752 | 交互卡底图，保留 |
| 27 | `Assets/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset_Cam_3_Right-X.png` | 2,097,296 | 野外天空盒，保留 |
| 28 | `Assets/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset_Cam_0_Front+Z.png` | 2,097,296 | 野外天空盒，保留 |
| 29 | `Assets/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset_Cam_5_Down-Y.png` | 2,097,292 | 野外天空盒，保留 |
| 30 | `Assets/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset_Cam_2_Left+X.png` | 2,097,292 | 野外天空盒，保留 |

### Brotli 实测（仅评估）

将最终发布构建的三个 gzip 流逐个解压，对相同输入用 Brotli quality 11 重压。此表是相同内容的压缩比较，Unity 生成的 Brotli 回退加载器本身未计入。

| 文件 | gzip（B） | Brotli（B） | 减少（B） |
|---|---|---|---|
| WebGL.data.unityweb | 113,571,039 | 103,359,950 | 10,211,089 |
| WebGL.framework.js.unityweb | 97,634 | 84,564 | 13,070 |
| WebGL.wasm.unityweb | 12,207,119 | 8,940,188 | 3,266,931 |
| 合计 | 125,875,792 | 112,384,702 | 13,491,090 |

三个流共可减少 10.72%。若以后启用，在保留 .unityweb 后缀时须把 `hosting/cloudflare/src/worker.js` 对 R2 的响应头改为 `Content-Encoding: br`，保留各文件的 MIME 和长度。部署脚本按版本上传这三个文件，需校验实际压缩格式、同步上传新 loader 与模板，再切换 Worker 的版本指针。若移除解压回退并改用 .br 后缀，同时修改 Worker 文件路由、deploy.sh 的上传清单和静态文件排除规则。静态站点的 `_headers` 只设置机器人索引策略；R2 文件由 Worker 响应，在那里设置编码。需再验证目标平板和原生解压。本次保持 gzip。

## 测试结果

| 环境 | 总数 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|---:|
| EditMode | 267 | 266 | 1 | 0 |
| PlayMode（含三个主动开启的验收场景） | 92 | 85 | 0 | 7 |

EditMode 唯一失败为任务书列出的旧用例 `ClosedStudyIdentityTests.SurveyButton_ShouldSayEntryIsClosedInsteadOfBlamingTheNetwork`。调用链在编辑模式中为 LocalizationManager 执行 DontDestroyOnLoad，Unity 拒绝执行。

PlayMode 跳过项为另外按环境变量启用的录制或调查场景。已执行用例包含 15/30/60 fps 等位移转角、NPC 通行和碰撞、实地行走和钻探、心跳计数、触屏提示，以及三条长路线。

- `TeacherReviewFlowCaptureTests.TeachingRoute_FieldToReport_ShouldCaptureEveryStep`，Passed，130.77 秒。
- `FieldFeedbackAcceptanceTests.ActualFieldScene_ShouldCompleteHammerTowerAndQuizWithScreenshots`，Passed，69.52 秒。
- `PhaseShifterGuidanceTests.ActualScenes_ShouldGuideEachStepOfThePhaseShifterTrip`，Passed，51.66 秒。

TeacherReview 让角色在真实采点和设备旁就位，使用真实工具、剧情、UI 并通过严格断言。它从野外开始，实验室部分首答 10/10；开头的风化排序题在另一个 NPC 测试及浏览器路线中核验。截图中的 10/11 对应该测试起点。野外步行、地形和放置碰撞另由 FieldOutcropSceneTests 覆盖。

### 修改过的测试期望

| 测试 | 原因 |
|---|---|
| GamePerformanceSettingsTests | 新增 15、30、60 fps，每档分摊相同位移并与原 30 fps 角度比较，容差为 0.01°。 |
| TeachingRouteContentTests | 折曲题与结论之间多了一张五步卡，更新固定出场顺序。 |
| InteractionPromptTests、MobileInteractionHintTests | 注音写入源文本；触屏只有一个情境键，且背包隐藏。仍检查真实图标、控件可见性和文字布局。 |
| QuestNpcPhysicsTests | 切割台关闭后不会轮询 playerInRange；用实际位置与半径验证通道可走，并断言装置组件关闭。 |
| FieldFeedbackAcceptanceTests | 更新日文注音与单键动作；答错后才显示复习插图，在该时机验证放大弹窗。连续钻探时移动到塔提示实际显示的位置，避免按钮拾取新掉落的岩芯。 |
| PhaseShifterGuidanceTests | 校验「使う」及 F/左键提示，布局比较使用去掉注音标记的正文，保留可见操作的命中与焦点断言。 |
| FieldOutcropSceneTests、TeacherReviewFlowCaptureTests | 将两个长路线用例的时间上限提高至 600 秒；保持路径、尺寸、UI 和剧情断言。增加 Enter 敲锤、空手实际返回 null、多尺寸与装置截图。 |
| ResearchRecoveryTests | 增加已完成秒窗、跨秒停顿及心跳重置的断言。 |

键盘复核步骤：在测试页用 Tab、空格逐项操作页面，然后在标题按 Enter。剧情用 Space / Enter，H 打开说明，Esc 关闭。走到 Kaede 前按 E，确认题按数字。以 Tab → 2 装备传送器，F 打开目的地再按 Enter；在野外按 3 选锤（先打开轮盘），方向键瞄准，Enter 敲三次，靠近样本按 E。依次完成 A/B/C 后回研究室作答，再到钻点以 Tab → 4 选塔，Enter 进入或确认预览，F 操作塔并按 E 拾芯。回研究室看完证据卡与结论，即显示报告。

### 本地 release 浏览器实测

在本机 Ego Lite 加载最终 WebGL release，画质 Low（值 1），Canvas 实际为 1280×720。键盘操作涵盖标题、教室、与 Kaede 对话、风化题、相位移动、野外三处采样、实验室三道岩石题、钻探和拾芯。导航通过按住方向键和 W 实际转身、俯仰和行走，位置复核读取游戏自身的本地存档。三处各按三次 Enter 并按 E 拾取，看到 [A 1/3](webgl/field-1-pickup.png)、[B 2/3](webgl/field-2-pickup.png)、[C 3/3](webgl/field-3-pickup.png)。随后用 Enter [放塔](webgl/release-tower-placed.png)，F [启动钻探](webgl/release-drilling.png)，E [取出 0～2 m 岩芯](webgl/release-core-first.png)。

本地模拟研究接口收到了浏览器客户端构造的事件。一次 `session_started` 记录了 10 个逻辑核心、32768 MB、Apple M1 Max（ANGLE Metal）、1280×720 和 Low。一条野外心跳的平均值为 30 fps，最低一秒为 29 fps，场景为 MainScene。这里核验字段实际产生；学校四核核显设备的帧率仍需实机测量。

取芯后再次回到研究室，实际回答的 11 个 questionId 顺序与基线相同。用键盘完成[五步证据卡](webgl/summary.png)后进入[浏览器调查报告](webgl/investigation-report.png)。该次自动按键有重答，报告显示首答正确 3/11、重答次数 8、最终掌握 11/11、实践活动 4/4。本地接口收到了 cardId 为 `slide.summary` 的 `knowledge_card_shown` 和 `knowledge_card_done`。严格 PlayMode 的首答统计见上表，两次记录来自各自独立的存档。问卷按钮保留在报告上，验收止于报告。

## 截图索引

| 核验对象 | 文件 |
|---|---|
| release 标题与开场 | [标题](title.png)、[教室](classroom.png) |
| 桌面 HUD、方向键说明 | [进度与道具](hud-and-tools.png)、[H 操作说明](keyboard-guide.png) |
| 1280×720 触屏，同机位 | 改前 [空闲](mobile-before-1280x720-idle.png) / [交谈](mobile-before-1280x720-talk.png)，改后 [空闲](mobile-after-1280x720-idle.png) / [交谈](mobile-after-1280x720-talk.png) |
| 844×390 触屏，同机位 | 改前 [空闲](mobile-before-844x390-idle.png) / [交谈](mobile-before-844x390-talk.png)，改后 [空闲](mobile-after-844x390-idle.png) / [交谈](mobile-after-844x390-talk.png) |
| 实验室三道岩石题 | [A](quiz-a.png)、[B](quiz-b.png)、[C](quiz-c.png) |
| 收尾卡 | [第一步](summary-1.png)、[第二步](summary-2.png)、[第三步](summary-3.png)、[第四步](summary-4.png)、[第五步](summary-5.png)、[结论台词](conclusion.png) |
| 实证版关闭的入口 | [切割台旁](cutting-station.png)、[显微镜旁](microscope.png) |
| 调查报告 | [严格 PlayMode](investigation-report.png)、[最终 WebGL](webgl/investigation-report.png) |
| 插画放大 | [11 张 1024 导入图的原生弹窗截图](illustrations/) |

插画复核在 WebGL 为活动导入平台的独立 Unity 编辑器中进行。实际加载的 11 张纹理全部为 1024×683；逐张打开原有放大弹窗，按 1280×720 截图。密集标签如粒度图的 2 mm、0.06 mm，柱状图的 A/B/C、东西方位，褶曲图的断层对照仍可辨读。日语 OCR 对小字个别汉字有误读，附图可按原尺寸查看。默认平台和原 PNG 保留原尺寸。

## 需要确认

1. 剧情证据能推出东侧较低，无法定位为「学校西侧的地下发生运动」。现用方案 A「つまり、大地（だいち）が動（うご）いて、東（ひがし）がわが下（さ）がったの。」备选方案 B「学校（がっこう）の地下（ちか）では、同（おな）じ層（そう）が東（ひがし）ほど深（ふか）いの。」方案 B 只陈述证据，上一句继续承担解释。若要保留西侧定位，需要补充地理证据。
2. B 柱与实际钻点有约 5.52 个 Unity 单位的平面距离。卡片按「B 附近」处理。若研究设计要求「B 就是钻点」，需要另行决定是否改动实地坐标或柱状图，当前两者均保留。
3. 任务分支已带有任务书提交 `24428d7`。其余提交按各项修改与 QA 分开。LFS 全仓指针扫描把 37 个在基线已有的普通 Git 对象标为历史异常（如 ProjectSettings、天空盒场景）；本次保留这些文件，按本次变更集合另行验证。已从 origin 取回 59 个变更的 LFS 对象，逐一计算 SHA-256，与提交中的指针全部相符。

基线浏览器预演中，页面资源记录出现过向现有研究域名发起的认证与遥测请求。浏览器的拦截记录不足以证明这些请求全部未入库，未查询或更改远端数据。最终构建的本地冒烟服务器额外返回 `connect-src 'self' blob: data:`，从页面层限定联网范围。

## 第 2 轮修正

本轮以第一轮交付 `0869724` 为改前，立项基线仍为 `cc10f56`。两轮包体均取自 Unity 6000.0.51f1 的本地 WebGL release。下列数字取代第一轮对插画降分辨率效果的判断。

### 1. 插画压缩回退

第一轮的判断有误。11 张插画虽然缩小到 1024×683，Unity 却把它们全部导入为 RGB24。改后保留 1024 的导入上限。编辑器在 WebGL 导入末尾复制最上面一行的边缘像素，将高度从 683 补到 684，再压成 DXT1。该处理位于 `Assets/Editor/StudyStoryTextureImport.cs`。插画源 PNG、其他平台的导入设置和运行时的加载代码均沿用原版。

逐张读取了导入后的 `Texture2D.format`，还解开两轮的实际发布数据，从 `data.unity3d` 的 ResourceManager 找到纹理，核对序列化格式和尺寸。结果为 **11 张 RGB24 → 11 张 DXT1**。这 11 张的纹理数据字节数从 23,079,936 降至 3,852,288。含序列化开销的 BuildReport 数字为 **3,853,696 B**，低于立项基线 12,581,248 B。设备驱动实际占用的显存未测量。

[逐张尺寸、格式和打包字节](round-2/illustrations-textures.tsv) · [压缩后重新打开的 11 张放大弹窗，1280×720](illustrations/)

### 2. 交互卡底图、透明部件与包体

6 张底图原为 1024×683 的 RGB24。将 WebGL 上限调到 2048 后，Unity 按源尺寸 1536×1024 导入，6 张均为 DXT1。23 张部件中，原先有 20 张 RGBA32、3 张 DXT5。对 20 张非对齐 PNG 只在上方或右方补 1～3 个透明像素，为每张设置一个与原图同大的 Sprite 矩形。3 张已经压缩的部件沿用原文件。最终 23 张全部为 DXT5。 透明部件的 PNG 和 Sprite 裁切信息由各平台共用；本次逐张读回的是 WebGL 打包结果。

逐像素比对了 40 张源图的原有矩形，内容均一致。在两轮打好的播放器中逐项读回，23 个部件的 Sprite 宽高全部相同；导入复核还确认每个旧资源路径仍能加载，Sprite 本地文件 ID 均为 21300000。场景中的摆放、中心点、缩放和移动动画继续使用原卡片配置。底图和部件序列化的纹理数据分别从 12,589,056 B 和 15,343,616 B 降到 4,718,592 B 和 4,294,656 B。

选取粒度卡同一步，用 WebGL 导入目标、同一研究室机位、同一台词在 1280×720 抓取改前和改后画面。对砾、砂、泥三个部件及各自标签的六个局部图块，在水平和垂直各 ±3 像素内配准，六处最佳偏移均为 (0, 0) 像素。[改前](round-2/grain-before.png) · [改后](round-2/grain-after.png) · [全部底图和部件的尺寸、格式、打包字节、Sprite 矩形](round-2/slides-textures.tsv)

| 实际测量项（B） | 立项基线 | 第一轮 | 第二轮 | 较第一轮减少 |
|---|---:|---:|---:|---:|
| Illustrations，BuildReport | 12,581,248 | 23,081,344 | 3,853,696 | 19,227,648 |
| Slides，BuildReport | 28,084,700 | 28,084,700 | 9,165,276 | 18,919,424 |
| WebGL.data.unityweb，gzip | 126,215,644 | 113,571,039 | 93,375,523 | 20,195,516 |
| WebGL.framework.js.unityweb，gzip | 97,412 | 97,634 | 97,634 | 0 |
| WebGL.wasm.unityweb，gzip | 12,201,942 | 12,207,119 | 12,207,119 | 0 |
| 三个 gzip 文件合计 | 138,514,998 | 125,875,792 | **105,680,276** | **20,195,516（16.04%）** |

资源类别按 Unity 打包报告计数，gzip 按最终构建目录的磁盘字节计数。三文件合计不含 loader、网页和按需加载的配音。

### 3. 收尾卡布局

结论移到卡片顶行，下方两行各放两项证据。五步共用同一组稳定的位置。增加了对全部 9 个部件以及返回按钮的矩形交叠测试。在 WebGL 导入目标下重跑严格教学路线，逐步查看了最终画面。第一轮浏览器小节链接的 `webgl/summary.png` 保留作历史记录；下列五张是本轮最终画面。

[第一步](summary-1.png) · [第二步](summary-2.png) · [第三步](summary-3.png) · [第四步](summary-4.png) · [第五步](summary-5.png) · [结论台词](conclusion.png)

### 4. 日文注音间距

能在旧剧本复现相同的留白。原有台词含「両（りょう）がわ」，原有褶曲题选项及反馈均用「しゅう曲（きょく）」。`FuriganaProcessor.BuildRuby` 以正文的 55% 绘制注音并居中。一个汉字配三个假名时会在正文两侧各预留 0.325 em，源码中没有插入普通空格。

收尾卡及其结论中的「東（ひがし）がわ」「両（りょう）がわ」改作「東側（ひがしがわ）」「両側（りょうがわ）」，让方位词作为一个词注音。同步剧情回退文字、两份日文本地化和配音索引。两个有配音的句子读音逐字相同，沿用原录音。「しゅう曲（きょく）」与原题统一；「曲」旁仍会有原排版器为注音预留的间距。全局处理器和原题均未改动。

### 5. 第一轮基线浏览器预演的本机记录

以下时间均为 **2026-12-08 UTC**。本机 HTTP 日志记录了 **07:18:31** 加载 `/base/index.html`。**07:24:56.085** 的本机工具记录保存了该页最后 15 条 HTTPS Resource Timing 记录，其中 13 条属于研究域名。表中是这份快照的出现次数。快照仅保留主机、路径和 `transferSize`，每条研究请求的该值都是 0；它没有保留逐条发起时间或 HTTP 状态码。

| 研究请求路径 | 快照中可见条数 | 可确定的时间范围 | 可恢复的 HTTP 状态码 |
|---|---:|---|---|
| `/auth/v1/signup` | 1 | 07:18:31 至 07:24:56.085 | 无逐条状态码 |
| `/functions/v1/research-participation` | 1 | 同上 | 无逐条状态码 |
| `/functions/v1/game-ingest-v2` | 11 | 同上 | 无逐条状态码 |

另在同一本地来源的空白页，以只读事务检查了基线 `/base` 专属的 IndexedDB 存档。该存档最后写入于 **07:29:48.357**，保存了 studyId `08866bac-f7bb-462b-9cdb-5f1aa2e52dda` 和协议 `open-play-v1`。基线客户端在收到成功的参与响应、校验研究标识后才保存这两个字段。这支持浏览器曾取得有效的研究上下文；无法据此给上述单条请求补填 200 或 201，也无法确认 11 条遥测在服务端的处理结果。

本机基线构建的网页版本为 `2026.12.08-review`；基线源码的内容版本为 `ja-ui-story-2026-11-23-v1.1-slides-layout-sfx`，路线为 `story-nine-step-three-sites-v5`，文案清单为 `v0.1`。快照未保存逐条请求体。后续 `/review` 的模拟研究会话使用另一存档。此次核查只读本机资料，未查询或修改远端数据库。

### 回归与验证范围

| 实际运行 | 结果 |
|---|---|
| WebGL 为活动平台的全量 EditMode | 270 项，269 通过、1 失败。唯一失败为已知旧用例 `ClosedStudyIdentityTests.SurveyButton_ShouldSayEntryIsClosedInsteadOfBlamingTheNetwork`，LocalizationManager 在 EditMode 调用 DontDestroyOnLoad |
| 全量 PlayMode，启用严格教学、野外触屏、相位移动三条验收路线 | 92 项，85 通过、0 失败、7 个按需用例跳过 |
| 第二轮最终配置，独立严格教学路线 | 1/1 通过，131.66 秒，到达调查报告 |
| 最终 release 包内纹理 | 40/40 个资源路径与导入读数逐项吻合，涵盖所有插画、底图和部件 |
| 本轮新增回归用例 | 插画块压缩、卡片块压缩、收尾卡互不交叠，3/3 通过 |

首次在隔离的 QA 副本运行 EditMode 时还缺少两个遥测测试所读取的服务端源文件、迁移夹具。把仓库现有文件复制到本地 QA 副本后重跑了全套，表中为重跑结果。未改动服务端源码。新截图来自 WebGL 为活动导入平台的 Unity PlayMode；第二轮直接核验最终发布包并跑到严格路线报告，第一轮的完整浏览器键盘冒烟记录保留在前文。

再次核对了 11 道题的标识、版本、选项文字和顺序、正误；均与立项基线相同。本轮四项资产与代码修正涉及的 40 个不同 LFS 对象（包含分项提交中的中间截图）已从 origin 取回，逐一核对了大小及 SHA-256。提交和截图均位于评审 worktree。

## 第 3 轮

石灰岩题正确反馈 `story.beat2.q2.fb_ok` 的末句改为「この石（いし）ができたころ、ここはあたたかい浅（あさ）い海（うみ）だったの。」。已同步剧情回退文字、两份日语本地化和配音索引，中英文也改为描述这块石头形成时当地的浅海环境。与上一轮逐字段比对，整份 `quest3.4.json` 只有该句反馈发生变化；`q.rock_limestone` 的题目 ID、选项、顺序、正误和 questionVersion 均相同。

用原 Kaede 参考音色生成 4 条录音。日语转写中，3 条符合目标读音，另 1 条将「塩酸」识别成「変酸」。从符合的候选中选用参考音色相似度最高的第 2 条（seed 311，0.981）。最终 MP3 长 11.06 秒，独立转写末句为「この石ができた頃、ここは暖かい浅い海だったの。」。按实际 MP3 重建 manifest 后仍为相同的 138 个键，目标键恰好出现一次，文件内容与上一轮相同。

Unity 6000.0.51f1 定向 EditMode 共 **34/34 通过，0 失败、0 跳过**：TeachingRouteContentTests 24 项、LocalizationDataTests 7 项、FixedQuizOrderTests 2 项、StoryVoiceTests 1 项。另运行 StoryQuizTests 编辑器自检，579 条断言全部通过；三语镜像、日文回退文字、配音文本与读音字段的一致性检查均通过。

## 触屏优化

基线为本分支的 `13c84a7`。验证使用 Unity 6000.0.51f1、WebGL 活动平台和日语界面。

| 分组 | 学生能看到或操作的变化 |
|---|---|
| T1 | 右下情境键的直径由 120 增至 156 个布局单位。没有可执行的动作时变暗。图鉴、仓库、切割台和显微镜全部关闭时隐藏跳跃。摇杆行程达到 90% 开始奔跑，回到阈值以下恢复行走，松手停止。操作说明已同步日、中、英三语。 |
| T3 | 触控按钮放在同一 Canvas 的安全区域内，窗口尺寸或刘海边距变化时更新锚点。以可见 Canvas 的短边 ≤ 480 像素作为手机判据。WebGL 读取 CSS 显示尺寸，同一帧只读取一次；编辑器和原生端读取 Screen 尺寸。浏览器即使保持 1280×720 渲染缓冲，844×390 的手机也会采用手机字号。手机进度标题、目标及动作提示的参考字号分别为 36、32、36。圆形按钮内的短标签使用无注音文字，最大参考字号 30。 |
| T2 | 「道具」与「メニュー」在右上。当前道具名显示在「道具」下方；工具图、标题和 Tab 说明让出空间。交互提示压成一行，底边在安全区高度的 22%，保留取芯深度、收塔警示和动作。触屏菜单可以重新打开操作说明，首次教学仍自动弹出。 |
| T4 | 在安全区左下四分之一按下后出现摇杆。贴近边缘时盘面向内收，移动量仍从手指实际落点计算。松手或取消会归位并变淡。移动和视角按起手的触点 ID 独立跟踪，跨过区域边界仍保留各自操作。 |

野外原有的实地行走用例通过角色碰撞体从入口连续走过 A、B、C 和钻点。此前本地 release 的键盘路线也通过研究室、采样点与取芯点。实证配置的跳跃隐藏以这两项记录为前提，桌面 Shift 奔跑继续沿用原输入路径。

### 验证结果

| 验证 | 实测结果 |
|---|---|
| EditMode 全量 | 共 270 项，269 通过。唯一失败仍是已知的 `ClosedStudyIdentityTests.SurveyButton_ShouldSayEntryIsClosedInsteadOfBlamingTheNetwork`。该测试在编辑模式初始化 LocalizationManager 时调用了仅限播放模式的 DontDestroyOnLoad。 |
| PlayMode 全量 | 共 93 项，86 通过，0 失败。余下 7 项需指定截图目录，已另行启用并通过，合计覆盖全部 93 项。`FieldFeedbackAcceptanceTests` 实际走过三处采样、钻点、放塔、取芯和收塔。严格模式 `TeacherReviewFlowCaptureTests` 通过，从教学开场测验到调查报告的 11 道题均通过既有顺序及答案断言。 |
| 输入与布局 | 使用 Input System 的两个独立触点验证满幅奔跑、同时移动和转向、依次松手与摇杆归位。菜单、对话、道具轮盘的既有回归通过。在四种横屏尺寸下检查可见控件与任务栏、交互提示、采集指引、当前道具标签的边界和重叠。 |
| 截图复验 | 改前、改后各自运行相同的两条截图路线，均为 2/2 通过。另在研究室等待既有目标动画自然结束，以相同机位截取 1280×720 桌面 HUD。两张 PNG 的 SHA-256 均为 `16caad699adaa331ff52c4bcceb6e79b5dfe407f382d98e6595965f0562dcbb5`，921,600 个像素全部一致。[桌面改前](touch/before-1280x720-desktop.png) · [桌面改后](touch/after-1280x720-desktop.png) |

四项独立素材截图（工具演出、教学卡、Safari 引导、手机卡片）合跑 4/4。目标动画、触屏提示、轮盘三个截图用例分别单独通过。曾在同一进程启用全部素材截图，出现野外第 2 处敲击、共享 MainScene 和弹窗状态等互相影响；最终以常规全量和上述截图组分别验证。浏览器页面与桥接代码的 Node 测试 28/28 通过。

### 四种尺寸的同机位截图

| 场景 | 844×390 | 1280×720 | 2048×1536 | 2400×1080 |
|---|---|---|---|---|
| 空闲 | [前](touch/before-844x390-idle.png) / [后](touch/after-844x390-idle.png) | [前](touch/before-1280x720-idle.png) / [后](touch/after-1280x720-idle.png) | [前](touch/before-2048x1536-idle.png) / [后](touch/after-2048x1536-idle.png) | [前](touch/before-2400x1080-idle.png) / [后](touch/after-2400x1080-idle.png) |
| 靠近 Kaede | [前](touch/before-844x390-kaede.png) / [后](touch/after-844x390-kaede.png) | [前](touch/before-1280x720-kaede.png) / [后](touch/after-1280x720-kaede.png) | [前](touch/before-2048x1536-kaede.png) / [后](touch/after-2048x1536-kaede.png) | [前](touch/before-2400x1080-kaede.png) / [后](touch/after-2400x1080-kaede.png) |
| 野外手持地质锤 | [前](touch/before-844x390-hammer.png) / [后](touch/after-844x390-hammer.png) | [前](touch/before-1280x720-hammer.png) / [后](touch/after-1280x720-hammer.png) | [前](touch/before-2048x1536-hammer.png) / [后](touch/after-2048x1536-hammer.png) | [前](touch/before-2400x1080-hammer.png) / [后](touch/after-2400x1080-hammer.png) |
| 钻塔旁 | [前](touch/before-844x390-tower.png) / [后](touch/after-844x390-tower.png) | [前](touch/before-1280x720-tower.png) / [后](touch/after-1280x720-tower.png) | [前](touch/before-2048x1536-tower.png) / [后](touch/after-2048x1536-tower.png) | [前](touch/before-2400x1080-tower.png) / [后](touch/after-2400x1080-tower.png) |

### 文件与旧测试期望

- T1 更新 `MobileControlsUI`、`ResearchExperienceSettings`、`FirstControlGuide`和两套三语本地化。首次操作教学的测试检查情境键与满幅奔跑。
- T3 更新 `MobileControlsUI`、`QuestUI`、`InteractionPrompt` 和路线截图测试。轮盘的旧断言采用左侧旧入口的屏幕方向；入口移到右上后，测试按新坐标核对按下、松手不会误选，再验证主动选择另一件工具。
- T2 更新 `CurrentToolHUD`、`InteractionPrompt`、`ControlGuideAccess`、`DrillTowerInteractionUI`、`ReadingText`、`CollectionGuidanceHUD` 和菜单。触屏提示测试改为检查单行及简短的最大深度说明，桌面仍检查原有提示。六个本地化键的两套镜像一致。
- T4 在 `MobileControlsUI` 和 `MobileWheelTouchRegressionTests` 中实现并验证浮动摇杆、触点归属及归位。同步调整调试辅助和三语摇杆说明。继续使用原 Canvas 和程序绘制的图标。新增按下处的 UI 命中检查复用指针事件与结果列表。
- T5 的提示条截图测试同步改变真实 Game View 和相机目标尺寸，断言实际文字生成器绘出的行数、字符数。轮盘网格检查保留汉字和注音的字形计数，去除仅用来标记注音的全角括号；桌面截图等原有 3.2 秒高亮动画自然结束再截取。
- 同意页、题库及选项、题目版本、遥测事件名、过场、两个场景和钻探演出的资源均保持基线内容。本轮没有变更语音或新增游戏贴图。

### 本地 WebGL release 触摸实测

使用 Unity 6000.0.51f1 的发布配置（`BuildOptions.None`、`DiskSizeLTO`）和 Chromium 设备模拟，Low 档，渲染缓冲 1280×720，最多 5 个触点。通过页面原有同意步骤、标题和开场，走到 Kaede 身边对话并答首题，再用道具轮盘和相位移动前往野外。沿路走至 A、B、C，各在同一岩面敲三次并拾取。回研究室完成三道鉴定题和钻探说明，再到野外放塔、钻进，拾取 **0～2 米的第一根岩芯**。三处岩样、钻点、研究室通道均无需跳跃或单独的奔跑按钮。[A 点采样](touch/webgl-touch-site-a.png) · [放塔](touch/webgl-touch-tower.png) · [第一根岩芯](touch/webgl-touch-first-core.png)

本次路线实际记录 402 次 `touchstart`、67 次 `touchmove` 和 402 次 `touchend`，键盘事件与独立鼠标按下事件均为 0。浏览器另产生 3 次由触摸生成的兼容鼠标按下事件。走位核对使用游戏已有的本地存档；对话、移动、转向、选工具、敲击和取芯均通过 Chromium 触摸事件完成。研究接口在本机返回测试数据，本地服务器限制跨域连接。

在 Kaede 前将视口切到 844×390，实测网页 Canvas 显示为 693×390，渲染缓冲仍为 1280×720。切回 1280×720 后继续同一次游戏。[浏览器手机画面](touch/webgl-touch-phone-kaede.png)

### 包体与待确认事项

| 本地 release 文件 | 基线字节 | 触屏版字节 | 差值 |
|---|---:|---:|---:|
| Build/WebGL.data.unityweb | 93,379,196 | 93,374,793 | -4,403 |
| Build/WebGL.wasm.unityweb | 12,207,025 | 12,206,022 | -1,003 |
| Build/WebGL.framework.js.unityweb | 97,634 | 97,684 | +50 |
| Build/WebGL.loader.js | 47,338 | 47,338 | +0 |
| StreamingAssets | 5,165,073 | 5,165,073 | +0 |
| 可运行文件合计（排除发布清单） | 110,933,224 | 110,927,873 | -5,351 |

上述为本地文件字节数。基线另有 26,881 字节的发布清单 release.json，总计统一排除该文件；页面构建版本标识长度相差 5 字节。范围内验证已完成，未发现需要用户决定的事项。已知 EditMode 旧失败按任务书保留。本次验证覆盖 Chromium 触屏模拟，未在学校实体设备上测量帧率或 GPU 占用。

### 第 2 轮

本轮以 `74ede74` 为基线。上表中四个场景、四种尺寸的 16 张「后」图已替换，仍可用同一行的「前」图比较机位。

| 评审项 | 改动与复核 |
|---|---|
| 1. 圆形按钮标签 | 所有标签统一放到圆环下方，与圆环留 5 个布局单位间距。保留完整的「コアをとる」「メニュー」，复用原有图形在文字背后衬深色。四尺寸测试把每个可见标签的矩形纳入安全区和两两相交检查，并检查单行、完整字数、与本按钮圆环之间的间隙及手机字号。 |
| 2. 提示条小图标 | 交互提示的图标只复制按钮图形。旁边的动作文字读一次即可。测试检查图标下连隐藏的文字组件也没有。[2400×1080 钻塔](touch/after-2400x1080-tower.png) |
| 3. Toast 遮挡 | 触屏 toast 移到右半屏，位于右上道具区下方、准星上方。在四个尺寸下同时显示 toast、采集说明、进度栏和钻塔提示条，按屏幕坐标逐对检查矩形。[2048×1536 持锤](touch/after-2048x1536-hammer.png) |
| 4. 岩样与岩芯提示 | 上轮截图保留了前一步的拾取反馈。用例在键盘路线拾取岩芯后立即切到触屏 A 点，又在触屏拾取 C 点岩样后直接切到钻塔。现等待上一条 toast 与样品袋自然消失，再拍持锤、待钻状态。另在实际拾取时检查岩样计数与岩芯消息。[第 1 处采样](touch/after-844x390-hammer.png) · [待钻](touch/after-844x390-tower.png) |
| 5. 钻塔名称读音 | `042b4c3`（2026-09-15）已将日文道具名写成「ボーリング装置（ドリルタワー）」。触屏说明面板使用专属三语键 `ui.collection.drill_tool.touch`，日文显示「ボーリング装置（そうち）」。在实际钻塔旁分别核对键盘和触屏标题，桌面继续使用原有道具名。题目和剧情台词保持原文。 |
| 6. 左侧说明面板 | 触屏持锤、连续敲击和待钻时，用一行短指令保留目标标记、击数或按钮名。面板由 182 降到 128 个布局单位，减少约 30%。已同步日、中、英提示。玩家可以随时重读；首次选工具等需要教学的阶段仍保留原高度。 |

在本轮本地 WebGL release（Unity 6000.0.51f1，DiskSizeLTO，Low）用 Chromium 设备模拟，从标题进入研究室，与 Kaede 对话并相位移动。实际敲击 A、B、C 三处并拾取，返回研究室鉴定后再放塔、钻进、拾取第一根岩芯。本地浏览器中，A、B 两处拾取分别显示 1/3、2/3，第一次到 C 点时站在可敲击岩面的距离之外，游戏给出了距离提示。重新靠近、完成采样后，C 点显示 3/3。岩芯显示「ボーリングコアを採取できました！」。沿途无需跳跃。共记录 596 次触摸按下、99 次移动、596 次抬起，键盘及独立鼠标按下均为 0。研究接口使用本地测试响应。[实际拾取 A 点岩样](touch/round2-webgl-rock.png) · [实际拾取首根岩芯](touch/round2-webgl-core.png)

| 验证 | 第 2 轮实测 |
|---|---|
| 四尺寸与桌面 | 四个触屏场景各重拍四种尺寸。1280×720 桌面复拍与已推送基准的 921,600 个像素及 PNG 文件字节完全一致，SHA-256 为 `16caad699adaa331ff52c4bcceb6e79b5dfe407f382d98e6595965f0562dcbb5`。[桌面基准](touch/after-1280x720-desktop.png) |
| PlayMode | 全量 93 项，常规运行 86 项通过，7 个按需启用的截图用例分组运行全部通过。野外验收路线及包含 11 道题的严格教学路线另行复跑通过。 |
| EditMode | 270 项中 269 项通过。唯一失败仍为任务书列出的 `ClosedStudyIdentityTests.SurveyButton_ShouldSayEntryIsClosedInsteadOfBlamingTheNetwork`，编辑模式下初始化 LocalizationManager 调用 DontDestroyOnLoad。 |
| 其它回归 | 网页和桥接测试 28/28 通过。三语资源逐字节匹配各自镜像。相对本轮基线核对过题目、剧情、配音、同意页、遥测及演出和场景资源。 |

首次跑野外路线时，键盘用例按下 E 时岩样仍在落下，拾取断言失败。键盘和虚拟按钮验收现共用同一段走近岩样的步骤，等待真实落地后才拾取，继续核对背包只增加一件和实际 toast 的内容。Toast 在出现时设置锚点，显示期间仅屏幕尺寸或安全区变化才重排。验证使用编辑器和浏览器触屏模拟，未在实体平板上测量性能。
