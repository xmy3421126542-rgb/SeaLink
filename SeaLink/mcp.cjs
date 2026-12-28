'use strict'
// Local stdio only. Only the process owner can choose the instance and expose control.
const path = require('node:path')
const { make, ClientError, publicFields } = require('./main.cjs')
const { runBatch } = require('./batch.cjs')

const current = '2026-07-28'
const legacy = ['2025-11-25', '2025-06-18', '2025-03-26', '2024-11-05']
const supportedVersions = [current, ...legacy]
const prefix = 'io.modelcontextprotocol/'
const serverInfo = { name: 'sealink', version: '1.3.0-beta' }
const capabilities = { tools: {} }
const defaults = 'minecraft,loader,loaderVersion,online,multiplayer,paused,control,ready,dimension,x,y,z,hand'
const reads = ['status', 'ping', 'read', 'hotbar', 'find']
const writes = ['look', 'slot', 'move', 'place', 'build', 'stop']
const object = v => v !== null && typeof v === 'object' && !Array.isArray(v)
const scalar = v => typeof v === 'string' || Number.isFinite(v) || typeof v === 'boolean'
const requestId = v => typeof v === 'string' || Number.isSafeInteger(v)

function tool(name, description, operations, readOnlyHint) {
  const properties = {
    op: { type: 'string', enum: operations },
    args: { type: 'array', items: { anyOf: [{ type: 'number' }, { type: 'string' }] }, maxItems: readOnlyHint ? 3 : 4 }
  }
  if (readOnlyHint) properties.fields = { type: 'string' }
  return {
    name, description,
    inputSchema: { type: 'object', properties, required: ['op'], additionalProperties: false },
    annotations: { readOnlyHint }
  }
}

const readTool = tool('sealink_read',
  'Minecraft. status or live ping: optional fields CSV, e.g. x,y,z,hand. hotbar. read [x,y,z]. find [block,radius 1..20,limit 1..96 (default 8)].',
  reads, true)
const controlTool = tool('sealink_control',
  'Player consent required. look [yaw,pitch], slot [1..9], move [forward/back/left/right/jump,1..20 ticks], place [x,y,z], build [x,y,z,minecraft:id] creative OP. stop ends movement. Verify changes.',
  writes, false)

function batchTool(control) {
  const xyz = { type:'array', items:{type:'integer'}, minItems:3, maxItems:3 }
  const rows = n => ({ type:'array', maxItems:32768, items:{type:'array',minItems:n,maxItems:n,items:{type:['integer','string']}} })
  const ops = ['preview','inspect','progress']
  if (control) ops.push('build','blueprint')
  return {
    name:'sealink_batch',
    description:'Inspect from..to inclusive, states optional. Preview blocks [x,y,z,id], boxes [x1,y1,z1,x2,y2,z2,id], or local .nbt/.json file + origin XYZ. Max 32768 cells. Progress returns last job.'+
      (control?' Build uses blocks/boxes. Blueprint uses file+origin. Creative OP, empty targets, supported minecraft: solids only. Preflight and readback included.':''),
    inputSchema:{ type:'object', required:['op'], additionalProperties:false, properties:{
      op:{type:'string',enum:ops}, blocks:rows(4),boxes:rows(7),file:{type:'string'},origin:xyz,from:xyz,to:xyz,states:{type:'boolean'}
    } },
    annotations:{ readOnlyHint:!control, destructiveHint:false, openWorldHint:false }
  }
}

function options(argv) {
  let home, control = false
  for (let i = 0; i < argv.length; i++) {
    const value = argv[i]
    if (value === '--allow-control' && !control) control = true
    else if (home === undefined && (value === '--home' || value.startsWith('--home='))) {
      home = value === '--home' ? argv[++i] : value.slice(7)
      if (!home?.trim() || home.startsWith('-')) return
    } else return
  }
  return { client: make(home ? path.resolve(home, 'link') : undefined), control }
}

function requireInput(condition, message = 'Invalid tool arguments.') {
  if (!condition) throw new ClientError(message)
}

function project(source, fields) {
  requireInput(object(source), 'Invalid game response.')
  return Object.fromEntries(fields.filter(k => Object.hasOwn(source, k) && scalar(source[k]))
    .map(k => [k, source[k]]))
}

