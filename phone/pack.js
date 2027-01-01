// The game's own pictures, from a file the player made with the mod ("Pictures for my phone"). The file stays in this browser; nothing is sent anywhere.
const Pack=(()=>{
let blob=null,idx=null,rows=null;const got=new Map(),S=8;
const db=()=>new Promise((y,n)=>{const r=indexedDB.open('terrabot',1);r.onupgradeneeded=()=>r.result.createObjectStore('f');r.onsuccess=()=>y(r.result);r.onerror=()=>n(r.error)});
const run=async(mode,f)=>{const d=await db();return new Promise((y,n)=>{const t=d.transaction('f',mode),q=f(t.objectStore('f'));t.oncomplete=()=>{y(q.result);d.close()};t.onerror=t.onabort=()=>n(t.error)})};
async function read(b){const n=new DataView(await b.slice(b.size-4).arrayBuffer()).getInt32(0,true);if(n<20||n>4e6||n>b.size)throw 0;const j=JSON.parse(await b.slice(b.size-4-n,b.size-4).text());if(j.pack!==1||!j.at)throw 0;blob=b;idx=j;got.clear();rows=[new Map(),new Map(),new Map()];j.sets.forEach((s,k)=>s.forEach((id,q)=>rows[q].has(id)||rows[q].set(id,k)))}
async function start(){try{const b=await run('readonly',s=>s.get('pack'));if(b)await read(b)}catch{}return!!idx}
async function load(f){const b=new Blob([await f.arrayBuffer()]);await read(b);try{await run('readwrite',s=>s.put(b,'pack'))}catch{return false}return true}
async function drop(){idx=blob=null;got.clear();try{await run('readwrite',s=>s.delete('pack'))}catch{}}
function need(n){let e=got.get(n);if(e)return e;e={img:null};const a=idx.at[n];e.p=a?createImageBitmap(new Blob([blob.slice(a[0],a[0]+a[1])],{type:'image/png'})).then(i=>{e.img=i},()=>{}):Promise.resolve();got.set(n,e);return e}
const pic=n=>need(n).img;
// which picture a block has among its neighbours, as the game chooses it
function edge(u,d,l,r,v){const k=(u?8:0)|(d?4:0)|(l?2:0)|(r?1:0);return[[162+18*v,54],[162,18*v],[216,18*v],[108+18*v,72],[108+18*v,0],[36*v,54],[18+36*v,54],[18+18*v,0],[108+18*v,54],[36*v,72],[18+36*v,72],[18+18*v,36],[90,18*v],[0,18*v],[72,18*v],[18+18*v,18]][k]}
async function ground(f,info){
 const{W,H,ty,frame,wall,wet,form}=f,names=new Set(['earth','top0','branch0','top1','branch1','top5','branch5']);for(let i=0;i<W*H;i++){const t=ty(i),w=wall(i);if(t>=0)names.add('t'+t);if(w)names.add('w'+w)}await Promise.all([...names].map(n=>need(n).p));
 const cv=document.createElement('canvas');cv.width=W*S;cv.height=H*S;const c=cv.getContext('2d');c.imageSmoothingEnabled=false;const put=(n,x,y,a,b,w,h)=>{const m=pic(n);if(!m||a<0||b<0||a>=m.width||b>=m.height)return;w=Math.min(w,m.width-a);h=Math.min(h,m.height-b);c.drawImage(m,a,b,w,h,x/2,y/2,w/2,h/2)},solid=t=>t>=0&&info.solid[t]=='1'&&t!=19;
 if(f.surf<H){const y0=Math.max(0,f.surf*16);c.fillStyle='#1c1513';c.fillRect(0,y0/2,W*S,H*S);c.globalAlpha=.47;for(let y=y0;y<H*16;y+=96)for(let x=0;x<W*16;x+=128)put('earth',x,y,16,0,128,96);c.globalAlpha=1}
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){const i=y*W+x,q=wall(i);if(q&&!(solid(ty(i))&&!form(i)))put('w'+q,x*16,y*16,36+36*((x*7+y*3)%3)+8,44,16,16)}c.globalCompositeOperation='source-atop';c.fillStyle='#0006';c.fillRect(0,0,W*S,H*S);c.globalCompositeOperation='source-over';
 const full=(x,y,t)=>{if(x<0||y<0||x>=W||y>=H)return true;const q=ty(y*W+x);return q==t||solid(t)&&solid(q)};
 for(let y=0;y<H;y++)for(let x=0;x<W;x++){const i=y*W+x,v=wet(i);let X=x*16,Y=y*16;if(v&63){const up=y>0&&(wet(i-W)&63),d=up?16:Math.max(2,Math.min(16,(v&63)*16/63|0));c.fillStyle=['#2864e68c','#ff5a14f2','#ffbe28d9','#be78ffcc'][v>>6];c.fillRect(X/2,(Y+16-d)/2,S,d/2)}
  const t=ty(i);if(t<0||t>=373&&t<=375||t==461)continue;let[a,b]=frame(i);
  if(t==5&&b>=198&&(a==22||a==44||a==66)){const k=Math.min(2,(b-198)/22|0);let g=i;while(g<W*H&&ty(g)==5)g+=W;const q=g<W*H?ty(g):2,z=q==23?1:q==199?5:0;if(a==22)put('top'+z,X-32,Y-64,k*82,0,80,80);else if(a==44)put('branch'+z,X-24,Y-12,0,k*42,40,40);else put('branch'+z,X,Y-12,42,k*42,40,40);continue}
  if(a<0||b<0)[a,b]=edge(full(x,y-1,t),full(x,y+1,t),full(x-1,y,t),full(x+1,y,t),(x*7+y*3)%3);let w=16,h=16,up=0;if(t==5||t==4){w=h=20;X-=2}else if([3,24,61,71,110,201].includes(t)){h=20;up=4}else if([73,74,113].includes(t)){h=32;up=16}Y-=up;const o=form(i),n='t'+t;
  if(!o)put(n,X,Y,a,b,w,h);else if(o==1)put(n,X,Y+8,a,b,16,8);else for(let k=0;k<8;k++){const cut=o==2||o==4?k*2:14-k*2;if(o<4)put(n,X+k*2,Y+cut,a+k*2,b,2,16-cut);else put(n,X+k*2,Y,a+k*2,b+cut,2,16-cut)}}
 // the same darkness deep in the ground
 const l=Art.light(f,info),m=document.createElement('canvas');m.width=W+1;m.height=H+1;const g=new ImageData(W+1,H+1);for(let k=0;k<l.length;k++)g.data[k*4+3]=Math.max(0,1-l[k])*255;m.getContext('2d').putImageData(g,0,0);c.imageSmoothingEnabled=true;c.drawImage(m,.5,.5,W,H,0,0,W*S,H*S);return cv}
const turned=(x,m,sx,sy,w,h,flip)=>{if(flip)x.scale(-1,1);x.drawImage(m,sx,sy,w,h,-w/2,-h/2,w,h)};
// each of these says false while the picture is still on its way, and then the page draws its own
function foe(x,q,at){const m=pic('n'+q.t);if(!m)return false;const c=Math.max(1,idx.npc[q.t]||1),h=m.height/c|0,k=Math.min(c-1,(q.k&&0)+(c>=6?2+((at>>1)%Math.min(3,c-2)):c>1?(at>>2)%Math.min(2,c):0));x.rotate(q.r);turned(x,m,0,h*k,m.width,h,q.k>0);return true}
function shot(x,q){const m=pic('p'+q.t);if(!m)return false;const h=m.height/Math.max(1,idx.shot[q.t]||1)|0;x.rotate(q.r);turned(x,m,0,0,m.width,h);return true}
function hero(a,worn,x,px,py){const m=pic('people');if(!m)return false;x.save();x.translate(px,py);if(a.d<0)x.scale(-1,1);const o=Math.min(8,a.o);[[0,39],[39,15],[54,18]].forEach(([y,h],q)=>{const r=rows[q].get(worn[q])??0;x.drawImage(m,o*72,r*72+y,72,h,-36,y-22,72,h)});x.restore();return true}
function tool(x,a,px,py){const m=pic('i'+a.h);if(!m)return false;x.save();x.translate(px,py-1);if(a.d<0){x.rotate(a.a);x.scale(-1,1)}else x.rotate(a.a);x.scale(.9,.9);x.drawImage(m,0,-m.height/2);x.restore();return true}
return{start,load,drop,get on(){return!!idx},ground,foe,shot,hero,tool}})();
