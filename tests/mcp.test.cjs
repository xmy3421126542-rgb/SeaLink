'use strict'
// Exercise real stdio processes against fake game files. No network or game is needed.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const os = require('node:os')
const path = require('node:path')
const { randomUUID } = require('node:crypto')
const { spawn, spawnSync } = require('node:child_process')
const { once } = require('node:events')
const { createInterface } = require('node:readline')
const { setTimeout: wait } = require('node:timers/promises')
const entry = path.resolve(__dirname, '../SeaLink/mcp.cjs')
const legacy = ['2025-11-25', '2025-06-18', '2025-03-26', '2024-11-05']
const modern = '2026-07-28'
const prefix = 'io.modelcontextprotocol/'
const identity = { name: 'sealink-test', version: '1' }
const metadata = {
  [prefix + 'protocolVersion']: modern,
  [prefix + 'clientInfo']: identity,
  [prefix + 'clientCapabilities']: {}
}
const read = 'sealink_read'
const control = 'sealink_control'

function isolated(title, hostArgs, run, fromEnv = false) {
  test(title, { timeout: 20000 }, async () => {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), 'sealink-mcp-'))
    const home = path.join(root, '模拟 世界')
    const file = name => path.join(home, 'link', name)
    fs.mkdirSync(file(''), { recursive: true })
    const uuid = randomUUID()
    const player = {
      online: true, binding: 'matched', multiplayer: false, version: '1.2.1', protocol: 1,
      minecraft: '1.21.1', loader: 'NeoForge', loaderVersion: '21.1.256',
      name: '测试 玩家', session: randomUUID(), dimension: 'minecraft:overworld', x: 1, y: 60, z: -2,
      hand: 'minecraft:stone', paused: false, control: false, menu: false, ready: false,
      private: 'not-for-sharing'
    }
    fs.writeFileSync(path.join(home, 'owner.txt'), '\ufeff' + player.name + '\r\n')
    fs.writeFileSync(path.join(home, 'owner.uuid'), uuid)
    const save = (name, body) => fs.writeFileSync(file(name + '.json'), JSON.stringify(body))
    let lastState
    const beat = extra => {
      lastState = extra
      save('status', { ...player, time: Date.now(), ...extra })
    }
    beat()
    const options = {
      cwd: root, windowsHide: true, env: { ...process.env, SEALINK_HOME: fromEnv ? home : root }
    }
    const child = spawn(process.execPath, [entry, ...(fromEnv ? [] : ['--home', home]), ...hostArgs], options)
    const closed = once(child, 'close')
    const lines = createInterface({ input: child.stdout })[Symbol.asyncIterator]()
    const collected = []
    let stderr = ''
    child.stderr.setEncoding('utf8')
    child.stderr.on('data', chunk => { stderr += chunk })
    let seq = 0
    function send(method, params, id) {
      child.stdin.write(JSON.stringify({ jsonrpc: '2.0', id, method, params }) + '\n')
    }
    async function receive() {
      const line = await lines.next()
      assert.equal(line.done, false, 'server terminated')
      collected.push(line.value)
      const parsed = JSON.parse(line.value)
      if (Array.isArray(parsed)) parsed.forEach(x => assert.equal(x.jsonrpc, '2.0'))
      else assert.equal(parsed.jsonrpc, '2.0')
      return parsed
    }
    async function rpc(method, params, id = ++seq) {
      send(method, params, id)
      const message = await receive()
      assert.equal(message.id, id)
      return message
    }
    async function init(version = legacy[0]) {
      const { result } = await rpc('initialize', {
        protocolVersion: version, capabilities: {}, clientInfo: identity
      })
      assert.equal(result.protocolVersion, legacy.includes(version) ? version : legacy[0])
      assert.deepEqual(result.capabilities, { tools: {} })
      assert.equal(result.serverInfo.name, 'sealink')
      send('notifications/initialized')
    }
    const call = (name, args, extra) => rpc('tools/call', { name, arguments: args, ...extra })
    const consume = async () => {
      for (let i = 0; i < 300 && !fs.existsSync(file('request.json')); i++) await wait(10)
      const q = JSON.parse(fs.readFileSync(file('request.json'), 'utf8'))
      fs.unlinkSync(file('request.json'))
      assert.equal(q.session, player.session)
      assert.equal(q.dimension, player.dimension)
      assert.equal(q.protocol, 1)
      return q
    }
    async function mock(name, args, response, expected = args.args || [], extra) {
      beat(lastState)
      const reply = call(name, args, extra)
      const q = await consume()
      assert.equal(q.op, args.op)
      assert.deepEqual(q.args, expected)
      save('reply', { id: q.id, ok: true, ...response, private: player.private, session: player.session })
      const result = (await reply).result
      assert(!result.isError, result.content[0].text)
      assert.equal(result.content[0].type, 'text')
      return JSON.parse(result.content[0].text)
    }
    const noRequest = () => assert(!fs.existsSync(file('request.json')), 'unexpected game request')
    try {
      await run({ child, init, send, receive, rpc, call, beat, player, mock, file, noRequest, consume, save })
      noRequest()
      child.stdin.end()
      assert.deepEqual(await closed, [0, null])
      assert.equal(stderr, '')
      for (const secret of [player.session, uuid, player.private, root])
        assert(!collected.join('\n').includes(secret), 'private data in response')
    } finally {
      if (child.exitCode === null && !child.killed) child.kill()
      await closed
      fs.rmSync(root, { recursive: true, force: true })
    }
  })
}

