#!/usr/bin/env node
// Bloop Remote Config tool: change tuning for live players and run A/B tests from here (no Firebase console needed).
// Talks to Firebase Remote Config (project bloop-ca080) and Google Analytics 4 (property 567046339) with the service
// account key in RemoteConfig/secrets/. No npm packages: Node 18+ only.
//
//   node RemoteConfig/rc.mjs help
//
// Every publish: read the live template -> change it -> Firebase validates it -> publish -> a before/after copy goes to
// RemoteConfig/history/. Undo with "rollback <version>". The game picks changes up on its next launch.

import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const CATALOG = JSON.parse(fs.readFileSync(path.join(HERE, 'catalog.json'), 'utf8'));
const SECRETS = path.join(HERE, 'secrets');
const HISTORY = path.join(HERE, 'history');
const LOCAL = path.join(HERE, 'local_override.json');
const GA4_PROPERTY = '567046339';
const EXPECTED_PROJECT = 'bloop-ca080';
const SCOPES = [
  'https://www.googleapis.com/auth/firebase.remoteconfig',
  'https://www.googleapis.com/auth/analytics.readonly',
  'https://www.googleapis.com/auth/analytics.edit',
].join(' ');
const GROUPS = {
  diff: 'Difficulty: level 1 + ease limits',
  auto: 'Difficulty: Auto learning',
  mode: 'Difficulty modes',
  fork: 'Forks (3.15)',
  ads: 'Ads pacing',
  ab: 'A/B tests',
  start: 'Start level A/B (3.15)',
  perf: 'Performance switches (3.16)',
  rc: 'Tool',
};

// ------------------------------------------------------------------ args

const argv = process.argv.slice(2);
const flags = {};
const pos = [];
for (let i = 0; i < argv.length; i++) {
  const a = argv[i];
  if (a.startsWith('--')) {
    const eq = a.indexOf('=');
    const k = eq > 0 ? a.slice(2, eq) : a.slice(2);
    if (eq > 0) flags[k] = a.slice(eq + 1);
    else if (i + 1 < argv.length && !argv[i + 1].startsWith('--') && ['note', 'split', 'days', 'keep', 'key', 'a', 'since', 'ab'].includes(k)) flags[k] = argv[++i];
    else flags[k] = true;
  } else pos.push(a);
}
const DRY = !!flags.dry;
const FORCE = !!flags.force;

function die(msg) { console.error('ERROR: ' + msg); process.exit(1); }

// ------------------------------------------------------------------ auth (service account -> OAuth token)

function keyFile() {
  if (process.env.GOOGLE_APPLICATION_CREDENTIALS && fs.existsSync(process.env.GOOGLE_APPLICATION_CREDENTIALS)) return process.env.GOOGLE_APPLICATION_CREDENTIALS;
  if (fs.existsSync(SECRETS))
    for (const f of fs.readdirSync(SECRETS).filter(f => f.endsWith('.json')).sort()) {
      const p = path.join(SECRETS, f);
      try { if (JSON.parse(fs.readFileSync(p, 'utf8')).private_key) return p; } catch { }
    }
  die('no service account key. Firebase console > Project settings > Service accounts > Generate new private key, then put the .json file in ' + SECRETS);
}

let cachedAuth = null;
async function auth() {
  if (cachedAuth) return cachedAuth;
  const file = keyFile();
  const sa = JSON.parse(fs.readFileSync(file, 'utf8'));
  const now = Math.floor(Date.now() / 1000);
  const b64 = o => Buffer.from(JSON.stringify(o)).toString('base64url');
  const unsigned = b64({ alg: 'RS256', typ: 'JWT' }) + '.' + b64({ iss: sa.client_email, scope: SCOPES, aud: 'https://oauth2.googleapis.com/token', iat: now, exp: now + 3600 });
  const sig = crypto.createSign('RSA-SHA256').update(unsigned).sign(sa.private_key).toString('base64url');
  const res = await fetch('https://oauth2.googleapis.com/token', {
    method: 'POST',
    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({ grant_type: 'urn:ietf:params:oauth:grant-type:jwt-bearer', assertion: unsigned + '.' + sig }),
  });
  const j = await res.json();
  if (!res.ok) die('Google sign-in failed: ' + JSON.stringify(j));
  if (sa.project_id !== EXPECTED_PROJECT) console.warn(`WARNING: key is for project ${sa.project_id}, expected ${EXPECTED_PROJECT}`);
  cachedAuth = { token: j.access_token, project: sa.project_id, email: sa.client_email, file };
  return cachedAuth;
}

