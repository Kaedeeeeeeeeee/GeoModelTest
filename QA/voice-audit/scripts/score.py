import json, sys, os, re, glob, difflib
from pathlib import Path
import mlx_whisper, pykakasi
S = Path(sys.argv[1])
model = str(next((Path.home()/'.cache/huggingface/hub/models--mlx-community--whisper-large-v3-mlx/snapshots').iterdir()))
kks = pykakasi.kakasi()
PUNCT = re.compile(r'[\s、。，,．.！!？?…「」『』（）()・—―\-~〜:：;；"\'”“]')
def hira(t):
    return PUNCT.sub('', ''.join(x['hira'] for x in kks.convert(t)))
BAD = ['しおさん','へんさん','ふんぴ','ふんひ','じそう','だいじ','ようかい','しさん']
lines = {l['key']: l for f in ('lines.json','lines2.json') if (S/f).exists() for l in json.load(open(S/f))}
cache_p = S/'asr_cands.json'
cache = json.load(open(cache_p)) if cache_p.exists() else {}
cands = [c for c in json.load(open(S/'candidates.json')) if c['key'] in lines]
for c in cands:
    name = f"{c['key']}-{c['seed']}"
    if name not in cache:
        r = mlx_whisper.transcribe(str(S/'wav'/f'{name}.wav'), path_or_hf_repo=model, language='ja',
                                   temperature=0.0, condition_on_previous_text=False, verbose=None)
        cache[name] = r['text'].strip()
        json.dump(cache, open(cache_p,'w'), ensure_ascii=False, indent=1)
    c['asr'] = cache[name]
    ref = hira(lines[c['key']]['read_kana'])
    got = hira(c['asr'])
    c['ref_h'], c['asr_h'] = ref, got
    c['kana_sim'] = round(difflib.SequenceMatcher(None, ref, got).ratio(), 3)
    c['bad'] = [b for b in BAD if b in got and b not in ref]
json.dump(cands, open(S/'scored.json','w'), ensure_ascii=False, indent=1)
print('scored', len(cands))
