'use strict'
// node --test tests/structure.test.cjs    No game, account or external files.
const assert = require('node:assert/strict')
const test = require('node:test')
const { gzipSync } = require('node:zlib')
const { parseStructure, StructureError } = require('../SeaLink/structure.cjs')

// Small Java-edition NBT writer for independent, in-memory fixtures.
const join = (...fields) => Buffer.concat(fields)
const tag = n => Buffer.from([n])
const int = n => { const b = Buffer.alloc(4); b.writeInt32BE(n); return b }
function text(s) {
  const b = Buffer.from(s), len = Buffer.alloc(2)
  len.writeUInt16BE(b.length)
  return join(len, b)
}
const field = (type, key, value) => join(tag(type), text(key), value)
const list = (key, type, items) => field(9, key, join(tag(type), int(items.length), ...items))
const triple = (key, xyz) => list(key, 3, xyz.map(int))
const compound = (...entries) => join(...entries, tag(0))
const root = (...entries) => field(10, '', compound(...entries))
function material(id = 'minecraft:stone', properties = {}) {
  const attrs = Object.entries(properties).map(([k, v]) => field(8, k, text(v)))
  return compound(field(8, 'Name', text(id)), field(10, 'Properties', compound(...attrs)))
}
function row(pos = [0, 0, 0], index = 0, ...extras) {
  return compound(field(3, 'state', int(index)), ...extras, triple('pos', pos))
}
function fixture({ size = [1, 1, 1], palette = [material()], rows = [row()], extra = [] } = {}) {
  return root(list('blocks', 10, rows), ...extra, list('palette', 10, palette),
    triple('size', size), field(3, 'DataVersion', int(3955)))
}
const rejected = input => assert.throws(() => parseStructure(input), StructureError)

test('raw and gzip Java structures preserve positions, order, size and supported default state', () => {
  const nbt = fixture({
    size: [3, 5, 2],
    palette: [material(), material('minecraft:oak_log', { axis: 'y' }),
      material('minecraft:air'), material('minecraft:structure_void'),
      material('minecraft:cave_air'), material('minecraft:void_air')],
    rows: [row([2, 4, 1], 1), row(), row([0, 0, 1], 2),
      row([0, 1, 0], 3), row([0, 2, 0], 4), row([0, 3, 0], 5)],
    extra: [list('entities', 0, [])]
  })
  for (const bytes of [nbt, gzipSync(nbt)]) {
    assert.deepEqual(parseStructure(bytes), {
      size: [3, 5, 2],
      blocks: [[2, 4, 1, 'minecraft:oak_log'], [0, 0, 0, 'minecraft:stone']]
    })
  }
})

test('plain Name palette and empty entity list work regardless of tag order', () => {
  const data = root(triple('size', [1, 1, 1]), list('entities', 10, []),
    list('palette', 10, [compound(field(8, 'Name', text('minecraft:oak_planks')))]),
    list('blocks', 10, [compound(triple('pos', [0, 0, 0]), field(3, 'state', int(0)))]))
  assert.equal(parseStructure(data).blocks[0][3], 'minecraft:oak_planks')
})

test('terrain structures allow default grass state only on snowy soil blocks', () => {
  const snow = (id, snowy) => fixture({ palette: [material(id, { snowy })] })
  assert.equal(parseStructure(snow('minecraft:grass_block', 'false')).blocks[0][3], 'minecraft:grass_block')
  rejected(snow('minecraft:grass_block', 'true'))
  rejected(snow('minecraft:stone', 'false'))
})

test('fail closed on entities, block data, multiple palettes and unrepresentable properties', () => {
  rejected(fixture({ extra: [list('entities', 10, [compound()])] }))
  rejected(fixture({ rows: [row([0, 0, 0], 0, field(10, 'nbt', compound()))] }))
  rejected(fixture({ extra: [list('palettes', 9, [])] }))
  for (const block of [
    material('minecraft:oak_log', { axis: 'z' }),
    material('minecraft:stone', { axis: 'y' }),
    material('minecraft:oak_stairs', { facing: 'north' }),
    material('minecraft:air'), material('create:shaft'), material('stone'),
    material('minecraft:../../secret'), material('minecraft:stone\n')
  ]) rejected(fixture({ palette: [block] }))
})

test('reject invalid dimensions, duplicate positions including skipped air, and illegal palette indices', () => {
  for (const size of [[0, 1, 1], [1, 1, 513], [1, -4, 1], [1, 2], [1, 1, 1, 1]]) {
    rejected(fixture({ size }))
  }
  for (const rows of [[], [row([-1, 0, 0])], [row([1, 0, 0])], [row(), row()],
    [row([0, 0, 0], -1)], [row([0, 0, 0], 1)], [compound(field(3, 'state', int(0)))],
    [compound(triple('pos', [0, 0, 0]))]]) rejected(fixture({ rows }))
  rejected(fixture({ palette: [material(), material('minecraft:air')],
    rows: [row(), row([0, 0, 0], 1)] }))
})

test('NBT shape, type, depth, truncation and lengths are bounded', () => {
  const data = fixture()
  for (let i = 0; i < data.length; i++) rejected(data.subarray(0, i))
  rejected(join(data, tag(0)))
  rejected(fixture({ extra: [triple('size', [1, 1, 1])] }))
  rejected(fixture({ extra: [field(10, '__proto__', compound())] }))
  let deep = compound()
  for (let i = 0; i < 128; i++) deep = compound(field(10, 'Properties', deep))
  rejected(root(list('palette', 10, [deep])))
  rejected(root(field(9, 'blocks', join(tag(10), int(0x7fffffff)))))
  rejected(root(field(9, 'blocks', join(tag(10), int(-1)))))
  rejected(root(field(9, 'palette', join(tag(10), int(4097)))))
  rejected(root(field(10, 'blocks', compound())))
  rejected(null)
  rejected('some/path.nbt')
  rejected(Buffer.alloc(8 * 1024 * 1024 + 1))
  rejected(gzipSync(data).subarray(0, 10))
  const bomb = gzipSync(Buffer.alloc(16 * 1024 * 1024 + 1), { level: 1 })
  assert.throws(() => parseStructure(bomb), /oversized gzip/)
})

test('errors never echo untrusted data', () => {
  const token = 'PRIVATE_MARKER_DO_NOT_ECHO'
  const data = fixture({ palette: [material(token)] })
  assert.throws(() => parseStructure(data), err => err instanceof StructureError && !err.message.includes(token))
})

test('the 32,768-block cap applies to placements after skipping air', () => {
  const cube = row()
  const rows = Array.from({ length: 32768 }, (_, i) => {
    const record = Buffer.from(cube)
    record.writeInt32BE(i % 32, record.length - 13)
    record.writeInt32BE((i >> 5) % 32, record.length - 9)
    record.writeInt32BE(i >> 10, record.length - 5)
    return record
  })
  const data = { size: [33, 32, 32], palette: [material(), material('minecraft:air')], rows }
  rows.push(row([32, 0, 0], 1))
  assert.equal(parseStructure(fixture(data)).blocks.length, 32768)
  rows.push(row([32, 0, 1]))
  assert.throws(() => parseStructure(fixture(data)), /exceeds/)
})
