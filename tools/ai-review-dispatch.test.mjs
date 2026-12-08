import assert from 'node:assert/strict';
import test from 'node:test';
import { childEnvironment, nextReview, processIssue, withIssueLock } from './ai-review-dispatch.mjs';

const owner = { login: 'anhtuantvtkd-ui' };
const ref = 'a'.repeat(40);
const path = 'DOCS/tasks/TASK-0050-a1-bkl-design.md';
const created = '2026-12-08T00:00:00Z';
const command = { id: 14, user: owner, body: `AI-REVIEW ${ref} ${path}`, created_at: created, updated_at: created };

test('only the owner can dispatch an exact, pinned, bounded design-file request', () => {
  for (const body of [
    command.body + '\nExtra shell instructions',
    `AI-REVIEW main ${path}`,
    `AI-REVIEW ${ref} DOCS/tasks/../../private.md`
  ]) assert.equal(nextReview([{ ...command, body }]), null);
  assert.equal(nextReview([{ ...command, user: { login: 'other' } }]), null);
  assert.equal(nextReview([command]).actor, 'gemini');
  assert.equal(nextReview([command, { ...command, updated_at: '2026-12-08T00:01:00Z' }]), null);
});

test('a run does not advance while the previous reviewer is active or blocked', () => {
  const started = { user: owner, body: '<!-- tvxd-review:14:gemini:started -->\n**GEMINI · STARTED**\n\nREF `' + ref + '` · `' + path + '`', created_at: '2026-12-08T00:00:00Z' };
  assert.equal(nextReview([command, started], Date.parse(started.created_at) + 60_000), null);
  assert.equal(nextReview([command, started], Date.parse(started.created_at) + 13 * 60_000).timedOut, true);
  assert.equal(nextReview([command, { ...started, body: started.body.replace('started', 'blocked') }]), null);
});

test('only the real Actions bot identity can advance a published handoff', () => {
  const marker = { body: '<!-- tvxd-review:14:gemini:done -->\n**GEMINI · ACK / DONE**\n\nREF `' + ref + '` · `' + path + '`' };
  assert.equal(nextReview([command, { ...marker, user: { login: 'someone', type: 'Bot' } }]).actor, 'gemini');
  assert.equal(nextReview([command, { ...marker, user: { login: 'github-actions[bot]', type: 'Bot' } }]).actor, 'codex');
  assert.equal(nextReview([command, { body: marker.body.replace(ref, 'b'.repeat(40)),
    user: { login: 'github-actions[bot]', type: 'Bot' } }]).actor, 'gemini');
});

test('one signal starts all three roles once, with prior feedback and a real ACK on each', async () => {
  const comments = [command];
  const called = [];
  const privateResults = [];
  const api = {
    get: async endpoint => {
      if (endpoint.endsWith('/issues/38')) return { state: 'open' };
      if (endpoint.includes('/comments?')) return comments;
      if (endpoint.endsWith('/issues/comments/14')) return command;
      assert.ok(endpoint.endsWith('/contents/' + path + '?ref=' + ref));
      return { encoding: 'base64', size: 6, content: Buffer.from('design').toString('base64') };
    },
    post: async (_endpoint, { body }) => comments.push({ user: owner, body }),
    review: async (job, data, previous) => {
      assert.equal(data, 'design');
      assert.equal(job.prior.length, called.length);
      assert.deepEqual(previous, called.map(actor => ({ actor, text: 'Result from ' + actor })));
      called.push(job.actor);
      return 'Result from ' + job.actor;
    },
    save: async (_issue, job, result) => privateResults.push([job.actor, result]),
    load: async (_issue, _job, actor) => privateResults.find(([reviewer]) => reviewer === actor)[1]
  };
  for (let run = 0; run < 3; run++) assert.equal(await processIssue(38, api), 'done');
  assert.equal(await processIssue(38, api), null);
  assert.deepEqual(called, ['gemini', 'codex', 'claude']);
  assert.equal(comments.filter(c => c.body.includes('ACK / DONE')).length, 3);
  assert.equal(comments.some(c => c.body.includes('Result from')), false);
  assert.equal(privateResults.length, 3);
});

test('an edit during a live review blocks publication and local save', async () => {
  const comments = [command];
  const result = await processIssue(38, {
    get: async endpoint => {
      if (endpoint.endsWith('/issues/38')) return { state: 'open' };
      if (endpoint.includes('/comments?')) return comments;
      if (endpoint.endsWith('/issues/comments/14')) {
        return { ...command, updated_at: '2026-12-08T00:01:00Z' };
      }
      return { encoding: 'base64', size: 6, content: Buffer.from('design').toString('base64') };
    },
    post: async (_endpoint, { body }) => comments.push({ user: owner, body }),
    review: async () => 'old result',
    save: async () => assert.fail('an edited command must never save a result')
  });
  assert.equal(result, 'blocked');
  assert.ok(comments.at(-1).body.includes('Lệnh đã được sửa'));
  assert.equal(comments.some(c => c.body.includes('ACK / DONE')), false);
});

test('the worker receives only the operating-system environment allowlist', () => {
  assert.deepEqual(childEnvironment({
    Path: 'C:/Windows', USERPROFILE: 'C:/Users/example',
    GITHUB_TOKEN: 'fake', OPENAI_API_KEY: 'fake', CUSTOM_SECRET: 'fake'
  }), { Path: 'C:/Windows', USERPROFILE: 'C:/Users/example' });
  assert.deepEqual(childEnvironment({ CODEX_HOME: 'D:/Example', GITHUB_TOKEN: 'fake' }, 'codex'),
    { CODEX_HOME: 'D:/Example' });
  assert.deepEqual(childEnvironment({ CODEX_HOME: 'D:/Example' }, 'gemini'), {});
});

test('a second invocation cannot claim an issue before the first releases its lock', async () => {
  const issue = 990000000 + (process.pid % 100000);
  const result = await withIssueLock(issue, () => withIssueLock(issue, () => 'unexpected'));
  assert.equal(result, 'already-running');
  assert.equal(await withIssueLock(issue, () => 'released'), 'released');
});