for (const version of [...legacy, '2000-01-01']) {
  isolated('legacy handshake ' + version, [], async ({ init, rpc, call, child, receive }) => {
    await init(version)
    assert.deepEqual((await rpc('ping')).result, {})
    const { tools } = (await rpc('tools/list')).result
    assert.deepEqual(tools.map(t => t.name), [read,'sealink_batch'])
    assert.deepEqual(tools[1].inputSchema.properties.op.enum, ['preview','inspect','progress'])
    assert.equal(tools[1].annotations.readOnlyHint,true)
    assert.equal(tools[0].annotations.readOnlyHint, true)
    assert.equal(tools[0].inputSchema.additionalProperties, false)
    const status = (await call(read, { op: 'status', fields: 'z,x' })).result
    assert.equal(status.content[0].text, '{"z":-2,"x":1}')
    assert.equal((await call(control, { op: 'move', args: ['left', 1] })).error.code, -32602)
    if (version === '2025-03-26') {
      child.stdin.write(JSON.stringify([
        { jsonrpc: '2.0', id: 201, method: 'ping' },
        { jsonrpc: '2.0', method: 'notifications/initialized' },
        { jsonrpc: '2.0', id: 202, method: 'tools/list' }
      ]) + '\n')
      const result = await receive()
      assert.deepEqual(result.map(r => r.id), [201, 202])
      assert.equal(result[1].result.tools[0].name, read)
    }
  }, true)
}

isolated('modern stateless discovery, version errors and inline calls', [], async ({ rpc, call, mock, player }) => {
  const meta = { _meta: metadata }
  const status = (await call(read, { op: 'status' }, meta)).result
  assert.equal(status.resultType, 'complete')
  assert.equal(JSON.parse(status.content[0].text).name, undefined)
  assert.equal(JSON.parse(status.content[0].text).multiplayer, false)
  assert.equal(JSON.parse(status.content[0].text).minecraft, '1.21.1')
  assert.equal(JSON.parse(status.content[0].text).loader, 'NeoForge')
  assert.equal(JSON.parse(status.content[0].text).loaderVersion, '21.1.256')
  const discovery = (await rpc('server/discover', meta, 'discover')).result
  assert.deepEqual(discovery.supportedVersions, [modern, ...legacy])
  assert.equal(discovery._meta[prefix + 'serverInfo'].name, 'sealink')
  assert.equal((await rpc('tools/list', meta)).result.tools[0].name, read)
  assert.equal((await rpc('ping', meta)).result.resultType, 'complete')
  const unknown = { ...metadata, [prefix + 'protocolVersion']: '2099-01-01' }
  const err = (await rpc('tools/list', { _meta: unknown })).error
  assert.equal(err.code, -32022)
  assert.deepEqual(err.data.supported, discovery.supportedVersions)
  assert.equal((await rpc('tools/list')).error.code, -32602)
  assert.equal((await rpc('server/discover', { _meta: { [prefix + 'protocolVersion']: modern } })).error.code, -32602)
  assert.equal((await rpc('unknown', meta)).error.code, -32601)
  const live = await mock(read, { op: 'ping', fields: 'name,x,y,z' }, { client: player }, [], meta)
  assert.deepEqual(live, { name: player.name, x: 1, y: 60, z: -2 })
})

