import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { NOW, buildDataset } from './fixtures.mjs';
import { handle } from './mockApi.mjs';

const showcase = buildDataset('showcase');
const gallery = buildDataset('gallery');

/** The string constants of one static class in Updog.Core/UpConstants.cs, so the gallery can't fall behind the app. */
function constantsOf(className) {
  const source = readFileSync(new URL('../../Updog.Core/UpConstants.cs', import.meta.url), 'utf8');
  const body = new RegExp(`static class ${className}\\s*\\{([^}]*)\\}`).exec(source)?.[1];
  assert.ok(body, `class ${className} not found in UpConstants.cs`);
  return [...body.matchAll(/const string \w+ = "([^"]+)"/g)].map((m) => m[1]);
}

const balanceChange = (t) => t.attributes.amount.valueInBaseUnits + (t.attributes.roundUp?.amount.valueInBaseUnits ?? 0);

test('account balances equal the sum of their transactions (showcase)', () => {
  const sums = new Map();
  for (const t of showcase.transactions) {
    const id = t.relationships.account.data.id;
    sums.set(id, (sums.get(id) ?? 0) + balanceChange(t));
  }
  for (const account of showcase.accounts)
    assert.equal(account.attributes.balance.valueInBaseUnits, sums.get(account.id) ?? 0, account.attributes.displayName);
});

test('saver balances match their accounts and no transaction is in the future', () => {
  const accounts = new Map(showcase.accounts.map((a) => [a.id, a]));
  for (const saver of showcase.savers)
    assert.equal(saver.attributes.balance.valueInBaseUnits, accounts.get(saver.relationships.account.data.id).attributes.balance.valueInBaseUnits);
  for (const t of showcase.transactions) assert.ok(Date.parse(t.attributes.createdAt) < NOW.getTime());
});

test('transactions are newest first with unique ids; HELD ones have no type or settledAt', () => {
  const ids = new Set(showcase.transactions.map((t) => t.id));
  assert.equal(ids.size, showcase.transactions.length);
  const times = showcase.transactions.map((t) => Date.parse(t.attributes.createdAt));
  assert.deepEqual(times, [...times].sort((a, b) => b - a));
  const held = showcase.transactions.filter((t) => t.attributes.status === 'HELD');
  assert.ok(held.length > 0);
  for (const t of held) {
    assert.equal(t.attributes.transactionType, null);
    assert.equal(t.attributes.settledAt, null);
  }
});

test('both legs of a transfer exist with opposite amounts', () => {
  const byAccount = Map.groupBy(showcase.transactions, (t) => t.relationships.account.data.id);
  const loanLegs = byAccount.get('demo-acct-home-loan').filter((t) => t.relationships.transferAccount.data);
  assert.ok(loanLegs.length > 0);
  for (const leg of loanLegs) {
    const other = byAccount.get(leg.relationships.transferAccount.data.id).find((t) =>
      t.relationships.transferAccount.data?.id === 'demo-acct-home-loan' && t.attributes.amount.valueInBaseUnits === -leg.attributes.amount.valueInBaseUnits);
    assert.ok(other, `no counterpart for ${leg.id}`);
  }
});

test('paging follows links.next and returns every transaction once', () => {
  const seen = [];
  let url = 'https://api.up.com.au/api/v1/transactions?page[size]=250';
  while (url) {
    const { status, body } = handle(showcase, url);
    assert.equal(status, 200);
    seen.push(...body.data.map((t) => t.id));
    url = body.links.next;
  }
  assert.deepEqual(seen, showcase.transactions.map((t) => t.id));
});

test('filters: since/until, per-account endpoint, page size limit', () => {
  const since = '2026-11-01T00:00:00+10:00';
  const { body } = handle(showcase, `https://api.up.com.au/api/v1/transactions?page[size]=1000&filter[since]=${encodeURIComponent(since)}`);
  assert.ok(body.data.length > 0);
  for (const t of body.data) assert.ok(Date.parse(t.attributes.createdAt) >= Date.parse(since));

  const own = handle(showcase, 'https://api.up.com.au/api/v1/accounts/demo-acct-home-loan/transactions?page[size]=1000').body.data;
  assert.ok(own.length > 0 && own.every((t) => t.relationships.account.data.id === 'demo-acct-home-loan'));

  assert.equal(handle(showcase, 'https://api.up.com.au/api/v1/transactions?page[size]=1001').status, 400);
  assert.equal(handle(showcase, 'https://api.up.com.au/api/v1/nope').status, 404);
  assert.equal(handle(showcase, 'https://api.up.com.au/api/v1/util/ping').status, 200);
});

test('gallery covers every account type, saver type, Maybuy status and Essentials state the app knows', () => {
  const saverByAccount = new Map(gallery.savers.map((s) => [s.relationships.account.data.id, s]));

  for (const type of constantsOf('AccountTypes'))
    assert.ok(gallery.accounts.some((a) => a.attributes.accountType === type), `account type ${type}`);
  assert.ok(gallery.accounts.some((a) => !constantsOf('AccountTypes').includes(a.attributes.accountType)), 'an unknown account type');

  for (const type of constantsOf('SaverTypes'))
    assert.ok(gallery.savers.some((s) => s.attributes.saverType === type), `saver type ${type}`);
  assert.ok(gallery.accounts.some((a) => a.attributes.accountSubtype && !constantsOf('SaverTypes').includes(a.attributes.accountSubtype)), 'an unknown subtype');

  const maybuyStatuses = new Set(gallery.savers.map((s) => s.attributes.maybuyInfo?.status));
  for (const status of constantsOf('MaybuyStatuses')) assert.ok(maybuyStatuses.has(status), `Maybuy ${status}`);

  const essentialsStates = new Set(gallery.savers.map((s) => s.attributes.essentialsInfo?.state));
  for (const state of constantsOf('EssentialsSaverStates')) assert.ok(essentialsStates.has(state), `Essentials ${state}`);

  assert.ok(gallery.accounts.some((a) => a.attributes.accountSubtype === 'SAVER' && !saverByAccount.has(a.id)), 'a saver account with no /savers record');
});

test('gallery covers every saver flag', () => {
  const infos = gallery.savers.map((s) => s.attributes);
  const has = (predicate) => infos.some(predicate);
  assert.ok(has((a) => a.saverInfo.locked), 'locked');
  assert.ok(has((a) => a.saverInfo.roundUpsEnabled), 'round-ups');
  assert.ok(has((a) => a.saverInfo.autoTransferEnabled), 'auto-transfer');
  assert.ok(has((a) => a.saverInfo.autoTransferPaused), 'auto-transfer paused');
  assert.ok(has((a) => a.essentialsInfo?.dynamicAutoTransfersEnabled), 'dynamic auto-transfer');
  assert.ok(has((a) => a.essentialsInfo?.manualAutoTransfersEnabled), 'manual auto-transfer');
  assert.ok(has((a) => a.saverInfo.goalAmount && a.saverInfo.goalDate), 'goal with a date');
});

test('everything is invented: ids are demo- prefixed', () => {
  for (const r of [...gallery.accounts, ...gallery.savers, ...gallery.transactions.slice(0, 200)])
    assert.match(r.id, /^demo-/);
});
