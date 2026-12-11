# 评审后改进任务书（实证2前：操作、包体、学习内容、文字）

项目：GeoModelTest（Unity 6000.0.51f1，内置渲染管线，发布为 WebGL，线上 geo-q.jp）。
基线：`origin/main`（cc10f56，线上版本 `2026.12.07-geoscience-lab`）。
评审报告全文（背景，可不读）：https://claude.ai/artifact/F6VNKY2nRp53ZzXetBw5Dh

## 背景

对象是中学 1 年级学生，在学校的弱电脑上用浏览器玩（最多 4 核 CPU、核显、**没有鼠标，只有触控板**），游戏＋问卷共 25 分钟。研究1的日志显示多数人跳读文字。用户（kaede）看过评审后决定做下面 A〜E 五组改动。**所有改动都不能增加运行时负担。**

## 工作方式

1. **不要动主检出目录** `/Volumes/DevSSD/Projects/GeoModelTest` 的工作区，只允许往它的 `QA/review-fixes/` 里写截图和报告。
2. 从 `origin/main` 建 worktree：`/Volumes/DevSSD/Projects/GeoModelTest-review`，分支名 `claude/project-thread-jdtqae`。在这个 worktree 里改、测。
3. 按 A〜E 分组提交（每组至少一个 commit，英文 commit message，不要写任何模型名），完成后 `git push -u origin claude/project-thread-jdtqae`（含 LFS）。**不要开 PR、不要合并、不要发布上线、不要部署 Supabase**，这些由我来做。
4. 遵守仓库 `CLAUDE.md` / `AGENTS.md`：新 UI 文字必须走本地化，zh-CN / en-US / ja-JP 三个文件都要加；手工建的屏幕 Canvas 要注册到 `GameUI.RegisterScreenCanvas`。
5. 日文文字的规则（沿用现有剧本）：每句 ≤40 字；小学学过的汉字保留并加注音（`漢字（かんじ）` 写法，由 `FuriganaProcessor` 处理），初中以上的字写假名，学科术语保留汉字加注音；语气与现有 Dr.Kaede 台词一致。
6. 有不确定、或发现任务书与代码事实不符的地方，不要猜：按最保守的做法处理，并写进报告的「需要确认」一节。

## 不能动的东西

- 11 道确认题的 `questionId`、选项 id、选项数量与顺序、正误、`questionVersion`（研究数据的可比性）。只允许改下面 C 组点名的反馈文字和题干里的称呼。
- 同意页文字（`Assets/WebGLTemplates/**/index.html` 里的同意书，有逐字测试）。
- 日志**事件名**：服务端 `supabase/functions/game-ingest-v2/index.ts` 有 `allowedEvents` 白名单，新增事件名会被拒收。E 组只能给已有事件加字段，并且要先读该函数确认多出来的字段不会被拒。
- 钻探演出、野外装饰、研究室场景、开场过场：本次不改。

## A. 操作（最优先）

### A1. 视角转动与帧率无关
`Assets/Scripts/Controllers/FirstPersonController.cs` 的 `HandleLook()` 把 `mouse.delta`（已经是本帧位移）又乘了 `Time.deltaTime`，于是帧率越低转得越快（15fps 是 30fps 的 2 倍，60fps 是一半）。
- 去掉这个帧时间依赖。鼠标/触控板位移 → 角度应只取决于位移量和灵敏度。
- 重新标定默认灵敏度：以**30fps 下现在的手感**为基准保持不变（WebGL 目标帧率是 30），即修完后 30fps 的转速与修之前 30fps 相同。设置里的灵敏度滑块及其已存的 PlayerPrefs 值要继续有意义（必要时做一次换算/迁移，写进报告）。
- 移动端触屏的视角输入（`MobileInputManager.LookInput`）也走 `HandleLook`，确认它修完后同样与帧率无关且手感不变（7 月调过 iPad 灵敏度，不要回退那次调整）。
- 加测试：同一段输入位移在 dt=1/15 和 dt=1/60 下得到的总转角相同（误差 <1%）。