isolated('read results, field projection and bounded search', [], async ({ init, mock, call, beat }) => {
  await init()
  beat({ control: true, ready: true })
  assert.equal((await call(control, { op: 'slot', args: [2] })).error.code, -32602)
  const state = { state: 'minecraft:stone' }
  assert.deepEqual(await mock(read, { op: 'read', args: [0, 60, '-1'] }, state), state)
  const slots = Array(9).fill('minecraft:stone 1')
  assert.deepEqual(await mock(read, { op: 'hotbar' }, { slots }), { slots })
  const matches = Array.from({ length: 12 }, (_, i) => [i, 0, 0].join(', '))
  const many = { matches, complete: true }
  const auto = await mock(read, { op: 'find', args: ['stone', 3] }, many, ['stone', 3, 8])
  assert.deepEqual(auto, { matches: matches.slice(0, 8), complete: false })
  const one = await mock(read, { op: 'find', args: ['minecraft:stone', 20, 1] }, many)
  assert.deepEqual(one, { matches: matches.slice(0, 1), complete: false })
  assert.deepEqual(await mock(read, { op: 'find', args: ['stone', 20, 96] }, many), many)
})

isolated('explicit startup opt-in, game consent, menu, revocation and stop', ['--allow-control'],
  async ({ init, rpc, call, mock, beat, file, noRequest }) => {
    await init()
    const tools = (await rpc('tools/list')).result.tools
    assert.deepEqual(tools.map(t => t.name), [read, control, 'sealink_batch'])
    assert.equal(tools[2].annotations.readOnlyHint,false)
    assert.equal(tools[1].annotations.readOnlyHint, false)
    const slot = { op: 'slot', args: [3] }
    const enabled = { control: true, ready: true }
    for (const state of [{}, { ...enabled, menu: true }, { ...enabled, ready: false }, { ...enabled, paused: true }]) {
      beat(state)
      assert.equal((await call(control, slot)).result.isError, true)
      noRequest()
    }
    beat(enabled)
    for (const marker of ['REVOKE', 'PAUSED']) {
      fs.writeFileSync(file(marker), '')
      assert.equal((await call(control, slot)).result.isError, true)
      noRequest()
      fs.unlinkSync(file(marker))
    }
    for (const [op, ...args] of [['slot', 3], ['look', 2.5, -90], ['move', 'jump', 20],
      ['place', 0, 60, -1], ['build', 0, 60, -1, 'minecraft:stone']]) {
      assert.deepEqual(await mock(control, { op, args }, {}), { ok: true })
    }
    beat({ paused: true })
    assert.deepEqual(await mock(control, { op: 'stop' }, {}), { ok: true })
  })

isolated('reject hidden operations, injected paths, malformed arguments and frames', ['--allow-control'],
  async ({ init, child, send, receive, rpc, call, beat, noRequest }) => {
    await init()
    beat({ control: true, ready: true })
    for (const input of [
      { op: 'move', args: ['jump', 1] }, { op: 'stop' }, { op: 'pause' }, { op: 'resume' },
      { op: 'status', fields: 'session' }, { op: 'status', fields: 'name,name' },
      { op: 'status', home: 'elsewhere' }, { op: 'status', args: ['--allow-control'] },
      { op: 'find', args: ['stone', 1, 97] }, { op: 'find', args: ['../owner.txt', 1] },
      { op: 'find', args: ['stone', 21] }, { op: 'hotbar', fields: 'x' }, { op: 'read', args: [{}, 2, 3] }
    ]) assert.equal((await call(read, input)).result.isError, true)
    for (const input of [
      { op: 'command', args: ['say hi'] }, { op: 'resume' }, { op: 'build', args: [0, 0, 0, 'minecraft:stone replace'] },
      { op: 'look', args: ['NaN', 0] }, { op: 'slot', args: [10] }, { op: 'move', args: ['left', 21] },
      { op: 'place', args: [1, 2, 3], file: 'other' }, { op: 'stop', fields: 'online' }
    ]) assert.equal((await call(control, input)).result.isError, true)
    assert.equal((await call(control, { op: 'stop' }, { home: 'other' })).error.code, -32602)
    send('tools/call', { name: control, arguments: { op: 'slot', args: [1] } })
    assert.deepEqual((await rpc('ping')).result, {})
    noRequest()
    child.stdin.write('not-json\n[]\n' + 'x'.repeat(65537) + '\n')
    assert.equal((await receive()).error.code, -32700)
    assert.equal((await receive()).error.code, -32600)
    assert.equal((await receive()).error.code, -32600)
    assert.deepEqual((await rpc('ping')).result, {})
  })

