'use strict'
// Run with node --test tests/cli.test.cjs. Never access a live game instance.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const os = require('node:os')
const path = require('node:path')
const { execFile, spawnSync } = require('node:child_process')
const { promisify } = require('node:util')
const { setTimeout: wait } = require('node:timers/promises')
const { make } = require('../SeaLink/main.cjs')
const runFile = promisify(execFile)
const tmp = fs.realpathSync(os.tmpdir())
const prefix = 'sealink-cli-'
test('offline launcher detection uses metadata and declines mismatches', () => {
  const { detectInstance } = require('../SeaLink/detect.cjs')
  const detect = p => detectInstance('\uFEFF'+JSON.stringify(p))
  assert.deepEqual(detect({ id:'renamed', clientVersion:'1.21.1', arguments:{game:[
    '--fml.mcVersion','1.21.1','--fml.neoForgeVersion','21.1.256'
  ]}}),{reason:'ok',mc:'1.21.1',loader:'NeoForge'})
  assert.deepEqual(detect({ inheritsFrom:'1.19.2', libraries:[{name:'net.minecraftforge:forge:1.19.2-43.5.0:universal'}] }),
    {reason:'ok',mc:'1.19.2',loader:'Forge'})
  assert.deepEqual(detect({libraries:[{name:'net.fabricmc:intermediary:1.21.10'},{name:'net.fabricmc:fabric-loader:0.18.4'}]}),
    {reason:'ok',mc:'1.21.10',loader:'Fabric'})
  assert.equal(detect({clientVersion:'1.21.1',inheritsFrom:'1.21.2'}).reason,'conflict')
  assert.equal(detect({minecraftVersion:'1.21',libraries:['net.neoforged:neoforge:21.0.167','net.fabricmc:fabric-loader:0.18.4']}).reason,'conflict')
  assert.equal(detect({clientVersion:'1.19.4'}).reason,'partial')
  assert.equal(detect({id:'my 1.21.1 Forge server'}).reason,'invalid')
  assert.equal(detectInstance('invalid').reason,'invalid')
})
const base = {
  version: '1.2.1', protocol: 1, name: '海 风-01', online: true, multiplayer: true, binding: 'matched',
  session: 'fake-test-session', dimension: 'minecraft:overworld', x: -1.25, y: 72, z: 0,
  paused: false, ready: false, control: false, menu: false, slot: 1, hand: 'minecraft:stone'
}
const writes = [
  ['look', -360, '+90.0'], ['slot', '9'], ['move', 'forward', 20],
  ['place', 0, 70, -1], ['build', 1, 70, -1, 'minecraft:stone']
]

function isolated(title, run) {
  test(title, async () => {
    const root = fs.mkdtempSync(path.join(tmp, prefix))
    try {
      const home = path.join(root, '测试 实例', 'SeaLink')
      const dir = path.join(home, 'link')
      const entry = path.join(home, 'main.cjs')
      fs.mkdirSync(dir, { recursive: true })
      fs.copyFileSync(path.join(__dirname, '../SeaLink/main.cjs'), entry)
      const file = name => path.join(dir, name)
      const owner = text => fs.writeFileSync(path.join(home, 'owner.txt'), text)
      const exists = name => fs.existsSync(file(name))
      const write = (name, value) => fs.writeFileSync(file(name + '.json'), JSON.stringify(value))
      const beat = extra => write('status', { ...base, time: Date.now(), ...extra })
      const read = name => JSON.parse(fs.readFileSync(file(name + '.json'), 'utf8'))
      const consume = () => {
        const q = read('request')
        fs.unlinkSync(file('request.json'))
        assert.match(q.id, /^[a-f0-9]{24}$/)
        assert.equal(q.protocol, 1)
        assert.equal(q.session, base.session)
        assert.equal(q.dimension, base.dimension)
        assert(Math.abs(q.time - Date.now()) < 3000)
        return q
      }
      const client = make(dir)
      async function mock([op, ...args], reply = { client: base }) {
        const sent = client.send(op, ...args)
        const q = consume()
        assert.equal(q.op, op)
        assert.deepEqual(q.args, args)
        await assert.rejects(client.send('ping'), /待处理/)
        write('reply', { id: q.id, ok: true, ...reply })
        const value = await sent
        assert(!('id' in value))
        assert(!JSON.stringify(value).includes(base.session))
        assert(!exists('client.lock'))
        return value
      }
      // Clear the inherited home, including in environments where a real instance is configured.
      const opts = (envHome = '') => ({
        cwd: root, env: { ...process.env, SEALINK_HOME: envHome }, encoding: 'utf8',
        timeout: 10000, windowsHide: true
      })
      function cli(args, envHome, expectedCode = 0) {
        const r = spawnSync(process.execPath, [entry, ...args], opts(envHome))
        assert.ifError(r.error)
        assert.equal(r.status, expectedCode, r.stderr || r.stdout)
        assert.equal(expectedCode ? r.stdout : r.stderr, '')
        const output = expectedCode ? r.stderr : r.stdout
        assert(!output.includes(root))
        assert(!output.includes(base.session))
        return output
      }
      async function cliRequest(args, respond) {
        beat()
        const result = runFile(process.execPath, [entry, ...args], opts())
        const until = Date.now() + 5000
        while (!exists('request.json') && result.child.exitCode === null && Date.now() < until) await wait(10)
        if (exists('request.json')) {
          const q = consume()
          write('reply', { id: q.id, ok: true, ...respond(q) })
        }
        return result
      }
      await run({ root, home, file, owner, exists, write, beat, read, consume, client, mock, cli, cliRequest })
      assert(!fs.readdirSync(dir).some(name => name.endsWith('.tmp')))
    } finally {
      assert.equal(path.dirname(root), tmp)
      assert(path.basename(root).startsWith(prefix))
      fs.rmSync(root, { recursive: true, force: true, maxRetries: 3 })
    }
  })
}

