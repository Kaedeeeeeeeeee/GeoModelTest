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
