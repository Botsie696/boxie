import fs from 'fs';
export const SR = 44100;
export function load(p){ const b=fs.readFileSync(p); return new Float32Array(b.buffer,b.byteOffset,b.length/4); }
export function mono(st){ const n=st.length/2, m=new Float32Array(n); for(let i=0;i<n;i++) m[i]=(st[2*i]+st[2*i+1])*0.5; return m; }
export function fft(re,im){ const n=re.length; for(let i=1,j=0;i<n;i++){ let bit=n>>1; for(;j&bit;bit>>=1) j^=bit; j^=bit; if(i<j){[re[i],re[j]]=[re[j],re[i]];[im[i],im[j]]=[im[j],im[i]];} }
  for(let len=2;len<=n;len<<=1){ const a=-2*Math.PI/len, wr=Math.cos(a), wi=Math.sin(a); for(let i=0;i<n;i+=len){ let cr=1,ci=0; for(let k=0;k<len/2;k++){ const ur=re[i+k],ui=im[i+k]; const vr=re[i+k+len/2]*cr-im[i+k+len/2]*ci, vi=re[i+k+len/2]*ci+im[i+k+len/2]*cr; re[i+k]=ur+vr; im[i+k]=ui+vi; re[i+k+len/2]=ur-vr; im[i+k+len/2]=ui-vi; const t=cr*wr-ci*wi; ci=cr*wi+ci*wr; cr=t; } } } }
export function spectra(m, N=2048, hop=512){ const frames=Math.floor((m.length-N)/hop); const win=new Float32Array(N); for(let i=0;i<N;i++) win[i]=0.5-0.5*Math.cos(2*Math.PI*i/N);
  const mags=[]; const re=new Float64Array(N), im=new Float64Array(N);
  for(let f=0;f<frames;f++){ for(let i=0;i<N;i++){ re[i]=m[f*hop+i]*win[i]; im[i]=0; } fft(re,im); const mg=new Float32Array(N/2); for(let k=0;k<N/2;k++) mg[k]=Math.hypot(re[k],im[k]); mags.push(mg); }
  return mags; }
export const db = x => 20*Math.log10(x+1e-12);
