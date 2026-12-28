'use strict'
// SeaLink Tools 1.3.0-beta. Local files only, Node.js 18+, no external packages.
const fs = require('node:fs')
const path = require('node:path')
const { randomBytes } = require('node:crypto')
const { setTimeout: wait } = require('node:timers/promises')

const readOps = new Set(['ping', 'read', 'find', 'hotbar', 'stop'])
const controlOps = new Set(['look', 'slot', 'move', 'place', 'build'])
const fields = new Set([
  'version', 'minecraft', 'loader', 'loaderVersion', 'protocol', 'time', 'online', 'multiplayer', 'paused', 'control', 'binding',
  'name', 'dimension', 'mode', 'ready', 'menu', 'x', 'y', 'z', 'yaw', 'pitch',
  'health', 'flying', 'slot', 'hand', 'crosshair'
])
const protocol = 1
const repair = '绑定文件异常。请退出游戏，备份并移走 SeaLink 目录下的 owner.txt 和 owner.uuid，再进入世界按绑定键。' +
  ' Invalid binding. Exit the game, move both files to a backup, then bind in-world (Ctrl+F8, macOS Cmd+F8).'
const pending = '已有待处理的请求，请稍后再试。 Another request is pending.'
const tooLarge = '请求超过 2048 字节。 Request exceeds 2048 bytes.'
const help = [
  'SeaLink Tools 1.3.0-beta  |  node main.cjs [选项 / options] [命令 / command] [args...]',
  '  --home DIR        SeaLink 根目录 / SeaLink folder (overrides SEALINK_HOME)',
  '  --compact         单行 JSON / single-line JSON',
  '  --fields x,y,z    只选状态字段 / select status or ping fields, compact output',
  '  --help, -h        帮助 / help',
  '  绑定 / bind       Ctrl+F8   控制 / control  Ctrl+F9   (macOS Cmd+F8 / Cmd+F9)',
  '',
  '本地 / local     status (心跳 / heartbeat)   pause (暂停 / revoke)   resume (恢复只读 / read-only)',
  '只读 / read      ping (默认 / default)   read X Y Z   hotbar   stop',
  '                 find BLOCK_ID RADIUS [maxResults]  (1..20, 1..96)',
  '授权 / Ctrl+F9   look YAW PITCH (±360, ±90)   slot N (1..9)',
  '                 move forward|back|left|right|jump TICKS (1..20)',
  '                 place X Y Z   build X Y Z minecraft:BLOCK (创造 / creative OP)',
  '批量 / batch     batch JSON   |   inspect X1 Y1 Z1 X2 Y2 Z2   |   progress',
  '蓝图 / plan      preview FILE X Y Z   |   blueprint FILE X Y Z  (SeaLink/blueprints)',
  '',
  '可选字段 / fields  ' + [...fields].join(','),
  '游戏版本 / game    node main.cjs status --fields minecraft,loader,loaderVersion',
  '示例 / example    node main.cjs status --fields name,x,y,z'
].join('\n')

// Only intentional messages go to stderr. Node filesystem errors can contain absolute paths.
class ClientError extends Error {}
function check(condition, message) {
  if (!condition) throw new ClientError(message)
}