isolated('cancellation suppresses responses to a published call', [], async ({ init, send, consume, rpc, save }) => {
  await init()
  send('tools/call', { name: read, arguments: { op: 'hotbar' } }, 'cancel-me')
  const q = await consume()
  send('notifications/cancelled', { requestId: 'cancel-me' })
  assert.deepEqual((await rpc('ping')).result, {})
  save('reply', { id: q.id, ok: true, slots: [] })
  await wait(150)
  assert.deepEqual((await rpc('ping')).result, {})
})

const bulk = 'sealink_batch'
const sample = {op:'build',blocks:[[1,60,1,'minecraft:stone']]}
const grant = {control:true,ready:true,mode:'creative'}
isolated('inspection works without a grant and MCP read-only rejects every write path', [],
  async ({init,call,beat,consume,save,noRequest}) => {
    await init()
    beat(grant)
    for (const input of [sample,{op:'blueprint',file:'plan.nbt',origin:[0,0,0]}]) {
      assert.equal((await call(bulk,input)).result.isError,true)
      noRequest()
    }
    beat({control:false})
    const check = call(bulk,{op:'inspect',from:[0,60,0],to:[1,60,0]})
    for(let i=0;i<2;i++){
      const q=await consume()
      assert.equal(q.op,'read')
      assert.deepEqual(q.args,[i,60,0])
      save('reply',{id:q.id,ok:true,state:'Block{minecraft:stone}'})
    }
    assert.deepEqual(JSON.parse((await check).result.content[0].text),{ok:true,total:2,counts:{'minecraft:stone':2}})
  })

isolated('batch stops on grant or dimension changes, never reissues a block', ['--allow-control'],
  async ({init,call,beat,consume,save,noRequest,player}) => {
    await init()
    for(const change of [{session:randomUUID()},{dimension:'minecraft:the_nether'},{control:false},{menu:true}]){
      beat(grant)
      const running=call(bulk,sample)
      const q=await consume()
      assert.equal(q.op,'read')
      beat({...grant,...change})
      save('reply',{id:q.id,ok:true,state:'Block{minecraft:air}'})
      const result=(await running).result
      assert.equal(result.isError,true)
      assert.equal(JSON.parse(result.content[0].text).placed,0)
      assert(!result.content[0].text.includes(player.session))
      noRequest()
    }
  })

isolated('batch MCP progress, preflight, build and independent readback', ['--allow-control'],
  async ({init,send,receive,beat,consume,save,call}) => {
    await init()
    beat(grant)
    send('tools/call',{name:bulk,arguments:sample,_meta:{progressToken:'tracking'}},93)
    const start=await receive()
    assert.equal(start.method,'notifications/progress')
    assert.equal(start.params.progressToken,'tracking')
    for(const [op,state] of [['read','Block{minecraft:air}'],['build'],['read','Block{minecraft:stone}']]){
      const q=await consume()
      assert.equal(q.op,op)
      save('reply',{id:q.id,ok:true,state})
    }
    const end=await receive()
    assert.equal(end.params.progress,end.params.total)
    const final=await receive()
    assert.equal(final.id,93)
    assert.deepEqual(JSON.parse(final.result.content[0].text),{ok:true,total:1,placed:1,skipped:0,verified:1,failed:0})
    const progress=JSON.parse((await call(bulk,{op:'progress'})).result.content[0].text)
    assert.equal(progress.phase,'done')
    assert(!progress.active)
  })

isolated('cancelled batch releases its lock and sends no further writes', ['--allow-control'],
  async ({init,send,beat,consume,save,rpc,file,noRequest}) => {
    await init()
    beat(grant)
    send('tools/call',{name:bulk,arguments:sample},94)
    const q=await consume()
    send('notifications/cancelled',{requestId:94})
    assert.deepEqual((await rpc('ping')).result,{})
    save('reply',{id:q.id,ok:true,state:'Block{minecraft:air}'})
    for(let i=0;i<100 && fs.existsSync(file('batch.lock'));i++)await wait(10)
    assert(!fs.existsSync(file('batch.lock')))
    noRequest()
  })

test('reject malformed startup flags', () => {
  for (const args of [['--allow-control=true'], ['--home'], ['--home', '--allow-control'], ['--allow-control', '--allow-control']]) {
    const child = spawnSync(process.execPath, [entry, ...args], {
      windowsHide: true, encoding: 'utf8', timeout: 3000, env: { ...process.env, SEALINK_HOME: '' }
    })
    assert.equal(child.status, 2)
    assert.equal(child.stdout, '')
  }
})