### A2. 键盘转视角（没有鼠标的电脑）
- 方向键 ←→ 转向、↑↓ 俯仰，按住匀速转（用 `Time.deltaTime`，这里才该乘）。先搜一遍确认方向键没有被别的玩法占用（切割台、交互卡、轮盘等模态界面打开时不应转视角，沿用 `GameInputState` 的现有拦截）。
- 主要操作「使う」目前是鼠标左键。触控板上边走边点很难，确认是否已有键盘等价键；没有的话加一个（建议 `F` 已被占用则用 `Enter`，以不冲突为准），敲锤、放置钻塔都要能只用键盘完成。
- 操作说明（`FirstControlGuide` / `ControlGuideDiagram` 及其文案）和 H 键说明同步更新：写明「マウスがないときは 矢印キー」。
- 验收：只用键盘（不碰鼠标/触控板）能从标题走完到调查报告。用 PlayMode 测试或在报告里写明手动验证步骤。

### A3. 移动端按钮
`Assets/Scripts/MobileSystem/MobileControlsUI.cs` 现在有两个交互按钮：`InteractButton`「調べる」（E）和 `SecondaryInteractButton`「使う」（F），学生分不清。
- 合并成**一个上下文按钮**：根据当前可做的事显示动词（例：話す／拾う／使う／コアをとる），没有可做的事时变暗。E 与 F 的内部逻辑可以保留，只是由同一个按钮按当前上下文分发。若存在两者同时可用的情形，列出来并按「离玩家最近/提示条正在显示的那个」优先，写进报告。
- 其余按钮（ジャンプ、走る、バッグ、道具、メニュー）：图标＋短文字都要一眼看懂，统一大小、间距、底色与桌面 HUD 的深色面板风格一致（参考 `GameUI` 的配色）。图鉴按钮在实证版不显示（已有开关）。「バッグ」如果在实证主线里没有用途，也隐藏。
- 不要引入新贴图大图；图标用现有的 `ControlButtonIcon` 绘制方式或 ≤256 的小图集。
- 交付：改前/改后同机位截图（触屏模拟，1280×720 和一个手机横屏比例），空闲状态和「可交互」状态各一张。

## B. 实证版包体

现状：首次下载 138 MB（`WebGL.data.unityweb` 126.2 MB，gzip）。`Assets/Resources/MineralData/Models`（96.5 MB 源文件）和 `Images`（14.6 MB）因为在 Resources 里被整体打包，但实证版的图鉴是关的（`ResearchExperienceSettings._encyclopediaEnabled: 0`），仓库入口也是关的。切割台和显微镜不在主线上（剧情和任务都没有引用），但走近仍可按 F 打开；切割台在 WebGL 里是蓝底红按钮的简易界面。

### B1. 实证版关闭切割台与显微镜入口
- 在 `ResearchExperienceSettings` 里按仓库/图鉴的同样方式加开关（默认关），关掉时不显示交互提示、按键无反应；系统本身保留。
- 先确认主线不依赖它们：`StoryDirector`、`QuestManager`、`InvestigationProgress`、教学全流程测试（`TeacherReviewFlowCaptureTests`）。如果主线里有任何一步需要显微镜或切割台，**停下来写进报告**，不要关。

### B2. 把关闭的功能的资源移出实证构建
- 目标：实证构建不包含 `MineralData/Models` 与 `MineralData/Images`（以及只被图鉴/切割台/显微镜/仓库使用的其它大资源，自己查 `Logs/webgl/asset-sizes.json` 或 BuildReport 找出前 30 大的资源逐一判断）。`MineralData/Data` 的 JSON 保留（收集记录仍在跑）。
- 引用点至少有：`EncyclopediaData.cs`、`MicroscopeController.cs`（约 1351 行）、`SampleCuttingDataStructures.cs`、`LayerDatabaseMapper.cs`、`MineralSystem/*`。资源缺失时这些代码必须安静地降级，不能报错刷屏、不能崩。
- 做法你来定，但要满足：(1) 不删资源，开关打开时能原样恢复完整构建；(2) 机制在仓库里、可重复（例如构建前后处理脚本，或把资源移到非 Resources 目录并按需加载），不是手工挪文件；(3) 主线里学生看得到的东西（岩芯、样本、岩屑、交互卡、插画）不受影响。
- 交付：改前/改后各一次 WebGL **release** 构建的 `Build/*.unityweb` 字节数对比表，以及按资源类别的体积前 20。构建产物本身不要提交。

