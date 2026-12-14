import json, subprocess, sys, re, difflib
from pathlib import Path
import mlx_whisper, pykakasi
S=Path(sys.argv[1])
model=str(next((Path.home()/'.cache/huggingface/hub/models--mlx-community--whisper-large-v3-mlx/snapshots').iterdir()))
kks=pykakasi.kakasi(); P=re.compile(r'[\s、。，,．.！!？?…「」『』（）()・—―\-~〜:：;；"\'”“]')
hira=lambda t:P.sub('',''.join(x['hira'] for x in kks.convert(t)))
BAD=['しおさん','へんさん','ふんぴ','ふんひ','じそう','だいじ','ようかい','しさん']
def bad(ref,got):
    b=[x for x in BAD if x in got and x not in ref]
    if 'ちそう' in ref and 'しそう' in got and 'しそう' not in ref: b.append('しそう')
    if 'ちそう' in ref and 'しょうそう' in got: b.append('しょうそう')
    return b
sc=json.load(open(S/'scored.json'))
(S/'mp3c').mkdir(parents=True,exist_ok=True)
cache_p=S/'asr_mp3.json'; cache=json.load(open(cache_p)) if cache_p.exists() else {}
for c in sc:
    n=f"{c['key']}-{c['seed']}"; mp=S/'mp3c'/f'{n}.mp3'
    if n not in cache:
        if not mp.exists():
            subprocess.run(['ffmpeg','-y','-loglevel','error','-i',str(S/'wav'/f'{n}.wav'),'-af','silenceremove=start_periods=1:start_threshold=-50dB,areverse,silenceremove=start_periods=1:start_threshold=-50dB,areverse,loudnorm=I=-18:TP=-2','-ac','1','-ar','44100','-b:a','64k',str(mp)],check=True)
        cache[n]=mlx_whisper.transcribe(str(mp),path_or_hf_repo=model,language='ja',temperature=0.0,condition_on_previous_text=False,verbose=None)['text'].strip()
        json.dump(cache,open(cache_p,'w'),ensure_ascii=False,indent=1)
    c['asr_mp3']=cache[n]; h=hira(cache[n])
    c['ks_mp3']=round(difflib.SequenceMatcher(None,c['ref_h'],h).ratio(),3)
    c['bad']=bad(c['ref_h'],c['asr_h'])+bad(c['ref_h'],h)
    c['ks_min']=min(c['kana_sim'],c['ks_mp3'])
json.dump(sc,open(S/'scored2.json','w'),ensure_ascii=False,indent=1)
from collections import defaultdict
g=defaultdict(list)
for c in sc: g[c['key']].append(c)
sel={}
for k,v in g.items():
    ok=[x for x in v if not x['bad']]
    if not ok: print('NO CLEAN CANDIDATE', k); ok=v
    m=max(x['ks_min'] for x in ok)
    sel[k]=max([x for x in ok if x['ks_min']>=m-0.02], key=lambda x:x['score'])
    sel[k]['clean_count']=len([x for x in v if not x['bad']])
json.dump(sel,open(S/'selected.json','w'),ensure_ascii=False,indent=1)
for k,x in sel.items(): print(f"{k}\t{x['seed']}\tclean={x['clean_count']}\tks={x['kana_sim']}/{x['ks_mp3']}\t{x['bad']}\t{x['asr_mp3']}")
