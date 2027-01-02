// The look of the films: pixel art made here by code, no pictures from the game. One dot is two world units, as in Terraria, so a block is 8 x 8 dots.
// Somebody who owns the game can load its own pictures instead (pack.js).
const Art=(()=>{
const S=8,hash=(x,y,s)=>{let h=Math.imul(x,374761393)^Math.imul(y,668265263)^Math.imul(s|0,1274126177);h=Math.imul(h^h>>>13,1274126177);return((h^h>>>16)>>>0)/4294967296};
const noise=(x,y,s)=>{const X=Math.floor(x),Y=Math.floor(y),u=x-X,v=y-Y,a=hash(X,Y,s),b=hash(X+1,Y,s),c=hash(X,Y+1,s),d=hash(X+1,Y+1,s),k=u*u*(3-2*u),l=v*v*(3-2*v);return a+(b-a)*k+(c-a)*l+(a-b-c+d)*k*l};
const set=(...a)=>new Set(a),GRASS={2:[59,0],23:[23,0],60:[60,59],70:[70,59],109:[109,0],199:[199,0],477:[2,0],492:[109,0],633:[633,57],661:[23,59],662:[199,59]},GREEN={2:[38,172,62],23:[120,98,190],60:[120,196,32],70:[84,104,255],109:[50,190,222],199:[205,62,60],477:[38,172,62],492:[50,190,222],633:[240,110,40],661:[120,98,190],662:[205,62,60]};
const DIRT=[151,107,75],STONE=[118,118,122],MUD=[92,68,73],ASH=[68,66,80];
const ORE={6:[[190,160,135],DIRT],7:[[226,132,70],STONE],8:[[240,210,60],STONE],9:[[220,228,236],STONE],22:[[130,115,215],STONE],204:[[225,75,85],STONE],166:[[188,180,140],STONE],167:[[104,125,145],STONE],168:[[120,175,120],STONE],169:[[170,190,215],STONE],37:[[240,120,80],[95,70,70]],58:[[255,120,40],ASH],107:[[45,140,235],STONE],221:[[255,130,80],STONE],108:[[90,215,120],STONE],222:[[245,100,230],STONE],111:[[250,75,105],STONE],223:[[160,185,165],STONE],211:[[190,240,40],MUD],63:[[60,110,250],STONE],64:[[250,50,60],STONE],65:[[40,220,110],STONE],66:[[250,210,60],STONE],67:[[190,70,240],STONE],68:[[220,235,255],STONE],408:[[90,240,210],STONE]};
const BRICK=set(38,39,41,43,44,45,46,47,75,76,118,119,120,121,122,140,148,152,175,176,177,202,206,226,262,268,273,274,284,346,347,348,350,367,370,415,416,417,418,347),PLANK=set(30,157,158,159,208,251,252,253,311,321,322,635,191,383);
const clamp=v=>v<0?0:v>255?255:v|0;
// what stands on the ground: [width, height] in blocks, and a painter with dots of the whole thing
const P=(f,...r)=>r.forEach(q=>f(...q));
const wood='#a3744b',dark='#5d3e27',lite='#c8986a';
const THINGS={
12:[2,2,f=>P(f,[2,3,5,5,'#b81f38'],[9,3,5,5,'#b81f38'],[2,5,12,5,'#e8324f'],[4,10,8,2,'#b81f38'],[6,12,4,2,'#8d1329'],[4,4,2,2,'#ff9aa8'])],
21:[2,2,f=>P(f,[1,3,14,12,dark],[2,4,12,4,'#b8814f'],[2,9,12,5,wood],[1,8,14,1,'#3a2618'],[7,7,2,4,'#ffd24a'],[2,4,12,1,lite])],
467:[2,2,f=>P(f,[1,3,14,12,'#454b66'],[2,4,12,4,'#8b93b8'],[2,9,12,5,'#6d759b'],[7,7,2,4,'#ffd24a'])],
28:[2,2,(f,h)=>{const c=['#8f6a4a','#7e7e88','#a0543c'][h*3|0];P(f,[4,2,8,2,'#4a3324'],[3,4,10,10,'#4a3324'],[4,4,8,9,c],[5,5,2,6,'#ffffff44'],[4,8,8,1,'#00000044'])}],
26:[3,2,(f,h,x)=>{const c=x>=54?['#8a1f25','#c8383a']:['#4c3a78','#7a62b4'];P(f,[1,6,22,4,c[1]],[3,10,18,5,c[0]],[2,3,3,3,c[1]],[19,3,3,3,c[1]],[10,4,4,2,'#e8e0c0'])}],
31:[2,2,(f,h,x)=>{const c=x>=36?['#a02028','#f05050']:['#3c2a80','#8a6cf0'];P(f,[3,2,10,12,c[0]],[2,4,12,8,c[0]],[5,4,6,7,c[1]],[6,5,2,2,'#fff'])}],
18:[2,1,f=>P(f,[0,1,16,3,lite],[0,3,16,1,dark],[1,4,3,4,wood],[12,4,3,4,wood])],
14:[3,2,f=>P(f,[0,2,24,3,lite],[0,5,24,1,dark],[3,6,3,10,wood],[18,6,3,10,wood])],
15:[1,2,f=>P(f,[1,0,2,15,wood],[1,8,6,2,lite],[5,10,2,5,wood])],
17:[3,2,f=>P(f,[2,2,20,14,'#5b5b62'],[3,3,18,12,'#87878f'],[8,7,8,7,'#3a1a10'],[9,9,6,5,'#ff8a2a'],[11,8,2,4,'#ffe27a'])],
77:[3,2,f=>P(f,[2,2,20,14,'#4a2020'],[3,3,18,12,'#8a3a34'],[7,7,10,7,'#2c0c08'],[8,9,8,5,'#ff6a1e'],[10,8,4,4,'#ffe27a'])],
133:[3,2,f=>P(f,[2,1,20,15,'#2c5a40'],[3,2,18,13,'#4f9a6c'],[7,7,10,7,'#12241a'],[8,9,8,5,'#ffae3a'])],
16:[2,1,f=>P(f,[1,1,14,3,'#7d7d88'],[5,4,6,2,'#55555e'],[3,6,10,2,'#7d7d88'])],134:[2,1,f=>P(f,[1,1,14,3,'#4f9ed0'],[5,4,6,2,'#2f6a94'],[3,6,10,2,'#4f9ed0'])],
10:[1,3,f=>P(f,[2,0,4,24,dark],[3,1,2,22,wood],[3,12,2,1,'#ffd24a'])],11:[2,3,f=>P(f,[1,0,14,24,dark],[2,1,12,22,wood],[4,3,8,8,'#8a5f3c'],[4,13,8,8,'#8a5f3c'],[12,12,1,2,'#ffd24a'])],
79:[4,2,f=>P(f,[0,3,3,13,dark],[29,5,3,11,dark],[3,7,26,6,'#b83a3a'],[3,7,7,4,'#eee8dc'],[3,13,26,2,wood])],
138:[2,2,f=>P(f,[3,1,10,14,'#55555c'],[1,3,14,10,'#55555c'],[3,2,9,11,'#85858d'],[2,4,11,7,'#85858d'],[4,4,4,3,'#a8a8b0'])],
27:[2,4,f=>P(f,[7,12,2,20,'#3c8a34'],[4,20,3,3,'#4cae42'],[9,24,3,3,'#4cae42'],[2,2,12,11,'#f0b41e'],[4,4,8,7,'#ffd94a'],[6,5,4,4,'#7a4a1e'])],
125:[2,2,f=>P(f,[3,2,10,9,'#a070e8'],[5,3,4,3,'#e8d8ff'],[3,12,10,3,wood])],
55:[2,2,f=>P(f,[0,2,16,8,dark],[1,3,14,6,lite],[3,4,10,1,dark],[3,6,8,1,dark],[7,10,2,6,wood])],
85:[2,2,f=>P(f,[3,2,10,14,'#5c5c66'],[4,3,8,12,'#8c8c98'],[6,6,4,1,'#4a4a54'],[6,9,4,1,'#4a4a54'])],
88:[3,2,f=>P(f,[1,1,22,14,dark],[2,2,20,5,wood],[2,8,20,5,wood],[11,4,2,1,'#ffd24a'],[11,10,2,1,'#ffd24a'])],
93:[1,3,f=>P(f,[3,6,2,16,'#777'],[1,1,6,6,'#ffe9a0'],[1,22,6,2,'#555'])],86:[3,2,f=>P(f,[2,0,3,16,wood],[19,0,3,16,wood],[2,3,20,2,lite],[5,5,14,8,'#e8e0d0'])],
};
const SIZE={186:[3,2],187:[3,2],87:[3,2],89:[3,2],90:[4,2],91:[1,3],100:[2,2],101:[3,4],104:[2,5],105:[2,3],114:[3,3],132:[2,2],139:[2,2],141:[1,1],207:[2,4],210:[1,1],215:[3,2],233:[3,2],236:[2,2],238:[2,2],240:[3,3],242:[6,4],254:[2,2],285:[6,3],35:[2,2],50:[1,1],96:[2,2],102:[3,4],106:[3,3],237:[3,2],231:[3,3],376:[2,2],404:[2,1]};
const solidOf=info=>t=>t>=0&&info.solid[t]=='1'&&t!=19;
function lit(f,info){const{W,H,ty,wet}=f,solid=solidOf(info);
 const full=new Uint8Array(W*H);for(let i=0;i<W*H;i++)full[i]=solid(ty(i))?1:0;const F=(x,y)=>x<0||y<0||x>=W||y>=H?1:full[y*W+x];
 // how deep inside the ground: it gets dark there, as it does in the game
 const deep=new Uint8Array(W*H).fill(30);let q=[];for(let i=0;i<W*H;i++)if(!full[i]){deep[i]=0;q.push(i)}for(let d=1;q.length&&d<12;d++){const n=[];for(const i of q){const x=i%W;for(const j of[i-W,i+W,x?i-1:-1,x<W-1?i+1:-1])if(j>=0&&j<W*H&&deep[j]>d){deep[j]=d;n.push(j)}}q=n}
 // light of torches and lava
 const glow=new Float32Array(W*H);const lamp=(x,y,r,v)=>{for(let j=-r;j<=r;j++)for(let i=-r;i<=r;i++){const X=x+i,Y=y+j,d=Math.hypot(i,j);if(d<r&&X>=0&&Y>=0&&X<W&&Y<H)glow[Y*W+X]=Math.max(glow[Y*W+X],v*(1-d/r))}};
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){const i=y*W+x,t=ty(i);if(t==4||t==33||t==93||t==17||t==77||t==42)lamp(x,y,11,.5);else if((wet(i)>>6)==1&&(wet(i)&63)&&(x+y)%3==0)lamp(x,y,6,.42)}
 const lum=new Float32Array((W+1)*(H+1)),LI=[1,1,.94,.8,.62,.46,.34,.26,.2,.17,.15,.14],one=(x,y)=>{x=x<0?0:x>=W?W-1:x;y=y<0?0:y>=H?H-1:y;const i=y*W+x,d=deep[i];return Math.min(1.5,LI[Math.min(11,d)]+glow[i]*(d>3?.4:1))};for(let y=0;y<=H;y++)for(let x=0;x<=W;x++)lum[y*(W+1)+x]=(one(x-1,y-1)+one(x,y-1)+one(x-1,y)+one(x,y))/4;
 return{full,F,deep,glow,lum}}
function ground(f,info,sharp){
 const{W,H,ty,frame,wall,wet,form}=f,w=W*S,h=H*S,img=new ImageData(w,h),px=new Uint32Array(img.data.buffer),solid=t=>t>=0&&info.solid[t]=='1'&&t!=19,rgb=(s,i)=>{const q=s.substr(i*6,6)||'888888';return[parseInt(q.slice(0,2),16),parseInt(q.slice(2,4),16),parseInt(q.slice(4),16)]};
 const{full,F,deep,glow,lum}=lit(f,info);
 const put=(x,y,r,g,b,k)=>{px[y*w+x]=0xff000000|clamp(b*k)<<16|clamp(g*k)<<8|clamp(r*k)};
 const wallrgb=[],tilergb=[];
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){
  const i=y*W+x,t=ty(i),wa=wall(i),air=!full[i]||form(i),X0=x*S,Y0=y*S,g=glow[i];
  if(air||deep[i]<2){// behind: a wall, or the earth far away
   if(wa||y>=f.surf){const c=wa?(wallrgb[wa]??=rgb(info.walls,wa)):[92,76,70],m=wa?.66:.5,br=wa&&(Math.max(...c)-Math.min(...c)>45&&c[0]>c[2]+40&&wa!=2&&wa!=16)||wa==4;
    for(let b=0;b<S;b++)for(let a=0;a<S;a++){const X=X0+a,Y=Y0+b;let n=noise(X/3.4,Y/3.4,wa*7+1)*.6+noise(X/1.4,Y/1.4,wa*7+2)*.4;let k=n<.34?.72:n<.5?.88:n<.66?1:1.13;if(!wa)k=(k-1)*.7+1;if(br&&(b==7||b==3&&0))k*=.7;if(wa&&!br&&noise(X/5,Y/5,9)>.47&&noise(X/5,Y/5,9)<.52)k*=.72;
     // shade next to the ground in front
     const near=(a<2&&F(x-1,y))||(a>5&&F(x+1,y))||(b<3&&F(x,y-1))||(b>6&&F(x,y+1));put(X,Y,c[0],c[1],c[2],k*m*(near?.72:1)*(1+g))}}}
  if(t<0)continue;
  if(full[i]){
   const gr=GRASS[t],ore=ORE[t],base=gr?rgb(info.tiles,gr[1]):ore?ore[1]:t==0?DIRT:t==1?STONE:t==57?ASH:t==59?MUD:(tilergb[t]??=rgb(info.tiles,t)),green=gr&&GREEN[t],br=BRICK.has(t),pl=PLANK.has(t),seed=ore?1:gr?gr[1]:t;
   const U=!F(x,y-1),D=!F(x,y+1),L=!F(x-1,y),R=!F(x+1,y),UL=!F(x-1,y-1),UR=!F(x+1,y-1),DL=!F(x-1,y+1),DR=!F(x+1,y+1),fo=form(i),l0=lum[y*(W+1)+x],l1=lum[y*(W+1)+x+1],l2=lum[(y+1)*(W+1)+x],l3=lum[(y+1)*(W+1)+x+1];
   for(let b=0;b<S;b++)for(let a=0;a<S;a++){
    if(fo==1&&b<4||fo==2&&b<a||fo==3&&b<7-a||fo==4&&7-b<a||fo==5&&7-b<7-a)continue;
    const X=X0+a,Y=Y0+b;let e=9;if(U)e=Math.min(e,b-(fo==1?4:0));if(D)e=Math.min(e,7-b);if(L)e=Math.min(e,a);if(R)e=Math.min(e,7-a);if(UL)e=Math.min(e,Math.max(a,b));if(UR)e=Math.min(e,Math.max(7-a,b));if(DL)e=Math.min(e,Math.max(a,7-b));if(DR)e=Math.min(e,Math.max(7-a,7-b));if(fo>1)e=Math.min(e,fo==2?b-a:fo==3?b-7+a:fo==4?7-b-a:a-b);
    if(!br&&!pl&&!fo&&(U&&L&&a+b<2||U&&R&&7-a+b<2||D&&L&&a+7-b<2||D&&R&&14-a-b<2))continue;
    if(!br&&!pl&&e==0&&!fo&&hash(X,Y,5)<.16)continue;
    let c=base,k;
    if(br){const row=Y>>2,o=(row&1)*4;k=(Y&3)==3||((X+o)&7)==7?.62:(Y&3)==0||((X+o)&7)==0?1.14:.96+hash(X,Y,t)*.1}
    else if(pl){k=(Y&3)==3?.6:(Y&3)==0?1.15:.92+noise(X/5,Y*3,t)*.2;if((X+(Y>>2)*5)%16==0)k*=.7}
    else{const n=noise(X/2.3,Y/2.3,seed*3+4)*.62+noise(X/1.1,Y/1.1,seed*3+5)*.38;k=n<.3?.74:n<.45?.87:n<.63?1:1.12;if(seed==1){const v=noise(X/3.6,Y/3,77);if(v>.46&&v<.515)k=.68}}
    if(ore){const n=noise(X/2.1,Y/2.1,t+300);if(n>.56){c=ore[0];k=n>.74?1.22:n>.64?1:.8}else if(n>.51)k=.6}
    if(green){const m=1.6+hash(X>>1,Y>>1,8)*2.4;if(e<=m){c=green;k=e<1?1.16:e<2?1:.76}else if(e<=m+1)k*=.72}
    else if(e==0)k=.52;else if(e==1)k*=b<3&&U?1.2:1.06;
    const p=(a+.5)/8,q=(b+.5)/8;put(X,Y,c[0],c[1],c[2],k*((l0*(1-p)+l1*p)*(1-q)+(l2*(1-p)+l3*p)*q))}}
 }
 const cv=document.createElement('canvas');cv.width=w;cv.height=h;const c=cv.getContext('2d');c.putImageData(img,0,0);
 // ---- everything that stands, hangs or flows ----
 const done=new Set();
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){
  const i=y*W+x,t=ty(i);if(t<0||full[i]||t>=373&&t<=375||t==461)continue;const X=x*S,Y=y*S,[fx,fy]=frame(i),hh=hash(x,y,3),f2=(a,b,ww,hg,col)=>{c.fillStyle=col;c.fillRect(X+a,Y+b,ww,hg)},col=k=>{const r=tilergb[t]??=rgb(info.tiles,t);return`rgb(${clamp(r[0]*k)},${clamp(r[1]*k)},${clamp(r[2]*k)})`};
  if(t==19){f2(0,0,8,3,dark);f2(0,0,8,2,wood);f2(0,0,8,1,lite);if((x&1)==0)f2(3,3,2,2,dark);continue}
  if(t==5||t==583||t==584||t==585||t==586||t==587||t==588||t==589||t==596||t==616||t==634){
   const top=fy>=198&&fx==22,br=fy>=198&&(fx==44||fx==66);if(top||ty(i-W)!=t&&!br&&fy<198&&y>0&&ty(i-W)<0&&fy<1&&0){let under=i;while(under<W*H&&ty(under)==5)under+=W;leaves(c,X+4,Y+2,ty(under),hh)}
   else if(br){const s=fx==44?-1:1;c.fillStyle=dark;c.fillRect(s<0?X+2:X,Y+3,6,2);bush(c,X+4+s*3,Y+2,6,5,[62,140,52],hh*99|0)}
   else{const wide=ty(i+1)==t||ty(i-1)==t?0:0;f2(1,0,6,8,'#4d3423');f2(2,0,4,8,'#8a6240');f2(2,0,1,8,'#a87c54');if(hh<.4)f2(3,2+(hh*9|0),2,2,'#5d3e27');if(full[i+W]&&wide==0){f2(0,6,8,2,'#5d3e27')}}
   continue}
  if(t==3||t==73||t==24||t==61||t==74||t==71||t==110||t==113||t==201||t==637||t==82||t==83||t==84||t==233){
   const n=ty(i+W),g=t==71?[90,110,255]:GREEN[n]||GREEN[2],tall=t==73||t==74||t==113,hgt=tall?12:5;if(t==71){f2(3,3,2,5,'#d8d0e8');f2(1,0,6,3,'#5a78ff');f2(2,0,3,1,'#b0c0ff');continue}
   for(let a=0;a<5;a++){const l=hgt*(.5+hash(x*5+a,y,4)*.6)|0;f2(a*1.6|0,8-l,1,l+1,`rgb(${g.map(v=>clamp(v*(.65+hash(x,a,2)*.5)))})`)}if(hh<.28)f2(3,8-hgt-1,3,3,['#ff6a8a','#ffd84a','#f4f4ff','#b48aff'][hh*14|0]);continue}
  if(t==52||t==62||t==115||t==205||t==382||t==528||t==636){const g=GREEN[{62:60,115:109,205:199,382:2,528:70,636:23}[t]||2],q=`rgb(${g.map(v=>v*.8|0)})`;f2(2+(hh*2|0),0,1,8,q);f2(5,0,1,5+(hh*3|0),q);f2(1,3,2,1,q);f2(5,5,2,1,q);continue}
  if(t==51||t==697){c.strokeStyle='#e8e8f099';c.lineWidth=1;c.beginPath();c.moveTo(X,Y);c.lineTo(X+8,Y+8);c.moveTo(X+8,Y);c.lineTo(X,Y+8);c.moveTo(X+4,Y);c.lineTo(X+4,Y+8);c.moveTo(X,Y+4);c.lineTo(X+8,Y+4);c.stroke();continue}
  if(t==4||t==33){f2(3,3,2,5,wood);f2(2,0,4,4,'#ff8a1e');f2(3,0,2,3,'#ffe98a');const g=c.createRadialGradient(X+4,Y+2,1,X+4,Y+2,26);g.addColorStop(0,'#ffc86455');g.addColorStop(1,'#ffc86400');c.fillStyle=g;c.fillRect(X-24,Y-24,56,56);continue}
  if(t==213||t==365||t==366||t==353||t==214){f2(3,0,2,8,t==214?'#9a9aa4':'#b89058');f2(3,(x+y)%2*4,2,1,'#6e5230');continue}
  if(t==165){const u=F(x,y-1)||fy%108<36&&ty(i-W)!=t,r=`rgb(${ty(i-W)==161?'150,200,240':'112,112,118'})`;for(let b=0;b<8;b++){const l=u?6-b*.7:b*.7+1;if(l>0)f2(4-l/2,b,l,1,r)}continue}
  if(t==129||t==178){const g=t==129?['255,120,230','150,140,255','120,220,255'][hh*3|0]:['190,70,240','250,210,60','60,110,250','40,220,110','250,50,60','220,235,255','255,160,40'][Math.min(6,fx/18|0)];for(const[a,b,w2,h2,k]of[[1,3,2,5,.7],[3,0,2,8,1],[5,2,2,6,.8]]){c.fillStyle=`rgb(${g.split(',').map(v=>clamp(v*k))})`;c.fillRect(X+a,Y+b,w2,h2)}continue}
  if(t==185){f2(1,5,6,3,'#55555b');f2(2,4,4,3,'#84848b');continue}
  const T=THINGS[t],size=T||SIZE[t];
  if(size){const a=(fx/18|0)%size[0],b=(fy/18|0)%size[1],o=(y-b)*W+x-a;if(done.has(o))continue;done.add(o);const Z=(x-a)*S,V=(y-b)*S,p=(A,B,w2,h2,k)=>{c.fillStyle=k;c.fillRect(Z+A,V+B,w2,h2)};if(T)T[2](p,hash(x-a,y-b,6),fx);else{const w2=size[0]*S,h2=size[1]*S;if(t==186||t==187){for(let k=0;k<5;k++){const s=5+hash(x-a,k,y)*6|0,A=k*(w2-8)/4|0;p(A,h2-s,9,s,'#3c3a40');p(A+1,h2-s+1,7,s-1,col(.85+k%2*.2))}}else{p(1,2,w2-2,h2-2,col(.5));p(2,3,w2-4,h2-4,col(.95));p(2,3,w2-4,1,col(1.3))}}continue}
  f2(1,1,6,7,col(.55));f2(2,2,4,5,col(1));f2(2,2,4,1,col(1.3))}
 // water, lava, honey
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){const i=y*W+x,v=wet(i);if(!(v&63))continue;const up=y>0&&(wet(i-W)&63),d=up?S:Math.max(2,Math.round((v&63)/63*S)),X=x*S,Y=y*S+S-d,k=v>>6,top=!up;c.fillStyle=['#2450c89e','#e8480ef2','#f0a81ee0','#b27af0c8'][k];c.fillRect(X,Y,S,d);if(k==1)for(let b=0;b<d;b+=2)for(let a=0;a<S;a+=2){const n=noise((X+a)/5,(Y+b)/3,55);if(n>.55){c.fillStyle=n>.68?'#ffd65a':'#ff8a1e';c.fillRect(X+a,Y+b,2,2)}}else if(k==0&&hash(x,y,21)<.2){c.fillStyle='#8ab4ff30';c.fillRect(X+(hash(x,y,22)*4|0),Y+d/2|0,4,1)}if(top){c.fillStyle=['#a8ccffc0','#ffe27a','#ffe89a','#fff'][k];c.fillRect(X,Y,S,1)}}
 return cv}
