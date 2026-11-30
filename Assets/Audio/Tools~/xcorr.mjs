import {load,mono,SR,db} from './dsp.mjs';
const st=load(process.argv[2]); const m=mono(st);
function best(t0, len, guess, range){ const a=Math.round(t0*SR), L=Math.round(len*SR); let bo=0,bc=-2; for(let o=guess-range;o<=guess+range;o++){ let s=0,sa=0,sb=0; for(let i=0;i<L;i+=4){ const x=m[a+i], y=m[a+i+o]; s+=x*y; sa+=x*x; sb+=y*y; } const c=s/Math.sqrt(sa*sb); if(c>bc){bc=c;bo=o;} } return [bo,bc]; }
function diff(t0,len,o){ const a=Math.round(t0*SR), L=Math.round(len*SR); let e=0,p=0; for(let i=0;i<L;i++){ for(let c=0;c<2;c++){ const x=st[2*(a+i)+c], y=st[2*(a+i+o)+c]; e+=(x-y)**2; p+=x*x; } } return db(Math.sqrt(e/p)); }
const g=Math.round(85.3333*SR);
for(const t of [6,10,15,20,25,28,29.5]){ const [o,c]=best(t,1.0,g,400); console.log('A1',t,'offset',o,(o/SR).toFixed(5),'corr',c.toFixed(5),'resid dB',diff(t,1.0,o).toFixed(1)); }
const g2=Math.round(32*SR);
for(const t of [1,3,5]){ const [o,c]=best(t,1.0,g2,400); console.log('intro',t,'offset',o,(o/SR).toFixed(5),'corr',c.toFixed(5),'resid',diff(t,1.0,o).toFixed(1)); }
