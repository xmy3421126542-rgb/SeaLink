'use strict'
// SeaLink Tools. Java Edition StructureTemplate files, including Create's .nbt exports.
// Read only the supported schema. Never deserialize generic NBT, entities, or scripts.
const { gunzipSync } = require('node:zlib')

const END = 0, INT = 3, STRING = 8, LIST = 9, COMPOUND = 10
const MAX_INPUT = 8 * 1024 * 1024
const MAX_INFLATED = 16 * 1024 * 1024
const MAX_SIDE = 512, MAX_PALETTE = 4096, MAX_ENTRIES = 131072, MAX_BUILD = 32768
const EMPTY = new Set(['minecraft:air', 'minecraft:cave_air', 'minecraft:void_air', 'minecraft:structure_void'])
const SNOWY_SOIL = new Set(['minecraft:grass_block', 'minecraft:mycelium', 'minecraft:podzol'])
const VERTICAL_WOOD = /^minecraft:(?:stripped_)?(?:(?:acacia|birch|cherry|dark_oak|jungle|mangrove|oak|pale_oak|spruce)_(?:log|wood)|(?:crimson|warped)_(?:stem|hyphae)|bamboo_block)$/

class StructureError extends Error {}
const invalid = '结构蓝图格式错误。 Invalid structure NBT.'
const tooBig = '结构蓝图超限。 Structure exceeds the supported limits.'
const entities = '不支持实体或方块实体。 Entities and block data are unsupported.'
const state = '无法还原方块属性。 Unsupported block state.'
function requireValid(ok, message = invalid) {
  if (!ok) throw new StructureError(message)
}

// Since block data, palette and dimensions can occur in any order, hold the
// coordinate/index records in a fixed-size typed array until the root is complete.
function decode(data) {
  let offset = 0
  function take(bytes) {
    requireValid(offset + bytes <= data.length)
    offset += bytes
    return offset - bytes
  }
  function byte() { return data[take(1)] }
  function int() { return data.readInt32BE(take(4)) }
  function text() {
    const length = data.readUInt16BE(take(2))
    requireValid(length <= 256, tooBig)
    // All supported tag names, IDs and state values are ASCII. Preserve high
    // bits to ensure that malformed modified UTF-8 cannot alias a valid key.
    const start = take(length)
    return data.toString('latin1', start, offset)
  }
  function list(type, member, limit) {
    requireValid(type === LIST && byte() === member)
    const n = int()
    requireValid(n > 0)
    requireValid(n <= limit, tooBig)
    return n
  }
  function triple(type) {
    requireValid(list(type, INT, 3) === 3)
    return [int(), int(), int()]
  }
  // The schema determines every permitted sub-reader. There is no recursive
  // traversal of untrusted tag types or allocation based on unchecked lengths.
  function fields(schema, error = invalid) {
    const result = Object.create(null)
    for (let type = byte(); type !== END; type = byte()) {
      const key = text()
      requireValid(Object.hasOwn(schema, key), error)
      requireValid(!Object.hasOwn(result, key))
      result[key] = schema[key](type)
    }
    return result
  }
  function string(type) {
    requireValid(type === STRING)
    return text()
  }
  function unsupportedData() { throw new StructureError(entities) }
  const properties = { axis: string, snowy: string }
  const paletteEntry = {
    Name: string,
    Properties(type) {
      requireValid(type === COMPOUND)
      return fields(properties, state)
    }
  }
  const entry = {
    pos: triple,
    state(type) {
      requireValid(type === INT)
      return int()
    },
    nbt: unsupportedData
  }
  const root = {
    DataVersion: entry.state,
    author: string,
    size: triple,
    entities(type) {
      requireValid(type === LIST)
      const element = byte()
      requireValid(element === COMPOUND || element === END, entities)
      requireValid(int() === 0, entities)
    },
    palettes() { throw new StructureError('不支持多调色板。 Multiple palettes are unsupported.') },
    palette(type) {
      const count = list(type, COMPOUND, MAX_PALETTE)
      const ids = []
      for (let i = 0; i < count; i++) {
        const { Name: id, Properties: props } = fields(paletteEntry, state)
        requireValid(typeof id === 'string' && /^minecraft:[a-z_]+$/.test(id),
          '只支持原版方块。 Expected a vanilla block ID.')
        if (props && Object.hasOwn(props, 'axis')) {
          requireValid(props.axis === 'y' && VERTICAL_WOOD.test(id), state)
        }
        if (props && Object.hasOwn(props, 'snowy')) {
          requireValid(props.snowy === 'false' && SNOWY_SOIL.has(id), state)
        }
        ids.push(id)
      }
      return ids
    },
    blocks(type) {
      const count = list(type, COMPOUND, MAX_ENTRIES)
      const rows = new Int32Array(count * 4)
      for (let i = 0; i < rows.length; i += 4) {
        const { pos, state } = fields(entry)
        requireValid(pos && state !== undefined)
        rows.set(pos, i)
        rows[i + 3] = state
      }
      return rows
    }
  }
  requireValid(byte() === COMPOUND)
  text() // Optional root name, never a path.
  const { size, palette, blocks: rows } = fields(root)
  requireValid(offset === data.length && size && palette && rows)
  requireValid(size.every(n => n > 0 && n <= MAX_SIDE), '尺寸需为 1–512。 Invalid structure dimensions.')
  const [sx, sy, sz] = size
  const seen = new Set(), blocks = []
  for (let i = 0; i < rows.length; i += 4) {
    const x = rows[i], y = rows[i + 1], z = rows[i + 2], index = rows[i + 3]
    requireValid(x >= 0 && x < sx && y >= 0 && y < sy && z >= 0 && z < sz,
      '蓝图坐标越界。 Block outside structure bounds.')
    requireValid(index >= 0 && index < palette.length)
    const key = (x * sy + y) * sz + z
    requireValid(!seen.has(key), '蓝图坐标重复。 Duplicate block position.')
    seen.add(key)
    const id = palette[index]
    if (EMPTY.has(id)) continue
    requireValid(blocks.length < MAX_BUILD, tooBig)
    blocks.push([x, y, z, id])
  }
  requireValid(blocks.length, '蓝图中没有可放置的方块。 Empty structure.')
  return { size, blocks }
}

// The caller validates the file path and applies the same block allowlist as
// for non-NBT batch builds before performing any game operations.
function parseStructure(buffer) {
  requireValid(Buffer.isBuffer(buffer))
  requireValid(buffer.length <= MAX_INPUT, tooBig)
  if (buffer[0] !== 0x1f || buffer[1] !== 0x8b) return decode(buffer)
  let raw
  try {
    raw = gunzipSync(buffer, { maxOutputLength: MAX_INFLATED })
  } catch {
    throw new StructureError('蓝图解压失败或超限。 Invalid or oversized gzip structure.')
  }
  return decode(raw)
}

module.exports = { parseStructure, StructureError }