function bush(c,x,y,rx,ry,g,s){x|=0;y|=0;for(let b=-ry;b<=ry;b++)for(let a=-rx;a<=rx;a++){const d=(a/rx)**2+(b/ry)**2+noise((a+s)/2,(b+s)/2,s)*.45;if(d>1.15)continue;const k=d>.98?.5:noise((a+s)/2.2,(b+s)/1.7,s+1)*.5+.72-b/ry*.16;c.fillStyle=`rgb(${g.map(v=>clamp(v*k))})`;c.fillRect(x+a,y+b,1,1)}}
function leaves(c,x,y,on,h){const g=on==23?[110,95,160]:on==199?[190,70,62]:on==109?[h>.5?235:90,120,220]:on==60?[70,150,30]:on==147?[200,220,235]:[56,142,50];c.fillStyle='#8a6240';c.fillRect(x-2,y-6,4,12);bush(c,x-9,y-12,10,8,g,h*90|0);bush(c,x+9,y-12,10,8,g,h*70+9|0);bush(c,x,y-20,13,11,g,h*50+20|0)}
// ---- figures: small drawings, letters are colours ----
const cache=new Map();
function pic(key,rows,pal){let v=cache.get(key);if(v)return v;const h=rows.length,w=Math.max(...rows.map(r=>r.length));v=document.createElement('canvas');v.width=w+2;v.height=h+2;const c=v.getContext('2d'),at=(x,y)=>rows[y]?.[x]&&rows[y][x]!='.'&&rows[y][x]!=' ';for(let y=-1;y<=h;y++)for(let x=-1;x<=w;x++){if(at(x,y))c.fillStyle=pal[rows[y][x]]||'#f0f';else if(at(x-1,y)||at(x+1,y)||at(x,y-1)||at(x,y+1))c.fillStyle=pal.o||'#1a1420';else continue;c.fillRect(x+1,y+1,1,1)}cache.set(key,v);return v}
const tone=(c,k)=>`rgb(${c.map(v=>clamp(v*k))})`;
const HEAD=['....hhhhhh....','...hhHHHhhh...','..hhHHHHHhhh..','..hhhhhhhhhh..','..hhhsssssss..','..hhssssewss..','..hhssssebss..','..hhssssssss..','...hsssssss...','....ssssss....'];
const HELM=['....ttttt.....','...tTTTTtt....','..tTTTTTTtt...','..ttttttttt...','..tttttttttt..','..ttttsssess..','..ttttssseb...','..tttttssss...','...ttttttss...','....tttttt....'];
const BODY=['....cccccc....','...cCCCCccc...','...cCCCCccc...','...ccCCcccc...','...cccccccc...','...ccccccc....','...kkkkkkk....'];
const LEGS=[['...llllllll...','...lll.lll....','...lll.lll....','...lll.lll....','...fff.fff....','...ffff.fff...'],['...llllllll...','..lll...lll...','.lll.....lll..','.ll.......lll.','.ff........ff.','..............'],
['...llllllll...','..llll.llll...','.lll....llll..','.lll.....lll..','.ff......fff..','.........fff..'],['...lllllll....','...llllllll...','...lll.llll...','..lll...lll...','..fff...fff...','..ff....ffff..'],['...llllll.....','...llllll.....','....lllll.....','....llll......','....ffff......','....fffff.....'],['...llllllll...','..lllllll.....','.llll.lll.....','.ff...lll.....','......fff.....','......ffff....']];
const STEP=[0,1,2,3,4,3,2,5,4];
const SETS=[[89,90,91,[200,130,80]],[687,[176,166,140]]];
const METAL={80:[205,120,65],81:[165,150,140],82:[205,215,230],83:[235,195,60],79:[165,150,140],77:[165,150,140],78:[205,215,230],76:[205,120,65],688:[175,165,135],691:[110,125,125],694:[135,160,140],696:[150,175,205],956:[90,75,160],957:[90,75,160],101:[90,75,160],123:[140,90,150],124:[140,90,150],151:[225,220,200],231:[225,95,35],232:[225,95,35],228:[80,160,60],229:[80,160,60],728:[110,85,55],728.5:0,792:[170,45,50],793:[170,45,50],374:[50,110,200],379:[90,190,110],403:[210,55,80],551:[225,210,140],955:[165,150,140],690:[110,125,125],693:[135,160,140],687:[175,165,135],1208:[235,120,70],1213:[225,90,210],1218:[145,165,150],894:[90,160,60],727:[165,118,75],729:[165,118,75],2361:[240,180,50],3187:[120,110,190]};
function hero(a,worn,x,dx,y){// a: body of this frame
 const head=worn[0]>0,body=worn[1]>0,legs=worn[2]>0,kh=METAL[worn[0]]||[120,110,105],kb=METAL[worn[1]]||METAL[worn[1]-1]||METAL[worn[0]]||[120,110,105],kl=METAL[worn[2]]||METAL[worn[2]-1]||kb,o=a.o,key='h'+worn.slice(0,3)+o,leg=LEGS[STEP[o]||0];
 const pal={h:'#5d3a20',H:'#7c5030',s:'#f0c098',e:'#fff',w:'#fff',b:'#2c3a66',t:tone(kh,.72),T:tone(kh,1.1),c:body?tone(kb,.75):'#2f8a4c',C:body?tone(kb,1.12):'#4cb86c',k:'#4a3322',l:legs?tone(kl,.8):'#3c4a86',f:legs?tone(kl,.55):'#6a4429'};
 const v=pic(key,[...(head?HELM:HEAD),...BODY,...leg],pal);x.save();x.translate(dx,y);if(a.d<0)x.scale(-1,1);x.drawImage(v,-16,-4,32,50);
 // arm
 const up=a.h>0,ang=up?(a.d<0?-1:1)*a.a+0:o==1?-.9:Math.sin((o-2)*.9)*(o>1?.7:.0)+1.45;x.translate(-1,20);x.rotate(up?ang:ang);x.fillStyle='#1a1420';x.fillRect(-3,-4,15,8);x.fillStyle=body?tone(kb,.9):'#3fa65e';x.fillRect(-2,-3,9,6);x.fillStyle='#f0c098';x.fillRect(7,-3,4,6);x.restore()}
