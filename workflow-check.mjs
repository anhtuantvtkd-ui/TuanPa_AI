import { createHash } from 'node:crypto';
import { readdir, readFile } from 'node:fs/promises';
import { resolve, basename } from 'node:path';
import { pathToFileURL } from 'node:url';
const states = ['NEEDS_INPUT','IMPLEMENTING','BLOCKED','READY_FOR_REVIEW','APPROVED','RELEASED'];
const text = v => typeof v === 'string' && v.trim().length > 0;
const sha = v => typeof v === 'string' && /^[a-f0-9]{40}$/i.test(v);
// Only the unchanged legacy records observed on main at c6cd3c7 are exempt.
// Normalize CRLF so Windows checkouts use the same fingerprints as CI.
const legacyRecords = new Map([
  ['TASK-0018.json', '9c3625ad7f1c11c68f7148630048d034d06d4ed52bf43ed6a0b4339a78a56ba4'],
  ['TASK-0019.json', '28b8d1e43e0b136c922d65f573eb3e9d7debe34c7afba094a820f8135449fa2e'],
  ['TASK-0020.json', '145b3c7f8b48238476842a01aba8fb30b0d3ee9ce1c23c996f46acf50ff431ff'],
  ['TASK-0036.json', 'da67b0404d2d962e911ad0a3bcac5378af6d3883f68a500b4ecf2737de2bf271'],
  ['TASK-0037.json', 'a06fdfa858b066b55a43b5db72c098b1650f5b0a4586e6651b074898269b525e'],
  ['TASK-0038.json', '21df9897c74bd6cb3db05fd5622809f7e0954addbe5120a0871a6da9a035f5de'],
  ['TASK-0039.json', '5b37e26841c71b79c81445b9a6cc52e0fb5566752cfd3d86b1d981a2f789738f'],
  ['TASK-0040.json', 'b348489deabd56fd8313234a7093f99141f97ba7efcdd83b98289172e6b4dc7b'],
  ['TASK-0041.json', 'd4a622ac764fbbe853aa1b45ad0caca42544014be99aa1192e3ff2d686435319'],
]);

export function validateTask(t) {
  const errors = [];
  const need = (ok,msg) => { if (!ok) errors.push(msg); };
  if (!t || typeof t !== 'object' || Array.isArray(t)) return ['task must be an object'];
  need(t.schema_version === 'TUANPA-ENG-1','schema_version');
  need(/^TASK-[0-9]{4,}$/.test(t.task_id || ''),'task_id');
  need(states.includes(t.status),'status');
  need(['low','medium','high'].includes(t.risk),'risk');
  for (const k of ['title','module','owner','writer','reviewer']) need(text(t[k]),k);
  for (const k of ['scope','out_of_scope','sources','missing_inputs','acceptance_criteria','required_checks','evidence'])
    need(Array.isArray(t[k]),k + ' must be an array');
  if (errors.length) return errors;
  if (t.status === 'NEEDS_INPUT') need(t.missing_inputs.length > 0,'record missing inputs');
  if (!['NEEDS_INPUT','BLOCKED'].includes(t.status)) {
    need(sha(t.base_commit),'base_commit must be full SHA');
    need(text(t.branch) && t.branch.startsWith('task/' + t.task_id + '-'),'task branch');
    need(t.writer !== 'unassigned','assign writer');
    for (const k of ['scope','sources','acceptance_criteria','required_checks']) need(t[k].length > 0,k + ' cannot be empty');
    need(t.missing_inputs.length === 0,'resolve missing inputs');
  }
  if (['READY_FOR_REVIEW','APPROVED','RELEASED'].includes(t.status)) {
    need(sha(t.result_commit),'result_commit must be full SHA');
    for (const check of t.required_checks) need(
      text(check) && t.evidence.some(e => e && e.check === check && e.status === 'PASS' && text(e.reference) && e.commit === t.result_commit),
      'missing current PASS evidence: ' + check);
  }
  if (['APPROVED','RELEASED'].includes(t.status)) {
    const r = t.review;
    need(r?.verdict === 'APPROVED' && r.reviewed_commit === t.result_commit && text(r.reviewer),'review current commit');
    if (t.risk === 'high') need(r?.independent === true && r.reviewer !== t.writer,'independent high-risk review');
    need(Array.isArray(r?.findings) && r.findings.every(f => f && (f.status === 'resolved' || !['critical','high'].includes(f.severity))),'resolve blocking findings');
    need(t.approval?.by === t.owner && t.approval?.commit === t.result_commit && text(t.approval?.reference),'owner approval evidence');
  }
  if (t.status === 'RELEASED') {
    const r=t.release;
    need(r?.source_commit === t.result_commit && text(r?.version),'release version and commit');
    need(Array.isArray(r?.artifacts) && r.artifacts.length > 0 && r.artifacts.every(a => text(a.path) && /^[a-f0-9]{64}$/i.test(a.sha256 || '')),'artifact SHA256');
    for (const k of ['installation_guide','rollback_guide','test_report']) need(text(r?.[k]),'release ' + k);
  }
  return errors;
}
export async function checkDirectory(root, knownLegacyRecords = legacyRecords) {
  let files;
  try { files = await readdir(resolve(root,'work-items')); }
  catch (e) { if(e.code === 'ENOENT') return {count:0,errors:[],legacy:[]}; throw e; }
  const errors=[]; const legacy=[]; let count=0;
  for (const f of files.filter(f => f.endsWith('.json')).sort()) {
    count++;
    try {
      const content=await readFile(resolve(root,'work-items',f),'utf8');
      const t=JSON.parse(content);
      if(basename(f,'.json') !== t.task_id) errors.push(f + ': filename must match task_id');
      const findings=validateTask(t);
      const expected=knownLegacyRecords.get(f);
      if (findings.length && expected === createHash('sha256').update(content.replace(/\r\n/g,'\n')).digest('hex')) {
        legacy.push(f);
      } else {
        errors.push(...findings.map(e => f + ': ' + e));
      }
    } catch(e) { errors.push(f + ': ' + e.message); }
  }
  return {count,errors,legacy};
}
if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  const result = await checkDirectory(process.cwd());
  if (result.legacy.length) console.warn('Unchanged legacy records with known findings: ' + result.legacy.join(', '));
  if(result.errors.length) { console.error(result.errors.join('\n')); process.exitCode=1; }
  else console.log('Workflow records valid: ' + result.count + (result.count ? '' : ' (no active tasks; no product acceptance implied)'));
}
