'use strict'
// Offline adapter for one DeepSeek Chat Completions tool_calls item on stdin.
// The local host chooses flags and SEALINK_HOME. Model output is never a command line.
const client = require('../SeaLink/main.cjs')
const { operate, readTool, controlTool, batchTool } = require('../SeaLink/mcp.cjs')
const { runBatch } = require('../SeaLink/batch.cjs')
const schemas = require('./deepseek-tools.json')
const args = process.argv.slice(2)
const allowControl = args.includes('--allow-control')
const object = value => value !== null && typeof value === 'object' && !Array.isArray(value)
const keysOnly = (value, keys) => object(value) && Object.keys(value).every(key => keys.includes(key))

function requireValid(ok, message = 'Invalid tool call.') {
  if (!ok) throw new client.ClientError(message)
}

function parse(text) {
  try {
    return JSON.parse(text)
  } catch {
    throw new client.ClientError('Invalid JSON.')
  }
}

async function readCall() {
  let length = 0
  const chunks = []
  for await (const chunk of process.stdin) {
    length += chunk.length
    requireValid(length <= 16384, 'Tool call exceeds 16 KiB.')
    chunks.push(chunk)
  }
  const call = parse(new TextDecoder('utf-8', { fatal: true }).decode(Buffer.concat(chunks)))
  // Some hosts keep the original stream index after merging all chunks.
  requireValid(keysOnly(call, ['id', 'type', 'function', 'index']) &&
    (call.index === undefined || (Number.isSafeInteger(call.index) && call.index >= 0)) &&
    call.type === 'function' &&
    typeof call.id === 'string' && /^[A-Za-z0-9_.:-]{1,128}$/.test(call.id))
  return call
}

async function execute(call) {
  const fn = call.function
  requireValid(keysOnly(fn, ['name', 'arguments']) && typeof fn.arguments === 'string')
  if (fn.name === 'sealink_batch') return runBatch(client,parse(fn.arguments),{control:allowControl})
  const read = fn.name === readTool.name
  requireValid(read || (allowControl && fn.name === controlTool.name), 'Tool unavailable in this mode.')
  const input = parse(fn.arguments)
  requireValid(keysOnly(input, ['op', 'args']) && typeof input.op === 'string')
  // Same operation allowlists, range checks, safe projections and in-game consent as MCP.
  return operate(client, read, input)
}

const message = err => err instanceof client.ClientError ? err.message : 'Local tool unavailable.'
async function main() {
  requireValid(args.every(arg => arg === '--allow-control' || arg === '--tools') &&
    new Set(args).size === args.length, 'Usage: node examples/local-tool.cjs [--tools] [--allow-control]')
  if (args.includes('--tools')) {
    const allowed = allowControl ? [readTool.name, controlTool.name] : [readTool.name]
    const batch = batchTool(allowControl)
    const extra = {type:'function',function:{name:batch.name,description:batch.description,parameters:batch.inputSchema}}
    return console.log(JSON.stringify([...schemas.filter(t => allowed.includes(t.function.name)),extra]))
  }
  const call = await readCall()
  let result
  try {
    result = await execute(call)
  } catch (err) {
    // A syntactically valid call ID still needs a paired tool message on failure.
    result = { error: message(err) }
  }
  console.log(JSON.stringify({ role: 'tool', tool_call_id: call.id, content: JSON.stringify(result) }))
}

main().catch(err => {
  console.error(message(err))
  process.exitCode = 1
})
