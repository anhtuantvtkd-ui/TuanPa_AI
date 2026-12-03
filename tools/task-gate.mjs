import { execFileSync, spawnSync } from 'node:child_process';
import { readFileSync, realpathSync } from 'node:fs';
import { resolve } from 'node:path';
import { pathToFileURL } from 'node:url';

export function runGate(args, cwd, dispatch = sendReview) {
  const [mode, id, writer, sha, packet, reviewer] = args;
  if (!['start','review'].includes(mode) || args.length !== (mode === 'start' ? 4 : 6) ||
      !/^TASK-\d{4,}$/.test(id) || !/^[0-9a-f]{40}$/.test(sha)) {
    throw Error('Usage: start TASK writer checkpointSHA | review TASK writer checkpointSHA packet gemini|codex');
  }
  const git = (...flags) => execFileSync('git', flags, {cwd, encoding:'utf8'}).trim();
  const root = git('rev-parse','--show-toplevel');
  const activeBranch = git('branch','--show-current');
  if (!activeBranch.startsWith('task/'+id+'-')) throw Error('BRANCH_MISMATCH: '+activeBranch);
  const task = JSON.parse(readFileSync(resolve(root,'work-items',id+'.json'),'utf8').replace(/^\uFEFF/,''));
  const branch = activeBranch;
  if (!branch || task.task_id !== id || branch !== task.branch) throw Error('BRANCH_MISMATCH');
  if (!writer || writer === 'unassigned' || task.writer !== writer) throw Error('WRITER_MISMATCH');
  if (git('rev-parse','HEAD') !== sha) throw Error('CHECKPOINT_MISMATCH');
  if (mode === 'start') return;
  if (!['gemini','codex'].includes(reviewer)) throw Error('UNKNOWN_REVIEWER');
  const path = realpathSync(resolve(cwd,packet));
  const data = readFileSync(path);
  if (!data.length || data.length > 16000) throw Error('PACKET_SIZE: '+data.length+' bytes');
  new TextDecoder('utf-8',{fatal:true}).decode(data);
  const ping = 'Review only. Task '+id+', commit '+sha+'. Read the diff in '+JSON.stringify(path)+'. Return findings. Do not edit files.';
  if (Buffer.byteLength(ping)>1000 || ping.split(/\s+/).length>200) throw Error('PING_SIZE');
  dispatch(reviewer,ping,root);
}

function sendReview(reviewer,ping,cwd) {
  const gemini = reviewer === 'gemini';
  const res = spawnSync(gemini?'agy':'codex',gemini?['--mode','plan','-p',ping]:['exec','--sandbox','read-only','-'],{
    cwd, input:gemini?undefined:ping, stdio:['pipe','inherit','inherit']
  });
  if (res.error) throw res.error;
  if (res.status !== 0) throw Error('REVIEWER_FAILED');
}

if (process.argv[1] && pathToFileURL(resolve(process.argv[1])).href === import.meta.url) {
  try { runGate(process.argv.slice(2),process.cwd()); console.log('Gate passed'); }
  catch (e) { console.error(e.message); process.exitCode=1; }
}
