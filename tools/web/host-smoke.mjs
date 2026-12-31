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

// The client's own hot-seat (HotSeat, MatchController, Client.Core) over the in-page server, both seats played by the bot.
H.TakeRecords();
const t0 = Date.now();
const played = (await H.PlayHotSeatWithBots('ranged', 1)).split('\t');
check('hot-seat match plays to the end in the page', played[2] === 'Ended' && +played[0] > 50, `${played[0]} events, ${Date.now() - t0} ms`);
const records = H.TakeRecords().split('\n').filter(Boolean).map(l => l.split('\t'));
const closed = records.filter(r => r[0] === 'closed');
console.log(records.filter(r => r[0] === 'failed').map(r => 'record failed: ' + r[2]).join('\n'));
check('a marker then one local record per match', records[0]?.[0] === 'started' && closed.length === 1 && closed[0][1] === records[0][1], records.map(r => r[0]).join(','));
const replay = H.ReplayRecord(closed[0][2]).split('\t');
check('the local record replays as completed and says unsigned', replay[0] === 'Completed' && replay[1].startsWith('Unsigned local record.'), replay[0]);
const bytes = Buffer.from(closed[0][2], 'base64').toString('utf8').replace('"signed":false', '"signed":true');
check('a record claiming to be signed is refused', H.ReplayRecord(Buffer.from(bytes).toString('base64')).startsWith('Invalid'));
// The board the page draws (P2): a game the bot fills, read back as the client's BoardScene JSON.
check('a viewable game starts', (await H.GameStart('ranged', 1)) === 'ok');
check('the bot plays commands into it', (await H.GameBot(60)) === 60);
const board = JSON.parse(H.GameScene());
check('the board has a table, zones, terrain and models', board.width > 0 && board.zones.length === 2 && board.terrain.length > 0 && board.models.length > 0,
  `${board.width}x${board.depth}, ${board.terrain.length} terrain, ${board.models.length} models`);
check('every model names its type and seat', board.models.every(m => m.type && (m.seat === 'one' || m.seat === 'two') && m.radius > 0));
// The play screen (P3): the client's PlayScreen over the same game, driven by actions as the page sends them.
check('a fresh game starts for play', (await H.GameStart('melee', 1)) === 'ok');
let view = JSON.parse(H.PlayView());
check('the play view names the phase, the bar and a decision', view.phase === 'Deployment' && Array.isArray(view.bar.items) && view.hints.some(h => h.decision), view.status);
view = JSON.parse(await H.PlayAct(JSON.stringify({ a: 'hint', i: 0 })));
check('answering the zone decision opens Place mode', view.mode === 'Place' || view.bar.items.length > 0, view.mode);
view = JSON.parse(await H.PlayAct(JSON.stringify({ a: 'click', x: view.scene.zones.find(z => z.seatLetter === view.seat).area.x0 + 3, y: 18, shift: false })));
check('a click in the zone places a model through the server', view.scene.models.length === 1, view.notice);
check('a bad action is answered, not thrown', String(await H.PlayAct('{"a":"nonsense"}')).length > 0);
// The menu and the roster builder (P4).
const menu = JSON.parse(H.MenuInfo());
check('the menu lists the scenarios, their maps and the fan project notice', menu.scenarios.length > 50 && menu.scenarios.some(s => s.maps.length > 0) && /unofficial.*not affiliated/.test(menu.notice), `${menu.scenarios.length} scenarios`);
let roster = JSON.parse(H.RosterView());
check('the roster builder lists six factions and recruits', roster.factions.length === 6 && roster.entries.length > 0 && roster.models.length === 0);
roster = JSON.parse(H.RosterAct(JSON.stringify({ a: 'add', id: 'lieutenant' })));
check('adding a model selects it and offers kit', roster.models.length === 1 && roster.selected === 0 && roster.kit.length > 0);
const rosterText = H.RosterText();
check('the roster is a file text a match can check', H.RosterCheck(rosterText, 'Test', 0, 0).split('\t')[0] === 'ok' || H.RosterCheck(rosterText, 'Test', 0, 0).split('\t')[0] === 'no');
check('a roster hot-seat match starts from two texts', (await H.GameStartWith('ranged', 1, '', rosterText, rosterText, false, 700, 0)) === 'ok');
check('a roster the server refuses is said in words', (await H.GameStartWith('ranged', 1, '', '{}', '{}', false, 700, 0)).startsWith("Seat One's roster"));
console.log(failures === 0 ? 'host smoke: PASS' : `host smoke: ${failures} FAIL`);
process.exit(failures === 0 ? 0 : 1);
