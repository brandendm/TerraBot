"""phone.py FILE: runs played on the phone (phone/play.html), as lines TBPHONE:spot:seed:keys, become examples in lessons/.
Text from outside: bounded, never run. Each is played again in move.c and kept only if it arrives here too."""
import sys,os,re,gzip,struct,glob,subprocess,ctypes as C,numpy as np
here=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,here); import lessons
LINE=r'TBPHONE:([0-9a-f]{6,20}):(\d{1,10}):([0-9a-z]{3,24000})(:fast)?(?::odd[-0-9.,]*)?(?![0-9a-z])'; LVL=here+'/../data/stuck/'
def spot(h):
    """The place, also when it has since left the list: then out of the history."""
    f=LVL+h+'.lvl'
    if os.path.exists(f): return f
    c=subprocess.run(['git','-C',here,'log','--all','--diff-filter=AM','-1','--format=%H','--','../data/stuck/'+h+'.lvl'],capture_output=True,text=True).stdout.strip()
    if not c: raise ValueError('unknown place')
    g=f'/tmp/{h}.lvl'; open(g,'wb').write(subprocess.run(['git','-C',here,'show',f'{c}:data/stuck/{h}.lvl'],capture_output=True,check=True).stdout); return g
def keys(s):
    if len(s)%3: raise ValueError('cut off')
    k=[]
    for i in range(0,len(s),3):
        v=int(s[i:i+2],36); n=int(s[i+2],36)
        if v>=1080 or n<1: raise ValueError('not keys')
        k+=[[v%3,v//3%3,v//9%10,v//90%2,v//180]]*n
    if len(k)>20000: raise ValueError('too long')
    return np.array(k,np.int32)
def take(text,out=here+'/lessons/',say=print):
    import movelearn as M; L,P=M.L,M.P; L.use_mix(0); good=0
    for h,seed,code,fast in (text if isinstance(text,list) else re.findall(LINE,text)[:40]):
        try:
            d=lessons.read(h if os.path.sep in h else spot(h)); h=os.path.basename(h).split('.')[0]; K=keys(code); t=d['ground']; g=d['gear'].copy(); seed=int(seed)
            if seed>=2**31: raise ValueError('not a seed')
            if fast: g[11]=100; g[12]=13   # played with the better pickaxe, one blow a block: then the example says so too, and the network sees it
            def play(K):
                "How it ends, after how many moves, its marks, and at which move the hands first did what was not possible there (the page only ever writes down what was)."
                m=np.zeros(L.size(),np.uint8); st=np.zeros(6,np.float32); o=np.zeros(M.OBS,np.float32); L.place(P(m),P(t),P(g),*map(int,d['start']),*map(int,d['goal']),C.c_uint(seed)); odd=[]
                for n,k in enumerate(K):
                    L.see(P(m),1,P(o)); k=k.copy(); k[4] and o[M.OBS-12+k[4]]==0 and odd.append(n); over=L.one(P(m),P(k),P(st))
                    if over: return over,n+1,float(st[5]),odd
                return 0,len(K),float(st[5]),odd
            over,n,s,odd=play(K)
            if over!=2 and odd:   # once a run came with one move written down a little wrong (2 January). Mended only if then everything fits: each deed of the hands possible, and the flag reached with the very last move.
                for p in range(odd[0],max(-1,odd[0]-40),-1):
                    for w in ([K[p]]*2,[],[[2,*K[p][1:]]],[[0,*K[p][1:]]],[[1,*K[p][1:]]]):
                        Q=np.array([*K[:p],*w,*K[p+1:]],np.int32); r=play(Q)
                        if r[0]==2 and not r[3] and r[1]==len(Q): K=Q; over,n,s,odd=r; say(f'mended: {h}, one move of {len(Q)}, number {p}'); break
                    if over==2: break
            if over!=2: raise ValueError('does not arrive when played again')
            f=f'{out}phone {h}-{seed}.run'; b=b'\x05run 1'+struct.pack('<10i',*d['start'],*d['goal'],1,2,seed,0,2,n*M.EVERY if hasattr(M,'EVERY') else n*4)+g.astype('<f4').tobytes()+struct.pack('<2f',s,s)+t.tobytes()+struct.pack('<i',n*5)+K[:n].astype(np.uint8).tobytes()
            gzip.GzipFile(f,'wb',mtime=0).write(b); good+=1; say(f'taken: {h}, {n*4/60:.1f} seconds')
        except Exception as x: say('left out:',h,type(x).__name__,x)
    return good
def docs(f):
    """Runs saved by the trainer page (collection runs, one document a line, or a list): places out of films bring their own ground along."""
    import json,base64,tempfile; t=open(f).read(); L=json.loads(t) if t.lstrip()[0]=='[' else [json.loads(l) for l in t.split('\n') if l.strip().startswith('{')]; o=[]; tmp=tempfile.mkdtemp()
    for d in L:
        d=d.get('data',d)
        if not re.fullmatch(r'[0-9a-z]{3,24000}',str(d.get('code',''))): continue
        if d.get('kind')=='film':
            b=base64.b64decode(d['lvl'])
            if len(b)>40000: continue
            h=tmp+'/film'+re.sub(r'\W','',str(d['clip']))[:20]+'.lvl'; open(h,'wb').write(b)
        elif re.fullmatch('[0-9a-f]{6,20}',str(d.get('spot',''))): h=d['spot']
        else: continue
        o.append((h,str(int(d['seed'])),d['code'],bool(d.get('fast'))))
    return o
if __name__=='__main__': print(take(docs(sys.argv[1]) if sys.argv[1].endswith('.json') else open(sys.argv[1]).read()),'taken')
