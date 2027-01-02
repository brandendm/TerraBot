"""take.py EVENT OUT: takes a hard spot out of an issue that the owner opened from the game (Crowd.Send). Text from outside: everything is checked and bounded, nothing in it is run."""
import sys,json,re,base64,zlib,os
here=os.path.dirname(os.path.abspath(__file__)); e=json.load(open(sys.argv[1])); n=int(e['issue']['number']); body=(e['issue'].get('body') or '')[:70000]; sys.path.insert(0,here); import lessons; got=[]
for k,(kind,b) in enumerate(re.findall(r'^(TBLESSON|TBRUN):([A-Za-z0-9+/=]{20,65000})\s*$',body,re.M)[:3]):
    try:
        z=zlib.decompressobj(31); raw=base64.b64decode(b,validate=True); d=z.decompress(raw,200000)
        if not z.eof: raise ValueError('too long')
        f=f"{here}/lessons/spot {n}{'' if kind=='TBLESSON' else f'-{k}'}.{'lvl' if kind=='TBLESSON' else 'run'}"; open(f,'wb').write(raw); q=lessons.read(f); ok=len(q['ground'])==lessons.N and q['ground'].max()<=13 and q['blank'] in (1,2) and all(0<v<220 for v in q['start']+q['goal']) and (kind=='TBLESSON')==(q['kind']=='lesson')
        if not ok: os.remove(f); raise ValueError('not a spot')
        got.append(kind)
    except Exception as x: print('left out:',type(x).__name__,x); os.path.exists(f) and os.remove(f) if 'f' in dir() else None
phone=0
if 'TBPHONE:' in body: import phone as ph; phone=ph.take(body)
open(sys.argv[2],'w').write((f'Taken: {phone} of your runs from the phone. The bots copy them in their next practice.' if phone else '' if not got else f"Taken: {got.count('TBLESSON')} spot, {got.count('TBRUN')} of your own runs. The learners get it within minutes if a round is on, else with the next one. The game shows how it comes along (Movement page), renewed about every hour.") or 'There was no whole spot in this. Please send it from the game once more.'); print(got)
