import json, subprocess, sys
from pathlib import Path
S=Path(sys.argv[1]); OUT=Path(sys.argv[2])
sel=json.load(open(S/'selected.json'))
rows=[]
for k,x in sel.items():
    wav=S/'wav'/f"{k}-{x['seed']}.wav"
    subprocess.run(['ffmpeg','-y','-loglevel','error','-i',str(wav),'-af',
        'silenceremove=start_periods=1:start_threshold=-50dB,areverse,silenceremove=start_periods=1:start_threshold=-50dB,areverse,loudnorm=I=-18:TP=-2',
        '-ac','1','-ar','44100','-b:a','64k',str(OUT/f'{k}.mp3')],check=True)
    rows.append(f"{k}\t{x['seed']-399}\t{x['asr_mp3']}\t{x['ks_min']}")
keys=sorted(p.stem for p in OUT.glob('*.mp3'))
old=json.load(open(OUT/'manifest.json'))
print('manifest keys', len(keys), 'same as before:', old['keys']==keys)
json.dump({'keys':keys}, open(OUT/'manifest.json','w'), ensure_ascii=False, indent=2)
(Path(sys.argv[3])).write_text('key\ttake\tasr\tkana_sim\n'+'\n'.join(rows)+'\n')
print(len(rows),'exported')