async function operate(client, read, input) {
  requireInput(object(input) && typeof read === 'boolean')
  const { op, args: supplied = [], fields } = input
  requireInput((read ? reads : writes).includes(op))
  requireInput(Object.keys(input).every(k => k === 'op' || k === 'args' || k === 'fields'))
  requireInput(Array.isArray(supplied) && supplied.length <= (read ? 3 : 4) &&
    supplied.every(v => Number.isFinite(v) || typeof v === 'string'))
  const args = [...supplied]
  if (op === 'status' || op === 'ping') {
    requireInput(fields === undefined || typeof fields === 'string')
    const selected = (fields ?? defaults).split(',').map(s => s.trim())
    requireInput(selected.every(k => publicFields.includes(k)) && new Set(selected).size === selected.length,
      'Use comma-separated public status fields.')
    const response = await client.send(op, ...args)
    return project(op === 'ping' ? response.client : response, selected)
  }
  requireInput(fields === undefined, 'fields only applies to status or ping.')
  if (op === 'find') {
    requireInput(typeof args[0] === 'string' && /^(?:[a-z0-9_-][a-z0-9_.-]*:)?[a-z0-9_-][a-z0-9_.-]*$/.test(args[0]),
      'Use a block ID such as minecraft:stone.')
    if (args.length === 2) args.push(8)
  }
  if (!read && op !== 'stop') {
    const state = client.status()
    requireInput(state.control === true && state.ready === true && !state.menu && !state.paused,
      'Control inactive. The player must authorize in-game and close menus.')
  }
  // The CLI validates all operation-specific arities, coordinates and limits again.
  const reply = await client.send(op, ...args)
  if (op === 'read') return project(reply, ['state'])
  if (op === 'hotbar') {
    requireInput(Array.isArray(reply.slots) && reply.slots.every(v => typeof v === 'string'))
    return { slots: reply.slots.slice(0, 9) }
  }
  if (op === 'find') {
    requireInput(Array.isArray(reply.matches) && reply.matches.every(v => typeof v === 'string'))
    return { matches: reply.matches.slice(0, +args[2]), complete: reply.complete === true && reply.matches.length <= +args[2] }
  }
  return project(reply, ['ok', 'interaction', 'result'])
}

class RpcError extends Error {
  constructor(code, message, data) {
    super(message)
    this.error = { code, message, data }
  }
}

function valid(condition) {
  if (!condition) throw new RpcError(-32602, 'Invalid params')
}

function respond(id, payload) {
  process.stdout.write(JSON.stringify({ jsonrpc: '2.0', id, ...payload }) + '\n')
}

