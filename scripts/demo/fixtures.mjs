// Synthetic Up API data for screenshots and visual checks. Everything here is invented (names, amounts, ids);
// none of it is derived from a real export. Shapes follow docs/up-openapi.json. Deterministic: same input, same output.
//
//   buildDataset('showcase')  a tidy, realistic user (README images)
//   buildDataset('gallery')   showcase plus one of every account kind/state/flag the Accounts page supports

export const NOW = new Date('2026-12-08T12:00:00+10:00');
export const TZ = 'Australia/Brisbane'; // fixed +10:00, no DST, so local days are stable
const OFFSET_MS = 10 * 3_600_000;
const DAY = 86_400_000;
const HOUR = 3_600_000;
const API = 'https://api.up.com.au/api/v1';

export const DATASETS = ['showcase', 'gallery'];

// ---------- helpers ----------

function mulberry32(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const pad = (n, w = 2) => String(n).padStart(w, '0');

/** ISO-8601 with the fixed +10:00 offset, like Up's `createdAt`. */
export function localIso(ms) {
  const d = new Date(ms + OFFSET_MS);
  return `${d.getUTCFullYear()}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}T${pad(d.getUTCHours())}:${pad(d.getUTCMinutes())}:${pad(d.getUTCSeconds())}+10:00`;
}

const localDate = (ms) => localIso(ms).slice(0, 10);

function localParts(ms) {
  const d = new Date(ms + OFFSET_MS);
  return { y: d.getUTCFullYear(), m: d.getUTCMonth(), d: d.getUTCDate(), dow: d.getUTCDay() };
}

/** Local midnight of the day containing `ms`. */
function dayStartOf(ms) {
  const { y, m, d } = localParts(ms);
  return Date.UTC(y, m, d) - OFFSET_MS;
}

export function money(cents, currencyCode = 'AUD') {
  const sign = cents < 0 ? '-' : '';
  const abs = Math.abs(cents);
  return { currencyCode, value: `${sign}${Math.floor(abs / 100)}.${pad(abs % 100)}`, valueInBaseUnits: cents };
}

const ref = (type, id) => ({ type, id });
const link = (path) => ({ related: `${API}/${path}` });

// ---------- categories (Up's public taxonomy, subset) ----------

const CATEGORY_TREE = {
  'good-life': ['Good Life', {
    'restaurants-and-cafes': 'Restaurants & Cafes', takeaway: 'Takeaway', booze: 'Booze', 'pubs-and-bars': 'Pubs & Bars',
    'events-and-gigs': 'Events & Gigs', hobbies: 'Hobbies', 'holidays-and-travel': 'Holidays & Travel',
    'tv-and-music': 'TV, Music and Streaming', 'games-and-software': 'Games & Software',
  }],
  home: ['Home', {
    groceries: 'Groceries', 'homeware-and-appliances': 'Homeware & Appliances', internet: 'Internet',
    'home-maintenance-and-improvements': 'Maintenance & Improvements', pets: 'Pets', utilities: 'Utilities',
  }],
  personal: ['Personal', {
    'clothing-and-accessories': 'Clothing & Accessories', 'fitness-and-wellbeing': 'Fitness & Wellbeing',
    'gifts-and-charity': 'Gifts & Charity', 'health-and-medical': 'Health & Medical', 'hair-and-beauty': 'Hair & Beauty',
    'mobile-phone': 'Mobile Phone', 'news-magazines-and-books': 'News, Magazines & Books', technology: 'Technology',
  }],
  transport: ['Transport', {
    fuel: 'Fuel', 'public-transport': 'Public Transport', 'car-insurance-and-maintenance': 'Car Insurance & Maintenance',
    parking: 'Parking', 'taxis-and-share-cars': 'Taxis & Share Cars',
  }],
};

const PARENT_OF = {};
for (const [parentId, [, children]] of Object.entries(CATEGORY_TREE))
  for (const id of Object.keys(children)) PARENT_OF[id] = parentId;

function buildCategories() {
  const out = [];
  for (const [parentId, [parentName, children]] of Object.entries(CATEGORY_TREE)) {
    out.push({
      type: 'categories', id: parentId, attributes: { name: parentName },
      relationships: { parent: { data: null }, children: { data: Object.keys(children).map((id) => ref('categories', id)) } },
      links: { self: `${API}/categories/${parentId}` },
    });
    for (const [id, name] of Object.entries(children)) {
      out.push({
        type: 'categories', id, attributes: { name },
        relationships: { parent: { data: ref('categories', parentId) }, children: { data: [] } },
        links: { self: `${API}/categories/${id}` },
      });
    }
  }
  return out;
}

// ---------- world: accounts + savers + transactions ----------

const UNCATEGORISABLE = new Set(['Transfer', 'Scheduled Transfer', 'Round Up', 'Interest', 'Bonus Payment', 'Drawdown', 'Lenders Mortgage Insurance', 'Redraw']);

class World {
  constructor(seed, now) {
    this.rng = mulberry32(seed);
    this.now = now.getTime();
    this.accounts = new Map(); // id -> { resource, running, fixed }
    this.savers = [];
    this.transactions = [];
    this.txnCount = 0;
  }

  int(min, max) { return min + Math.floor(this.rng() * (max - min + 1)); }
  chance(p) { return this.rng() < p; }
  pick(items) { return items[Math.floor(this.rng() * items.length)]; }
  weighted(items) {
    let r = this.rng() * items.reduce((sum, item) => sum + item.weight, 0);
    for (const item of items) { r -= item.weight; if (r <= 0) return item; }
    return items[items.length - 1];
  }

  /** `balanceCents` is fixed when given; otherwise the balance is the sum of the account's transactions (see finish()). */
  addAccount({ id, name, type = 'TRANSACTIONAL', subtype = null, ownership = 'INDIVIDUAL', balanceCents = null, createdAt, saverId = null }) {
    const resource = {
      type: 'accounts', id,
      attributes: {
        displayName: name, accountType: type, ownershipType: ownership,
        balance: money(balanceCents ?? 0), createdAt: localIso(createdAt),
        ...(subtype ? { accountSubtype: subtype } : {}),
      },
      relationships: {
        transactions: { links: { related: `${API}/accounts/${id}/transactions` } },
        ...(saverId ? { saver: { data: ref('savers', saverId), links: { related: `${API}/savers/${saverId}` } } } : {}),
      },
      links: { self: `${API}/accounts/${id}` },
    };
    this.accounts.set(id, { resource, running: 0, fixed: balanceCents !== null });
    return resource;
  }

  addSaver({ id, accountId, type = 'SAVER', ownership = 'JOINT', balanceCents, createdAt, info, extra = {} }) {
    this.savers.push({
      type: 'savers', id,
      attributes: {
        saverType: type, ownershipType: ownership, balance: money(balanceCents), createdAt: localIso(createdAt),
        saverInfo: {
          name: info.name, goalAmount: null, goalDate: null, amountToReachGoal: null, iconType: ':moneybag:',
          locked: false, roundUpsEnabled: false, autoTransferEnabled: false, autoTransferPaused: false, ...info,
        },
        ...extra,
      },
      relationships: { account: { data: ref('accounts', accountId), links: { related: `${API}/accounts/${accountId}` } } },
      links: { self: `${API}/savers/${id}` },
    });
  }

  running(accountId) { return this.accounts.get(accountId).running; }

  tx(acctId, at, cents, description, opts = {}) {
    const { type = 'Purchase', cat = null, roundUp = 0, transfer = null, tags = [], message = null, foreign = null,
      status = 'SETTLED', method = 'CONTACTLESS', who = null, card = false } = opts;
    if (at >= this.now) return; // never in the future
    const account = this.accounts.get(acctId);
    const categorizable = !UNCATEGORISABLE.has(type);
    const held = status === 'HELD';
    const id = `demo-txn-${pad(++this.txnCount, 6)}`;
    const foreignAmount = foreign ? money(foreign.cents, foreign.currency) : null;
    this.transactions.push({
      type: 'transactions', id,
      attributes: {
        status, rawText: card ? description.toUpperCase() : null, description, message,
        isCategorizable: categorizable,
        holdInfo: card ? { amount: money(cents), foreignAmount } : null,
        roundUp: roundUp ? { amount: money(-roundUp), boostPortion: null } : null,
        cashback: null,
        amount: money(cents),
        foreignAmount,
        cardPurchaseMethod: card ? { method, cardNumberSuffix: '0000' } : null,
        settledAt: held ? null : localIso(at + (card ? this.int(1, 40) * 60_000 : 0)),
        createdAt: localIso(at),
        transactionType: held ? null : type,
        note: null,
        performingCustomer: { displayName: who ?? '$sam' },
        deepLinkURL: `up://transaction/${id}`,
      },
      relationships: {
        account: { data: ref('accounts', acctId), links: link(`accounts/${acctId}`) },
        transferAccount: { data: transfer ? ref('accounts', transfer) : null, ...(transfer ? { links: link(`accounts/${transfer}`) } : {}) },
        category: cat && categorizable
          ? { data: ref('categories', cat), links: { self: `${API}/transactions/${id}/relationships/category`, related: `${API}/categories/${cat}` } }
          : { data: null, links: { self: `${API}/transactions/${id}/relationships/category` } },
        parentCategory: cat && categorizable
          ? { data: ref('categories', PARENT_OF[cat]), links: { related: `${API}/categories/${PARENT_OF[cat]}` } }
          : { data: null },
        tags: { data: tags.map((tag) => ref('tags', tag)), links: { self: `${API}/transactions/${id}/relationships/tags` } },
      },
      links: { self: `${API}/transactions/${id}` },
      _at: at,
    });
    account.running += cents - roundUp;
  }

  /** Both legs of a transfer; the `to` leg is omitted when `to` is null (the other side isn't one of the user's accounts). */
  transfer(from, to, at, cents, descFrom, descTo, type = 'Transfer') {
    this.tx(from, at, -cents, descFrom, { type, transfer: to });
    if (to) this.tx(to, at + 3000, cents, descTo, { type, transfer: from });
  }

  finish() {
    for (const account of this.accounts.values())
      if (!account.fixed) account.resource.attributes.balance = money(account.running);
    this.transactions.sort((a, b) => b._at - a._at || (a.id < b.id ? 1 : -1));
    for (const t of this.transactions) delete t._at;
  }
}

// ---------- showcase ----------

const toMerchants = (rows) => rows.map(([name, cat, min, max, weight]) => ({ name, cat, min, max, weight }));

const MERCHANTS = toMerchants([
  ['Fresh Harvest Market', 'groceries', 1800, 14500, 6],
  ['Corner Grocer', 'groceries', 600, 2800, 3],
  ['The Daily Grind', 'restaurants-and-cafes', 480, 1450, 8],
  ['Lantern Noodle House', 'restaurants-and-cafes', 1800, 4200, 3],
  ['Sunday Pizza Co', 'takeaway', 2200, 4800, 2],
  ['Bao Brothers', 'takeaway', 1400, 2600, 2],
  ['The Anchor Hotel', 'pubs-and-bars', 1800, 6500, 1.5],
  ['Bottle Barn', 'booze', 2500, 7500, 1],
  ['Roadside Fuel', 'fuel', 4800, 8800, 2],
  ['Metro Transit', 'public-transport', 300, 900, 2],
  ['CityPark', 'parking', 400, 2200, 1],
  ['Greenleaf Pharmacy', 'health-and-medical', 1200, 4500, 1],
  ['Threadworks', 'clothing-and-accessories', 3500, 14000, 0.6],
  ['Bookworm', 'news-magazines-and-books', 1800, 4500, 0.5],
  ['Gadget Hub', 'technology', 2500, 18000, 0.3],
  ['Salon Mira', 'hair-and-beauty', 6500, 14000, 0.3],
  ['Hardware Depot', 'home-maintenance-and-improvements', 1500, 25000, 0.7],
  ['Pet Palace', 'pets', 2000, 9000, 0.6],
  ['Cinema Lux', 'events-and-gigs', 1900, 5200, 0.5],
  ['Ticketline', 'events-and-gigs', 6500, 18000, 0.2],
]);

const COUPLE_MERCHANTS = toMerchants([
  ['Fresh Harvest Market', 'groceries', 4500, 18500, 5],
  ['Corner Grocer', 'groceries', 800, 3200, 3],
  ['Lantern Noodle House', 'restaurants-and-cafes', 4800, 9800, 2],
  ['Sunday Pizza Co', 'takeaway', 3200, 6400, 2],
  ['Homewares & Co', 'homeware-and-appliances', 2500, 14000, 0.5],
  ['Cinema Lux', 'events-and-gigs', 3800, 7800, 0.4],
]);

const MONTHLY_DEBITS = [
  { name: 'FlexiNet', cat: 'internet', day: 3, cents: () => 7900 },
  { name: 'Streamly', cat: 'tv-and-music', day: 8, cents: () => 1599 },
  { name: 'Pocket Gym', cat: 'fitness-and-wellbeing', day: 1, cents: () => 2250 },
  { name: 'PowerCo Energy', cat: 'utilities', day: 12, cents: (w) => w.int(14500, 21500) },
  { name: 'Shield Car Insurance', cat: 'car-insurance-and-maintenance', day: 15, cents: () => 6420 },
  { name: 'Tello Mobile', cat: 'mobile-phone', day: 20, cents: () => 4500 },
];

const SAVERS = [
  { key: 'holiday', name: 'Holiday', icon: ':airplane:', goalFraction: 0.68, goalMonths: 7, perFortnight: 110, roundUps: true, auto: true },
  { key: 'emergency', name: 'Emergency Fund', icon: ':shield:', goalFraction: 0.62, perFortnight: 180, auto: true },
  { key: 'car', name: 'Car Rego & Service', icon: ':car:', goalFraction: 0.84, goalMonths: 3, perFortnight: 35, auto: true, locked: true },
  { key: 'gifts', name: 'Gifts', icon: ':gift:', perFortnight: 0, monthly: 60, roundUps: true },
];

const SALARY_CENTS = 365_000;
const LOAN_REPAYMENT_CENTS = 65_000;
const MONTHS_OF_HISTORY = 30;

function buildShowcase() {
  const w = new World(20260607, NOW);
  const now = w.now;
  const start = now - MONTHS_OF_HISTORY * 30 * DAY;

  const spending = 'demo-acct-spending';
  const twoUp = 'demo-acct-2up';
  const loan = 'demo-acct-home-loan';
  const laptop = { account: 'demo-acct-laptop', id: 'demo-saver-laptop' };

  w.addAccount({ id: spending, name: 'Spending', createdAt: start });
  w.addAccount({ id: twoUp, name: '2Up Spending', ownership: 'JOINT', createdAt: start + 5 * DAY });
  w.addAccount({ id: loan, name: 'Home Loan', type: 'HOME_LOAN', ownership: 'JOINT', createdAt: start });
  for (const s of SAVERS) {
    s.account = `demo-acct-${s.key}`;
    s.id = `demo-saver-${s.key}`;
    w.addAccount({ id: s.account, name: s.name, type: 'SAVER', subtype: 'SAVER', ownership: 'JOINT', createdAt: start + 10 * DAY, saverId: s.id });
  }
  w.addAccount({ id: laptop.account, name: 'New Laptop', type: 'SAVER', subtype: 'MAYBUY', ownership: 'INDIVIDUAL', createdAt: now - 84 * DAY, saverId: laptop.id });

  // Salary every 14 days; the latest was 6 days ago.
  const lastSalaryDay = dayStartOf(now - 6 * DAY);
  const isSalaryDay = (dayStart) => ((lastSalaryDay - dayStart) / DAY) % 14 === 0;
  // History opens on a salary day so no account starts overdrawn.
  const firstDay = lastSalaryDay - 14 * DAY * Math.floor((lastSalaryDay - dayStartOf(start)) / (14 * DAY));
  const trip = { start: now - 8 * 30 * DAY, days: 8 };
  const flightDay = dayStartOf(trip.start - 20 * DAY);

  for (let dayStart = firstDay; dayStart < now; dayStart += DAY) {
    const { d, dow } = localParts(dayStart);
    const at = (hour, minute = 0) => dayStart + hour * HOUR + minute * 60_000 + w.int(0, 59) * 1000;
    const past = (ms) => ms < now;
    const canSpend = (cents) => w.running(spending) > cents + 20_000;

    if (dayStart === firstDay) {
      w.tx(loan, at(9), -20_000_000, 'Home loan drawdown', { type: 'Drawdown' });
      w.tx(loan, at(9, 5), -400_000, 'Lenders mortgage insurance', { type: 'Lenders Mortgage Insurance' });
    }

    if (isSalaryDay(dayStart)) {
      w.tx(spending, at(8, 30), SALARY_CENTS, 'Brightside Studios', { type: 'Salary' });
      w.transfer(spending, loan, at(9, 15), LOAN_REPAYMENT_CENTS, 'Repayment to Home Loan', 'Repayment from Spending', 'Scheduled Transfer');
      for (const s of SAVERS)
        if (s.perFortnight) w.transfer(spending, s.account, at(9, 30), s.perFortnight * 100, `Auto Transfer to ${s.name}`, 'Auto Transfer from Spending', 'Scheduled Transfer');
      // The partner chips in to the joint account at the same time.
      w.transfer(spending, twoUp, at(9, 45), 40_000, 'Transfer to 2Up Spending', 'Transfer from Spending');
      w.tx(twoUp, at(10), 40_000, 'Transfer from $taylor', { type: 'Transfer', who: '$taylor' });
      // The last six fortnights fund the laptop Maybuy.
      if (dayStart > now - 6 * 14 * DAY) w.transfer(spending, laptop.account, at(10, 15), 10_995, 'Transfer to New Laptop', 'Transfer from Spending', 'Scheduled Transfer');
    }

    for (const debit of MONTHLY_DEBITS) {
      const when = at(11);
      if (d === debit.day && past(when)) w.tx(spending, when, -debit.cents(w), debit.name, { type: 'Direct Debit', cat: debit.cat });
    }
    if (d === 1 && past(at(2))) {
      for (const s of SAVERS) {
        const interest = Math.round(w.running(s.account) * 0.0425 / 12);
        if (interest > 0) w.tx(s.account, at(2), interest, 'Interest', { type: 'Interest' });
      }
      w.tx(loan, at(2), -Math.round(-w.running(loan) * 0.0585 / 12), 'Interest', { type: 'Interest' });
    }
    if (d === 18) {
      const gifts = SAVERS.find((s) => s.key === 'gifts');
      w.transfer(spending, gifts.account, at(18), gifts.monthly * 100, 'Quick save transfer to Gifts', 'Quick save transfer from Spending');
    }

    // Everyday card spend.
    const weekend = dow === 0 || dow === 6;
    const count = Math.max(0, Math.round((weekend ? 2.2 : 1.5) + (w.rng() - 0.5) * 2.4));
    for (let i = 0; i < count; i++) {
      const m = w.weighted(MERCHANTS);
      const cents = w.int(m.min, m.max);
      const when = at(w.int(7, 21), w.int(0, 59));
      if (!past(when) || !canSpend(cents)) continue;
      const recent = when > now - 30 * HOUR;
      w.tx(spending, when, -cents, m.name, {
        cat: m.cat, card: true, roundUp: cents % 100 === 0 ? 0 : 100 - (cents % 100),
        status: recent && w.chance(0.5) ? 'HELD' : 'SETTLED',
        method: m.cat === 'groceries' || w.chance(0.2) ? 'CARD_PIN' : 'CONTACTLESS',
      });
    }

    // Joint account groceries and meals.
    const coupleCount = Math.max(0, Math.round((weekend ? 1.1 : 0.55) + (w.rng() - 0.5)));
    for (let i = 0; i < coupleCount; i++) {
      const m = w.weighted(COUPLE_MERCHANTS);
      const cents = w.int(m.min, m.max);
      const when = at(w.int(8, 20), w.int(0, 59));
      if (!past(when) || w.running(twoUp) < cents + 5000) continue;
      w.tx(twoUp, when, -cents, m.name, { cat: m.cat, card: true, who: w.chance(0.5) ? '$sam' : '$taylor' });
    }

    // Occasional extras.
    if (w.chance(0.03)) w.tx(spending, at(12), -w.int(2000, 8000), w.pick(['Alex Morgan', 'Jordan Lee', 'Riley Chen']), { type: 'Pay Anyone', cat: 'restaurants-and-cafes' });
    if (w.chance(0.02)) w.tx(spending, at(15), w.int(1500, 7500), w.pick(['Jordan Lee', 'Riley Chen']), { type: 'Osko Payment Received' });
    if (w.chance(0.015)) w.tx(spending, at(14), w.int(1500, 9000), w.pick(['Threadworks', 'Gadget Hub']), { type: 'Refund', cat: 'clothing-and-accessories', card: true });

    // A holiday: flights, then international purchases.
    if (dayStart === flightDay)
      w.tx(spending, at(10), -112_000, 'SkyHigh Airlines', { cat: 'holidays-and-travel', card: true, method: 'ONLINE', tags: ['Holiday'] });
    if (dayStart >= trip.start && dayStart < trip.start + trip.days * DAY) {
      for (let i = 0; i < 3; i++) {
        const yen = w.int(900, 9800);
        const venue = w.pick(['Tsukiji Sushi Bar', 'Shibuya Ramen', 'Kyoto Tea House', 'Asakusa Souvenirs']);
        w.tx(spending, at(w.int(9, 21), w.int(0, 59)), -Math.round(yen * 0.97), venue, {
          type: 'International Purchase', cat: venue.includes('Souvenirs') ? 'gifts-and-charity' : 'restaurants-and-cafes', card: true,
          foreign: { cents: -yen, currency: 'JPY' }, tags: ['Holiday'],
        });
      }
    }
  }

  w.finish();

  // Saver records come from the balances the transactions produced.
  const { y, m } = localParts(now);
  for (const s of SAVERS) {
    const balance = w.accounts.get(s.account).resource.attributes.balance.valueInBaseUnits;
    const goal = s.goalFraction ? Math.ceil(balance / s.goalFraction / 50_000) * 50_000 : null;
    w.addSaver({
      id: s.id, accountId: s.account, balanceCents: balance, createdAt: start + 10 * DAY,
      info: {
        name: s.name, iconType: s.icon, locked: !!s.locked, roundUpsEnabled: !!s.roundUps, autoTransferEnabled: !!s.auto,
        goalAmount: goal ? money(goal) : null, amountToReachGoal: goal ? money(goal - balance) : null,
        goalDate: s.goalMonths ? localDate(Date.UTC(y, m + s.goalMonths, 28)) : null,
      },
    });
  }
  const laptopSaved = w.accounts.get(laptop.account).resource.attributes.balance.valueInBaseUnits;
  w.addSaver({
    id: laptop.id, accountId: laptop.account, type: 'MAYBUY', ownership: 'INDIVIDUAL', balanceCents: laptopSaved, createdAt: now - 84 * DAY,
    info: { name: 'New Laptop', iconType: ':maybuy:', autoTransferEnabled: true },
    extra: { maybuyInfo: maybuyInfo({ price: 219_900, installments: 20, completed: 6, saved: laptopSaved, status: 'ACTIVE', now }) },
  });

  return w;
}

function maybuyInfo({ price, installments, completed, saved, status, now }) {
  return {
    url: null, price: money(price), installments, installmentFrequency: 'FORTNIGHTLY',
    installmentAmount: money(Math.round(price / installments)), status,
    createdAt: localIso(now - 90 * DAY), savedAt: null, boughtAt: status === 'BOUGHT' ? localIso(now - 5 * DAY) : null, completedAt: null,
    completedInstallments: completed, remainingInstallments: installments - completed,
    remainingAmount: money(Math.max(price - saved, 0)),
    nextScheduledAt: status === 'ACTIVE' ? localIso(now + 8 * DAY) : null,
  };
}

// ---------- gallery: every case the Accounts page supports ----------

function addGallery(w) {
  const now = w.now;
  const created = now - 400 * DAY;
  let n = 0;
  const nextId = (prefix) => `demo-g-${prefix}-${++n}`;

  const spending = (name, cents, ownership = 'INDIVIDUAL') =>
    w.addAccount({ id: nextId('spend'), name, ownership, balanceCents: cents, createdAt: created });

  // `accountSubtype` overrides what the account reports (to model a product the app doesn't know yet);
  // `noRecord` leaves the account's saver relationship dangling.
  const saver = ({ name, cents, subtype = 'SAVER', ownership = 'JOINT', info = {}, extra = {}, noRecord = false, accountSubtype }) => {
    const accountId = nextId('acct');
    const saverId = nextId('saver');
    w.addAccount({ id: accountId, name, type: 'SAVER', subtype: accountSubtype ?? subtype, ownership, balanceCents: cents, createdAt: created, saverId });
    if (!noRecord)
      w.addSaver({ id: saverId, accountId, type: subtype, ownership, balanceCents: cents, createdAt: created, info: { name, ...info }, extra });
  };

  const goal = (balance, goalCents, goalDate = null) => ({
    goalAmount: money(goalCents), goalDate, amountToReachGoal: money(Math.max(goalCents - balance, 0)),
  });

  // Spending
  spending('Spending (own, overdrawn)', -4_250);
  spending('2Up (joint, small balance)', 1_875, 'JOINT');
  spending('Everyday account with a very long name that should truncate rather than push the balance off screen', 1_234_567);
  spending('💳 Name with a leading emoji', 56_000);

  // Essentials: every state and auto-transfer mode
  const essentials = (name, cents, { state, minimum = 38_000, dynamic = false, manual = false, method = 'NONE', info = {} }) => saver({
    name, cents, subtype: 'ESSENTIALS', ownership: 'INDIVIDUAL', info: { iconType: ':essentials:', ...info },
    extra: {
      essentialsInfo: {
        state, stateUpdatedAt: localIso(now - 20 * DAY), minimumSavingsAmount: money(minimum), nextMinimumSavingsAmount: money(41_000),
        dynamicAutoTransfersEnabled: dynamic, manualAutoTransfersEnabled: manual, automatedSavingsMethod: method,
      },
    },
  });
  essentials('Essentials (activating)', 0, { state: 'ACTIVATING', minimum: 0 });
  essentials('Essentials (active, dynamic)', 52_000, { state: 'ACTIVE', dynamic: true, method: 'DYNAMIC_AUTO_TRANSFER' });
  essentials('Essentials (active, manual)', 36_000, { state: 'ACTIVE', manual: true, method: 'MANUAL_AUTO_TRANSFER', info: { autoTransferEnabled: true } });
  essentials('Essentials (pending closure)', 12_000, { state: 'PENDING_CLOSURE' });

  // Savers
  const plain = (name, cents, info = {}, ownership = 'JOINT') => saver({ name, cents, ownership, info });
  plain('Saver (no goal)', 25_000, { iconType: ':sunny:' });
  plain('Saver (goal part-way, dated)', 310_000, { iconType: ':beach_with_umbrella:', ...goal(310_000, 800_000, localDate(now + 200 * DAY)) });
  plain('Saver (goal reached)', 500_000, { iconType: ':trophy:', ...goal(500_000, 500_000) });
  plain('Saver (over goal)', 520_000, { iconType: ':star:', ...goal(520_000, 500_000) });
  plain('Saver (locked)', 80_000, { iconType: ':lock:', locked: true });
  plain('Saver (round-ups)', 14_000, { iconType: ':gift:', roundUpsEnabled: true });
  plain('Saver (auto-transfer)', 90_000, { iconType: ':house:', autoTransferEnabled: true });
  plain('Saver (auto-transfer paused)', 42_000, { iconType: ':dog:', autoTransferEnabled: true, autoTransferPaused: true });
  plain('Saver (every flag)', 120_000, { iconType: ':rocket:', locked: true, roundUpsEnabled: true, autoTransferEnabled: true, ...goal(120_000, 300_000, localDate(now + 90 * DAY)) });
  plain('Saver (emoji from icon type)', 7_500, { iconType: ':ice_cube:' });
  plain('🧳 Saver (emoji only in the name)', 18_000, { iconType: ':not_an_emoji:' });
  plain('Saver (Up icon, no emoji)', 33_000, { iconType: ':maybuy:' });
  plain('Saver (blank icon)', 4_000, { iconType: '' });
  plain('Saver (own, not joint)', 61_000, { iconType: ':credit_card:' }, 'INDIVIDUAL');
  plain('Saver (large balance)', 123_456_789, { iconType: ':moneybag:', ...goal(123_456_789, 200_000_000) });
  plain('Saver (zero balance)', 0, { iconType: ':seedling:', ...goal(0, 100_000) });
  saver({ name: 'Saver (no /savers record)', cents: 15_000, noRecord: true });
  saver({ name: 'Saver (unknown product subtype)', cents: 9_900, accountSubtype: 'FUTURE_PRODUCT', info: { iconType: ':crystal_ball:' } });

  // Save Up 1000
  saver({
    name: 'Save Up 1000 (in progress)', cents: 31_000, subtype: 'SAVE_UP_1000', info: { iconType: ':save_up:' },
    extra: { saveUpInfo: { startedAt: localIso(now - 60 * DAY), level: 12, streak: 4, saveToStart: false, complete: false, totalSaved: money(31_000), percentageComplete: 0.31, estimatedCompletionAt: localIso(now + 180 * DAY) } },
  });
  saver({
    name: 'Save Up 1000 (complete)', cents: 100_000, subtype: 'SAVE_UP_1000', info: { iconType: ':save_up:' },
    extra: { saveUpInfo: { startedAt: localIso(now - 300 * DAY), level: 40, streak: 40, complete: true, completedAt: localIso(now - 10 * DAY), totalSaved: money(100_000), percentageComplete: 1 } },
  });

  // Home Deposit
  saver({
    name: 'Home Deposit (with linked savings)', cents: 2_450_000, subtype: 'HOME_DEPOSIT', info: { iconType: ':house_with_garden:' },
    extra: { homeDepositInfo: { propertyPrice: money(75_000_000), depositPercentage: 20, depositAmount: money(15_000_000), includeStampDutyInCosts: true, externalSavings: money(3_100_000), totalSavings: money(5_550_000), remainingGoalAmount: money(9_450_000) } },
  });

  // Maybuys: every status
  const maybuy = (name, status, completed, saved) => saver({
    name, cents: saved, subtype: 'MAYBUY', ownership: 'INDIVIDUAL', info: { iconType: ':maybuy:' },
    extra: { maybuyInfo: maybuyInfo({ price: 89_900, installments: 10, completed, saved, status, now }) },
  });
  maybuy('Maybuy (active)', 'ACTIVE', 3, 26_970);
  maybuy('Maybuy (paused)', 'PAUSED', 4, 35_960);
  maybuy('Maybuy (goal saved)', 'SAVED', 10, 89_900);
  maybuy('Maybuy (bought)', 'BOUGHT', 10, 89_900);
  maybuy('Maybuy (not bought)', 'NOT_BOUGHT', 6, 53_940);
  maybuy('Maybuy (deleted)', 'DELETED', 2, 17_980);
  saver({
    name: 'Maybuy (no price)', cents: 5_000, subtype: 'MAYBUY', ownership: 'INDIVIDUAL', info: { iconType: ':maybuy:' },
    extra: { maybuyInfo: { status: 'ACTIVE' } },
  });

  // Home loan and an account type the app has never seen
  w.addAccount({ id: nextId('loan'), name: 'Second Home Loan (joint)', type: 'HOME_LOAN', ownership: 'JOINT', balanceCents: -31_250_000, createdAt: created });
  w.addAccount({ id: nextId('other'), name: 'Future Product (unknown account type)', type: 'TERM_DEPOSIT', balanceCents: 1_000_000, createdAt: created });
}

// ---------- public API ----------

export function buildDataset(name = 'showcase') {
  if (!DATASETS.includes(name)) throw new Error(`Unknown dataset "${name}". Use one of: ${DATASETS.join(', ')}`);

  const world = buildShowcase();
  if (name === 'gallery') addGallery(world);

  const tagIds = [...new Set(world.transactions.flatMap((t) => t.relationships.tags.data.map((tag) => tag.id)))];
  return {
    now: world.now,
    accounts: [...world.accounts.values()].map((a) => a.resource),
    savers: world.savers,
    transactions: world.transactions,
    categories: buildCategories(),
    tags: tagIds.map((id) => ({
      type: 'tags', id,
      relationships: { transactions: { links: { related: `${API}/transactions?filter%5Btag%5D=${encodeURIComponent(id)}` } } },
    })),
  };
}
