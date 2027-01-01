"""Plans against the Twins (drill "discover", Scout.cs).  pick DIR N OUT: the best N different plans of all islands, as jobs for a second look.  report DIR DIR2: what won, and which things the winners share."""
import sys,glob,re,collections,csv,os
def rows(d,tag): return [l.split('RESULT '+tag+'|',1)[1].rstrip('\n').split('|') for l in {l for f in glob.glob(d+'/**/*.txt',recursive=True) for l in open(f,errors='ignore') if 'RESULT '+tag+'|' in l}]
def plans(d): return sorted(([r[0],int(r[1]),int(r[2]),float(r[3]),int(r[4]),float(r[5]),int(r[6]),float(r[7])] for r in rows(d,'plan') if len(r)>=8),key=lambda r:-r[7])
if sys.argv[1]=='pick':
    P=plans(sys.argv[2]); n=int(sys.argv[3]); got=[]; arms=collections.Counter(); print(len(P),'plans',file=sys.stderr)
    for r in P:
        v=r[0].split(','); key=(v[0],v[1]); 
        if r[1]<3 or arms[key]>=3: continue   # at most three with the same weapons: different ideas, not one in forty versions
        arms[key]+=1; got.append(r[0])
        if len(got)>=n: break
    got=['net']+got; k=4
    open(sys.argv[4],'w').write(''.join(f't{i}|28996|discover try 25 {" ".join(got[i::max(1,(len(got)+k-1)//k)])}|5000||\n' for i in range(max(1,(len(got)+k-1)//k))))
else:
    names={int(r['id']):r['name'] for r in csv.DictReader(open(os.path.dirname(os.path.abspath(__file__))+'/../data/items.csv'))}; P=plans(sys.argv[2]); T=sorted(rows(sys.argv[3],'tried'),key=lambda r:(-int(r[1])/int(r[2]),float(r[3])))
    o=open('data/discover.csv','w'); o.write('plan;won;fights;seconds;damage_taken;share;work;words\n'); [o.write(';'.join(r)+'\n') for r in T]; print(len(P),'plans tried'); [print(f'{r[1]}/{r[2]} {r[3]}s hurt {r[4]} work {r[6]} {r[7]}') for r in T[:15]]; print([r for r in T if r[0]=='net'])
    # what the winners have that the rest has not
    top=P[:max(50,len(P)//20)]; A=collections.Counter(); B=collections.Counter(); q=open('data/discover_items.csv','w'); q.write('item,share_of_best_5_percent,share_of_all,times\n')
    for S,C in ((top,A),(P,B)):
        for r in S: v=list(map(int,r[0].split(','))); C.update({i for i in v[:4]+v[8:] if i>0}|{f'first{v[5]}',f'style{v[6]}'})
    L=sorted(((A[i]/len(top),B[i]/len(P),i,B[i]) for i in A),key=lambda x:-x[0]); [q.write(f'{names.get(i,i)},{a:.3f},{b:.3f},{n}\n') for a,b,i,n in L]; [print(names.get(i,i),f'{a:.2f} {b:.2f}') for a,b,i,n in L[:40]]
