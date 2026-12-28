'use strict'
// node --test tests/batch.test.cjs. All game traffic stays in the in-memory fixture.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const os = require('node:os')
const path = require('node:path')
const { ClientError } = require('../SeaLink/main.cjs')
const { runBatch, parseCommand, plan, readBlueprint } = require('../SeaLink/batch.cjs')

const stone = 'minecraft:stone', glass = 'minecraft:glass', log = 'minecraft:oak_log'
const block = id => 'Block{' + id + '}'
const air = block('minecraft:air')
const line = { op: 'build', boxes: [[1, 2, 3, 3, 2, 3, stone]] }
const control = { control: true }

function isolated(title, fn) {
  test(title, async () => {
    const home = fs.mkdtempSync(path.join(fs.realpathSync(os.tmpdir()), 'sealink-batch-'))
    try {
      const link = path.join(home, 'link'), blueprints = path.join(home, 'blueprints')
      fs.mkdirSync(link)
      fs.mkdirSync(blueprints)
      const status = { online: true, paused: false, ready: true, control: true, menu: false, mode: 'creative' }
      const world = new Map(), calls = []
      const client = {
        home, pins: 0, status: () => ({ ...status }),
        pin() {
          this.pins++
          return {
            async send(op, x, y, z, id) {
              const key = [x, y, z].join(',')
              calls.push({ op, key, id })
              const override = await client.hook?.(op, key, id)
              if (override !== undefined) return override
              if (status.paused) throw new ClientError('Paused')
              if (op === 'read') return { state: world.get(key) ?? air }
              if (op !== 'build' || !status.control) throw new ClientError('Unauthorized')
              if (world.has(key)) throw new ClientError('Occupied')
              world.set(key, block(id) + (id === log ? '[axis=y]' : ''))
              return { ok: true }
            }
          }
        }
      }
      const run = (req, opts) => runBatch(client, req, opts)
      await fn({ client, world, calls, status, link, blueprints, run,
        writes: () => calls.filter(c => c.op === 'build'), progress: () => run({ op: 'progress' }) })
    } finally {
      fs.rmSync(home, { recursive: true, force: true })
    }
  })
}

isolated('a single pin covers preflight, writes and verification, then replay is idempotent',
  async ({ run, client, world, calls, writes }) => {
    world.set('2,2,3', block(stone))
    const req = { ...line, blocks: [[-1, 4, 5, log]] }
    const result = await run(req, control)
    assert.deepEqual(result, { ok: true, total: 4, placed: 3, skipped: 1, verified: 4, failed: 0 })
    assert.equal(client.pins, 1)
    assert.deepEqual(calls.map(c => c.op), [...Array(4).fill('read'), ...Array(3).fill(['build', 'read']).flat()])
    assert.deepEqual(writes().map(c => c.key).sort(), ['-1,4,5', '1,2,3', '3,2,3'])
    assert.equal(world.get('-1,4,5'), block(log) + '[axis=y]')
    const again = await run(req, control)
    assert.deepEqual(again, { ok: true, total: 4, placed: 0, skipped: 4, verified: 4, failed: 0 })
    assert.equal(writes().length, 3)
  })

isolated('a conflict anywhere prevents every write and returns only bounded issue samples',
  async ({ world, run, writes, progress }) => {
    for (let i = 2; i <= 9; i++) world.set(i + ',2,3', block(glass))
    const before = new Map(world)
    const req = { op: 'build', boxes: [[9, 2, 3, 1, 2, 3, stone]] }
    const result = await run(req, control)
    assert.equal(result.ok, false)
    assert.equal(result.failed, 8)
    assert.equal(result.wouldPlace, 0)
    assert.equal(result.issues.length, 5)
    assert.deepEqual(world, before)
    assert.equal(writes().length, 0)
    const last = await progress()
    assert.equal(last.phase, 'stopped')
    assert.equal(last.active, false)
  })

