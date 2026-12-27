// Starts the whole shop for the browser tests in this folder: a throw-away database, the real web app and worker, and a small
// stand-in for Razorpay. Needs .NET, PostgreSQL (SHOP_TEST_PG, else postgres/postgres on this computer) and "npm run build".
import { spawn, execFileSync } from 'node:child_process';
import { createHmac, pbkdf2Sync, randomBytes, randomUUID } from 'node:crypto';
import { mkdirSync, mkdtempSync, openSync, rmSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const root = resolve(import.meta.dirname, '../../..');
const pg = new URL(process.env.SHOP_TEST_PG ?? 'postgres://postgres:postgres@localhost:5432/postgres');
const name = `shop_full_${process.pid}`;
const sql = (text, db = name) => execFileSync('psql', ['-qAt', '-v', 'ON_ERROR_STOP=1', '-h', pg.hostname, '-p', pg.port || '5432', '-U', pg.username, '-d', db, '-c', text], { env: { ...process.env, PGPASSWORD: pg.password }, encoding: 'utf8' }).trim();
const folder = mkdtempSync(join(tmpdir(), 'shop-full-'));
const SECRET = 'stand-in-secret';

// Razorpay, as far as the shop uses it. POST /pay stands for the buyer who pays in the window.
const [orders, payments] = [new Map(), new Map()];
createServer(async (q, a) => {
  let body = '';
  for await (const part of q) body += part;
  const json = body ? JSON.parse(body) : {};
  const [, , kind, id, act] = new URL(q.url, 'http://x').pathname.split('/');
  const say = (data, status = 200) => { a.writeHead(status, { 'content-type': 'application/json' }); a.end(JSON.stringify(data)); };
  if (q.url === '/v1/pay') {
    const pay = { id: `pay_${randomUUID().slice(0, 14).replace(/-/g, '')}`, order_id: json.order, status: 'captured', amount: orders.get(json.order)?.amount, currency: 'INR', method: 'upi' };
    payments.set(pay.id, pay);
    return say({ razorpay_order_id: json.order, razorpay_payment_id: pay.id, razorpay_signature: createHmac('sha256', SECRET).update(`${json.order}|${pay.id}`).digest('hex') });
  }
  if (kind === 'orders' && !id) { const order = { id: `order_${randomUUID().slice(0, 14).replace(/-/g, '')}`, amount: json.amount }; orders.set(order.id, order); return say(order); }
  if (kind === 'orders' && act === 'payments') return say({ items: [...payments.values()].filter(p => p.order_id === id) });
  if (kind === 'payments' && !id) return say({ items: [] });
  if (kind === 'payments' && act === 'refund') return say({ id: `rfnd_${id.slice(4)}`, payment_id: id, status: 'processed', amount: json.amount });
  if (kind === 'payments' && payments.has(id)) return say(payments.get(id));
  return say({ error: { description: 'Not found' } }, 404);
}).listen(4180);

sql(`CREATE DATABASE ${name}`, 'postgres');
const env = {
  ...process.env, ASPNETCORE_ENVIRONMENT: 'Production', DOTNET_ENVIRONMENT: 'Production', ASPNETCORE_URLS: 'http://localhost:4181',
  ConnectionStrings__Default: `Host=${pg.hostname};Port=${pg.port || 5432};Database=${name};Username=${pg.username};Password=${pg.password}`,
  Files__Root: join(folder, 'files'), DataProtection__KeysPath: join(folder, 'keys'), Setup__CodePath: join(folder, 'code.txt'), Ai__Provider: 'Fake', Shop__Path: join(root, 'ecommerce/web/dist'), Shop__StrictPerMinute: '100000',
  Shop__razorpay__Enabled: 'true', Shop__razorpay__KeyId: 'rzp_test_standin', Shop__razorpay__KeySecret: SECRET, Shop__razorpay__WebhookSecret: 'stand-in-webhook', Shop__razorpay__BaseUrl: 'http://localhost:4180/v1/',
};
// What the web app and the worker say, to read after a failure (GitHub prints it).
mkdirSync(join(import.meta.dirname, '../full-logs'), { recursive: true });
const running = [];
const run = project => { const log = openSync(join(import.meta.dirname, `../full-logs/${project}.log`), 'w'); const p = spawn('dotnet', ['run', '--no-launch-profile', ...(process.env.SHOP_TEST_BUILT ? ['--no-build'] : []), '--project', join(root, 'src', project)], { env, stdio: ['ignore', log, 'inherit'], detached: true }); running.push(p); return p; };
const stop = () => {
  for (const p of running) try { process.kill(-p.pid); } catch { /* it has ended */ }
  setTimeout(() => { try { sql(`DROP DATABASE IF EXISTS ${name} WITH (FORCE)`, 'postgres'); } catch { /* the server is gone */ } rmSync(folder, { recursive: true, force: true }); process.exit(); }, 1500);
};
process.on('SIGINT', stop);
process.on('SIGTERM', stop);

run('BookStudio.Web');
for (let i = 0; ; i++) {
  try { if ((await fetch('http://localhost:4181/api/v1/shop')).ok) break; } catch { /* not yet */ }
  if (i > 240) { console.error('The web app did not start.'); stop(); break; }
  await new Promise(r => setTimeout(r, 500));
}
// The first Super Admin comes from Book Studio's own sign-in (StudioDoor.cs), which has its own tests. Here the account is written directly, with ASP.NET's password format.
const salt = randomBytes(16);
const head = Buffer.alloc(13);
[head[0]] = [1];
head.writeUInt32BE(2, 1); head.writeUInt32BE(100_000, 5); head.writeUInt32BE(16, 9);
const hash = Buffer.concat([head, salt, pbkdf2Sync('full-stack-password', salt, 100_000, 32, 'sha512')]).toString('base64');
const columns = { Id: 'owner', UserName: 'owner@shop.test', NormalizedUserName: 'OWNER@SHOP.TEST', Email: 'owner@shop.test', NormalizedEmail: 'OWNER@SHOP.TEST', DisplayName: 'The Owner', PasswordHash: hash, SecurityStamp: 'START' };
sql(`INSERT INTO shop."Users" (${Object.keys(columns).map(c => `"${c}"`)}, "EmailConfirmed", "PhoneNumberConfirmed", "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount", "Blocked", "IsStaff", "CreatedAt") VALUES (${Object.values(columns).map(v => `'${v}'`)}, true, false, false, true, 0, false, true, now())`);
sql('INSERT INTO shop."UserRoles" ("UserId", "RoleId") SELECT \'owner\', "Id" FROM shop."Roles" WHERE "Name" = \'Super Admin\'');
run('BookStudio.Worker');
createServer((q, a) => a.end('ready')).listen(4182);
console.log('ready');
