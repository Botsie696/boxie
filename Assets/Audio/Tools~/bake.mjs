import fs from 'fs'; import {load,SR,db} from './dsp.mjs';
const x=load(process.argv[2]); const outDir=process.argv[3];
const S=617620, P=3763200, C=29400, G=0.79;
function wav(path, frames, get){ const b=Buffer.alloc(44+frames*4); b.write('RIFF',0); b.writeUInt32LE(36+frames*4,4); b.write('WAVE',8); b.write('fmt ',12); b.writeUInt32LE(16,16); b.writeUInt16LE(1,20); b.writeUInt16LE(2,22); b.writeUInt32LE(SR,24); b.writeUInt32LE(SR*4,28); b.writeUInt16LE(4,32); b.writeUInt16LE(16,34); b.write('data',36); b.writeUInt32LE(frames*4,40);
  let o=44, pk=0; let rng=1; for(let i=0;i<frames;i++) for(let c=0;c<2;c++){ const v=get(i,c)*G; pk=Math.max(pk,Math.abs(v)); rng=(rng*1103515245+12345)>>>0; const dither=((rng/4294967296)-(((rng*69069)>>>0)/4294967296))/32768; b.writeInt16LE(Math.max(-32768,Math.min(32767,Math.round((v+dither)*32767))),o); o+=2; }
  fs.writeFileSync(path,b); return pk; }
const loop=(i,c)=>{ const a=x[2*(S+i)+c]; if(i<P-C) return a; const w=(i-(P-C))/C; const g=0.5*(1+Math.cos(Math.PI*w)); return a*g + x[2*(S+i-P)+c]*(1-g); };
console.log('loop peak', db(wav(outDir+'/theme_loop.wav', P, loop)).toFixed(2));
console.log('intro peak', db(wav(outDir+'/theme_intro.wav', S, (i,c)=>x[2*i+c])).toFixed(2));
// seam check: jump size at wrap vs typical
let typ=0; for(let i=1000;i<P-1000;i+=97) typ+=Math.abs(loop(i,0)-loop(i-1,0)); typ/=(P/97);
console.log('wrap step', Math.abs(loop(P-1,0)-loop(0,0)).toFixed(5), 'typical step', typ.toFixed(5));
console.log('intro->loop step', Math.abs(x[2*(S-1)]-loop(0,0)).toFixed(5));
