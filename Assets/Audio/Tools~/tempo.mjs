import fs from 'fs';
const {fps,on}=JSON.parse(fs.readFileSync(process.argv[2])); const F=on.length;
const at=x=>{ const i=Math.floor(x), f=x-i; if(i+1>=F) return 0; return on[i]*(1-f)+on[i+1]*f; };
const res=[]; for(let bpm=60;bpm<=200;bpm+=0.02){ const lag=fps*60/bpm; let a=0; for(let f=0;f<F-lag*4-2;f++) a+=on[f]*(at(f+lag)+0.5*at(f+2*lag)+0.25*at(f+4*lag)); res.push([a,bpm]); }
res.sort((x,y)=>y[0]-x[0]); const out=[]; for(const r of res){ if(out.every(o=>Math.abs(o[1]-r[1])>1)) out.push(r); if(out.length>6)break;} console.log(out.map(o=>o[1].toFixed(2)+':'+(o[0]/out[0][0]).toFixed(3)).join(' '));
// refine best: phase search
const bpm=+process.argv[3]||out[0][1]; const period=fps*60/bpm; let bp=0,bs=-1; for(let ph=0;ph<period;ph+=0.05){ let s=0; for(let t=ph;t<F-1;t+=period) s+=at(t); if(s>bs){bs=s;bp=ph;} }
console.log('bpm',bpm.toFixed(3),'phase s',(bp/fps).toFixed(4),'beat s',(60/bpm).toFixed(4));
// fine tempo: maximize comb sum over whole song around bpm
let best=[0,0,0]; for(let b=bpm-0.3;b<=bpm+0.3;b+=0.002){ const p=fps*60/b; for(let ph=0;ph<p;ph+=0.1){ let s=0; for(let t=ph;t<F-1;t+=p) s+=at(t); if(s>best[0]) best=[s,b,ph]; } }
console.log('fine bpm',best[1].toFixed(3),'phase s',(best[2]/fps).toFixed(4));
