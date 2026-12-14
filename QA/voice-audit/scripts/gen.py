"""PR #9 配音：生成缺少的句子，并重做开头声音不像 Kaede 的句子。
每句生成多个版本，取「开头 1 秒和参考音声纹最像」且基频、时长都正常的一版。
用法：gen_fix.py <voice_lines.json> <Voice/ja-JP 目录> <redo keys，逗号分隔>
路径用环境变量配置：GEO_VOICE_HOME（TTS 环境，默认 ~/geo-voice）、GEO_VOICE_REFS（参考音目录，
默认仓库根目录下的 _voice_candidates）、GEO_VOICE_WORK（候选 wav 的工作目录，默认 <GEO_VOICE_HOME>/regen）。
"""
import json, os, subprocess, sys, time
from pathlib import Path
import numpy as np, soundfile as sf, torch
VOICE_HOME = os.path.expanduser(os.environ.get('GEO_VOICE_HOME', '~/geo-voice'))
sys.path.insert(0, VOICE_HOME)
from qwen_tts import Qwen3TTSModel
from voice_sim import embed, head_sim, load24k, trim_lead
from pitch_check import f0_track

LINES = json.load(open(sys.argv[1], encoding='utf-8'))
OUT = sys.argv[2]
REDO = set(filter(None, sys.argv[3].split(',')))
CAND = os.environ.get('GEO_VOICE_REFS', str(Path(__file__).resolve().parents[3] / '_voice_candidates'))
REF = {'kaede': (f'{CAND}/kaede_v2_3.wav', 'わたしはカエデ。好きなものは、地層とおかし！'),
       'narration': (f'{CAND}/narration_1.wav', '昼休みの教室。とつぜん、大きなゆれがきた！')}
MED_SPC = {'kaede': 0.193, 'narration': 0.223}  # 上一轮 94 句的每字秒数中位数
REGEN = os.environ.get('GEO_VOICE_WORK', os.path.join(VOICE_HOME, 'regen'))
WORK = os.path.join(REGEN, 'wav')
CANDS_FILE = os.path.join(REGEN, 'candidates.json')
os.makedirs(WORK, exist_ok=True)

manifest = set(json.load(open(f'{OUT}/manifest.json'))['keys'])
todo = [l for l in LINES if l['speaker'] != 'player' and (l['key'] not in manifest or l['key'] in REDO)]
print(len(todo), 'lines:', sum(l['key'] in REDO for l in todo), 'redo,', sum(l['key'] not in manifest for l in todo), 'new', flush=True)

t0 = time.time()
m = Qwen3TTSModel.from_pretrained('Qwen/Qwen3-TTS-12Hz-1.7B-Base', device_map='mps', dtype=torch.float16, attn_implementation='sdpa')
PROMPTS = {r: m.create_voice_clone_prompt(ref_audio=w, ref_text=t, x_vector_only_mode=False) for r, (w, t) in REF.items()}
REF_EMB = {r: embed(m, load24k(w)) for r, (w, _) in REF.items()}


def chars(s):
    return max(1, sum(1 for c in s if c not in '　 、。！？…—「」『』（）!?,.'))




def score(line, w, sr):
    x24 = np.interp(np.linspace(0, len(w) - 1, int(len(w) * 24000 / sr)), np.arange(len(w)), w).astype(np.float32) if sr != 24000 else w.astype(np.float32)
    x24 = trim_lead(x24)
    sim = head_sim(m, x24, REF_EMB[line['speaker']])
    nz = np.where(np.abs(x24) > 10 ** (-50 / 20))[0]
    dur = (nz[-1] - nz[0]) / 24000 if len(nz) else 0.0
    spc = dur / chars(line['read']) / MED_SPC[line['speaker']]
    x16 = np.interp(np.linspace(0, len(x24) - 1, int(len(x24) * 16000 / 24000)), np.arange(len(x24)), x24)
    f = f0_track(x16, 16000)
    head, rest = f[:80], f[80:]
    fr = (np.nanmedian(head) / np.nanmedian(rest)) if np.sum(~np.isnan(head)) > 5 and np.sum(~np.isnan(rest)) > 5 else 1.0
    penalty = 0.0
    if not (0.5 <= spc <= 2.0): penalty += 0.2
    if not (0.8 <= fr <= 1.35): penalty += 0.05
    return sim - penalty, dict(sim=round(sim, 3), spc=round(float(spc), 2), f0ratio=round(float(fr), 2))


def to_mp3(wav_path, mp3_path):
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', wav_path, '-af',
                    'silenceremove=start_periods=1:start_threshold=-50dB,areverse,silenceremove=start_periods=1:start_threshold=-50dB,areverse,loudnorm=I=-18:TP=-2',
                    '-ac', '1', '-ar', '44100', '-b:a', '64k', mp3_path], check=True)


report = []
CANDS = json.load(open(CANDS_FILE)) if os.path.exists(CANDS_FILE) else []
for i, l in enumerate(todo, 1):
    takes = int(os.environ.get('TAKES', 0)) or (4 if l['key'] in REDO else 3)
    best = None
    t = time.time()
    for s in range(takes):
        torch.manual_seed(int(os.environ.get('SEED0', 200)) + s)
        wavs, sr = m.generate_voice_clone(text=[l['read']], language=['Japanese'], voice_clone_prompt=PROMPTS[l['speaker']])
        sc, info = score(l, wavs[0], sr)
        info['seed'] = int(os.environ.get('SEED0', 200)) + s
        sf.write(f"{WORK}/{l['key']}-{info['seed']}.wav", wavs[0], sr)
        CANDS.append(dict(key=l['key'], seed=info['seed'], score=round(float(sc),4), **{k:v for k,v in info.items() if k!='seed'}))
        json.dump(CANDS, open(CANDS_FILE, 'w'), ensure_ascii=False, indent=1)
        if best is None or sc > best[0]:
            best = (sc, wavs[0], sr, info)
    _, w, sr, info = best
    tmp = f"{WORK}/{l['key']}.wav"
    sf.write(tmp, w, sr)
    to_mp3(tmp, f"{OUT}/{l['key']}.mp3")
    info.update(key=l['key'], kind='redo' if l['key'] in REDO else 'new', takes=takes, gen_s=round(time.time() - t, 1))
    report.append(info)
    print(f"{i}/{len(todo)}", info, flush=True)
    json.dump(report, open(os.path.expanduser(os.environ.get('REPORT', '~/geo-voice/fix_report.json')), 'w'), ensure_ascii=False, indent=1)
print('done', round(time.time() - t0), 's', flush=True)