function validate(op, args) {
  check(readOps.has(op) || controlOps.has(op) || ['status', 'pause', 'resume'].includes(op),
    '不支持此操作。请用 --help 查看可用命令。 Unsupported command. See --help.')
  check(args.every(v => typeof v === 'string' || Number.isFinite(v)), '参数必须是字符串或有限数值。 Use strings or finite numbers.')
  check(Buffer.byteLength(JSON.stringify(args)) <= 2048, tooLarge)
  const int = (v, min, max) => /^[+-]?\d+$/.test(v) && +v >= min && +v <= max
  const angle = (v, limit) => /^[+-]?(?:\d+\.?\d*|\.\d+)(?:e[+-]?\d+)?$/i.test(v) && Math.abs(+v) <= limit
  const [a, b, c, d] = args
  switch (op) {
    case 'find':
      check((args.length === 2 || args.length === 3) && typeof a === 'string' &&
        /^(?:[a-z0-9_.-]+:)?[a-z0-9_./-]+$/.test(a) && int(b, 1, 20) &&
        (c === undefined || int(c, 1, 96)), '用法 / Usage  find 方块ID/BLOCK_ID 半径/RADIUS(1..20) [maxResults(1..96)]')
      break
    case 'look':
      check(args.length === 2 && angle(a, 360) && angle(b, 90), '用法 / Usage  look 偏航角/YAW(±360) 俯仰角/PITCH(±90)')
      break
    case 'slot':
      check(args.length === 1 && int(a, 1, 9), '用法 / Usage  slot 栏位/N(1..9)')
      break
    case 'move':
      check(args.length === 2 && ['forward', 'back', 'left', 'right', 'jump'].includes(a) &&
        int(b, 1, 20), '用法 / Usage  move forward|back|left|right|jump 步长/TICKS(1..20)')
      break
    case 'read':
    case 'place':
    case 'build':
      check(args.length === (op === 'build' ? 4 : 3) &&
        [a, b, c].every(v => int(v, -2147483648, 2147483647)), op + ' 需要三个整数坐标 X Y Z' +
        (op === 'build' ? ' 和原版方块ID。 Use integer X Y Z and a vanilla block ID.' : '。 Use integer X Y Z.'))
      if (op === 'build') check(/^minecraft:[a-z_]+$/.test(d), 'build 需要原版方块ID。 Use a vanilla ID like minecraft:stone.')
      break
    default:
      check(args.length === 0, op + ' 不接受额外参数。 No arguments expected.')
  }
}

function cleanName(raw) {
  const name = typeof raw === 'string' ? raw.replace(/^\p{Zs}+|\p{Zs}+$/gu, '') : ''
  if ([...name].length > 64 || /[\p{Cc}\p{Cf}\p{Cs}\p{Zl}\p{Zp}]/u.test(name)) return ''
  return name
}

// Keep new public fields from future clients, but never forward session keys or echoed tokens.
function publicResult(data, token) {
  return JSON.parse(JSON.stringify(data, (key, value) => {
    if (key.toLowerCase() === 'session') return undefined
    if (typeof value === 'string' && typeof token === 'string' && token && value.includes(token)) {
      return value.replaceAll(token, '[hidden]')
    }
    return value
  }))
}

