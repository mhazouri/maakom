// Lists i18n keys referenced in src/app (string literals that look like dotted keys) and reports keys missing from the dictionaries.
// Usage: node tools/i18n-keys.cjs [--missing]
const fs = require('fs');
const path = require('path');
const root = path.join(__dirname, '..', 'src', 'app');
const files = [];
(function walk(d) { for (const f of fs.readdirSync(d)) { const p = path.join(d, f); if (fs.statSync(p).isDirectory()) walk(p); else if (/\.(ts|html)$/.test(f) && !f.endsWith('.spec.ts')) files.push(p); } })(root);
const NS = ['app','nav','common','auth','welcome','errors','realtime','workspace','notifications','severity','citizen','case','lifecycle','actions','fields','validation','hospital','gop','evacuation','exceptional','embassy','documents','chat','notes','sla','escalations','transitions','audit','caseList','create','dashboard','kpi','opsDashboard','insDashboard','embDashboard','evacBoard','govDashboard','gov','reports','admin','sim','charts','map','pager','units','visibility'];
const re = /'([a-z][A-Za-z0-9]*(?:\.[A-Za-z0-9_]+)+)'/g;
const keys = new Set();
for (const f of files) { const s = fs.readFileSync(f, 'utf8'); let m; while ((m = re.exec(s))) { const k = m[1]; if (NS.includes(k.split('.')[0]) && !/\.(ts|html|json|scss|css|js)$/.test(k)) keys.add(k); } }
const flat = (o, p = '', out = {}) => { for (const [k, v] of Object.entries(o)) { const q = p ? p + '.' + k : k; typeof v === 'string' ? (out[q] = v) : flat(v, q, out); } return out; };
const sorted = [...keys].sort();
if (process.argv.includes('--missing')) {
  for (const lang of ['en', 'ar']) {
    const dict = flat(JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'src', 'i18n', lang + '.json'), 'utf8')));
    const missing = sorted.filter((k) => !(k in dict) && !sorted.some((o) => o.startsWith(k + '.')));
    console.log(`${lang}: ${missing.length} missing`); if (missing.length) console.log('  ' + missing.join('\n  '));
  }
} else console.log(sorted.join('\n'));

// Duplicate keys inside one JSON object silently override each other – report them.
if (process.argv.includes('--missing')) {
  for (const lang of ['en', 'ar']) {
    const text = fs.readFileSync(path.join(__dirname, '..', 'src', 'i18n', lang + '.json'), 'utf8');
    const stack = [];
    const dups = [];
    const tokens = /"((?:[^"\\]|\\.)*)"\s*:|[{}]/g;
    let t;
    while ((t = tokens.exec(text))) {
      if (t[0] === '{') stack.push(new Set());
      else if (t[0] === '}') stack.pop();
      else {
        const set = stack[stack.length - 1];
        if (set.has(t[1])) dups.push(t[1]);
        set.add(t[1]);
      }
    }
    console.log(`${lang}: duplicate keys: ${dups.length ? dups.join(', ') : 'none'}`);
  }
}
