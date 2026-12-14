# 日语配音生成流程（重录时照此复用）

整理自 `~/geo-voice` 的脚本、日志，以及 12-08 重录 15 条时的实际命令。

## 1. 台词清单：`tools/voice/export_voice_lines.py`

- 运行：`python3 tools/voice/export_voice_lines.py`，输出 `tools/voice/voice_lines.json`。
- 来源：`Assets/Resources/Localization/Data/ja-JP.json`，按 `ROUTE` 列出的 11 个剧情 JSON 收集台词：textKey、hintKey、选项反馈、幻灯片各步和 doneKey。
- 当前清单共 145 行：kaede 132、narration 6、player 7。player 不配音，所以成品是 138 个 mp3。
- 每行字段：`key`（也是 mp3 文件名）、`speaker`、`text`（带注音的显示文字）、`read`（实际送给 TTS 的文字）、`read_kana`（全假名版，备用）。
- **`read` 的规则（和读音错误直接相关）**：`RUBY` 正则把「漢字（かな）」中的注音删掉、**保留汉字**；只有 `KANA_TERMS` 集合里的 19 个地质词（岩芯、鍵層、泥岩、石灰岩、中生代等）改用注音假名。`REPLACE` 另外处理 G-Lab、mm、A・B・C、Dr.Kaede。也就是说，塩酸、噴火这类词不在 `KANA_TERMS` 里，TTS 拿到的是汉字，读音由模型自己决定，所以会出现「しおさん」「ふんひ」。修法：把出错的词加进 `KANA_TERMS`（或对出错句改用 `read_kana`），重新导出后再生成。

## 2. 模型和参考音色

- TTS：`Qwen/Qwen3-TTS-12Hz-1.7B-Base`，`qwen_tts.Qwen3TTSModel`，本机 MPS、float16、`attn_implementation='sdpa'`，语言 `Japanese`，走 voice clone（`create_voice_clone_prompt(..., x_vector_only_mode=False)` + `generate_voice_clone`）。
- Python 环境：`~/geo-voice/.venv/bin/python`（3.12；用 `uv pip` 装包，venv 里没有 pip）。
- 参考音色（两个角色）：
  - kaede：`/Volumes/DevSSD/Projects/GeoModelTest/_voice_candidates/kaede_v2_3.wav`，参考文本「わたしはカエデ。好きなものは、地層とおかし！」
  - narration：`/Volumes/DevSSD/Projects/GeoModelTest/_voice_candidates/narration_1.wav`，参考文本「昼休みの教室。とつぜん、大きなゆれがきた！」
- 参考音本身是用 `Qwen3-TTS-12Hz-1.7B-VoiceDesign` 生成的（`~/geo-voice/kaede_v2.py`，第 3 个 instruct，seed 5003；`design.py` 生成 narration）。重录不需要再跑这一步。

## 3. 批量生成脚本

### 首次全量（11-19）：`~/geo-voice/gen_all.py`

```
~/geo-voice/.venv/bin/python ~/geo-voice/gen_all.py <voice_lines.json> <输出目录>
```

每句 seed=1 生成 1 条；按角色算「每字秒数」中位数，偏离 0.5～2 倍的句子换 seed 101、102 重生成，取最接近中位数的一版。报告写 `~/geo-voice/gen_report.json`。

### 补录 / 重录（11-23 起，12-08 也用它）：`~/geo-voice/gen_fix.py`（推荐）

```
TAKES=4 SEED0=200 REPORT=<报告.json> \
  ~/geo-voice/.venv/bin/python -u ~/geo-voice/gen_fix.py <voice_lines.json> <Voice/ja-JP 目录> <要重录的 key，逗号分隔>
```

