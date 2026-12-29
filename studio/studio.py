#!/usr/bin/env python3
"""The studio's command line. The page is studio/page; this makes the data it shows.

studio.py data RUN      problems, logs and tests from the games of RUN (folders under $AB/raw), into page/data
studio.py lab           accuracy.json, lab.json and lab.bin: fights from film.sh + accuracy.py (/tmp/acc.json, /tmp/*.film)
studio.py engine        page/data/engine.json from engine/fight.wasm
studio.py replay FILE   recordings from the page's database (db_list of `recordings`, saved as JSON) played in the real game, key for key"""
import sys,os,re,json,gzip,base64,glob,random,statistics as S,collections,struct
H=os.path.dirname(os.path.abspath(__file__)); D=H+'/page/data'; os.makedirs(D,exist_ok=True); AB=os.environ.get('AB',os.path.expanduser('~/ab')); sys.path[:0]=[H,H+'/../night']
def save(n,o): t=json.dumps(o,separators=(',',':'),ensure_ascii=False); open(f'{D}/{n}.json','w').write(t); print(n,len(t)//1024,'KB')
def records(f):
    d=open(f,'rb').read(); o=0; R=[]
    while o<len(d):
        x0,y0,w,h=struct.unpack_from('4i',d,o+4); e=o+20+w*h*2+16+12+20+12+8; n=struct.unpack_from('3i',d,e)[2]; e+=12+24*n; R.append(d[o:e]); o=e
    return R
def data(run):
    import scout
    G=[g for g in (scout.read(f) for f in sorted(glob.glob(f'{AB}/raw/{run}/**/b-*',recursive=True)) if os.path.isdir(f)) if g]
    P=scout.scout(G); won=lambda g:next((t for t,l in g['L'] if 'Wall defeated' in l),0)/3600; W=[g for g in G if g['won']]
    use=collections.Counter()
    for g in W:
        for t,a,b,c in g['stage']:
            if t/3600<=won(g): use[c]+=1/3/len(W)
    prob=[dict(what=k,cost=round(v['cost'],2),times=v['times'],worst=[[n,round(c,1),t] for c,n,t in sorted(v['where'],reverse=True)[:3]],before=v['tail']) for k,v in P[:40]]
    save('problems',dict(run=run,games=len(G),won=len(W),mid=round(S.median(map(won,W))),deaths=round(sum(len(g['died']) for g in G)/len(G),2),use=[[k,round(v,2)] for k,v in use.most_common(16)],list=prob))
    order=sorted(W,key=won); pick=[('Fastest',order[0]),('Second fastest',order[1]),('Typical',order[len(order)//2]),('Slow',order[int(len(order)*.9)]),('Slowest win',order[-1])]+[('Lost',g) for g in G if not g['won']][:3]; out=[]
    for tag,g in pick:
        L=[]
        for t,l in g['L']:
            if re.match(r'plan |goal set|arrived|  |gear: Collect|min at|where it was',l) or won(g) and t/3600>won(g)+.1: continue
            l=re.sub(r'\s+',' ',l)[:150]
            if L and L[-1][1]==l: continue
            L.append([t,l])
        if len(L)>700: k=[re.search(r'died|defeated|crafted|chest|bought|moved|stuck|lifeline|trapped|low on|pyramid|---',l) is not None for _,l in L]; L=[q for q,i in zip(L,k) if i][:700]
        pos=g['pos']; step=max(1,len(pos)//260); st=[]; 
        for t,a,b,c in g['stage']:
            if not st or st[-1][1]!=a: st.append([t,a])
        out.append(dict(name=g['name'],tag=tag,min=round(won(g) or g['end']/3600,1),won=bool(g['won']),deaths=[[t,b] for t,_,_,_,b in g['died']],path=[[t,x,y] for t,x,y in pos[::step]],stage=st,L=L))
    save('logs',out)
    R=json.load(open(H+'/runs.json')); A=json.load(open(AB+'/games.json')); T=[]
    for r,q in R.items():
        arms=[]
        for a,name in q['a'].items():
            v=[x for x in A if x['run']==r and x['name'].split('-')[0]==a]; w=[x['won']/3600 for x in v if x['won']]
            if v: arms.append(dict(a=a,name=name,n=len(v),won=len(w),mid=round(S.median(w),1),deaths=round(sum(len([d for d in x['deaths'] if d<=(x['won'] or x['end'])]) for x in v)/len(v),2),t=sorted(round(x) for x in w)))
        T.append(dict(run=r,title=q['t'],verdict=q['v'],arms=arms))
    save('tests',sorted(T,key=lambda q:-int(q['run'])))
def lab():
    import accuracy as A; a=json.load(open('/tmp/acc.json')); F={'still':A.films('/tmp/still.film'),'run':A.films('/tmp/run.film')}; rec=records(H+'/../mini/train.bin'); random.seed(4)
    fs=[f for f in a['fights'] if f['n']>40 and len(f['who'])>1]; off=sorted(fs,key=lambda f:-f['off'])[:14]; dif=[f for f in fs if f['dead'][0]!=f['dead'][1] and f not in off]; random.shuffle(dif); rest=[f for f in fs if f['off']<6 and f['dead'][0]==f['dead'][1] and f not in off]; random.shuffle(rest)
    show=[]; seen=set()
    for f in off+dif[:12]+rest[:30]:
        if f['place'] in seen: continue
        seen.add(f['place']); show.append(f)
    places=[f['place'] for f in show]; raw=b''.join(rec[p] for p in places); open(D+'/lab.bin','wb').write(raw); z=base64.b64encode(gzip.compress(raw,9)).decode(); out=[]
    for k,f in enumerate(show):
        _,dead,fr=F[f['pol']][f['i']]; film=[]
        for x in fr[:200]:
            e=x.index(-1,3); film.append([round(x[0]),round(x[1]),x[2],[[x[i],round(x[i+1]),round(x[i+2]),x[i+3]] for i in range(3,e,4)],[[s[0],round(s[1]),round(s[2])] if isinstance(s,list) else s for s in x[e+1:]]])
        out.append(dict(k=k,place=f['place'],pol=f['pol'],off=f['off'],who=f['who'],dead=f['dead'],film=film))
    os.remove(D+'/lab.bin'); save('places',[z]); save('lab',out); save('accuracy',dict(kinds=a['kinds'],lived=a['lived'],apart=sum(f['dead'][0]!=f['dead'][1] for f in a['fights'])))
def engine(): save('engine',[base64.b64encode(open(H+'/engine/fight.wasm','rb').read()).decode()])
def replay(f):
    """Plays them in the real game, key for key, and prints what to write back into each recording as `real`."""
    import subprocess,accuracy as A; T=open(f).read()
    try: R=json.loads(T); R=R if isinstance(R,list) else R.get('documents') or R.get('docs') or [R]
    except ValueError: R=[json.loads(l) for l in T.splitlines() if l.startswith('{') and '"keys"' in l]
    if not os.path.exists('/tmp/setup.bin'): subprocess.run([sys.executable,'both.py','setup','/tmp/setup.bin','1'],cwd=H+'/../mini',check=True)
    d=open('/tmp/setup.bin','rb').read(); n,=struct.unpack_from('i',d); o=4; one={}
    for _ in range(n): c=struct.unpack_from('6i',d,o); e=o+24+20*c[5]; one[c[0]]=(d[o:e],c[2]); o=e
    W='/tmp/replay'; do=[]
    for r in R:
        q=r.get('data',r)
        if not q.get('real') and re.fullmatch('[0-5]{1,280}',str(q.get('keys',''))) and q.get('luck')==500 and q.get('place') in one: do.append((re.sub(r'\W','',str(r.get('id','x'))),q))
    if not do: print('nothing to replay'); return
    open(W+'.bin','wb').write(struct.pack('i',len(do))+b''.join(one[q['place']][0] for _,q in do)); open(W+'.txt','w').write(''.join(f"{i} {q['keys']}\n" for i,(_,q) in enumerate(do))); subprocess.run(['bash',H+'/film.sh',W+'.bin',f'script,{W}.txt',W+'.film'],capture_output=True)
    F=A.films(W+'.film')
    for i,(id,q) in enumerate(do):
        if i not in F: print(id,'did not play'); continue
        _,dead,fr=F[i]; n=len(q['keys']); top=one[q['place']][1]; dead=bool(dead) and len(fr)<=n+1; fr=fr[:n+1]; lost=sum(max(0,fr[j][2]-fr[j+1][2]) for j in range(len(fr)-1))
        print(json.dumps(dict(path='recordings/'+id,real=dict(lived=not dead,lost=round(min(1,lost/top),3)),here=dict(lived=q.get('lived'),lost=q.get('lost')))))
if __name__=='__main__': c=sys.argv[1] if len(sys.argv)>1 else ''; {'data':data,'lab':lab,'engine':engine,'replay':replay}[c](*sys.argv[2:]) if c in ('data','lab','engine','replay') else print(__doc__)