isolated('UTF-8 binding, Unicode code points, missing or damaged profile, mismatches', async t => {
  const { owner, client, beat } = t
  await assert.rejects(client.send('ping'), /owner.txt.*Ctrl\+F8/)
  fs.writeFileSync(path.join(t.home, 'owner.uuid'), '00000000-0000-4000-8000-000000000001')
  assert.throws(client.state, /备份并移走/)
  beat()
  for (const bad of [
    '', '   ', '\u3000', 'X'.repeat(65), '🌊'.repeat(65), '坏\n名字', 'xx\n\n',
    '\tBob', 'Bob\u0000', 'B\u007f', 'Bob\u0085', 'Bob\u202e', 'Bob\u2028', 'Bob\u2029',
    '\uFEFF\uFEFFBob', ' '.repeat(513) + base.name, Buffer.from([0xff, 0xfe, 0xc3])
  ]) {
    owner(bad)
    assert.throws(client.state, /备份并移走.*owner.txt.*owner.uuid/)
  }
  for (const name of [base.name, 'A name with spaces', '测试 123', '🌊'.repeat(64), 'é漢한글_7']) {
    owner('\uFEFF\u3000' + name + '  \r\n')
    beat({ name })
    assert.equal(client.status().name, name)
  }
  owner(' Test_User1\n')
  beat({ name: 'test_user1', version: '1.1.0', protocol: undefined, multiplayer: undefined })
  assert.equal(client.state().session, base.session)
  assert(!('session' in await client.send('status')))
  beat({ name: 'Other' })
  await assert.rejects(client.send('move', 'forward', 1), /不匹配/)
  beat({ name: 'Test_User1', binding: 'mismatch' })
  assert.throws(client.status, /不匹配/)
  beat({ online: false, binding: 'invalid' })
  assert.throws(client.state, /备份并移走/)
  assert(!t.exists('request.json'))
})

isolated('single player, remote multiplayer and protocol compatibility', async t => {
  t.owner(base.name)
  for (const multiplayer of [false, true]) {
    t.beat({ multiplayer })
    assert.equal(t.client.status().multiplayer, multiplayer)
    await t.mock(['ping'], { client: { ...base, multiplayer } })
  }
  t.beat({ version: '1.1.0', protocol: undefined, multiplayer: undefined })
  await t.mock(['hotbar'])
  t.beat({ protocol: 999 })
  assert.equal(t.client.status().protocol, 999)
  await assert.rejects(t.client.send('ping'), /Unsupported protocol/)
  assert(!t.exists('request.json'))
})

isolated('missing, corrupt, stale, future and offline heartbeats', async t => {
  t.owner(base.name)
  assert.throws(t.client.state, /心跳/)
  fs.writeFileSync(t.file('status.json'), '{broken')
  assert.throws(t.client.status, /心跳/)
  for (const time of [null, 'bad', Date.now() - 6000, Date.now() + 10000]) {
    t.beat({ time })
    assert.throws(t.client.state, /心跳/)
  }
  t.beat({ online: false, binding: 'offline', name: undefined, session: undefined, control: true })
  assert.equal(t.client.status().online, false)
  assert.equal(t.client.status().control, false)
  await assert.rejects(t.client.send('ping'), /未连接/)
  for (const extra of [{ session: '' }, { session: undefined }, { dimension: null }]) {
    t.beat(extra)
    await assert.rejects(t.client.send('ping'), /未连接/)
  }
})

