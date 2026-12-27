// The way to the shop's server. The server decides everything that matters: prices, stock, who may see what.
const BASE = '/api/v1';

/** What went wrong, in the server's words. field: the form field it is about. */
export class ApiError extends Error {
  constructor(message, status, field) { super(message); this.status = status; this.field = field; }
}

export async function call(path, { method, body, form } = {}) {
  let answer;
  try {
    answer = await fetch(BASE + path, {
      method: method ?? (body !== undefined || form ? 'POST' : 'GET'),
      headers: { 'X-Requested-With': 'shop', ...(body !== undefined && { 'Content-Type': 'application/json' }) },
      body: form ?? (body === undefined ? undefined : JSON.stringify(body)),
      credentials: 'same-origin',
    });
  } catch {
    throw new ApiError('We can’t reach the shop. Check your internet and try again.', 0);
  }
  if (answer.status === 204) return null;
  const json = (answer.headers.get('content-type') ?? '').includes('json');
  const data = json ? await answer.json().catch(() => null) : null;
  if (!answer.ok) throw new ApiError(data?.detail ?? 'Something went wrong. Please try again in a minute.', answer.status, data?.field);
  if (!json) throw new ApiError('The shop’s server isn’t here.', 0); // a page without a server, such as a preview
  return data;
}
export const post = (path, body = {}) => call(path, { body });
export const put = (path, body = {}) => call(path, { method: 'PUT', body });
export const drop = path => call(path, { method: 'DELETE' });
export const link = path => BASE + path;

/** Everything on sale. The list comes in pages. */
export async function catalogue() {
  const all = [];
  for (let page = 1; page <= 10; page++) {
    const part = await call(`/products?size=100&page=${page}`);
    all.push(...part.items);
    if (all.length >= part.total) break;
  }
  return all;
}

let razorpay;
/** Loads Razorpay's own payment window, only when somebody pays. */
export const paymentWindow = () => (razorpay ??= new Promise((done, failed) => {
  const script = document.createElement('script');
  script.src = 'https://checkout.razorpay.com/v1/checkout.js';
  script.onload = () => done(window.Razorpay);
  script.onerror = () => { razorpay = undefined; script.remove(); failed(new ApiError('The payment window didn’t open. Check your internet and try again.', 0)); };
  document.head.append(script);
}));