### B3. 顺手的两项（小）
- 11 张知识插画 `Assets/Resources/Story/Illustrations/*.png` 的 WebGL 尺寸上限是 2048，交互卡底图已是 1024；统一降到 1024，确认插画放大查看（`IllustrationPreviewModal`）时文字仍清晰，不清晰就保持 2048 并写进报告。
- Brotli：只评估，不改。报告里写明把 `webGLCompressionFormat` 改成 Brotli 后体积能小多少，以及 `hosting/cloudflare`（`_headers`、`worker.js`、`deploy.sh`）要跟着改什么。

## C. 学习内容（文字与一张新卡，不加题）

当前在用的剧情文件：`quest1.1 / quest1.2 / quest2.1 / quest3.2 / beat2 / quest3.4 / quest4.1 / quest4.2 / core-return / beat3 / beat4`（`Assets/Resources/Story/*.json`），文字同时存在于 JSON 的 `text` 和三个本地化文件的对应 key 里，**两边都要改且一致**。

### C1. 岩石判定题与学生采的三块石头挂钩
学生在野外 A/B/C 三处各敲了一块石头，回研究室后的三道题却只是口头给条件。
- `quest3.4` 的两张交互卡（`slide.grain`、`slide.lime`）和三道题的题干里，把被检验的石头称作学生带回来的样本：例如题干由「このサンプル——」改成「Aでとった石——」，以此类推 B、C。A/B/C 与泥岩/石灰岩/チャート的对应要和野外三个采样点的顺序一致（查 `FieldSiteTestData`、锤子采样点的命名）。只改称呼，不改题目考的条件、选项和正误。
- 泥岩题反馈说「あの露頭のあたりは昔、静かで深い海の底だった」，紧接着石灰岩题反馈说「あの露頭のあたりは昔、あたたかい浅い海だったの」，连读像自相矛盾。把后者改成点明是另一层/另一个时代（例：「べつの層（そう）ができたころは、あたたかい浅（あさ）い海（うみ）だったの」）。

### C2. 示準化石用语题不再被上一题的反馈剧透
`beat3`：`q.fossil_ammonite_era` 的正确反馈是「正解！　アンモナイトは中生代の示準化石。サンヨウチュウなら古生代だよ。」，下一题 `q.fossil_index_term` 立刻问这个词。把这条反馈改成不含「示準化石」一词（例：「正解！　アンモナイトは、きょうりゅうと同じ中生代の生きもの。サンヨウチュウなら古生代だよ。」）。选项不动。

### C3. 结论前加一张收尾交互卡
`beat4` 最后：两道题之后 Kaede 直接说「つまり、学校の西がわの地下で、地層が大きく動いたの」，没有推理。在「4つの証拠がそろった！　なぞときの時間だよ。」之后加一张 `slides` 类型的卡（id 建议 `slide.summary`，4〜5 步，沿用 `KnowledgeSlides` 现有能力，不写新系统）：
1. 証拠①ゆがんだ地層（がけ）
2. 証拠②3つのちがう岩石（海の深さがかわった）
3. 証拠③化石と火山灰（時代と、できごと）
4. 証拠④東ほど深い鍵層と、しゅう曲
5. まとめ：両がわからおす力で地層が曲がり、東がわが下がった ＝ 大地が動いた
- 结论那句「学校の西がわの地下で」要有来由：核对现有剧本里西/东的设定（`slide.keybed` 是 A 西→C 东、鍵層东深；`q.strata_tilt` 反馈说「東へ傾きながら沈んでる」），让收尾卡的最后一步和结论台词说的是同一件事、方向不矛盾。**如果现有设定推不出「西がわ」，不要硬编**：给出 2 个文字方案写进报告让我选，代码里先用与现有反馈一致的说法。
- 画面：不生成新插画。用色块、现有 4 张证据相关的小图（Slides 目录里已有的 part 图）和文字标签拼。新增贴图总量 0。
- 日志：`knowledge_card_shown/done` 会自动带新卡 id，确认服务端不按卡 id 做白名单。

### C4. 柱状图卡里放进学生自己的钻点
`slide.keybed` 第 1 步「西から東へ、A・B・Cの地点の柱状図だよ。」之后（或并入这一步）说明其中一根是学生刚钻的那个点（例：「まん中のBは、きみがほった場所（ばしょ）。」）。只加文字/标签，不改图。若与野外实际方位矛盾，写进报告。

