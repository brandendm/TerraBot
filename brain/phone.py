"""phone.py FILE: runs played on the phone (phone/play.html), as lines TBPHONE:spot:seed:keys, become examples in lessons/.
Text from outside: bounded, never run. Each is played again in move.c and kept only if it arrives here too."""
import sys,os,re,gzip,struct,glob,subprocess,ctypes as C,numpy as np
here=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,here); import lessons
LINE=r'TBPHONE:([0-9a-f]{6,20}):(\d{1,10}):([0-9a-z]{3,24000})(:fast)?(?![0-9a-z])'; LVL=here+'/../data/stuck/'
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
    for h,seed,code,fast in re.findall(LINE,text)[:40]:
        try:
            d=lessons.read(spot(h)); K=keys(code); t=d['ground']; g=d['gear'].copy(); seed=int(seed)
            if seed>=2**31: raise ValueError('not a seed')
            if fast: g[11]=100; g[12]=13   # played with the better pickaxe, one blow a block: then the example says so too, and the network sees it
            m=np.zeros(L.size(),np.uint8); st=np.zeros(6,np.float32); L.place(P(m),P(t),P(g),*map(int,d['start']),*map(int,d['goal']),C.c_uint(seed)); over=0; n=0
            for k in K:
                k=k.copy(); over=L.one(P(m),P(k),P(st)); n+=1
                if over: break
            if over!=2: raise ValueError('does not arrive when played again')
            f=f'{out}phone {h}-{seed}.run'; s=float(st[5]); b=b'\x05run 1'+struct.pack('<10i',*d['start'],*d['goal'],1,2,seed,0,2,n*M.EVERY if hasattr(M,'EVERY') else n*4)+g.astype('<f4').tobytes()+struct.pack('<2f',s,s)+t.tobytes()+struct.pack('<i',n*5)+K[:n].astype(np.uint8).tobytes()
            gzip.GzipFile(f,'wb',mtime=0).write(b); good+=1; say(f'taken: {h}, {n*4/60:.1f} seconds')
        except Exception as x: say('left out:',h,type(x).__name__,x)
    return good
if __name__=='__main__': print(take(open(sys.argv[1]).read()),'taken')