// For compatibility make() takes the link directory, not the SeaLink root used by --home.
function make(dir = path.resolve(process.env.SEALINK_HOME || __dirname, 'link')) {
  const file = name => path.join(dir, name)
  const ownerFile = file('../owner.txt')
  const marker = file('PAUSED')
  const revoke = file('REVOKE')
  const lock = file('client.lock')
  const request = file('request.json')

  function owner() {
    let name
    try {
      // TextDecoder strips one UTF-8 BOM. Allow one final line ending from a text editor.
      const stat = fs.lstatSync(ownerFile)
      check(stat.isFile() && stat.size <= 512, repair)
      const utf8 = new TextDecoder('utf-8', { fatal: true })
      name = cleanName(utf8.decode(fs.readFileSync(ownerFile)).replace(/(?:\r\n?|\n)$/, ''))
    } catch (err) {
      if (err.code === 'ENOENT' && !fs.existsSync(file('../owner.uuid'))) {
        throw new ClientError('未找到 owner.txt。请在单人或多人世界内按绑定键。 Press Ctrl+F8 in-world to bind (macOS Cmd+F8).')
      }
      throw new ClientError(repair)
    }
    check(name, repair)
    return name
  }

  function readJson(name) {
    try {
      return JSON.parse(fs.readFileSync(file(name + '.json'), 'utf8'))
    } catch (err) {
      if (err.code === 'ENOENT' || err instanceof SyntaxError) return null
      throw err
    }
  }

  // An open Windows file may temporarily prevent the game's atomic replacement.
  // Poll metadata, not the old JSON contents, and still check the request ID.
  function replyStamp() {
    const st = fs.statSync(file('reply.json'), { throwIfNoEntry:false, bigint:true })
    return st ? [st.ino,st.mtimeNs,st.size].join('/') : ''
  }

  function heartbeat() {
    const expected = owner()
    const s = readJson('status')
    check(Number.isFinite(s?.time) && Math.abs(Date.now() - s.time) <= 5500,
      '客户端心跳缺失或已过期，请确认实例、模组和游戏运行状态。 Missing or stale heartbeat. Check the instance and mod.')
    check(s.binding !== 'invalid', repair)
    if (s.online === true) {
      check(cleanName(s.name).toLowerCase() === expected.toLowerCase() &&
        (s.binding === undefined || s.binding === 'matched'), '当前游戏角色与 owner.txt 不匹配。 Player mismatch.')
    }
    return s
  }

  // Legacy API for trusted local scripts. Never expose state() directly through the CLI.
  function state() {
    const s = heartbeat()
    check(s.online === true && typeof s.session === 'string' && s.session &&
      typeof s.dimension === 'string' && s.dimension, '指定玩家未连接，请确认已用绑定角色进入世界。 Join a world as the bound player.')
    check(s.protocol === undefined || s.protocol === protocol, '模组协议版本不兼容。 Unsupported protocol version.')
    return s
  }

  function status() {
    const s = heartbeat()
    s.paused = s.paused === true || fs.existsSync(marker)
    s.control = s.online === true && !s.paused && !fs.existsSync(revoke) && s.control === true
    if (!s.control) s.ready = false
    return publicResult(s, s.session)
  }

  function mark(filename, text) {
    try {
      fs.writeFileSync(filename, text, { flag: 'wx' })
    } catch (err) {
      if (err.code !== 'EEXIST') throw err
    }
  }

  function pause() {
    fs.mkdirSync(dir, { recursive: true })
    mark(marker, 'paused')
    // Leave REVOKE for Java even if resume() runs before the next tick.
    mark(revoke, 'revoke')
    return { paused: true }
  }

  function resume() {
    fs.rmSync(marker, { force: true })
    return { paused: false }
  }

  function send(op, ...args) { return exchange(null, op, args) }

  // Pin every request, including reads, to the same player session and dimension.
  // Never refresh a long-running builder into a new world or a later grant.
  function pin() {
    const { session, dimension } = state()
    return { send: (op, ...args) => exchange({ session, dimension }, op, args) }
  }

  async function exchange(pinned, op, args) {
    validate(op, args)
    if (op === 'status') return status()
    check(readOps.has(op) || controlOps.has(op), '请直接使用 pause() 或 resume()。 Call pause() or resume() directly.')
    const s = state()
    if (pinned) check(s.session === pinned.session && s.dimension === pinned.dimension, 'World or authorization changed.')
    if (!pinned && controlOps.has(op)) check(!fs.existsSync(file('batch.lock')), 'Local batch active.')
    check(op === 'ping' || op === 'stop' || (!s.paused && !fs.existsSync(marker)), 'SeaLink 已暂停。 Link paused.')
    if (controlOps.has(op)) {
      check(!fs.existsSync(revoke), '当前为只读模式，等待游戏确认撤销授权。 Read-only. Revocation pending.')
      check(s.control === true, '当前为只读模式。请由玩家在游戏内授权。 Read-only. Press Ctrl+F9 in-world to allow control (macOS Cmd+F9).')
      if (pinned) check(s.ready === true && !s.menu && s.mode === 'creative', 'Batch requires creative mode and active control.')
    }
    const id = randomBytes(12).toString('hex')
    const body = JSON.stringify({ id, protocol, session: s.session, dimension: s.dimension, time: Date.now(), op, args })
    check(Buffer.byteLength(body) <= 2048, tooLarge)
    try {
      fs.writeFileSync(lock, id, { flag: 'wx' })
    } catch (err) {
      if (err.code === 'EEXIST') throw new ClientError(pending)
      throw err
    }
    const temp = file(id + '.tmp')
    try {
      // One request slot. Only publish complete JSON, then wait for a matching reply.
      check(!fs.existsSync(request), pending)
      const previous = replyStamp()
      fs.writeFileSync(temp, body, { flag: 'wx' })
      fs.renameSync(temp, request)
      const until = Date.now() + 4000
      while (Date.now() < until) {
        const reply = replyStamp() !== previous || until-Date.now()<3200 ? readJson('reply') : null
        if (reply?.id === id) {
          if (reply.ok !== true) {
            const reason = reply.reason
            const safe = typeof reason === 'string' && /^[\p{L}\p{N} .,:+_()-]{1,160}$/u.test(reason) &&
              !reason.includes(s.session)
            throw new ClientError(safe ? reason : '游戏拒绝了请求。 Request rejected.')
          }
          delete reply.id
          // 1.1 ignores the optional find limit. Truncate conservatively in this case.
          if (op === 'find' && args.length === 3 && Array.isArray(reply.matches) && reply.matches.length > +args[2]) {
            reply.matches.length = +args[2]
            reply.complete = false
          }
          return publicResult(reply, s.session)
        }
        await wait(60)
      }
      // The mod owns request.json, even after timeout. Never retry or remove it here.
      throw new ClientError('未收到回复，执行结果未知。请先检查游戏状态，避免重复操作。 Timeout. Check game state before retrying.')
    } finally {
      fs.rmSync(temp, { force: true })
      try {
        if (fs.readFileSync(lock, 'utf8') === id) fs.unlinkSync(lock)
      } catch (err) {
        if (err.code !== 'ENOENT') throw err
      }
    }
  }
  return { state, status, send, pause, resume, pin, home: path.resolve(dir, '..') }
}