isolated('CLI home precedence, spaces and Unicode paths, pretty/compact output, hidden fields', async t => {
  t.owner(base.name)
  t.beat({ nested: [{ session: 'private', value: 1 }], echo: 'test ' + base.session })
  const expected = t.client.status()
  assert.deepEqual(expected.nested, [{ value: 1 }])
  assert(!('session' in expected))
  const pretty = t.cli(['status'])
  assert.equal(pretty.trimEnd(), JSON.stringify(expected, null, 2))
  assert(!pretty.includes('private'))
  const compact = t.cli(['--compact', 'status'], t.home)
  assert.equal(compact.trimEnd(), JSON.stringify(expected))
  const wrong = path.join(t.root, '另一 实例')
  assert.match(t.cli(['status'], wrong, 1), /owner.txt/)
  t.beat()
  const relative = path.relative(t.root, t.home)
  const selected = t.cli(['status', '--home', relative, '--fields', 'name,x,y,z,crosshair'], wrong)
  assert.equal(selected.trimEnd(), JSON.stringify({ name: base.name, x: -1.25, y: 72, z: 0 }))
  assert.equal(t.cli(['--home=' + t.home, '--fields=control,menu', 'status'], wrong).trimEnd(),
    '{"control":false,"menu":false}')
  const fromEnv = t.cli(['--compact', 'pause'], wrong)
  assert.equal(fromEnv.trim(), '{"paused":true}')
  assert(fs.existsSync(path.join(wrong, 'link', 'REVOKE')))
  assert(!t.exists('PAUSED'))
  assert.deepEqual(JSON.parse(t.cli(['resume', '--home', wrong])), { paused: false })
  assert(!fs.existsSync(path.join(wrong, 'link', 'PAUSED')))
  assert.match(t.cli(['pause', '--home', path.join(t.home, 'owner.txt')], '', 1), /权限/)
  assert.match(t.cli(['--help']), /选项.*options[\s\S]*--fields[\s\S]*maxResults/)
  assert(!t.exists('request.json'))
})

isolated('default ping, fresh reply projection, simultaneous clients and safe errors', async t => {
  t.owner(base.name)
  const result = await t.cliRequest([], q => {
    assert.equal(q.op, 'ping')
    assert.deepEqual(q.args, [])
    assert.match(t.cli(['ping'], '', 1), /待处理/)
    return { session: base.session, client: base }
  })
  assert.equal(result.stderr, '')
  assert(!result.stdout.includes('session'))
  assert(!result.stdout.includes(t.root))
  const data = JSON.parse(result.stdout)
  assert.equal(data.client.name, base.name)
  assert.equal(data.ok, true)
  assert(!('id' in data))
  const projected = await t.cliRequest(['--fields', 'name,z,x,y', 'ping'], () => ({
    x: 900, client: { ...base, x: 12, y: 64, z: 32 }
  }))
  assert.equal(projected.stdout.trimEnd(), JSON.stringify({ name: base.name, z: 32, x: 12, y: 64 }))
  const compact = await t.cliRequest(['ping', '--compact'], () => ({ client: base }))
  assert.equal(compact.stdout.trimEnd(), JSON.stringify(data))
  for (const reason of ['leaked ' + base.session, t.root, 'unsafe\nerror']) {
    await assert.rejects(t.cliRequest(['ping'], () => ({ ok: false, reason })), err => {
      assert.equal(err.stdout, '')
      assert.equal(err.stderr.trim(), '游戏拒绝了请求。 Request rejected.')
      return true
    })
  }
})