function tool(x,kind,a,px,py){const s=a.d<0?-1:1;x.save();x.translate(px-s,py-1);x.scale(s,1);x.rotate(s*a.a);const r=(a,b,w,h,c)=>{x.fillStyle=c;x.fillRect(a,b,w,h)};
 if(kind=='b'){x.strokeStyle='#3a2414';x.lineWidth=6;x.beginPath();x.arc(6,0,15,-1.25,1.25);x.stroke();x.strokeStyle='#b07a44';x.lineWidth=3;x.beginPath();x.arc(6,0,15,-1.25,1.25);x.stroke();r(10,-14,1,28,'#eee')}
 else if(kind=='g'){r(6,-5,30,8,'#1a1420');r(7,-4,28,4,'#8a8f9c');r(7,-4,28,1,'#c4cad6');r(7,0,9,7,'#6a4429')}
 else if(kind=='p'||kind=='a'){x.rotate(-.75);r(6,-3,28,6,'#1a1420');r(7,-2,26,4,'#9a6a3c');if(kind=='p'){r(26,-14,8,28,'#1a1420');r(27,-13,5,26,'#c0c4d0');r(27,-13,2,26,'#e8ecf4')}else{r(24,-14,13,15,'#1a1420');r(25,-13,11,13,'#c0c4d0')}}
 else if(kind=='s'){x.rotate(-.75);r(6,-3,36,6,'#1a1420');r(14,-2,27,4,'#c8d0e0');r(14,-2,27,1,'#fff');r(7,-2,6,4,'#8a5a30');r(12,-6,3,12,'#d8a83a')}else if(kind=='t'){r(8,-5,10,10,'#1a1420');r(9,-4,8,8,'#a07850')}else{r(8,-4,8,8,'#1a1420');r(9,-3,6,6,'#d8a83a')}x.restore()}
