// Regenerates src/app/core/api/models.ts from docs/api/openapi.json:
//   node tools/generate-models.cjs ../../docs/api/openapi.json src/app/core/api/models.ts
const fs = require('fs');
const spec = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
const S = spec.components.schemas;
const nameOf = (full) => full.replace(/^Maakom\.[A-Za-z]+\./, '');
const ref2 = (r) => {
  const full = r.replace('#/components/schemas/', '');
  const m = full.match(/PagedResultDto`1\[\[Maakom\.[A-Za-z]+\.([A-Za-z]+),/);
  if (m) return `PagedResult<${m[1]}>`;
  if (!full.startsWith('Maakom')) return 'unknown';
  return nameOf(full);
};
function ts(s) {
  if (!s) return 'unknown';
  if (s.$ref) return ref2(s.$ref);
  if (s.allOf) return s.allOf.map(ts).join(' & ');
  if (s.oneOf) return s.oneOf.map(ts).join(' | ');
  switch (s.type) {
    case 'string': return s.format === 'binary' ? 'Blob' : 'string';
    case 'integer': case 'number': return 'number';
    case 'boolean': return 'boolean';
    case 'array': return ts(s.items) + '[]';
    case 'object': return s.additionalProperties ? `Record<string, ${ts(s.additionalProperties)}>` : 'Record<string, unknown>';
  }
  return 'unknown';
}
let out = ['/* eslint-disable */', '// GENERATED from docs/api/openapi.json (Maakom.* schemas). Enums are serialized as strings.', '',
  'export interface PagedResult<T> { totalCount: number; items: T[]; }', ''];
const names = Object.keys(S).filter(n => n.startsWith('Maakom.')).sort((a, b) => nameOf(a).localeCompare(nameOf(b)));
const enums = [];
for (const full of names) {
  const s = S[full]; const n = nameOf(full);
  if (s.enum) {
    out.push(`export const ${n}Values = [${s.enum.map(v => `'${v}'`).join(', ')}] as const;`);
    out.push(`export type ${n} = (typeof ${n}Values)[number];`, '');
    enums.push(n);
    continue;
  }
  out.push(`export interface ${n} {`);
  const req = new Set(s.required || []);
  for (const [k, v] of Object.entries(s.properties || {})) {
    const refd = v.$ref ? S[v.$ref.replace("#/components/schemas/","")] : null; const nullable = v.type !== "array" && (v.nullable || (!!refd && !refd.enum)); // collections are always initialised server-side
    const opt = nullable ? '?' : '';
    let t = ts(v);
    if (nullable) t += " | null";
    out.push(`  ${k}${opt}: ${t};`);
  }
  out.push('}', '');
}
fs.writeFileSync(process.argv[3], out.join('\n'));
console.log('enums:', enums.join(','));
