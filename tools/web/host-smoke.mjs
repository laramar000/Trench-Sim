// Smoke test for the in-page match host (docs/web.md): node tools/web/host-smoke.mjs <publish-dir> [content-dir]
// <publish-dir> is the output of `dotnet publish src/Web.Host -c Release -o <dir>`.
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const pub = path.resolve(process.argv[2] ?? 'pub');
const content = path.resolve(process.argv[3] ?? new URL('../../content', import.meta.url).pathname);
const { dotnet } = await import(pathToFileURL(path.join(pub, 'wwwroot/_framework/dotnet.js')).href);
const rt = await dotnet.create();
const FS = rt.Module.FS;
(function copy(src, dst) {
  try { FS.mkdir(dst); } catch { /* exists */ }
  for (const e of fs.readdirSync(src, { withFileTypes: true })) {
    if (e.isDirectory()) copy(path.join(src, e.name), `${dst}/${e.name}`);
    else FS.writeFile(`${dst}/${e.name}`, fs.readFileSync(path.join(src, e.name)));
  }
})(content, '/content');

const H = (await rt.getAssemblyExports(rt.getConfig().mainAssemblyName)).Host;
let failures = 0;
const check = (name, ok, note = '') => { console.log(`${ok ? 'PASS' : 'FAIL'} ${name} ${note}`); if (!ok) failures++; };
const lines = text => text.split('\n').filter(Boolean).map(l => { const i = l.indexOf('\t'); return { conn: +l.slice(0, i), msg: JSON.parse(l.slice(i + 1)) }; });
const send = (conn, m) => lines(H.Receive(conn, JSON.stringify({ v: 2, ...m })));

check('start', H.Start() === 'ok');
const created = send(1, { type: 'CreateMatch', scenario: 'ranged' });
const code = created.find(l => l.msg.code)?.msg.code;
check('create match', !!code && created[0].conn === 1, code);
const joined = send(2, { type: 'JoinMatch', code });
check('second seat welcomed', joined.some(l => l.conn === 2 && l.msg.type === 'Welcome'));
check('both seats get events', joined.some(l => l.conn === 1 && l.msg.type === 'EventPublished') && joined.some(l => l.conn === 2 && l.msg.type === 'EventPublished'));
const garbage = lines(H.Receive(3, 'not json'));
check('garbage is refused, not fatal', garbage.length === 1 && garbage[0].msg.type === 'Rejected', garbage[0]?.msg.type);
check('tick runs', typeof H.Tick() === 'string');
check('disconnect runs', typeof H.Disconnect(2) === 'string');
console.log(failures === 0 ? 'host smoke: PASS' : `host smoke: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
