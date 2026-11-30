import {load,mono,spectra,SR,db} from './dsp.mjs';
const st=load(process.argv[2]); const m=mono(st); const n=m.length;
let s=0,pk=0; for(const v of st){s+=v*v; pk=Math.max(pk,Math.abs(v));} console.log('overall rms dB', db(Math.sqrt(s/st.length)).toFixed(1),'peak',db(pk).toFixed(2));
let line=''; for(let t=0;t<n/SR;t+=1){ let a=0,c=0; for(let i=t*SR;i<Math.min(n,(t+1)*SR);i++){a+=m[i]*m[i];c++;} line+=db(Math.sqrt(a/c)).toFixed(0)+' '; } console.log('rms/sec:',line);
// leading/trailing
let first=0; while(Math.abs(m[first])<0.001) first++; let last=n-1; while(Math.abs(m[last])<0.001) last--; console.log('first sound',(first/SR).toFixed(3),'last',(last/SR).toFixed(3));
const N=2048,hop=512; const mags=spectra(m,N,hop); const F=mags.length; const fps=SR/hop;
// onset flux (log)
const flux=new Float32Array(F); for(let f=1;f<F;f++){ let a=0; for(let k=2;k<400;k++){ const d=Math.log1p(100*mags[f][k])-Math.log1p(100*mags[f-1][k]); if(d>0)a+=d;} flux[f]=a; }
// remove local mean
const on=new Float32Array(F); for(let f=0;f<F;f++){ let a=0,c=0; for(let j=Math.max(0,f-8);j<Math.min(F,f+8);j++){a+=flux[j];c++;} on[f]=Math.max(0,flux[f]-a/c); }
let best=[]; for(let bpm=70;bpm<=190;bpm+=0.05){ const lag=fps*60/bpm; let a=0; for(let f=0;f+lag*4<F;f++){ const l=Math.round(lag), l2=Math.round(lag*2), l4=Math.round(lag*4); a+=on[f]*(on[f+l]+0.5*on[f+l2]+0.25*on[f+l4]); } best.push([a,bpm]); }
best.sort((x,y)=>y[0]-x[0]); console.log('tempo candidates', best.slice(0,8).map(b=>b[1].toFixed(2)+':'+(b[0]/best[0][0]).toFixed(3)).join(' '));
// key via chroma
const chroma=new Float64Array(12); for(let f=0;f<F;f++) for(let k=3;k<N/2;k++){ const hz=k*SR/N; if(hz<55||hz>4000) continue; const pc=((Math.round(12*Math.log2(hz/440))+9)%12+12)%12; chroma[pc]+=mags[f][k]*mags[f][k]; }
const names=['C','C#','D','D#','E','F','F#','G','G#','A','A#','B']; const mx=Math.max(...chroma); console.log('chroma', names.map((nm,i)=>nm+':'+(chroma[i]/mx).toFixed(2)).join(' '));
const maj=[6.35,2.23,3.48,2.33,4.38,4.09,2.52,5.19,2.39,3.66,2.29,2.88], min=[6.33,2.68,3.52,5.38,2.60,3.53,2.54,4.75,3.98,2.69,3.34,3.17];
function corr(a,b){ const ma=a.reduce((x,y)=>x+y)/12, mb=b.reduce((x,y)=>x+y)/12; let s=0,sa=0,sb=0; for(let i=0;i<12;i++){s+=(a[i]-ma)*(b[i]-mb); sa+=(a[i]-ma)**2; sb+=(b[i]-mb)**2;} return s/Math.sqrt(sa*sb); }
const ks=[]; for(let r=0;r<12;r++){ const rot=p=>p.map((_,i)=>p[(i-r+12)%12]); ks.push([corr([...chroma],rot(maj)),names[r]+' major']); ks.push([corr([...chroma],rot(min)),names[r]+' minor']); }
ks.sort((a,b)=>b[0]-a[0]); console.log('keys', ks.slice(0,5).map(k=>k[1]+' '+k[0].toFixed(3)).join(', '));
fs_write(on,fps);
function fs_write(on,fps){ import('fs').then(fs=>fs.writeFileSync(process.argv[3], JSON.stringify({fps, on:Array.from(on)}))); }