async function api(method, url, body, extraHeaders = {}) {
  const { token } = await auth();
  const res = await fetch(url, {
    method,
    headers: { Authorization: 'Bearer ' + token, 'Accept-Encoding': 'gzip', ...(body ? { 'Content-Type': 'application/json; UTF-8' } : {}), ...extraHeaders },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { }
  return { ok: res.ok, status: res.status, etag: res.headers.get('etag'), json, text };
}

const rcUrl = async (suffix = '') => `https://firebaseremoteconfig.googleapis.com/v1/projects/${(await auth()).project}/remoteConfig${suffix}`;

function explain(r, what) {
  const msg = r.json?.error?.message || r.text;
  let hint = '';
  if (r.status === 401 || r.status === 403) {
    if (/SERVICE_DISABLED|has not been used|is disabled/i.test(msg)) hint = '\n  -> the API is switched off for the project: open the link in the message above and press ENABLE, wait a minute, retry.';
    else if (what.startsWith('GA4')) hint = '\n  -> add the service account e-mail (node RemoteConfig/rc.mjs auth) to GA4: Admin > Property access management > + > Viewer (Editor for ga4-setup).';
    else hint = '\n  -> the key needs the Firebase Remote Config Admin role (Google Cloud console > IAM > the service account).';
  }
  die(`${what}: HTTP ${r.status} ${msg}${hint}`);
}

// ------------------------------------------------------------------ template helpers

async function getTemplate() {
  const r = await api('GET', await rcUrl());
  if (!r.ok) explain(r, 'read Remote Config');
  const t = r.json || {};
  t.conditions ??= [];
  t.parameters ??= {};
  t.parameterGroups ??= {};
  return { t, etag: r.etag };
}

function allParams(t) {
  const out = {};
  for (const [k, p] of Object.entries(t.parameters || {})) out[k] = p;
  for (const g of Object.values(t.parameterGroups || {})) for (const [k, p] of Object.entries(g.parameters || {})) out[k] = p;
  return out;
}

function prefixOf(key) { const i = key.indexOf('_'); return i > 0 ? key.slice(0, i) : ''; }

function removeParam(t, key) {
  delete t.parameters[key];
  for (const [gn, g] of Object.entries(t.parameterGroups)) {
    if (g.parameters) delete g.parameters[key];
    if (GROUPS[prefixOf(key)] === gn && g.parameters && Object.keys(g.parameters).length === 0) delete t.parameterGroups[gn];
  }
}

function putParam(t, key, p) {
  removeParam(t, key);
  const gn = GROUPS[prefixOf(key)];
  if (!gn) { t.parameters[key] = p; return; }
  t.parameterGroups[gn] ??= { description: 'Bloop - written by RemoteConfig/rc.mjs', parameters: {} };
  t.parameterGroups[gn].parameters ??= {};
  t.parameterGroups[gn].parameters[key] = p;
}

function valueType(key) {
  const c = CATALOG.keys[key];
  if (!c) return prefixOf(key) === 'ab' || key === 'rc_rev' ? 'STRING' : undefined;
  return c.type === 'bool' ? 'BOOLEAN' : c.type === 'string' ? 'STRING' : 'NUMBER';
}

// Check a value against the catalog; returns the string to store.
function checkValue(key, raw) {
  const c = CATALOG.keys[key];
  if (!c) {
    if (!FORCE) die(`${key} is not in RemoteConfig/catalog.json (see "keys"). Only diff_/auto_ fields that exist in the game work; add --force if you are sure.`);
    if (!['diff', 'auto', 'fork'].includes(prefixOf(key))) die(`${key}: the game only reads unknown keys under diff_ / auto_ / fork_`);
    return String(raw);
  }
  if (c.type === 'bool') {
    const v = String(raw).toLowerCase();
    if (['true', '1', 'on', 'yes'].includes(v)) return 'true';
    if (['false', '0', 'off', 'no'].includes(v)) return 'false';
    die(`${key} is on/off: use true or false`);
  }
  const n = Number(raw);
  if (!Number.isFinite(n)) die(`${key} needs a number, got "${raw}"`);
  if (c.type === 'int' && !Number.isInteger(n)) die(`${key} needs a whole number, got ${raw}`);
  if ((n < c.min || n > c.max) && !FORCE) die(`${key} = ${n} is outside its safe range ${c.min}..${c.max} (built-in ${c.builtIn}). --force to go past it.`);
  return String(n);
}

const shown = v => v === undefined ? '(built-in)' : v.useInAppDefault ? '(built-in)' : v.value;
function builtIn(key) { const c = CATALOG.keys[key]; return c ? String(c.builtIn) : '?'; }

function describeParam(key, p, conds) {
  const lines = [];
  const d = p.defaultValue;
  lines.push(`  ${key.padEnd(38)} everyone: ${d && !d.useInAppDefault ? d.value : 'built-in ' + builtIn(key)}`);
  for (const [cn, v] of Object.entries(p.conditionalValues || {})) {
    const ab = cn.match(/^ab_(.+)_([A-Z])$/);
    lines.push(`  ${''.padEnd(38)} ${ab ? `test ${ab[1]} group ${ab[2]}` : 'when ' + cn}: ${v.useInAppDefault ? 'built-in ' + builtIn(key) : v.value}`);
  }
  return lines.join('\n');
}

// Flat view for before/after comparison: key -> "everyone=..; cond=.."
function flat(t) {
  const out = {};
  for (const [k, p] of Object.entries(allParams(t))) {
    const parts = [`everyone=${shown(p.defaultValue)}`];
    for (const [cn, v] of Object.entries(p.conditionalValues || {})) parts.push(`${cn}=${shown(v)}`);
    out[k] = parts.join('  ');
  }
  for (const c of t.conditions) out['(condition) ' + c.name] = c.expression;
  return out;
}

function printDiff(before, after) {
  const a = flat(before), b = flat(after);
  const keys = [...new Set([...Object.keys(a), ...Object.keys(b)])].filter(k => k !== 'rc_rev').sort();
  let n = 0;
  for (const k of keys) {
    if (a[k] === b[k]) continue;
    n++;
    if (a[k] === undefined) console.log(`  + ${k}: ${b[k]}`);
    else if (b[k] === undefined) console.log(`  - ${k}: ${a[k]}   ${k.startsWith('(condition)') || k.startsWith('ab_') ? '(removed)' : '(back to built-in)'}`);
    else console.log(`  ~ ${k}: ${a[k]}\n      -> ${b[k]}`);
  }
  if (n === 0) console.log('  (no change)');
  return n;
}

function stamp() {
  const d = new Date();
  const p = x => String(x).padStart(2, '0');
  return `${d.getFullYear()}${p(d.getMonth() + 1)}${p(d.getDate())}-${p(d.getHours())}${p(d.getMinutes())}`;
}

async function publish(before, after, etag, note) {
  console.log('\nChange:');
  const n = printDiff(before, after);
  if (n === 0) { console.log('Nothing to publish.'); return; }
  putParam(after, 'rc_rev', { defaultValue: { value: stamp() }, valueType: 'STRING', description: 'Publish stamp (rc.mjs); the game logs it as rev' });
  const body = { conditions: after.conditions, parameters: after.parameters, parameterGroups: after.parameterGroups, version: { description: (note || 'rc.mjs').slice(0, 250) } };
  if (body.conditions.length === 0) delete body.conditions;
  if (Object.keys(body.parameterGroups).length === 0) delete body.parameterGroups;
  const v = await api('PUT', (await rcUrl()) + '?validate_only=true', body, { 'If-Match': etag || '*' });
  if (!v.ok) explain(v, 'Firebase rejected the change');
  if (DRY) { console.log('\nDRY RUN: Firebase says it is valid. Nothing published (run again without --dry).'); return; }
  const r = await api('PUT', await rcUrl(), body, { 'If-Match': etag || '*' });
  if (r.status === 409) die('someone changed Remote Config at the same moment - run the command again');
  if (!r.ok) explain(r, 'publish');
  fs.mkdirSync(HISTORY, { recursive: true });
  const ver = r.json?.version?.versionNumber ?? '?';
  const file = path.join(HISTORY, `${stamp()}_v${ver}.json`);
  fs.writeFileSync(file, JSON.stringify({ note, before, after: r.json }, null, 2));
  console.log(`\nPUBLISHED as version ${ver}. Players get it on their next app launch (cold start).`);
  console.log(Number(ver) > 1 ? `Undo: node RemoteConfig/rc.mjs rollback ${Number(ver) - 1}` : 'Undo: node RemoteConfig/rc.mjs reset <the keys above>');
  console.log(`Before/after copy: ${path.relative(path.dirname(HERE), file).split(path.sep).join('/')}`);
}

const clone = o => JSON.parse(JSON.stringify(o));

// ------------------------------------------------------------------ commands

async function cmdAuth() {
  const a = await auth();
  console.log(`key:      ${a.file}\nproject:  ${a.project}\naccount:  ${a.email}`);
  const r = await api('GET', await rcUrl());
  console.log(`Remote Config: ${r.ok ? 'OK (version ' + (r.json?.version?.versionNumber ?? 'none yet') + ')' : 'HTTP ' + r.status + ' ' + (r.json?.error?.message || '')}`);
  const g = await api('POST', `https://analyticsdata.googleapis.com/v1beta/properties/${GA4_PROPERTY}:runReport`,
    { dateRanges: [{ startDate: '7daysAgo', endDate: 'today' }], metrics: [{ name: 'activeUsers' }] });
  console.log(`GA4 reports:   ${g.ok ? 'OK (' + (g.json?.rows?.[0]?.metricValues?.[0]?.value ?? 0) + ' active users, 7 days)' : 'HTTP ' + g.status + ' ' + (g.json?.error?.message || '').split('\n')[0]}`);
  if (!g.ok) console.log(`  -> for A/B reports: GA4 Admin > Property access management > add ${a.email} as Viewer; Google Cloud: enable "Google Analytics Data API".`);
}

function cmdKeys() {
  const word = (pos[1] || '').toLowerCase();
  let last = '';
  for (const [k, c] of Object.entries(CATALOG.keys)) {
    if (word && !k.toLowerCase().includes(word) && !c.what.toLowerCase().includes(word)) continue;
    const g = prefixOf(k);
    if (g !== last) { console.log(`\n${g}_  ${CATALOG.groups[g] || ''}`); last = g; }
    const range = c.type === 'bool' ? 'true/false' : `${c.min}..${c.max}`;
    console.log(`  ${k.padEnd(38)} ${String(c.builtIn).padEnd(6)} ${range.padEnd(10)} ${c.what}`);
  }
}

async function cmdStatus() {
  const { t } = await getTemplate();
  const ps = allParams(t);
  console.log(`Live Remote Config: version ${t.version?.versionNumber ?? '(nothing published yet)'}${t.version?.updateTime ? ', ' + t.version.updateTime : ''}${t.version?.description ? ' - ' + t.version.description : ''}`);
  const tuned = Object.keys(ps).filter(k => !k.startsWith('ab_') && k !== 'rc_rev').sort();
  console.log(`\nChanged from the built-in game (${tuned.length}):`);
  if (tuned.length === 0) console.log('  nothing - every player gets the game exactly as built');
  for (const k of tuned) console.log(describeParam(k, ps[k], t.conditions));
  const tests = Object.keys(ps).filter(k => k.startsWith('ab_'));
  console.log(`\nA/B tests running (${tests.length}):`);
  if (tests.length === 0) console.log('  none');
  for (const k of tests) console.log(`  ${k.slice(3)}: ${ps[k].description || ''}`);
}

async function cmdSet() {
  const pairs = pos.slice(1);
  if (pairs.length === 0 || pairs.length % 2) die('usage: set <key> <value> [<key> <value> ...] [--note "why"] [--dry]');
  const { t, etag } = await getTemplate();
  const after = clone(t);
  const ps = allParams(after);
  for (let i = 0; i < pairs.length; i += 2) {
    const key = pairs[i];
    const val = checkValue(key, pairs[i + 1]);
    const p = ps[key] ? clone(ps[key]) : { description: (CATALOG.keys[key]?.what || '').slice(0, 250) };
    if (CATALOG.keys[key] && val === String(CATALOG.keys[key].builtIn) && !Object.keys(p.conditionalValues || {}).length) { removeParam(after, key); continue; }
    p.defaultValue = { value: val };
    const vt = valueType(key); if (vt) p.valueType = vt;
    putParam(after, key, p);
  }
  await publish(t, after, etag, flags.note || 'set ' + pairs.join(' '));
}

async function cmdReset() {
  const keys = pos.slice(1);
  if (!keys.length) die('usage: reset <key> [<key> ...]   (back to the built-in value for everyone not in a test)');
  const { t, etag } = await getTemplate();
  const after = clone(t);
  const ps = allParams(after);
  for (const key of keys) {
    const p = ps[key];
    if (!p) { console.log(`${key}: already built-in`); continue; }
    if (Object.keys(p.conditionalValues || {}).length) {
      const q = clone(p); q.defaultValue = { useInAppDefault: true }; putParam(after, key, q);
      console.log(`${key}: in an A/B test - only the everyone value goes back to built-in`);
    } else removeParam(after, key);
  }
  await publish(t, after, etag, flags.note || 'reset ' + keys.join(' '));
}

function testParts(name) {
  if (!/^[a-z][a-z0-9]{0,11}$/.test(name)) die('test name: lowercase letters/digits, starts with a letter, at most 12 characters (e.g. lvl1, forks, stuck)');
  return { seed: `ab_${name}`, condB: `ab_${name}_B`, condA: `ab_${name}_A`, label: `ab_${name}` };
}

async function cmdAbStart() {
  const name = pos[2];
  if (!name) die('usage: ab start <name> <key>=<value> [...] [--a key=value ...] [--split 50] [--new-users] [--note "..."] [--dry]');
  if (name === 'start') die('"start" is the start-level A/B/C built into the app (new installs: A = Start first, B = Crimson first, C = Overgrown Ruins first): no template test needed.\n' +
    'Change the shares of new players with: set start_bShare <0-100> (A gets the rest; C is no longer rolled since 2026-12-08). Read it with: ab report start --since <release date>.');
  const { seed, condB, condA, label } = testParts(name);
  const bVals = pos.slice(3).map(s => s.split('='));
  if (!bVals.length || bVals.some(x => x.length !== 2)) die('give the B values as key=value');
  const aVals = (flags.a ? String(flags.a).split(',') : []).map(s => s.split('='));
  const split = flags.split !== undefined ? Number(flags.split) : 50;
  if (!(split > 0 && split < 100)) die('--split is the % of players in group B (1-99)');

  const { t, etag } = await getTemplate();
  const after = clone(t);
  const ps = allParams(after);
  if (ps[label]) die(`a test called ${name} is already running (ab end ${name} --keep A|B first)`);
  const running = Object.keys(ps).filter(k => k.startsWith('ab_'));
  for (const [k] of [...bVals, ...aVals])
    for (const [cn] of Object.entries(ps[k]?.conditionalValues || {}))
      if (cn.startsWith('ab_')) die(`${k} is already in test ${cn.slice(3, -2)} - end that one first`);
  if (running.length) console.warn(`NOTE: ${running.length} other test(s) running (${running.map(k => k.slice(3)).join(', ')}). Players can be in both; the "ab" label holds 36 characters.`);

  let scope = '';
  if (flags['new-users']) {
    const iso = new Date().toISOString().slice(0, 19);
    scope = `app.firstOpenTimestamp >= ('${iso}') && `;
  }
  after.conditions = [
    { name: condB, expression: `${scope}percent('${seed}') <= ${split}`, tagColor: 'ORANGE' },
    { name: condA, expression: `${scope}percent('${seed}') > ${split}`, tagColor: 'TEAL' },
    ...after.conditions,
  ];
  const keysDesc = [];
  for (const [vals, cond] of [[bVals, condB], [aVals, condA]])
    for (const [k, raw] of vals) {
      const val = checkValue(k, raw);
      const p = ps[k] ? clone(ps[k]) : { defaultValue: { useInAppDefault: true }, description: (CATALOG.keys[k]?.what || '').slice(0, 250) };
      p.conditionalValues ??= {};
      p.conditionalValues[cond] = { value: val };
      const vt = valueType(k); if (vt) p.valueType = vt;
      putParam(after, k, p);
      keysDesc.push(`${cond.slice(-1)}:${k}=${val}`);
    }
  const today = new Date().toISOString().slice(0, 10);
  putParam(after, label, {
    defaultValue: { useInAppDefault: true },
    conditionalValues: { [condB]: { value: 'B' }, [condA]: { value: 'A' } },
    valueType: 'STRING',
    description: `started ${today}; B ${split}%${flags['new-users'] ? '; new users only' : ''}; ${keysDesc.join(' ')}`.slice(0, 256),
  });
  await publish(t, after, etag, flags.note || `A/B ${name} start: ${keysDesc.join(' ')}`);
  if (!DRY) console.log(`\nReport (give it 2-3 days, GA4 is ~1 day behind): node RemoteConfig/rc.mjs ab report ${name}`);
}

async function cmdAbEnd() {
  const name = pos[2];
  const keep = String(flags.keep || '').toUpperCase();
  if (!name || !['A', 'B'].includes(keep)) die('usage: ab end <name> --keep A|B   (A = back to how it was, B = give everyone the B values)');
  const { condB, condA, label } = testParts(name);
  const { t, etag } = await getTemplate();
  const after = clone(t);
  const ps = allParams(after);
  if (!ps[label]) die(`no test called ${name} (see: ab list)`);
  for (const [k, p0] of Object.entries(ps)) {
    if (k === label || !p0.conditionalValues) continue;
    const kept = p0.conditionalValues[keep === 'B' ? condB : condA];
    if (!p0.conditionalValues[condA] && !p0.conditionalValues[condB]) continue;
    const p = clone(p0);
    delete p.conditionalValues[condA];
    delete p.conditionalValues[condB];
    if (kept) p.defaultValue = kept;
    const noCond = Object.keys(p.conditionalValues).length === 0;
    if (noCond) delete p.conditionalValues;
    const isBuiltIn = !p.defaultValue || p.defaultValue.useInAppDefault || (CATALOG.keys[k] && p.defaultValue.value === String(CATALOG.keys[k].builtIn));
    if (noCond && isBuiltIn) removeParam(after, k); else putParam(after, k, p);
  }
  removeParam(after, label);
  after.conditions = after.conditions.filter(c => c.name !== condA && c.name !== condB);
  await publish(t, after, etag, flags.note || `A/B ${name} end, kept ${keep}`);
}

async function cmdAbList() {
  const { t } = await getTemplate();
  const ps = allParams(t);
  const tests = Object.keys(ps).filter(k => k.startsWith('ab_'));
  if (!tests.length) { console.log('No A/B tests running.'); return; }
  for (const k of tests) {
    console.log(`${k.slice(3)}: ${ps[k].description || ''}`);
    for (const c of t.conditions.filter(c => c.name.startsWith(k + '_'))) console.log(`   ${c.name}: ${c.expression}`);
  }
}

// --- A/B report from GA4 (user property "ab", registered as a user-scoped custom dimension) ---

async function ga4(body) {
  const r = await api('POST', `https://analyticsdata.googleapis.com/v1beta/properties/${GA4_PROPERTY}:runReport`, body);
  if (!r.ok) {
    if (/customUser:ab/.test(r.json?.error?.message || '')) die('GA4 does not know the "ab" user property yet. Run: node RemoteConfig/rc.mjs ga4-setup (or GA4 Admin > Custom definitions > Create: scope User, user property "ab").');
    explain(r, 'GA4 report');
  }
  return r.json?.rows || [];
}

function z2(p1, n1, p2, n2) {
  if (n1 < 1 || n2 < 1) return 0;
  const p = (p1 * n1 + p2 * n2) / (n1 + n2);
  const se = Math.sqrt(p * (1 - p) * (1 / n1 + 1 / n2));
  return se > 0 ? (p2 - p1) / se : 0;
}

async function cmdAbReport() {
  const name = pos[2];
  if (!name) die('usage: ab report <name> [--since YYYY-MM-DD]');
  testParts(name);
  let since = flags.since;
  if (!since) {
    try {
      const { t } = await getTemplate();
      since = allParams(t)[`ab_${name}`]?.description?.match(/started (\d{4}-\d\d-\d\d)/)?.[1];
    } catch { }
  }
  if (!since && name === 'start') console.warn('NOTE: the start-level A/B is built into the app: give --since <date the build with it went live> for a clean count.');
  since ??= '28daysAgo';
  const dateRanges = [{ startDate: since, endDate: 'today' }];
  const group = v => (v.split(',').map(s => s.split('=')).find(([n]) => n === name) || [])[1];

  // 2026-12-08: testers + debug builds (your own Xcode-installed phone) left out, like `players` (--testers keeps them)
  const users = await ga4({ dateRanges, dimensions: [{ name: 'customUser:ab' }],
    metrics: [{ name: 'totalUsers' }, { name: 'newUsers' }, { name: 'sessions' }, { name: 'userEngagementDuration' }],
    dimensionFilter: realOnly(null) });
  // "new players" = started the tutorial while in the test (first_open itself comes before the game sets "ab")
  const events = ['tutorial_begin', 'retention_d1', 'retention_d3', 'retention_d7', 'run_start', 'level_first_clear', 'quit_after_death', 'tutorial_complete', 'run_end'];
  const ev = await ga4({ dateRanges, dimensions: [{ name: 'customUser:ab' }, { name: 'eventName' }],
    metrics: [{ name: 'totalUsers' }, { name: 'eventCount' }],
    dimensionFilter: realOnly({ filter: { fieldName: 'eventName', inListFilter: { values: events } } }) });

  const G = {};
  const g = k => (G[k] ??= { users: 0, newUsers: 0, sessions: 0, engage: 0, ev: {} });
  for (const r of users) {
    const k = group(r.dimensionValues[0].value); if (!k) continue;
    const m = r.metricValues.map(x => Number(x.value));
    g(k).users += m[0]; g(k).newUsers += m[1]; g(k).sessions += m[2]; g(k).engage += m[3];
  }
  for (const r of ev) {
    const k = group(r.dimensionValues[0].value); if (!k) continue;
    const e = r.dimensionValues[1].value;
    const x = (g(k).ev[e] ??= { users: 0, count: 0 });
    x.users += Number(r.metricValues[0].value); x.count += Number(r.metricValues[1].value);
  }
  const names = Object.keys(G).sort();
  console.log(`A/B test ${name} since ${since} (GA4 property ${GA4_PROPERTY}; today's data is incomplete)\n`);
  if (!names.length) { console.log('No players with this test yet (GA4 lags ~24 h; the "ab" dimension only counts data after it was registered).'); return; }
  const row = (label, f) => console.log(label.padEnd(30) + names.map(n => String(f(G[n])).padStart(12)).join(''));
  const pct = (a, b) => b > 0 ? (100 * a / b).toFixed(1) + '%' : '-';
  const per = (a, b) => b > 0 ? (a / b).toFixed(2) : '-';
  const E = (x, e, f = 'users') => x.ev[e]?.[f] || 0;
  for (const n of names) G[n].fresh = E(G[n], 'tutorial_begin') || G[n].newUsers;
  row('group', x => names.find(n => G[n] === x));
  row('players', x => x.users);
  row('new players (tutorial)', x => x.fresh);
  row('came back day 1 (of new)', x => pct(E(x, 'retention_d1'), x.fresh));
  row('came back day 3 (of new)', x => pct(E(x, 'retention_d3'), x.fresh));
  row('came back day 7 (of new)', x => pct(E(x, 'retention_d7'), x.fresh));
  row('minutes played / player', x => per(x.engage / 60, x.users));
  row('sessions / player', x => per(x.sessions, x.users));
  row('runs / player', x => per(E(x, 'run_start', 'count'), x.users));
  row('new levels cleared / player', x => per(E(x, 'level_first_clear', 'count'), x.users));
  row('tutorial finished', x => pct(E(x, 'tutorial_complete'), x.fresh));
  row('rage quits / 100 runs', x => per(100 * E(x, 'quit_after_death', 'count'), E(x, 'run_end', 'count')));
  console.log('\n(Day N = came back on exactly that day. Approximate: a player whose first launch was offline joins a group one session late.)');
  // every other group against A (the start test has three: B = Crimson first, C = Overgrown Ruins first)
  for (const other of names.filter(n => n !== 'A' && G.A)) {
    const n1 = G.A.fresh, n2 = G[other].fresh;
    const p1 = n1 ? E(G.A, 'retention_d1') / n1 : 0, p2 = n2 ? E(G[other], 'retention_d1') / n2 : 0;
    const z = z2(p1, n1, p2, n2);
    console.log(`\nDay-1 return, ${other} vs A: ${((p2 - p1) * 100).toFixed(1)} points, z = ${z.toFixed(2)} ` +
      (Math.min(n1, n2) < 200 ? '(too few new players to call it: wait for ~200+ per group)'
        : Math.abs(z) >= 1.96 ? `-> ${z > 0 ? other : 'A'} is better (95% sure)` : '-> no clear winner yet'));
  }
  // where each group's players got to and stopped, level by level (with the world each group played there)
  await levelFunnel(dateRanges, name, grp => G[grp]?.fresh || 0);
}

// GA4 custom dimensions the reports read: "ab" (user property: the A/B groups), "level" + "world" (level / run event
// parameters: the level position and the world played there, for the level funnel / `levels`). Safe to rerun.
const GA4_DIMS = [
  { parameterName: 'ab', displayName: 'AB test group', scope: 'USER', description: 'Remote Config / app A/B groups (RemoteTuning), e.g. lvl1=B,start=A' },
  { parameterName: 'level', displayName: 'Level', scope: 'EVENT', description: 'Level position (1 = the first level) on level and run events' },
  { parameterName: 'world', displayName: 'World', scope: 'EVENT', description: 'The world played at that level (Start, Crimson, ...); start-level A/B group B plays Crimson as level 1' },
  // `players` report (2026-12-05)
  { parameterName: 'highest_level', displayName: 'Highest level', scope: 'USER', description: 'The level the player is on (furthest reached)' },
  { parameterName: 'playtime_bucket', displayName: 'Playtime bucket', scope: 'USER', description: 'Total play time so far (0-5m ... 50h+)' },
  { parameterName: 'tester', displayName: 'Tester', scope: 'USER', description: 'yes = used debug unlocks on this install (left out of reports)' },
  { parameterName: 'build', displayName: 'Build', scope: 'USER', description: 'debug / release (debug builds are left out of reports)' },
  { parameterName: 'minutes_bucket', displayName: 'Minutes bucket', scope: 'EVENT', description: 'level_first_clear: total play time when the level was first cleared (0-2m ... 20h+)' },
  { parameterName: 'minutes', displayName: 'Playtime milestone', scope: 'EVENT', description: 'playtime_milestone: total play time passed this many minutes' },
  // level 1 / 2 progress + difficulty (2026-12-05)
  { parameterName: 'difficulty', displayName: 'Difficulty', scope: 'EVENT', description: 'Difficulty mode picked (Auto / Easy / Medium / Hard / Ultra) on level and run events' },
  { parameterName: 'pct_bucket', displayName: 'Level percent bucket', scope: 'EVENT', description: 'level_end on a death: how far through the level, in 10% steps (0-9 ... 90-99)' },
];
// GA4 custom metrics (numbers GA4 sums) for the `players` report.
const GA4_METRICS = [
  { parameterName: 'minutes_played', displayName: 'Minutes played', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'Total play time (minutes) when the event was sent' },
  { parameterName: 'days_since_install', displayName: 'Days since install', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'Days since install when the event was sent' },
  { parameterName: 'attempts', displayName: 'Attempts', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'level_first_clear: tries it took' },
  // level 1 / 2 progress + difficulty (2026-12-05)
  { parameterName: 'pct', displayName: 'Progress step percent', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'level_progress: the % step reached for the first time (10/25/50/75/90)' },
  { parameterName: 'level_pct', displayName: 'Level percent', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'How far through the level the run got (death screen %), -1 = last world' },
  { parameterName: 'best_pct', displayName: 'Best level percent', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'level_end on a death: furthest % ever reached in that level' },
  { parameterName: 'best_pct_before', displayName: 'Best percent before clear', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'level_first_clear: furthest % reached before the clearing run' },
  { parameterName: 'attempt', displayName: 'Attempt', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'level_start / level_end / level_progress: which try at the level this is' },
  { parameterName: 'level_minutes', displayName: 'Level minutes', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'Minutes spent inside that level, all attempts summed' },
  { parameterName: 'difficulty_level', displayName: 'Difficulty level', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'Difficulty actually applied (0-10, Auto moves it)' },
  { parameterName: 'deaths_on_level', displayName: 'Deaths on level', scope: 'EVENT', measurementUnit: 'STANDARD', description: 'Deaths on that level so far' },
];

async function cmdGa4Setup() {
  const a = await auth();
  let failed = 0;
  const reg = async (kind, d) => {
    const r = await api('POST', `https://analyticsadmin.googleapis.com/v1beta/properties/${GA4_PROPERTY}/${kind === 'metric' ? 'customMetrics' : 'customDimensions'}`, d);
    if (r.ok) console.log(`GA4: ${d.scope.toLowerCase()} ${kind} "${d.parameterName}" registered. Reports count data from now on.`);
    else if (/already exists|ALREADY_EXISTS/i.test(r.text)) console.log(`GA4: "${d.parameterName}" is already registered.`);
    else {
      failed++;
      console.log(`GA4 could not register ${kind} "${d.parameterName}" (HTTP ${r.status}: ${(r.json?.error?.message || '').split('\n')[0]}).`);
    }
  };
  for (const d of GA4_DIMS) await reg('dimension', d);
  for (const m of GA4_METRICS) await reg('metric', m);
  if (failed) console.log(`Do it by hand once (1 minute each): Firebase console > Analytics > Custom definitions > Create custom dimension / metric:\n` +
    GA4_DIMS.map(d => `  dimension "${d.displayName}", scope ${d.scope === 'USER' ? 'User, user property' : 'Event, event parameter'} "${d.parameterName}"`).join('\n') + '\n' +
    GA4_METRICS.map(m => `  metric "${m.displayName}", scope Event, event parameter "${m.parameterName}", unit Standard`).join('\n') +
    `\nOr give ${a.email} the Editor role in GA4 and rerun.`);
}

// GA4 report that returns null (with a hint) instead of stopping, for the optional parts of a report.
async function ga4Soft(body, what) {
  const r = await api('POST', `https://analyticsdata.googleapis.com/v1beta/properties/${GA4_PROPERTY}:runReport`, body);
  if (r.ok) return r.json?.rows || [];
  const msg = (r.json?.error?.message || r.text || '').split('\n')[0];
  console.log(`\n(${what}: not available - ${/customEvent:|customUser:/.test(msg) ? 'GA4 does not know a dimension / metric this report reads yet: run ga4-setup (GA4 counts it from the day it is registered)' : msg})`);
  return null;
}

// Level funnel: per level position (and the world played there), how many players got there, cleared it for the first
// time, and quit right after dying on it. `split` = an A/B test name (one block per group) or null (everyone).
async function levelFunnel(dateRanges, split, freshOf) {
  const dims = [{ name: 'eventName' }, { name: 'customEvent:level' }, { name: 'customEvent:world' }];
  if (split) dims.unshift({ name: 'customUser:ab' });
  const rows = await ga4Soft({ dateRanges, dimensions: dims, metrics: [{ name: 'totalUsers' }, { name: 'eventCount' }], limit: 10000,
    dimensionFilter: realOnly({ filter: { fieldName: 'eventName', inListFilter: { values: ['level_start', 'level_first_clear', 'quit_after_death'] } } }) },
    'level funnel');
  if (!rows) return;
  const B = {};   // group -> "level|world" -> counts
  for (const r of rows) {
    const d = r.dimensionValues.map(x => x.value);
    const grp = split ? (d[0].split(',').map(s => s.split('=')).find(([n]) => n === split) || [])[1] : 'all';
    if (!grp) continue;
    const [ev, lvl, world] = split ? d.slice(1) : d;
    const L = Number(lvl);
    if (!(L >= 1)) continue;
    const key = `${String(L).padStart(3, '0')}|${world && world !== '(not set)' ? world : '?'}`;
    const x = ((B[grp] ??= {})[key] ??= { reached: 0, cleared: 0, quits: 0 });
    const users = Number(r.metricValues[0].value), count = Number(r.metricValues[1].value);
    if (ev === 'level_start') x.reached += users;
    else if (ev === 'level_first_clear') x.cleared += users;
    else if (ev === 'quit_after_death') x.quits += count;
  }
  const groups = Object.keys(B).sort();
  if (!groups.length) { console.log('\nLevel funnel: no level events with "level" / "world" yet.'); return; }
  for (const grp of groups) {
    const fresh = freshOf ? freshOf(grp) : 0;
    console.log(`\nLEVEL FUNNEL${split ? ` - group ${grp}` : ''}${fresh ? ` (${fresh} new players)` : ''}`);
    console.log('  level  world                  players  cleared  of those  quit after a death');
    for (const key of Object.keys(B[grp]).sort()) {
      const [lvl, world] = key.split('|'); const x = B[grp][key];
      console.log(`  ${String(Number(lvl)).padStart(5)}  ${world.slice(0, 20).padEnd(20)} ${String(x.reached).padStart(9)} ${String(x.cleared).padStart(8)} ${(x.reached ? (100 * x.cleared / x.reached).toFixed(0) + '%' : '-').padStart(9)} ${String(x.quits).padStart(19)}`);
    }
  }
  console.log('(players = played the level at least once; cleared = cleared it for the first time; same date range.)');
}

async function cmdLevels() {
  const since = flags.since || '28daysAgo';
  console.log(`Levels since ${since} (GA4 property ${GA4_PROPERTY}; ~1 day behind). Level = position, world = what was played there.`);
  await levelFunnel([{ startDate: since, endDate: 'today' }], flags.ab ? String(flags.ab) : null, null);
}

// --- players: where players are, how long it took them to get there, the average player vs the top players ---
// GA4 has no per-player rows (no names, no accounts): "top players" = the top 10% / 1% of the spread. A per-player list
// would need the free GA4 -> BigQuery export.
const MINUTES_BUCKETS = ['0-2m', '2-5m', '5-10m', '10-15m', '15-20m', '20-30m', '30-45m', '45-60m', '1-1.5h', '1.5-2h', '2-3h', '3-5h', '5-10h', '10-20h', '20h+'];
const PLAYTIME_BUCKETS = ['0-5m', '5-15m', '15-30m', '30-60m', '1-2h', '2-5h', '5-10h', '10-20h', '20-50h', '50h+'];
const MILESTONES = [5, 15, 30, 60, 120, 300, 600, 1200, 3000, 6000];   // TelemetryConfig.PlaytimeMinutes
const fmtMin = m => m < 60 ? `${Math.round(m)}m` : Number.isInteger(m / 60) ? `${m / 60}h` : `${(m / 60).toFixed(m < 600 ? 1 : 0)}h`;

// The bucket where share p (0..1) of the counts is reached, buckets taken in `order`.
function bucketAt(counts, order, p) {
  const total = order.reduce((s, b) => s + (counts?.[b] || 0), 0);
  if (!total) return '-';
  let cum = 0;
  for (const b of order) { cum += counts[b] || 0; if (cum >= p * total - 1e-9) return b; }
  return order[order.length - 1];
}

// Leaves testers (debug unlocks used) and debug builds out unless --testers.
function realOnly(expr) {
  const and = expr ? [expr] : [];
  if (!flags.testers) and.push(
    { notExpression: { filter: { fieldName: 'customUser:tester', stringFilter: { value: 'yes' } } } },
    { notExpression: { filter: { fieldName: 'customUser:build', stringFilter: { value: 'debug' } } } });
  return and.length === 0 ? undefined : and.length === 1 ? and[0] : { andGroup: { expressions: and } };
}
const eventsIn = names => ({ filter: { fieldName: 'eventName', inListFilter: { values: names } } });
const groupOf = (abValue, split) => !split ? 'all' : (abValue.split(',').map(s => s.split('=')).find(([n]) => n === split) || [])[1] || null;

async function cmdPlayers() {
  const since = flags.since || '28daysAgo';
  const recent = Math.max(1, Number(flags.days || 7));
  const split = flags.ab ? String(flags.ab) : null;
  const range = [{ startDate: since, endDate: 'today' }];
  const abDim = split ? [{ name: 'customUser:ab' }] : [];
  console.log(`Players since ${since}${split ? `, by A/B test "${split}"` : ''}${flags.testers ? ', testers included' : ' (testers + debug builds left out)'}. GA4 is ~1 day behind.`);

  // 1. each level: players who started it / cleared it for the first time (each counted once per player)
  const prog = await ga4Soft({ dateRanges: range, dimensions: [...abDim, { name: 'eventName' }, { name: 'customEvent:level' }, { name: 'customEvent:world' }],
    metrics: [{ name: 'totalUsers' }], limit: 10000, dimensionFilter: realOnly(eventsIn(['level_start', 'level_first_clear'])) }, 'where players are');
  if (!prog) return;
  // 2. how long the first clear took: the spread (minutes_bucket) + averages
  const time = await ga4Soft({ dateRanges: range, dimensions: [...abDim, { name: 'customEvent:level' }, { name: 'customEvent:minutes_bucket' }],
    metrics: [{ name: 'eventCount' }, { name: 'customEvent:minutes_played' }, { name: 'customEvent:days_since_install' }, { name: 'customEvent:attempts' }],
    limit: 10000, dimensionFilter: realOnly(eventsIn(['level_first_clear'])) }, 'time to clear each level');
  // 3. total play time: players past each playtime milestone (once per player)
  const play = await ga4Soft({ dateRanges: range, dimensions: [...abDim, { name: 'customEvent:minutes' }], metrics: [{ name: 'totalUsers' }],
    limit: 1000, dimensionFilter: realOnly(eventsIn(['playtime_milestone'])) }, 'total play time');
  // 4. playing lately: active players by the level they are on + their total play time (user properties)
  const now = await ga4Soft({ dateRanges: [{ startDate: `${recent}daysAgo`, endDate: 'today' }],
    dimensions: [...abDim, { name: 'customUser:highest_level' }, { name: 'customUser:playtime_bucket' }], metrics: [{ name: 'activeUsers' }],
    limit: 10000, dimensionFilter: realOnly(null) }, `playing in the last ${recent} days`);

  const G = {};
  const g = k => (G[k] ??= { started: {}, cleared: {}, worlds: {}, time: {}, play: {}, now: {}, nowPlay: {} });
  const add = (o, k, v) => { o[k] = (o[k] || 0) + v; };
  const split1 = r => { const d = r.dimensionValues.map(x => x.value); return split ? [groupOf(d[0], split), d.slice(1)] : ['all', d]; };
  for (const r of prog) {
    const [grp, [ev, lvl, world]] = split1(r); const L = Number(lvl);
    if (!grp || !(L >= 1)) continue;
    const x = g(grp), u = Number(r.metricValues[0].value);
    if (ev === 'level_start') { add(x.started, L, u); if (world && world !== '(not set)') add(x.worlds[L] ??= {}, world, u); }
    else add(x.cleared, L, u);
  }
  for (const r of time || []) {
    const [grp, [lvl, bucket]] = split1(r); const L = Number(lvl);
    if (!grp || !(L >= 1)) continue;
    const m = r.metricValues.map(v => Number(v.value)), t = (g(grp).time[L] ??= { n: 0, min: 0, days: 0, tries: 0, b: {} });
    t.n += m[0]; t.min += m[1]; t.days += m[2]; t.tries += m[3]; add(t.b, bucket, m[0]);
  }
  for (const r of play || []) {
    const [grp, [mins]] = split1(r);
    if (grp && Number(mins) > 0) add(g(grp).play, Number(mins), Number(r.metricValues[0].value));
  }
  for (const r of now || []) {
    const [grp, [lvl, bucket]] = split1(r); const L = Number(lvl);
    if (!grp || !(L >= 1)) continue;
    const u = Number(r.metricValues[0].value), x = g(grp);
    add(x.now, L, u); add(x.nowPlay[L] ??= {}, bucket, u);
  }

  const groups = Object.keys(G).filter(k => Object.keys(G[k].started).length || Object.keys(G[k].cleared).length).sort();
  if (!groups.length) {
    console.log('\nNo player data yet. It starts with the live build that has the Firebase SDK (GO_LIVE_CHECKLIST section 4);\n' +
      'GA4 counts each dimension from the day ga4-setup registered it.');
    return;
  }
  const pct = (a, b) => b ? `${Math.round(100 * a / b)}%` : '-';
  for (const grp of groups) {
    const x = G[grp];
    const maxL = Math.max(1, ...Object.keys(x.started).map(Number), ...Object.keys(x.cleared).map(n => Number(n) + 1));
    const reached = {};   // players who got to level L (L 1 = everyone; L > 1 = first clears of L - 1), never rising
    for (let L = 1; L <= maxL; L++) reached[L] = L === 1 ? Math.max(x.started[1] || 0, x.cleared[1] || 0) : x.cleared[L - 1] || 0;
    for (let L = 1; L <= maxL; L++) if (L > 1) reached[L] = Math.min(reached[L], reached[L - 1]);
    const total = reached[1];
    if (!total) continue;
    const here = L => Math.max(0, reached[L] - (reached[L + 1] || 0));
    let avg = 0, cum = 0, median = 1;
    for (let L = 1; L <= maxL; L++) avg += L * here(L);
    for (let L = 1; L <= maxL; L++) { cum += here(L); if (cum >= total / 2) { median = L; break; } }
    const topLevel = p => { let best = 1; for (let L = 1; L <= maxL; L++) if (reached[L] >= p * total) best = L; return best; };
    const best = Math.max(...Object.keys(reached).filter(L => reached[L] > 0).map(Number));
    const playAt = p => { let m = 0; for (const t of MILESTONES) if ((x.play[t] || 0) >= p * total) m = t; return m ? `${fmtMin(m)}+ played` : 'under 5m played'; };
    const world = L => Object.entries(x.worlds[L] || {}).sort((a, b) => b[1] - a[1]).map(([w]) => w).join('/') || '?';

    console.log(`\n=== ${split ? `GROUP ${grp}` : 'ALL PLAYERS'}: ${total} players ===`);
    console.log(`  AVERAGE PLAYER  on level ${median} (median; average ${(avg / total).toFixed(1)}), ${playAt(0.5)} (median)`);
    console.log(`  TOP 10%         level ${topLevel(0.1)} or further, ${playAt(0.1)}`);
    console.log(`  TOP 1%          level ${topLevel(0.01)} or further, ${playAt(0.01)}`);
    console.log(`  FURTHEST        level ${best}`);
    if (Object.keys(x.play).length)
      console.log('  PLAY TIME       ' + MILESTONES.filter(t => x.play[t]).map(t => `${fmtMin(t)}+ ${pct(x.play[t], total)}`).join('  '));

    console.log(`\n  WHERE PLAYERS ARE (the furthest level each player has got to)`);
    console.log(`  level  world              reached   on it now  share ${`played last ${recent}d`.padStart(17)}  their total play (median)`);
    for (let L = 1; L <= maxL; L++) {
      if (!reached[L]) continue;
      console.log(`  ${String(L).padStart(5)}  ${world(L).slice(0, 17).padEnd(17)} ${String(reached[L]).padStart(8)} ${String(here(L)).padStart(11)} ${pct(here(L), total).padStart(6)} ${String(x.now[L] || 0).padStart(17)}  ${bucketAt(x.nowPlay[L], PLAYTIME_BUCKETS, 0.5)}`);
    }

    const tl = Object.keys(x.time).map(Number).sort((a, b) => a - b);
    if (tl.length) {
      console.log(`\n  HOW LONG IT TOOK TO CLEAR EACH LEVEL (total play time at the first clear)`);
      console.log('  level  world              cleared  fastest 10%  typical  slowest 10%  average  avg days  avg tries');
      for (const L of tl) {
        const t = x.time[L]; if (!t.n) continue;
        console.log(`  ${String(L).padStart(5)}  ${world(L).slice(0, 17).padEnd(17)} ${String(t.n).padStart(8)} ${bucketAt(t.b, MINUTES_BUCKETS, 0.1).padStart(12)} ${bucketAt(t.b, MINUTES_BUCKETS, 0.5).padStart(8)} ${bucketAt(t.b, MINUTES_BUCKETS, 0.9).padStart(12)} ${fmtMin(t.min / t.n).padStart(8)} ${(t.days / t.n).toFixed(1).padStart(9)} ${(t.tries / t.n).toFixed(1).padStart(10)}`);
      }
    }
  }
  console.log(`\n(reached = got to that level; on it now = furthest level is this one; played last ${recent}d = active players on it` +
    ` (--days N); typical = median. No names: GA4 has no per-player rows - a per-player top list needs the GA4 BigQuery export.)`);
}

async function cmdHistory() {
  const n = Number(pos[1] || 10);
  const r = await api('GET', (await rcUrl(':listVersions')) + `?pageSize=${n}`);
  if (!r.ok) explain(r, 'list versions');
  for (const v of r.json?.versions || [])
    console.log(`v${String(v.versionNumber).padEnd(5)} ${v.updateTime}  ${(v.updateUser?.email || '').padEnd(40)} ${v.description || v.updateType || ''}`);
}

async function cmdRollback() {
  const ver = pos[1];
  if (!ver || !/^\d+$/.test(ver)) die('usage: rollback <version number>   (see: history)');
  if (DRY) { console.log(`DRY RUN: would roll back to version ${ver}`); return; }
  const r = await api('POST', await rcUrl(':rollback'), { versionNumber: ver });
  if (!r.ok) explain(r, 'rollback');
  console.log(`Rolled back: version ${ver} is live again as version ${r.json?.version?.versionNumber}.`);
}

function cmdLocal() {
  const sub = pos[1];
  const read = () => fs.existsSync(LOCAL) ? JSON.parse(fs.readFileSync(LOCAL, 'utf8')) : {};
  const write = o => { fs.writeFileSync(LOCAL, JSON.stringify(o, null, 2) + '\n'); };
  if (sub === 'set') {
    const o = read();
    for (let i = 2; i + 1 < pos.length; i += 2) o[pos[i]] = pos[i].startsWith('ab_') || pos[i] === 'rc_rev' ? pos[i + 1] : checkValue(pos[i], pos[i + 1]);
    write(o); console.log('Editor test values (used on the next Play):', o);
  } else if (sub === 'reset') {
    const o = read(); for (const k of pos.slice(2)) delete o[k]; write(o); console.log('Editor test values:', o);
  } else if (sub === 'clear') {
    if (fs.existsSync(LOCAL)) fs.unlinkSync(LOCAL); console.log('Editor test values cleared (the editor plays as built).');
  } else console.log(fs.existsSync(LOCAL) ? fs.readFileSync(LOCAL, 'utf8') : 'No editor test values (RemoteConfig/local_override.json).');
}

function help() {
  console.log(`Bloop Remote Config - change the live game without an app update.

  node RemoteConfig/rc.mjs <command>

  auth                                   check the key + what it can reach
  keys [word]                            what can be changed, built-in values, safe ranges
  status                                 what is live now (changes + running A/B tests)
  set <key> <value> [<key> <value> ...]  give everyone a new value
  reset <key> [...]                      back to the built-in value
  ab start <name> <key>=<B value> [...]  A/B test: B gets these values, A keeps the current ones
        [--split 50] [--new-users] [--a key=value,key=value]
  ab list                                running tests
  ab report <name> [--since YYYY-MM-DD]  compare groups (GA4: returns, minutes, runs, levels, rage quits)
  ab end <name> --keep A|B               stop; B = give everyone the B values
  levels [--since YYYY-MM-DD] [--ab name] each level: players, first clears, quits after a death, the world played
  players [--since YYYY-MM-DD] [--ab name] [--days 7] [--testers]
                                         where players are, how long each level took, average vs top 10% / 1% players
  ga4-setup                              register the GA4 dimensions + metrics the reports read (safe to rerun)
  history [n]                            published versions
  rollback <version>                     put an older version live again
  local set|reset|show|clear ...         editor test values (RemoteConfig/local_override.json, no Firebase)

  --dry     validate with Firebase, publish nothing      --note "why"   saved with the version
  --force   allow a key outside the catalog / its range`);
}

const cmd = pos[0];
const run = {
  auth: cmdAuth, keys: cmdKeys, status: cmdStatus, set: cmdSet, reset: cmdReset, history: cmdHistory, rollback: cmdRollback,
  'ga4-setup': cmdGa4Setup, local: cmdLocal, levels: cmdLevels, players: cmdPlayers,
  ab: () => ({ start: cmdAbStart, end: cmdAbEnd, list: cmdAbList, report: cmdAbReport }[pos[1]] || (() => die('ab start | list | report | end')))(),
}[cmd];
if (!run) help();
else Promise.resolve(run()).catch(e => die(e.stack || String(e)));