// monsters by what their names say
const TINT=[[/skeleton|bone|undead miner|archer/,[222,214,190]],[/blood|crimson|flesh|crimera|face monster/,[200,60,60]],[/dune|sand|antlion|ichor/,[215,175,85]],[/jelly/,[80,140,240]],[/\bblue|\bice\b|frost|icy/,[80,140,240]],[/green|cactus|jungle|hornet|tortoise|angler|man eater|snatcher/,[90,180,70]],[/\bred\b|blood|crimson|flesh|crimera|hungry|face/,[200,60,60]],[/purple|corrupt|eater|devour|shadow|cursed|servant|demon|wraith|possess|ghost/,[130,90,190]],[/lava|fire|hell|molten|burning|magma/,[240,110,40]],[/yellow|gold|ichor|sand|dune|desert|antlion|mummy/,[220,180,80]],[/pink|pixie|unicorn|chaos|enchanted|hallow|illuminant/,[240,120,210]],[/skelet|bone|undead|tim|rune|archer/,[222,218,196]],[/mush|fungi|spore|anomura/,[90,120,250]],[/zombie/,[110,150,90]],[/black|dark|spider|crawler|widow/,[80,70,90]]];
const KIND=[[/slime|sludge|gastropod|pinky|slimer/,'slime'],[/bat\b|bat$|vampire|harpy|raven|vulture|bird|pixie|moth|flying|bee$|hornet|wyvern head|buzzard/,'bat'],[/eye|servant|ichor|hungry|jelly|floaty|eater of souls|crimera|corruptor|meteor|elemental ball|skull|creeper/,'eye'],[/worm|splicer|digger|devourer|crawltipede|eater of worlds|destroyer|wyvern|leech|serpent/,'seg'],[/fish|shark|piranha|goldfish|arapaima|tuna/,'fish'],[/spider|crawler|widow|beetle|ladybug|anomura|fungus|crab|antlion|basilisk|tortoise|scorpion|snail|mimic|unicorn|wolf|herpling|derpling|bunny|squirrel|frog|rat|mouse|lizard/,'beast'],[/sword|hammer|axe$|sickle|spike|ball|flame|arrow|bulb|snatcher|man eater|clinger|trap/,'thing']];
const body={};
function foe(x,t,name,size,turn,look,tick){const n=(name||'').toLowerCase(),b=body[t]??=(()=>{const c=(TINT.find(q=>q[0].test(n))||[0,[170,95,80]])[1],k=(KIND.find(q=>q[0].test(n))||[0,'man'])[1];return{c,k}})(),c=b.c,[w,h]=size||[30,40],lo=tone(c,.55),mid=tone(c,.9),hi=tone(c,1.25),out='#1a1420',r=(X,Y,W,H,C)=>{x.fillStyle=C;x.fillRect(Math.round(X/2)*2,Math.round(Y/2)*2,Math.round(W/2)*2||2,Math.round(H/2)*2||2)},blob=(W,H,a,C)=>{for(let Y=-H/2;Y<H/2;Y+=2){const v=(Y+1)/(H/2),l=Math.round(Math.sqrt(Math.max(0,1-v*v))*W/4)*4;r(-l/2,Y+a,l,2,C)}};
 const f=tick>>2,T=b.k;
 if(T=='slime'){const q=f%4<2?0:2,H=h-q,W=w+q;x.globalAlpha=.86;for(let Y=0;Y<H;Y+=2){const v=Y/H,l=W*Math.min(1,.45+Math.sqrt(v)*.62);r(-l/2-2,h/2-H+Y,l+4,2,out);if(Y>0&&Y<H-2)r(-l/2,h/2-H+Y,l,2,v<.3?hi:v>.8?lo:mid)}x.globalAlpha=1;r(-W*.24,h/2-H*.62,W*.14,H*.16,'#fff9')}
 else if(T=='bat'){const u=f%2?-1:1;for(const s of[-1,1])for(let k=0;k<4;k++){r(s*(w*.28+k*5)-3,-2-u*k*3-2,6,10-k,out);r(s*(w*.28+k*5)-2,-2-u*k*3,4,7-k,lo)}blob(w*.72+4,h*.8+4,0,out);blob(w*.72,h*.8,0,mid);blob(w*.4,h*.35,-h*.16,hi);r(-5,-3,3,3,'#ff4');r(3,-3,3,3,'#ff4')}
 else if(T=='eye'){x.save();blob(w+4,h+4,0,out);blob(w,h,0,c[0]>190&&c[1]<80?'#e8d8d0':mid);blob(w*.8,h*.7,-h*.08,c[0]>190&&c[1]<80?'#fff':hi);r(-w*.14,-h*.02,w*.28,h*.32,lo);r(-w*.07,h*.06,w*.14,h*.18,'#000');x.restore()}
 else if(T=='seg'){x.rotate(turn||0);blob(w+4,h+4,0,out);blob(w,h,0,mid);blob(w*.6,h*.5,-h*.1,hi);r(-w*.3,-h*.06,4,4,'#f44');r(w*.18,-h*.06,4,4,'#f44')}
 else if(T=='fish'){const s=look?-1:1;x.scale(s,1);blob(w+4,h*.8+4,0,out);blob(w,h*.8,0,mid);r(-w*.62,-h*.3,w*.18,h*.6,lo);r(w*.28,-h*.12,4,4,'#fff')}
 else if(T=='beast'){blob(w+4,h*.78+4,0,out);blob(w,h*.78,0,mid);blob(w*.66,h*.35,-h*.16,hi);for(let k=-1.5;k<2;k++)r(k*w*.24-2,h*.3,4,h*.2+((f+k*2|0)%2?0:-2),out);r(-w*.34,-h*.1,4,4,'#f33');r(w*.24,-h*.1,4,4,'#f33')}
 else if(T=='thing'){x.rotate(turn||0);blob(w+4,h+4,0,out);blob(w,h,0,mid);blob(w*.5,h*.4,-h*.12,hi)}
 else{// a walking figure
  const s=look?1:-1,a=f%4<2?1:-1,top=-h/2,hd=Math.min(h*.34,22);x.scale(s,1);r(-w*.3-2+a*2,h*.18,w*.26+4,h*.32,out);r(w*.04-2-a*2,h*.18,w*.26+4,h*.32,out);r(-w*.3+a*2,h*.18,w*.26,h*.32-2,lo);r(w*.04-a*2,h*.18,w*.26,h*.32-2,lo);r(-w*.36-2,top+hd-2,w*.72+4,h*.36+4,out);r(-w*.36,top+hd,w*.72,h*.36,mid);r(-w*.36,top+hd,w*.72,2,hi);if(c[0]==222)for(let k=0;k<3;k++)r(-w*.26,top+hd+4+k*5,w*.52,2,'#4a4038');r(0,top+hd+4,w*.6+2,8,out);r(2,top+hd+6,w*.6-2,4,hi);r(-hd/2-2,top-2,hd+4,hd+2,out);r(-hd/2,top,hd,hd-2,hi);r(0,top+hd*.38,3,4,c[0]==222?'#200':'#e22');r(hd*.28,top+hd*.38,3,4,c[0]==222?'#200':'#e22')}
}
function shot(x,t,s,turn){const[w,h,k]=s||[8,8,0];x.rotate(turn||0);const r=(a,b,c,d,e)=>{x.fillStyle=e;x.fillRect(a,b,c,d)};if(k==1){r(-3,-14,6,28,'#1a1420');r(-1,-10,2,22,'#b07a44');r(-3,-14,6,6,'#d8dce8');r(-3,10,6,4,'#e85040')}else if(k==2){r(-5,-5,10,10,'#1a1420');r(-4,-4,8,8,'#a8b0c0')}else if(k==3){r(-5,-9,10,18,'#1a1420');r(-4,-8,8,16,'#c8302a');r(-1,-12,2,4,'#ffd24a')}else{const a=Math.max(6,Math.min(w,26)),b=Math.max(6,Math.min(h,26));r(-a/2-1,-b/2-1,a+2,b+2,'#7a3a10aa');r(-a/2,-b/2,a,b,'#ffb43a');r(-a/4,-b/4,a/2,b/2,'#fff2b8')}}
// the sky and far hills, in the window and not in the world, so that they move slowly
function sky(x,w,h,day,horizon,sx){const g=x.createLinearGradient(0,0,0,h);if(day){g.addColorStop(0,'#3a78d8');g.addColorStop(1,'#a8d2f8')}else{g.addColorStop(0,'#070a20');g.addColorStop(1,'#242c60')}x.fillStyle=g;x.fillRect(0,0,w,h);if(!day)for(let k=0;k<70;k++){x.fillStyle=k%3?'#ffffff88':'#fff';x.fillRect(hash(k,1,1)*w|0,hash(k,2,1)*h|0,2,2)}x.fillStyle=day?'#fff3a8':'#e8e8d8';x.beginPath();x.arc(w*.78,h*.14,20,0,7);x.fill();
 if(day)for(let k=0;k<5;k++){const X=((hash(k,5,2)*w*1.6-sx*.03)%(w*1.5)+w*1.5)%(w*1.5)-w*.25,Y=h*(.06+hash(k,6,2)*.26);x.fillStyle='#ffffffc8';for(let j=0;j<4;j++)x.fillRect((X+j*18-8*(j%3))|0,(Y-(j%3)*7)|0,44,14)}
 for(const[q,a,b,col]of[[.05,70,150,day?'#7fa8d8':'#1a2250'],[.1,46,70,day?'#4f8a5c':'#14203c'],[.18,26,20,day?'#3a7440':'#0f182c']]){x.fillStyle=col;for(let X=0;X<w;X+=4){const u=(X+sx*q)/a/2.4,y=horizon-b-noise(u,q*99,7)*a*1.5-noise(u*3,1,8)*a*.3;if(y<h)x.fillRect(X,Math.round(y/4)*4,4,h-y+4)}}}
return{S,light:(f,i)=>lit(f,i).lum,ground,hero,tool,foe,shot,sky}})();
