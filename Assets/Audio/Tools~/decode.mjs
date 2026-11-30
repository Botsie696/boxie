import { createRequire } from 'module';
import fs from 'fs';
const require = createRequire(process.argv[4]);
const { MPEGDecoder } = require('mpg123-decoder');
const dec = new MPEGDecoder(); await dec.ready;
const r = dec.decode(new Uint8Array(fs.readFileSync(process.argv[2])));
const [L, R] = r.channelData; const n = L.length;
const out = new Float32Array(n * 2);
for (let i = 0; i < n; i++) { out[2*i] = L[i]; out[2*i+1] = R[i]; }
fs.writeFileSync(process.argv[3], Buffer.from(out.buffer));
console.log('samples', n, 'rate', r.sampleRate, 'secs', (n / r.sampleRate).toFixed(3), 'errors', r.errors.length);