isolated('reject invalid options and arguments before publishing or changing markers', async t => {
  t.owner(base.name)
  t.beat({ control: true, ready: true })
  for (const args of [
    ['status', '--fields', 'session'], ['ping', '--fields', 'x,session'], ['--fields=__proto__'],
    ['--fields=x,x'], ['--fields=x,'], ['--fields', 'constructor'], ['hotbar', '--fields', 'x'],
    ['--fields'], ['--home'], ['--home', '--compact'], ['--compact', '--compact'], ['--wat'],
    ['pause', 'extra'], ['state'], ['status', 'junk']
  ]) assert(t.cli(args, '', 1).trim())
  for (const args of [
    ['chat', '/test'], ['find', 'stone'], ['find', 'A B', 1], ['find', 'stone', 0],
    ['find', 'stone', 21], ['find', 'stone', 4, 97], ['find', 'stone', 4, 0], ['find', 'stone', 4, 1.2],
    ['find', 'stone', 4, 5, 6], ['look', NaN, 0], ['look', 'Infinity', -45], ['look', 360.1, 0],
    ['look', 10, -91], ['slot', 0], ['slot', 10], ['slot', '1.2'], ['read', 0, 0],
    ['move', 'run', 1], ['move', 'back', 21], ['move', 'forward', '0x1'], ['place', 0, {}, 0],
    ['read', 2147483648, 70, 0], ['build', 0, 0, 0, 'mod:block'], ['build', 0, 0, 0, 'minecraft:stone keep'],
    ['ping', 'x'], ['status', 'x'], ['hotbar', null], ['stop', undefined]
  ]) await assert.rejects(t.client.send(...args), /不支持|参数|用法|坐标|方块ID/)
  t.beat()
  await assert.rejects(t.client.send('find', 'a'.repeat(2049), 1), /2048/)
  await assert.rejects(t.client.send('find', 'a'.repeat(2000), 1), /2048/)
  assert(!t.exists('request.json') && !t.exists('client.lock') && !t.exists('PAUSED') && !t.exists('REVOKE'))
})

isolated('read-only by default, immediate pause/resume revocation, all ten operations', async t => {
  const { client, beat, mock, exists } = t
  t.owner(base.name)
  for (const control of [undefined, false, 'true', 1]) {
    beat({ control })
    for (const command of writes) await assert.rejects(client.send(...command), /只读/)
  }
  beat({ control: true, ready: true })
  client.pause()
  client.pause()
  assert(exists('PAUSED') && exists('REVOKE'))
  assert.equal(client.status().paused, true)
  await assert.rejects(client.send('read', 0, 70, 0), /已暂停/)
  await mock(['ping'])
  await mock(['stop'])
  client.resume()
  assert(!exists('PAUSED') && exists('REVOKE'))
  assert.equal(client.status().paused, false)
  assert.equal(client.status().control, false)
  assert.equal(client.status().ready, false)
  for (const command of writes) await assert.rejects(client.send(...command), /只读.*撤销授权/)
  assert(!exists('request.json'))
  await mock(['hotbar'])
  // Java acknowledges revocation before clearing the marker.
  beat()
  fs.unlinkSync(t.file('REVOKE'))
  await assert.rejects(client.send('slot', 1), /只读.*Ctrl\+F9/)
  beat({ paused: true })
  await assert.rejects(client.send('hotbar'), /已暂停/)
  beat()
  await mock(['read', 0, 70, 0])
  await mock(['find', 'minecraft:stone', '4'])
  await mock(['find', 'mod:thing/name_2', 20, 96])
  const limited = await mock(['find', 'stone', 1, '1'], { matches: ['a', 'b'], complete: true })
  assert.deepEqual(limited, { ok: true, matches: ['a'], complete: false })
  beat({ control: true, ready: true })
  for (const command of writes) await mock(command)
})

isolated('occupied slot, stale replies, session change and timeout preserve other clients’ files', async t => {
  t.owner(base.name)
  t.beat()
  t.write('request', { id: 'someone-else' })
  await assert.rejects(t.client.send('ping'), /待处理/)
  assert.equal(t.read('request').id, 'someone-else')
  assert(!t.exists('client.lock'))
  fs.unlinkSync(t.file('request.json'))
  t.write('reply', { ok: true, id: 'old-id' })
  const sent = t.client.send('hotbar')
  const q = t.consume()
  t.write('reply', { ok: false, id: q.id, reason: 'expired or session changed' })
  await assert.rejects(sent, /session changed/)
  assert(!t.exists('client.lock'))
  const lost = t.client.send('ping')
  const pending = t.read('request')
  fs.writeFileSync(t.file('client.lock'), 'other-client')
  await assert.rejects(lost, /结果未知/)
  assert.deepEqual(t.read('request'), pending)
  assert.equal(fs.readFileSync(t.file('client.lock'), 'utf8'), 'other-client')
})