function parse(argv) {
  const options = new Map()
  const positional = []
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i]
    if (arg === '--help' || arg === '-h') return { help: true }
    if (!arg.startsWith('--')) {
      positional.push(arg)
      continue
    }
    const key = arg.split('=', 1)[0]
    check(!options.has(key), '请勿重复指定选项。 Duplicate option.')
    if (arg === '--compact') {
      options.set(key, true)
    } else {
      check(key === '--home' || key === '--fields', '未知选项，请用 --help 查看用法。 Unknown option. See --help.')
      const value = arg === key ? argv[++i] : arg.slice(key.length + 1)
      check(value?.trim() && !value.startsWith('-'), key + ' 需要参数。 Missing value.')
      options.set(key, value)
    }
  }
  const [op = 'ping', ...args] = positional
  const selected = options.get('--fields')?.split(',').map(name => name.trim())
  if (selected) {
    check(op === 'status' || op === 'ping', '--fields 仅支持 status 和 ping。 Select fields only for status or ping.')
    check(new Set(selected).size === selected.length && selected.every(name => fields.has(name)),
      '--fields 包含未知、重复或不可公开的字段。 Invalid field selection. See --help.')
  }
  return { op, args, home: options.get('--home'), compact: options.has('--compact') || !!selected, selected }
}

async function main(argv) {
  const { op, args, home, compact, selected, help: showHelp } = parse(argv)
  if (showHelp) return console.log(help)
  const client = make(home ? path.resolve(home, 'link') : undefined)
  let result
  if (['batch','inspect','progress','preview','blueprint'].includes(op)) {
    const { parseCommand, runBatch } = require('./batch.cjs')
    const abort = new AbortController()
    const cancel = () => abort.abort()
    process.once('SIGINT', cancel)
    process.once('SIGTERM', cancel)
    try {
      result = await runBatch(client, parseCommand(op, args), { control: true, signal: abort.signal })
      if (!result.ok) process.exitCode = 2
    } finally {
      process.removeListener('SIGINT', cancel)
      process.removeListener('SIGTERM', cancel)
    }
  } else if (op === 'pause' || op === 'resume') {
    validate(op, args)
    result = client[op]()
  } else {
    result = await client.send(op, ...args)
  }
  if (selected) {
    const source = op === 'ping' ? result.client : result
    check(source && typeof source === 'object' && !Array.isArray(source), '回复缺少客户端状态。 Missing client status.')
    result = Object.fromEntries(selected.filter(name => Object.hasOwn(source, name)).map(name => [name, source[name]]))
  }
  console.log(JSON.stringify(result, null, compact ? 0 : 2))
}

module.exports = { ...make(), make, ClientError, publicFields: Object.freeze([...fields]) }
if (require.main === module) {
  main(process.argv.slice(2)).catch(err => {
    console.error(err instanceof ClientError ? err.message : '本地文件读写失败，请确认 SeaLink 目录和权限。 Check the folder and file permissions.')
    process.exitCode = 1
  })
}