- 处理对象：清单里非 player、并且（不在输出目录 `manifest.json` 里，或在 redo 列表里）的句子。
- 每句候选数：环境变量 `TAKES`；未设时 redo 句 4 条、新句 3 条。seed 从 `SEED0`（默认 200）依次加 1。
- 选择：对每个候选打分 = 开头 1 秒与参考音的声纹余弦相似度（`voice_sim.py`，用 Base 模型自带 speaker encoder）；每字秒数相对中位数（kaede 0.193、narration 0.223）不在 0.5～2.0 扣 0.2；开头/其余基频比（`pitch_check.py`）不在 0.8～1.35 扣 0.05。取分最高的一条。**脚本本身不看读音**。
- 输出：wav 存 `~/geo-voice/fix_wav/<key>.wav`，再经 ffmpeg 去首尾静音（-50 dB）、`loudnorm=I=-18:TP=-2`、单声道 44.1 kHz 64 kbps 转成 `<Voice/ja-JP>/<key>.mp3`。报告含 sim、spc、f0ratio、seed、gen_s。

### 12-08 的做法（读音把关）

1. 从 `tools/voice/voice_lines.json` 筛出要重录的 key 存成小清单，复制 `gen_fix.py` 并把 WORK 目录改到工作区里；输出目录放一个空的 `{"keys":[]}` manifest。
2. 在复制版里加一行，把每个候选都存成 `<key>-<seed>.wav`（原脚本只留最佳那条）。
3. 用 mlx-whisper（`whisper-large-v3-turbo`，`language='ja'`）逐条转写候选，人工挑读音正确的；读音正确的候选里再取声纹相似度最高的一条。例：石灰岩反馈 4 个候选中 3 条正确、1 条把「塩酸」读成「変酸」，选了 seed 311（相似度 0.981）。
4. 读错的句子会手改 `read`（如把假名换回汉字、加逗号断句）再生成。
5. 成品 mp3 放进 `Assets/StreamingAssets/Voice/ja-JP/`，按实际文件重建 `manifest.json`（138 个 key）。

## 4. 本次转写（asr.json）用的设置

- `mlx-whisper 0.4.3`，模型 `mlx-community/whisper-large-v3-mlx`（完整 large-v3，非 turbo），装在 `~/geo-voice/.venv`。
- `language='ja'`、`temperature=0.0`、`condition_on_previous_text=False`，不加 initial_prompt。
- 脚本：同目录 `asr_all.py`。运行：`~/geo-voice/.venv/bin/python -I asr_all.py <Voice/ja-JP 目录> asr.json`。

## 5. 12-14 重录 39 条时的做法

- 37 条读错句 + `slide.coral.intro`、`slide.era.intro`，用 `voice_lines.json` 的 `read`（读错的句子已改为全假名）。
- `scripts/gen.py`：`gen_fix.py` 的副本，WORK 改到临时目录，并把每个候选存成 `<key>-<seed>.wav`、分数写入 `candidates.json`。`TAKES=6 SEED0=400`；`story.s9.c4` 6 条全不合格，加录 `SEED0=406` 6 条。
- `scripts/score.py`：每个候选 wav 用 large-v3 转写，pykakasi 转平假名，与 `read_kana` 的平假名（去标点）算 SequenceMatcher 相似度；读音完全不同的词（しおさん、ふんぴ、じそう、だいじ、ようかい 等）记为读错。
- `scripts/score2.py`：再把每个候选按成品流程转成 mp3 后转写一次。Whisper 对「ちそう／しそう」很不稳定，同一条录音 wav 和 mp3 可能一个听成「地層」一个听成「思想」，所以要求两次转写都没有读错（参考里有ちそう时，出现しそう、しょうそう也算读错），再在两次相似度较低值最高的几条（差 0.02 以内）里取声纹分最高的。
- `scripts/export.py`：按原流程转 mp3 覆盖 `Assets/StreamingAssets/Voice/ja-JP/`，manifest 键不变（仍 138 个）。结果见 `regen.tsv`（第几条 = seed − 399），全部 138 条成品的复查转写见 `asr_after.tsv`。
- pykakasi 会把 Whisper 写出的「岩」读成いわ、「頃」读成ごろ，相似度略低于 1 多是这个原因，不代表读错。
