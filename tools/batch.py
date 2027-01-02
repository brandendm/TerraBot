"""batch.py OUT [N]: films of deaths from the real games on GitHub for the trainer page (phone/trainer): most from between the Wall and the Molten Pickaxe, where most games end, of every killer some."""
import sys,os,subprocess,json,re,collections
out=sys.argv[1]; N=int(sys.argv[2]) if len(sys.argv)>2 else 60; os.makedirs(out,exist_ok=True); here=os.path.dirname(os.path.abspath(__file__))+'/..'
git=lambda *a:subprocess.run(['git','-C',here,*a],capture_output=True).stdout
git('fetch','-q','origin','real-live-1','real-live-2','real-live-3'); L=[]
for m in (1,2,3):
    b=f'origin/real-live-{m}'; have=set(re.findall(r'\t(.*\.film)',git('ls-tree','-r',b).decode())); g=None
    for l in git('show',b+':games.txt').decode().split('\n'):
        c=l.split('|')
        if c[0]=='GAME': g=c[1]; stage=0
        elif len(c)>3 and g:
            if c[1]=='got': stage={'Wall of Flesh done':1,'Molten Pick done':2}.get(c[2],stage)
            if c[1]=='died' and c[3] in have:
                k=re.match(r'Died: (.*?), while (.*)',c[2]); k=k.groups() if k else (c[2],'')
                L.append(dict(id=re.sub(r'\W','-',c[3][:-5]),b=b,f=c[3],game=g,min=int(c[0]),killer=k[0],doing=k[1],stage=stage))
pick=[]; n=collections.Counter()
for want in (1,0,2):
    for r in range(1,9):
        for e in L:
            if e['stage']==want and e not in pick and n[want,e['killer']]<r and sum(x['stage']==want for x in pick)<(N*2//3 if want==1 else N//6): pick.append(e); n[want,e['killer']]+=1
for e in pick: open(f"{out}/{e['id']}.bin",'wb').write(git('show',f"{e.pop('b')}:{e.pop('f')}"))
json.dump(pick,open(out+'/index.json','w'),separators=(',',':')); print(len(L),'deaths,',len(pick),'taken',collections.Counter(e['stage'] for e in pick),collections.Counter(e['killer'] for e in pick).most_common(8))