isolated('axis and snowy properties must agree with the expected default state', async ({ run, world, writes }) => {
  const req = { op: 'build', blocks: [[0, 0, 0, log], [1, 0, 0, 'minecraft:grass_block']] }
  world.set('0,0,0', block(log) + '[axis=x]')
  world.set('1,0,0', block('minecraft:grass_block') + '[snowy=true]')
  assert.equal((await run(req, control)).failed, 2)
  world.set('0,0,0', block(log) + '[axis=y]')
  world.set('1,0,0', block('minecraft:grass_block') + '[snowy=false]')
  assert.equal((await run(req, control)).skipped, 2)
  assert.equal(writes().length, 0)
})

isolated('read-only previews and JSON blueprints resolve relative positions without leaking files',
  async ({ run, blueprints, status, world, writes }) => {
    const file = '蓝图 01.json'
    const blocks = [[0, 0, 0, stone]]
    const origin = [10, 80, -13]
    const req = { op: 'blueprint', file, origin }
    fs.writeFileSync(path.join(blueprints, file), '\uFEFF' + JSON.stringify(blocks))
    status.control = status.ready = false
    assert.equal((await run({ ...req, op: 'preview' })).wouldPlace, 1)
    assert.equal(writes().length, 0)
    await assert.rejects(run(req, control), ClientError)
    status.control = status.ready = true
    fs.writeFileSync(path.join(blueprints, file), JSON.stringify({ blocks, boxes: [[1, 1, 1, 0, 1, 1, glass]] }))
    const result = await run(req, control)
    assert.equal(result.verified, 3)
    assert.deepEqual([...world.keys()].sort(), ['10,80,-13', '10,81,-12', '11,81,-12'])
    await assert.rejects(run({ ...req, origin: [29999999, 0, 0] }, control), ClientError)
    assert.equal(writes().length, 3)
  })

isolated('host control, online status, player grant, creative mode and menu are checked before any IO',
  async ({ run, calls, status }) => {
    await assert.rejects(run(line), ClientError)
    for (const [key, denied] of Object.entries({
      online: false, paused: true, control: false, ready: false, mode: 'survival', menu: true
    })) {
      const original = status[key]
      status[key] = denied
      await assert.rejects(run(line, control), ClientError)
      status[key] = original
    }
    assert.deepEqual(calls, [])
  })

isolated('pause during construction stops subsequent placements, then replay checks existing work',
  async ({ run, client, status, writes, progress, world }) => {
    client.hook = (op, key, id) => {
      if (op !== 'build') return
      world.set(key, block(id))
      status.paused = true
      return { ok: true }
    }
    const stopped = await run(line, control)
    assert.equal(stopped.ok, false)
    assert.match(stopped.reason, /Paused/)
    assert.deepEqual(stopped.issues[0].at, [1, 2, 3])
    assert.equal(writes().length, 1)
    assert.equal((await progress()).active, false)
    status.paused = false
    client.hook = undefined
    const resumed = await run(line, control)
    assert.equal(resumed.skipped, 1)
    assert.equal(resumed.placed, 2)
    assert.equal(resumed.verified, 3)
    assert.equal(writes().length, 3)
  })

isolated('cancelling during preflight stops local execution before the first placement',
  async ({ client, run, writes, progress }) => {
    const controller = new AbortController()
    client.hook = () => { controller.abort() }
    const stopped = await run(line, { ...control, signal: controller.signal })
    assert.equal(stopped.ok, false)
    assert.equal(writes().length, 0)
    assert.equal((await progress()).phase, 'stopped')
  })

isolated('delayed visibility retries only reads, and mismatched placement aborts the remaining work',
  async ({ client, run, world, calls, writes }) => {
    let lag = 1
    client.hook = (op, key) => {
      if (op === 'read' && world.has(key)) {
        if (key === '1,2,3' && lag-- > 0) return { state: air }
        if (key === '2,2,3') return { state: block(glass) }
      }
    }
    const result = await run(line, control)
    assert.equal(result.ok, false)
    assert.equal(result.verified, 1)
    assert.deepEqual(result.issues[0].at, [2, 2, 3])
    assert.deepEqual(writes().map(c => c.key), ['1,2,3', '2,2,3'])
    assert.equal(calls.filter(c => c.key === '1,2,3' && c.op === 'read').length, 3)
  })

