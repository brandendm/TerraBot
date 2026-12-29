import re,sys,glob
for f in sorted(glob.glob(f'/root/fr/wg-{sys.argv[1]}-*/TerraBot-log.txt')):
    on=off=0;so=sf=0;last=''
    for l in open(f,errors='ignore'):
        m=re.search(r'hook: \d+->(\S+).*saved (-?\d+), hoped (-?\d+)',l)
        if m:
            if m[1]=='off': off+=1; sf+=int(m[2])
            else: on+=1; so+=int(m[2])
            last=l
    print(f.split('/')[3],'on path',on,f'{so/60:.0f}s','off',off,f'{sf/60:.0f}s', last.split(';')[1][:40] if last else '')
