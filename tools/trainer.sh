# trainer.sh OUT: puts the trainer page together (phone/trainer, its pictures, the practice world, the newest network, films and hard places). Publish OUT with every file.
cd "$(dirname "$0")/.."; O=$1; mkdir -p $O; cp phone/trainer/* $O/; cp phone/art.js phone/pack.js phone/data.json phone/engine/practice.wasm $O/; git fetch -q origin best; git show origin/best:move.bin | python3 -c "import sys,json,base64;print(json.dumps(base64.b64encode(sys.stdin.buffer.read()).decode()))" > $O/move.pack.json
T=$(mktemp -d); python3 tools/batch.py $T 60; python3 - $O $T <<'P'
import sys,csv,json,base64,os
o=sys.argv[1]; p={r['spot']:float(r['now']) for r in csv.DictReader(open('data/spots.csv'))}; l=[dict(id=f[:-4],p=p.get(f[:-4])) for f in open('data/stuck/index.txt').read().split() if f.endswith('.lvl')]
l.sort(key=lambda s:50 if s['p'] is None else s['p']); l=[s for s in l if s['p'] is None or s['p']<90][:20] or l[:8]
def pile(name,l,path):
    a=b''
    for s in l: b=open(path(s),'rb').read(); s['o']=len(a); s['n']=len(b); a+=b
    json.dump(base64.b64encode(a).decode(),open(f'{o}/{name}.pack.json','w'))
    json.dump(l,open(f'{o}/{name}.json','w'),separators=(',',':'))
pile('spots',l,lambda s:f"data/stuck/{s['id']}.lvl"); pile('clips',json.load(open(sys.argv[2]+'/index.json')),lambda s:f"{sys.argv[2]}/{s['id']}.bin"); print(len(l),'places',l[:5])
P