isolated('unacknowledged writes, unknown states and local exceptions fail without retries or sensitive text',
  async ({ client, run, writes, progress }) => {
    client.hook = op => op === 'build' ? { ok: false } : undefined
    assert.equal((await run(line, control)).ok, false)
    for (const hook of [() => ({ state: 'SECRET_MARKER' }), () => { throw new Error('SECRET_MARKER') }]) {
      client.hook = hook
      const result = await run(line, control)
      assert.equal(result.ok, false)
      assert.doesNotMatch(JSON.stringify(result), /SECRET_MARKER/)
      assert.equal((await progress()).active, false)
    }
    assert.equal(writes().length, 1)
  })

isolated('progress is pollable during execution, and a second batch cannot take the lock',
  async ({ run, progress, link }) => {
    assert.equal((await progress()).phase, 'idle')
    const phases = []
    const current = run(line, { ...control, progress: p => phases.push(p.phase) })
    const running = await progress()
    assert.equal(running.phase, 'preflight')
    assert.equal(running.active, true)
    await assert.rejects(run(line, control), /Another batch/)
    assert.equal((await current).ok, true)
    assert.deepEqual([...new Set(phases)], ['preflight', 'build', 'done'])
    assert.deepEqual(await progress(),
      { ok: true, phase: 'done', done: 3, total: 3, placed: 3, verified: 3, failed: 0, active: false })
    assert.deepEqual(fs.readdirSync(link), ['batch-progress.json'])
    fs.writeFileSync(path.join(link, 'batch-progress.json'), '{"phase":"SECRET_MARKER"}')
    await assert.rejects(progress(), /Cannot read batch progress/)
  })

isolated('inspect uses inclusive bounds, accepts reversed corners and optionally breaks down states',
  async ({ run, world, status, writes }) => {
    status.control = status.ready = false
    const req = { op: 'inspect', from: [1, 2, 0], to: [0, 1, 0] }
    world.set('1,2,0', block(log) + '[axis=x]')
    world.set('0,1,0', block(log) + '[axis=y]')
    world.set('0,2,0', 'Block{create:shaft}[axis=x,waterlogged=false]')
    assert.deepEqual(await run(req),
      { ok: true, total: 4, counts: { [log]: 2, 'create:shaft': 1, 'minecraft:air': 1 } })
    const detailed = await run({ ...req, states: true })
    assert.equal(detailed.counts[block(log) + '[axis=x]'], 1)
    assert.equal(detailed.counts[block(log) + '[axis=y]'], 1)
    assert.equal(writes().length, 0)
  })

isolated('inspection bounds the reply even when many distinct block types are present',
  async ({ run, world }) => {
    for (let i = 0; i < 36; i++) world.set(i + ',0,0', block('sandbox:type_' + i))
    const r = await run({ op: 'inspect', from: [0, 0, 0], to: [35, 0, 0] })
    assert.equal(Object.keys(r.counts).length, 32)
    assert.equal(r.other, 4)
    assert.equal(Object.values(r.counts).reduce((a, b) => a + b, r.other), r.total)
  })