isolated('example host filters tool schemas and rejects injected paths, commands or authorization', async t => {
  const script = path.join(__dirname, '../examples/local-tool.cjs')
  const options = { cwd: t.root, env: { ...process.env, SEALINK_HOME: t.home },
    encoding: 'utf8', timeout: 10000, windowsHide: true }
  const toolCall = (name, args) => JSON.stringify({
    type: 'function', id: 'call_01', function: { name, arguments: JSON.stringify(args) }
  })
  function invoke(input, flags = [], code = 0) {
    const p = spawnSync(process.execPath, [script, ...flags], { ...options, input })
    assert.ifError(p.error)
    assert.equal(p.status, code, p.stderr)
    assert(!p.stdout.includes(t.root) && !p.stderr.includes(t.root))
    assert(!p.stdout.includes(base.session))
    if (code) return assert.equal(p.stdout, '')
    const result = JSON.parse(p.stdout)
    if (flags.includes('--tools')) return result
    assert.equal(result.role, 'tool')
    assert.equal(result.tool_call_id, 'call_01')
    return JSON.parse(result.content)
  }
  t.owner(base.name)
  t.beat()
  const read = 'sealink_read'
  const control = 'sealink_control'
  const enabled = ['--allow-control']
  const { readTool, controlTool } = require('../SeaLink/mcp.cjs')
  assert.deepEqual(invoke('', ['--tools']).map(v => v.function.name), [read,'sealink_batch'])
  const schemas = invoke('', ['--tools', ...enabled])
  assert.deepEqual(schemas.map(v => v.function.name), [read, control,'sealink_batch'])
  assert(schemas[2].function.parameters.properties.op.enum.includes('blueprint'))
  assert.match(invoke(toolCall('sealink_batch',{op:'blueprint',file:'test.nbt',origin:[0,0,0]})).error,/allow-control/)
  for (const [i, spec] of [readTool, controlTool].entries()) {
    const params = schemas[i].function.parameters
    assert.deepEqual(params.properties.op.enum, spec.inputSchema.properties.op.enum)
    assert.equal(params.additionalProperties, false)
  }
  t.beat()
  assert.equal(invoke(toolCall(read, { op: 'status' })).online, true)
  const merged = JSON.parse(toolCall(read, { op: 'status' }))
  t.beat()
  assert.equal(invoke(JSON.stringify({ ...merged, index: 0 })).online, true)
  invoke(JSON.stringify({ ...merged, index: -1 }), [], 1)
  assert.match(invoke(toolCall(control, { op: 'slot', args: [1] }), enabled).error, /Control inactive/)
  t.beat({ control: true, ready: true })
  assert.match(invoke(toolCall(control, { op: 'slot', args: [1] })).error, /unavailable/)
  for (const invalid of [
    toolCall(read, { op: 'slot', args: [1] }), toolCall('exec', { op: 'ping' }),
    toolCall(read, { op: 'status', home: t.home }), toolCall(read, { op: '--allow-control' }),
    toolCall(read, { op: 'find', args: ['../owner.txt', 3] }),
    toolCall(read, { op: 'find', args: ['minecraft:stone && echo fail', 4] }),
    toolCall(control, { op: 'pause' }), toolCall(control, { op: 'move', args: ['forward', 21] })
  ]) assert(invoke(invalid, enabled).error)
  invoke('bad json', [], 1)
  invoke('x'.repeat(16385), [], 1)
  invoke('', ['--home', t.home], 1)
  assert(!t.exists('request.json') && !t.exists('PAUSED'))
  t.beat({ control: true, ready: true })
  const result = runFile(process.execPath, [script, ...enabled], options)
  result.child.stdin.end(toolCall(control, { op: 'slot', args: [2] }))
  const until = Date.now() + 5000
  while (!t.exists('request.json') && result.child.exitCode === null && Date.now() < until) await wait(10)
  if (t.exists('request.json')) {
    const q = t.consume()
    assert.equal(q.op, 'slot')
    assert.deepEqual(q.args, [2])
    t.write('reply', { id: q.id, ok: true, session: base.session })
  }
  const out = await result
  assert.deepEqual(JSON.parse(out.stdout), { role: 'tool', tool_call_id: 'call_01', content: '{"ok":true}' })
})

isolated('config prints absolute paths and only enables control on request', async t => {
  const script = path.join(__dirname, '../SeaLink/config.cjs')
  const opts = { encoding: 'utf8', cwd: t.root, windowsHide: true, env: { ...process.env, SEALINK_HOME: t.home } }
  for (const flags of [[], ['--allow-control']]) {
    const result = spawnSync(process.execPath, [script, ...flags], opts)
    assert.equal(result.status, 0, result.stderr)
    assert.deepEqual(JSON.parse(result.stdout).mcpServers.sealink, {
      command: process.execPath, args: [path.join(path.dirname(script), 'mcp.cjs'), '--home', path.resolve(t.home), ...flags]
    })
  }
  const bad = spawnSync(process.execPath, [script, '--bad'], opts)
  assert.equal(bad.status, 2)
  assert.equal(bad.stdout, '')
})