function serve({ client, control }) {
  const tools = [...(control ? [readTool, controlTool] : [readTool]), batchTool(control)]
  const pending = new Map()
  let negotiated

  async function dispatch(method, params, token) {
    valid(object(params) && (params._meta === undefined || object(params._meta)))
    const meta = params._meta || {}
    const version = meta[prefix + 'protocolVersion']
    // Handshake-based clients and stateless clients can share the same implementation.
    if (method === 'initialize' && version === undefined) {
      valid(typeof params.protocolVersion === 'string' && object(params.clientInfo) && object(params.capabilities))
      const protocolVersion = legacy.includes(params.protocolVersion) ? params.protocolVersion : legacy[0]
      negotiated = protocolVersion
      return { protocolVersion, capabilities, serverInfo }
    }
    const modern = version !== undefined
    if (modern) {
      valid(typeof version === 'string' && object(meta[prefix + 'clientCapabilities']))
      if (version !== current) throw new RpcError(-32022, 'Unsupported protocol version',
        { supported: supportedVersions, requested: version })
    } else {
      valid(method !== 'server/discover' && (negotiated || method === 'ping'))
    }
    const complete = result => modern
      ? { resultType: 'complete', _meta: { [prefix + 'serverInfo']: serverInfo }, ...result }
      : result
    switch (method) {
      case 'server/discover':
        return complete({ supportedVersions, capabilities })
      case 'ping':
        return complete({})
      case 'tools/list':
        valid(params.cursor === undefined)
        return complete({ tools })
      case 'tools/call': {
        const selected = tools.find(t => t.name === params.name)
        if (!selected) throw new RpcError(-32602, 'Unknown tool')
        valid(Object.keys(params).every(k => ['name', 'arguments', '_meta'].includes(k)))
        valid(object(params.arguments))
        try {
          const key = meta?.progressToken
          let last = -1, lastTime = 0
          function progress({phase,done,total}) {
            if (!requestId(key) || token.signal.aborted || phase==='stopped') return
            const two = ['build','blueprint'].includes(params.arguments.op)
            const max = two ? total*2 : total
            const value = phase==='done' ? max : (phase==='build'?total:0)+done
            if (value<=last || (last>=0 && value!==max && Date.now()-lastTime<5000)) return
            last=value; lastTime=Date.now()
            process.stdout.write(JSON.stringify({jsonrpc:'2.0',method:'notifications/progress',
              params:{progressToken:key,progress:value,total:max,message:phase}})+'\n')
          }
          const result = selected.name==='sealink_batch'
            ? await runBatch(client,params.arguments,{control,signal:token.signal,progress})
            : await operate(client, selected === readTool, params.arguments)
          if (selected.name==='sealink_batch' && !result.ok)
            return complete({isError:true,content:[{type:'text',text:JSON.stringify(result)}]})
          return complete({ content: [{ type: 'text', text: JSON.stringify(result) }] })
        } catch (e) {
          const text = e instanceof ClientError ? e.message : 'Local SeaLink files unavailable.'
          return complete({ isError: true, content: [{ type: 'text', text }] })
        }
      }
      default:
        throw new RpcError(-32601, 'Method not found')
    }
  }

  async function receive(line) {
    let message
    try {
      message = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(line))
    } catch {
      return respond(null, { error: { code: -32700, message: 'Parse error' } })
    }
    // The March 2025 revision alone requires accepting JSON-RPC batches.
    if (negotiated === '2025-03-26' && Array.isArray(message) && message.length) {
      const replies = (await Promise.all(message.map(processMessage))).filter(Boolean)
      if (replies.length) process.stdout.write(JSON.stringify(replies) + '\n')
      return
    }
    const reply = await processMessage(message)
    if (reply) process.stdout.write(JSON.stringify(reply) + '\n')
  }

  async function processMessage(message) {
    if (!object(message) || message.jsonrpc !== '2.0' || typeof message.method !== 'string' ||
        (Object.hasOwn(message, 'id') && !requestId(message.id)) || pending.has(message.id)) {
      return { jsonrpc: '2.0', id: null, error: { code: -32600, message: 'Invalid request' } }
    }
    const { id, method, params = {} } = message
    if (id === undefined) {
      // Never execute a tool as a notification. A published game request cannot be withdrawn.
      if (method === 'notifications/cancelled') {
        pending.get(params?.requestId)?.abort()
        pending.delete(params?.requestId)
      }
      return
    }
    const token = new AbortController()
    pending.set(id, token)
    let result
    try {
      result = { result: await dispatch(method, params, token) }
    } catch (e) {
      result = { error: e instanceof RpcError ? e.error : { code: -32603, message: 'Internal error' } }
    }
    if (pending.get(id) === token) {
      pending.delete(id)
      return { jsonrpc: '2.0', id, ...result }
    }
  }

  // Bound memory while splitting UTF-8 JSON lines, including fragmented multi-byte text.
  const buffer = Buffer.alloc(64 * 1024)
  process.stdin.on('end', () => {
    for (const token of pending.values()) token.abort()
  })
  let used = 0
  process.stdin.on('data', chunk => {
    let start = 0
    while (start < chunk.length) {
      const lf = chunk.indexOf(10, start)
      const end = lf < 0 ? chunk.length : lf
      if (used + end - start <= buffer.length) chunk.copy(buffer, used, start, end)
      used += end - start
      if (lf < 0) break
      if (used > buffer.length) respond(null, { error: { code: -32600, message: 'Message too large' } })
      else if (used) void receive(buffer.subarray(0, used))
      used = 0
      start = lf + 1
    }
  })
}

module.exports = { operate, readTool, controlTool, batchTool }
if (require.main === module) {
  const optionsFromHost = options(process.argv.slice(2))
  if (optionsFromHost) serve(optionsFromHost)
  else {
    console.error('Usage: node mcp.cjs [--home DIR] [--allow-control]')
    process.exitCode = process.argv.length === 3 && ['--help', '-h'].includes(process.argv[2]) ? 0 : 2
  }
}