isolated('paths, device names, invalid encodings, oversized or linked files cannot be used as blueprints',
  async ({ client, blueprints, run, calls }) => {
    for (const file of ['../a.json', '..\\a.json', 'NUL.json', 'com1.nbt', 'CON .json',
      '/a.json', 'a/b.json', 'C:\\a.json', 'a:ads.json', 'a.cjs', 'a.json\0', 'x'.repeat(120) + '.json']) {
      assert.throws(() => readBlueprint(client.home, file), /local blueprint filename/)
    }
    fs.mkdirSync(path.join(blueprints, 'folder.json'))
    const json = path.join(blueprints, 'plan.json')
    fs.writeFileSync(json, JSON.stringify([[0, 0, 0, stone]]))
    // Some Windows sandboxes prohibit hard links. Simulate only that stat
    // result there, restoring the original before any asynchronous operation.
    const stat = fs.fstatSync
    try {
      try {
        fs.linkSync(json, path.join(client.home, 'second-link'))
      } catch (e) {
        if (!['EACCES', 'EPERM', 'ENOTSUP', 'ENOSYS'].includes(e.code)) throw e
        fs.fstatSync = fd => Object.assign(stat(fd), { nlink: 2 })
      }
      assert.throws(() => readBlueprint(client.home, 'plan.json'), /size or link/)
    } finally {
      fs.fstatSync = stat
    }
    fs.writeFileSync(path.join(blueprints, 'bad.json'), Buffer.from([0xff]))
    fs.writeFileSync(path.join(blueprints, 'bad.nbt'), 'PRIVATE_MARKER')
    fs.writeFileSync(path.join(blueprints, 'empty.json'), '')
    fs.writeFileSync(path.join(blueprints, 'big.json'), Buffer.alloc(8 * 1024 * 1024 + 1))
    for (const file of ['folder.json', 'bad.json', 'bad.nbt', 'empty.json', 'big.json', 'missing.json']) {
      await assert.rejects(run({ op: 'blueprint', file, origin: [0, 0, 0] }, control),
        err => err instanceof ClientError && !err.message.includes(client.home) && !err.message.includes('PRIVATE_MARKER'))
    }
    assert.deepEqual(calls, [])
  })

isolated('reject unsafe materials, overlapping plans, out-of-range inputs and unexpected fields before IO',
  async ({ run, calls }) => {
    const one = [0, 0, 0, stone]
    for (const req of [null, {}, { ...line, file: 'a.json' }, { op: 'build' },
      { op: 'build', blocks: [one, one] }, { op: 'build', blocks: [one], boxes: [[0, 0, 0, 1, 0, 0, stone]] },
      { op: 'inspect', from: [0, 0, 0], to: [32, 31, 31] },
      { op: 'inspect', from: [0, 0, 0], to: [0, 0, 0], states: 'false' },
      { op: 'preview', boxes: [[0, 0, 0, 32768, 0, 0, stone]] },
      { op: 'progress', home: '../another-instance' }]) {
      await assert.rejects(run(req, control), ClientError)
    }
    for (const id of ['minecraft:tnt', 'minecraft:command_block', 'minecraft:air', 'create:shaft', 'stone', 4]) {
      assert.throws(() => plan({ blocks: [[0, 0, 0, id]] }), ClientError)
    }
    for (const xyz of [[30000000, 0, 0], [-30000000, 0, 0], [0, 2032, 0], [0, 0, NaN], [0, '1', 0], [0, 0.5, 1]]) {
      assert.throws(() => plan({ blocks: [[...xyz, stone]] }), ClientError)
    }
    assert.equal(plan({ boxes: [[0, 0, 0, 31, 31, 31, glass]] }).length, 32768)
    assert.deepEqual(calls, [])
  })

test('CLI parser handles inline JSON, relative blueprint origins, signed bounds and progress', () => {
  assert.deepEqual(parseCommand('batch', [JSON.stringify(line)]), line)
  assert.deepEqual(parseCommand('blueprint', ['a.nbt', '-1', '+20', '11']),
    { op: 'blueprint', file: 'a.nbt', origin: [-1, 20, 11] })
  assert.deepEqual(parseCommand('inspect', ['1', '0', '1', '-4', '1', '2']),
    { op: 'inspect', from: [1, 0, 1], to: [-4, 1, 2] })
  assert.deepEqual(parseCommand('progress', []), { op: 'progress' })
  assert.throws(() => parseCommand('batch', ['{invalid}']), ClientError)
  assert.throws(() => parseCommand('preview', ['a.nbt', '1.1', '2', '3']), ClientError)
  assert.throws(() => parseCommand('progress', ['unexpected']), ClientError)
})
