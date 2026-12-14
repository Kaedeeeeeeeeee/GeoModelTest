import json, sys, time, subprocess, glob, os
from pathlib import Path
import mlx_whisper
src, out = sys.argv[1], sys.argv[2]
model = str(next((Path.home()/'.cache/huggingface/hub/models--mlx-community--whisper-large-v3-mlx/snapshots').iterdir()))
files = sorted(glob.glob(f'{src}/*.mp3'))
res = []; t0 = time.time()
for i, f in enumerate(files, 1):
    dur = float(subprocess.run(['ffprobe','-v','error','-show_entries','format=duration','-of','csv=p=0',f],capture_output=True,text=True).stdout)
    r = mlx_whisper.transcribe(f, path_or_hf_repo=model, language='ja', temperature=0.0,
                               condition_on_previous_text=False, verbose=None)
    res.append(dict(key=Path(f).stem, asr=r['text'].strip(), duration=round(dur, 2)))
    print(i, len(files), res[-1], flush=True)
    json.dump(res, open(out, 'w'), ensure_ascii=False, indent=1)
print('done', len(res), round(time.time()-t0, 1), 's', flush=True)
