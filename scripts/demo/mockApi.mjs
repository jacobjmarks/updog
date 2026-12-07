// An in-memory stand-in for the parts of the Up API that updog calls, backed by a fixtures dataset.
// `handle(dataset, url)` returns { status, body } for a GET to https://api.up.com.au/....

const MAX_PAGE_SIZE = 1000;
const DEFAULT_PAGE_SIZE = 30;
const PREFIX = '/api/v1/';

const json = (status, body) => ({ status, body });
const problem = (status, title, detail) => json(status, { errors: [{ status: String(status), title, detail }] });

function paginate(items, url, path) {
  const params = url.searchParams;
  const size = params.has('page[size]') ? Number(params.get('page[size]')) : DEFAULT_PAGE_SIZE;
  if (!Number.isInteger(size) || size < 1 || size > MAX_PAGE_SIZE)
    return problem(400, 'Invalid Parameter', `page[size] must be an integer between 1 and ${MAX_PAGE_SIZE}`);

  const after = Number(params.get('page[after]') ?? 0);
  const page = items.slice(after, after + size);

  let next = null;
  if (after + size < items.length) {
    const nextParams = new URLSearchParams(params);
    nextParams.set('page[after]', String(after + size));
    next = `${url.origin}${PREFIX}${path}?${nextParams}`;
  }

  return json(200, { data: page, links: { prev: null, next } });
}

function filterTransactions(transactions, params) {
  const since = params.get('filter[since]');
  const until = params.get('filter[until]');
  const status = params.get('filter[status]');
  const category = params.get('filter[category]');
  const tag = params.get('filter[tag]');

  return transactions.filter((t) => {
    const createdAt = Date.parse(t.attributes.createdAt);
    return (!since || createdAt >= Date.parse(since))
      && (!until || createdAt < Date.parse(until))
      && (!status || t.attributes.status === status)
      && (!category || t.relationships.category.data?.id === category)
      && (!tag || t.relationships.tags.data.some((x) => x.id === tag));
  });
}

export function handle(dataset, url) {
  const u = typeof url === 'string' ? new URL(url) : url;
  if (!u.pathname.startsWith(PREFIX)) return problem(404, 'Not Found', u.pathname);
  const path = u.pathname.slice(PREFIX.length);
  const params = u.searchParams;

  if (path === 'util/ping') return json(200, { meta: { id: 'demo-ping', statusEmoji: '⚡️' } });

  if (path === 'accounts') {
    const type = params.get('filter[accountType]');
    const ownership = params.get('filter[ownershipType]');
    const accounts = dataset.accounts.filter((a) =>
      (!type || a.attributes.accountType === type) && (!ownership || a.attributes.ownershipType === ownership));
    return paginate(accounts, u, path);
  }

  if (path === 'savers') return paginate(dataset.savers, u, path);
  if (path === 'tags') return paginate(dataset.tags, u, path);

  if (path === 'categories') {
    const parent = params.get('filter[parent]');
    return json(200, {
      data: parent ? dataset.categories.filter((c) => c.relationships.parent.data?.id === parent) : dataset.categories,
    });
  }

  if (path === 'transactions') return paginate(filterTransactions(dataset.transactions, params), u, path);

  const byAccount = /^accounts\/([^/]+)\/transactions$/.exec(path);
  if (byAccount) {
    if (!dataset.accounts.some((a) => a.id === byAccount[1])) return problem(404, 'Not Found', 'No account');
    const own = dataset.transactions.filter((t) => t.relationships.account.data.id === byAccount[1]);
    return paginate(filterTransactions(own, params), u, path);
  }

  return problem(404, 'Not Found', `The demo API does not implement ${path}`);
}
