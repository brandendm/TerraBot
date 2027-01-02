// A film of a real game: reading it, showing it, and making a place to play out of one moment of it.
const Film=(()=>{
async function open(buf){return parse(new Uint8Array(await new Response(new Blob([buf]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer()))}
function parse(b){const v=new DataView(b.buffer);let p=0;const i32=()=>(p+=4,v.getInt32(p-4,true)),i16=()=>(p+=2,v.getInt16(p-2,true)),u8=()=>b[p++],str=()=>{let n=0,s=0,c;do{c=b[p++];n|=(c&127)<<s;s+=7}while(c>127);p+=n;return new TextDecoder().decode(b.subarray(p-n,p))};
if(str()!='film 2')throw 0;const f={title:str()};str();str();u8();i32();i32();f.x0=i32();f.y0=i32();const W=f.W=i32(),H=f.H=i32();i32();const n=i32(),many=i32();f.cast=[];for(let k=0;k<n;k++){str();str();i32();const worn=[];for(let q=0;q<8;q++)worn.push(i32());p+=12;f.cast.push(worn)}
const N=W*H,z=Math.max(W,H)<900?2:Math.max(W,H)<1900?1:.2;p+=N;const day=u8();i32();const surf=i32();i32();const T=p,FO=p+6*N,WA=p+7*N,WE=p+9*N;p+=10*N;i32();
f.day=day;f.surf=surf;f.ty=i=>v.getUint16(T+i*2,true)-1;f.frame=i=>[v.getInt16(T+2*N+i*2,true),v.getInt16(T+4*N+i*2,true)];f.form=i=>b[FO+i];f.wall=i=>v.getUint16(WA+i*2,true);f.wet=i=>b[WE+i];f.shots=[];
for(let q=0;q<many;q++){const s={b:[],f:[],p:[]};for(let k=0;k<n;k++){const X=i16()/z,Y=i16()/z,l=i16(),m=i16(),h=i16(),a=i16()/1000;const d=v.getInt8(p++),o=u8();s.b.push({x:X,y:Y,l,m,h,a,d,o})}for(let k=u8();k--;){const t=i16(),id=i16(),X=i16()/z,Y=i16()/z,r=i16()/1000;s.f.push({t,id,x:X,y:Y,r,l:i32(),m:i32(),k:u8()})}for(let k=u8();k--;)s.p.push({t:i16(),id:i16(),x:i16()/z,y:i16()/z,r:i16()/1000});f.shots.push(s)}
// where it was hurt, and where it died
f.hurt=[];for(let i=1;i<many;i++){const d=f.shots[i-1].b[0].l-f.shots[i].b[0].l;if(d>3)f.hurt.push([i,d])}f.end=f.shots.findIndex(s=>s.b[0].l<=0);if(f.end<0)f.end=many-1;return f}
const SPIKE=new Set([48,232]),THORN=new Set([32,69,352,655]),SAND=new Set([53,112,116,234,123,224]),SOFT=new Set([0,2,23,59,60,70,57,147,40,109,199,477,492]),HARD=new Set([58,107,108,111,221,222,223,226,41,43,44,25,117,203,37,56,76,75]);
// 220 x 150 tiles around it, in the kinds the practice world knows; what the film doesn't show is solid and can't be dug
function level(f,at,goal,info){const s=f.shots[at].b[0],px=Math.round((s.x+10)/16-.5),py=Math.round(s.y/16),ox=px-110,oy=py-75,t=new Uint8Array(33000).fill(9);
for(let y=0;y<150;y++)for(let x=0;x<220;x++){const X=x+ox,Y=y+oy;if(X<1||Y<1||X>=f.W-1||Y>=f.H-1)continue;const i=Y*f.W+X,q=f.ty(i),w=f.wet(i);let k=0;if(q==19)k=2;else if(q==51)k=7;else if(SPIKE.has(q))k=10;else if(THORN.has(q))k=11;else if(q==80)k=13;else if(q>=0&&info.solid[q]=='1')k=f.form(i)==1?3:SAND.has(q)?12:HARD.has(q)?9:SOFT.has(q)?8:1;else if((w&63)>20)k=w>>6==1?4:w>>6==0||w>>6==2?5:0;t[y*220+x]=k}
const solid=(x,y)=>{const k=t[y*220+x];return k==1||k==2||k==3||k==6||k==8||k==9||k==12},free=(x,y)=>{for(let a=0;a<2;a++)for(let b=0;b<3;b++){const k=t[(y+b)*220+x+a];if(k&&k!=5&&k!=2)return false}return true};
// the nearest place to stand
const stand=(x,y)=>{let best=null,bd=1e9;for(let b=-14;b<=14;b++)for(let a=-10;a<=10;a++){const X=x+a,Y=y+b;if(X<2||Y<2||X>216||Y>144||!free(X,Y)||!(solid(X,Y+3)||solid(X+1,Y+3)))continue;const d=a*a+b*b*(b<0?1.6:1);if(d<bd){bd=d;best=[X,Y]}}return best};
const from=stand(110,75),to=goal&&stand(goal[0]-ox,goal[1]-oy-1);return{t,from,goal:to,ox,oy}}
// ---- showing it ----
function life(x,a,b,w,v){x.fillStyle='#000a';x.fillRect(a,b,w,6);x.fillStyle=v>.5?'#5fd35a':v>.25?'#ffb03a':'#ff4a3a';x.fillRect(a+1,b+1,(w-2)*Math.max(0,Math.min(1,v)),4)}
function scene(x,F,at,V,info){const{w,h,k,r,cx,cy}=V,s=F.shots[at|0],n=F.shots[Math.min((at|0)+1,F.shots.length-1)],u=at%1,a=s.b[0],e=n.b[0],px=a.x+(e.x-a.x)*u+10,py=a.y+(e.y-a.y)*u+21,ox=w/2-cx*k,oy=h/2-cy*k,sy=F.surf*16*k+oy,go=(l,q)=>{const e=l.find(j=>j.id==q.id&&j.t==q.t&&Math.abs(j.x-q.x)<300&&Math.abs(j.y-q.y)<300)||q;return[q.x+(e.x-q.x)*u,q.y+(e.y-q.y)*u]};
x.setTransform(r,0,0,r,0,0);x.fillStyle='#15100f';x.fillRect(0,0,w,h);x.imageSmoothingEnabled=false;if(sy>0){x.save();x.beginPath();x.rect(0,0,w,Math.min(h,sy));x.clip();Art.sky(x,w,h,F.day,Math.min(h*1.1,sy),cx*k);x.restore()}
x.setTransform(r*k,0,0,r*k,r*ox,r*oy);x.drawImage(F.pic,0,0,F.W*16,F.H*16);x.textAlign='center';
for(const q of s.p){const[X,Y]=go(n.p,q);if(info.shot[q.t]?.[2]==2){x.strokeStyle='#1a1420';x.lineWidth=5;x.beginPath();x.moveTo(px,py);x.lineTo(X,Y);x.stroke();x.strokeStyle='#9aa2b4';x.lineWidth=2;x.stroke()}x.save();x.translate(X,Y);if(!Pack.on||!Pack.shot(x,q))Art.shot(x,q.t,info.shot[q.t],q.r);x.restore()}
const said=[];for(const q of s.f){const[X,Y]=go(n.f,q),R=(info.size[q.t]||[30,40])[1]/2;x.save();x.translate(X,Y);if(!Pack.on||!Pack.foe(x,q,at|0))Art.foe(x,q.t,info.npcs[q.t],info.size[q.t],q.r,q.k,at|0);x.restore();const N=info.npcs[q.t]||'';if(q.l<q.m)life(x,X-20,Y+R+4,40,q.l/q.m);if(!said.some(e=>e[0]==N&&Math.hypot(e[1]-X,e[2]-Y)<400)){said.push([N,X,Y]);name(x,N,X,Y-R-10,'#ffd9d0',k)}}
if(a.l>0){const kind=a.h>0?info.held[a.h]:'';if(!Pack.on||!Pack.hero(a,F.cast[0],x,px,py-21))Art.hero(a,F.cast[0],x,px,py-21);if(kind&&(!Pack.on||!Pack.tool(x,a,px,py)))Art.tool(x,kind,a,px,py)}else{x.fillStyle='#8d8d96';x.fillRect(px-9,py-2,18,22);x.fillRect(px-7,py-6,14,4);x.fillStyle='#5b5b64';x.fillRect(px-5,py+4,10,2);x.fillRect(px-5,py+9,10,2)}
return{px,py,a}}
function name(x,t,X,Y,c,k){x.font=`700 ${Math.max(13,13/k)}px Grandstander,system-ui`;x.lineJoin='round';x.lineWidth=4/Math.min(1,k);x.strokeStyle='#000';x.strokeText(t,X,Y);x.fillStyle=c;x.fillText(t,X,Y)}
return{open,level,scene,name}})();