### C5. 配音
新增或改动的台词没有对应的 mp3（`StreamingAssets/Voice/ja-JP/<textKey>.mp3` + `manifest.json`，工具在 `tools/voice/`）。列出所有受影响的 textKey。旧 mp3 与新文字不一致的必须处理：能用现有流程（MBP `~/geo-voice`，同一批声音）重新生成就生成；跑不通就从 manifest 里去掉这些条目让它们静音，并在报告里列清单。**不能出现声音念的和字幕不一样。**

## D. 文字

| 位置 | 现状 | 改成 |
| --- | --- | --- |
| 标题页脚 `ui.start.footer` | 約20分の地学調査体験 | 約15分の地学調査体験（与同意页「教材体験が 15 分程度」一致；三语都改） |
| 标题副标题 `ui.start.subtitle` | 地形を読み解くフィールドワーク | 地層を読み解くフィールドワーク（三语对应改为 strata/地层） |
| 开场教室与刚到研究室时的目标 | 「研究室へ向かう」（此时不能移动，或人已在研究室） | 开场对话期间不显示这一步，或改成与实际一致的文字；`quest.step.1` 的含义与进度条 1/9 的计数不要被破坏（`InvestigationProgress`） |
| 进度栏、目标、操作说明 4 页、道具栏、提示条、toast、钻探提示、调查报告 | 汉字无注音（調査、掘削、岩芯、採取、試料、採集…） | 用和对话相同的注音方式显示。先确认这些 UI 的字号在 720p 下加注音后仍清晰、不溢出；溢出的地方缩短文字而不是缩小字号 |

- 调查报告里目前有的 key 带注音（`report.title` 等）、有的不带，统一。
- 检查 ja-JP 里仍残留的开发期标题（如 `quest.chapter4.kaede.title` = 「quest4.1 Dr.kaedeと話しましょう」）：确认学生界面上不会显示；会显示的改掉，不会显示的不动并在报告里写一句。

## E. 日志里加设备与帧率

- 给已有的 `session_started` 加：CPU 逻辑核数、设备内存（浏览器给得出时）、WebGL 显卡字符串（`WEBGL_debug_renderer_info`，取不到就空）、实际渲染分辨率、初始画质档。
- 给已有的 `session_heartbeat` 加：上一心跳区间的平均 fps、最低 1 秒 fps、当前画质档、当前场景名。统计要轻：每帧只累加计数，不分配内存。
- 先读 `supabase/functions/game-ingest-v2/index.ts` 和相关 migration，确认新增字段会被原样存进 payload、不会被校验拒掉。需要改服务端才能存的话，**不要改服务端**，写进报告。
- 页面上 `window.GeoModelPerformance` 已有 `logicalProcessors / memoryMb / quality`，可复用。

## 验证与交付

1. EditMode、PlayMode 全量各跑一次。已知与本次无关的旧失败：`ClosedStudyIdentityTests.SurveyButton_ShouldSayEntryIsClosedInsteadOfBlamingTheNetwork`。其它失败都要解释或修。受影响的旧测试期望值可以改，但要在报告里逐条说明为什么。
2. 教学全流程（`TeacherReviewFlowCaptureTests` 严格模式）通过，11 道题 id 与顺序不变。
3. 本地 WebGL 构建（release 配置）冒烟：标题 → 教室 → 研究室 → 野外敲三处 → 研究室三题 → 钻探 → 研究室（含新收尾卡）→ 报告。浏览器 Low 档 1280×720。
4. 截图（1280×720，PNG，放 `QA/review-fixes/`）：
   - 标题页；带注音的进度栏＋道具栏；操作说明新增的键盘说明页
   - 移动端按钮改前/改后（见 A3）
   - `quest3.4` 三道题题干（显示 A/B/C 称呼）
   - 新收尾卡每一步一张；结论台词一张
   - 切割台/显微镜旁边（确认没有交互提示）
5. 报告 `QA/review-fixes/REPORT.md`（中文）：每组做了什么、改了哪些文件、测试结果、包体对比表、配音受影响清单、**需要确认**的事项、没做或做不了的事项及原因。数字都要来自实际运行，不要估算。
6. 最后核对：`git status` 干净、`git log origin/main..HEAD` 只含本次提交、LFS 对象已推送。

## 优先顺序

时间不够时按 A1 → A2 → D → C → B1 → B2 → E → A3 → B3 的顺序保证质量，做不完的如实写进报告，不要为了做完而降低前面各项的验证。
