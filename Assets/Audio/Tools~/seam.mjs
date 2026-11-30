import {load,mono,SR,db} from './dsp.mjs';
const st=load(process.argv[2]); const m=mono(st); const P=3763200; const beat=SR*60/90; // 29400 samples
// find downbeat phase: the A1 start transient near 5.45s; search onset energy maximum near multiples of beat
function corrWin(a,L){ let s=0,sa=0,sb=0; for(let i=0;i<L;i++){ for(let c=0;c<2;c++){ const x=st[2*(a+i)+c], y=st[2*(a+i+P)+c]; s+=x*y; sa+=x*x; sb+=y*y; } } return [s/Math.sqrt(sa*sb), db(Math.sqrt(sa/L/2))]; }
// beat phase: sum of abs diff energy at beat grid
let bestPh=0,bv=-1; for(let ph=0;ph<beat;ph+=10){ let v=0; for(let t=ph+beat;t<m.length-200;t+=beat){ let e1=0,e0=0; for(let i=0;i<220;i++){ e1+=m[t+i]**2; e0+=m[t-220+i]**2; } v+=Math.max(0,e1-e0);} if(v>bv){bv=v;bestPh=ph;} }
console.log('beat phase samples',bestPh,(bestPh/SR).toFixed(4));
const rows=[]; for(let b=0;;b++){ const t=Math.round(bestPh+b*beat); if(t/SR>31) break; if(t/SR<7) continue; const [c,lv]=corrWin(t-Math.round(beat),Math.round(beat)); const [c2]=corrWin(t, Math.round(beat/2)); rows.push([c,c2,t,lv]); }
rows.sort((a,b)=>(b[0]+b[1])-(a[0]+a[1])); for(const r of rows.slice(0,10)) console.log('S',r[2],(r[2]/SR).toFixed(3),'s beatInBar',(Math.round((r[2]-bestPh)/beat))%4,'corrBefore',r[0].toFixed(4),'corrAfter',r[1].toFixed(4),'lvl',r[3].toFixed(1));
