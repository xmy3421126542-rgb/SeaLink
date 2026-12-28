'use strict'
// SeaLink Tools 1.3.0-beta. No eval, commands, arbitrary paths, or network transports.
const fs = require('node:fs')
const path = require('node:path')
const { randomBytes } = require('node:crypto')
const { setTimeout: delay } = require('node:timers/promises')
const { ClientError } = require('./main.cjs')
const { parseStructure, StructureError } = require('./structure.cjs')

const LIMIT = 32768
const MAX_BYTES = 8 * 1024 * 1024
const SAMPLE = 5
const AIR = new Set(['minecraft:air','minecraft:cave_air','minecraft:void_air'])
const record = v => v != null && typeof v === 'object' && !Array.isArray(v)
function check(ok, reason) { if (!ok) throw new ClientError(reason) }
function keys(item, allowed) {
  check(record(item) && Object.keys(item).every(k => allowed.includes(k)), 'Unexpected batch field.')
}
function point(p) {
  check(Array.isArray(p) && p.length === 3 && p.every(Number.isSafeInteger) &&
    Math.abs(p[0]) < 30000000 && Math.abs(p[2]) < 30000000 && p[1] >= -2032 && p[1] <= 2031, 'Invalid XYZ coordinates.')
  return p
}

// Only inert full blocks. The unmodified client also checks the live game registry,
// build bounds, chunk, full collision shape, absence of block entities, air and OP.
const safe = new Set(('stone cobblestone mossy_cobblestone smooth_stone stone_bricks mossy_stone_bricks cracked_stone_bricks chiseled_stone_bricks ' +
  'granite polished_granite diorite polished_diorite andesite polished_andesite cobbled_deepslate polished_deepslate deepslate_bricks deepslate_tiles ' +
  'bricks mud_bricks quartz_block smooth_quartz quartz_bricks glass tinted_glass terracotta dirt coarse_dirt rooted_dirt packed_mud clay ' +
  'prismarine prismarine_bricks dark_prismarine sea_lantern obsidian crying_obsidian blackstone polished_blackstone polished_blackstone_bricks ' +
  'end_stone end_stone_bricks nether_bricks red_nether_bricks netherrack sandstone smooth_sandstone cut_sandstone red_sandstone smooth_red_sandstone ' +
  'cut_red_sandstone basalt polished_basalt purpur_block iron_block gold_block diamond_block emerald_block lapis_block coal_block ' +
  'netherite_block glowstone moss_block calcite tuff amethyst_block bone_block hay_block snow_block grass_block podzol mycelium').split(' '))
for (const w of 'oak spruce birch jungle acacia dark_oak mangrove cherry'.split(' ')) {
  safe.add(w+'_planks')
  for (const k of ['_log','_wood']) for (const p of ['','stripped_']) safe.add(p+w+k)
}
for (const w of ['warped','crimson']) {
  safe.add(w+'_planks')
  for (const k of ['_stem','_hyphae']) for (const p of ['','stripped_']) safe.add(p+w+k)
}
for (const color of 'white orange magenta light_blue yellow lime pink gray light_gray cyan purple blue brown green red black'.split(' ')) {
  for (const k of ['_concrete','_wool','_stained_glass','_terracotta']) safe.add(color+k)
}
function material(id) {
  check(typeof id === 'string' && id.startsWith('minecraft:') && safe.has(id.slice(10)),
    'Unsupported material. Use a supported vanilla solid block.')
  return id
}
function region(a,b,remaining,visit) {
  point(a); point(b)
  const lo = a.map((v,i) => Math.min(v,b[i]))
  const hi = a.map((v,i) => Math.max(v,b[i]))
  check(hi.reduce((n,v,i) => n*(v-lo[i]+1),1) <= remaining, 'Batch exceeds 32768 cells.')
  for (let y=lo[1];y<=hi[1];y++) for (let z=lo[2];z<=hi[2];z++) for (let x=lo[0];x<=hi[0];x++) visit([x,y,z])
}
function plan(data, origin = [0,0,0]) {
  keys(data,['blocks','boxes'])
  point(origin)
  const blocks = data.blocks === undefined ? [] : data.blocks
  const boxes = data.boxes === undefined ? [] : data.boxes
  check(Array.isArray(blocks) && Array.isArray(boxes) && blocks.length + boxes.length <= LIMIT, 'Invalid batch size.')
  const cells = [], used = new Set()
  function put(p,id) {
    const pos = point(p.map((v,i) => v+origin[i]))
    const key = pos.join(',')
    check(!used.has(key), 'Duplicate or overlapping coordinates.')
    used.add(key)
    cells.push([...pos,id])
  }
  for (const b of blocks) {
    check(Array.isArray(b) && b.length===4, 'Expected [x,y,z,id].')
    put(point(b.slice(0,3)),material(b[3]))
  }
  for (const b of boxes) {
    check(Array.isArray(b) && b.length===7, 'Expected [x1,y1,z1,x2,y2,z2,id].')
    const id = material(b[6])
    region(b.slice(0,3), b.slice(3,6), LIMIT-cells.length, p=>put(p,id))
  }
  check(cells.length, 'Empty blueprint.')
  return cells
}

function readBlueprint(home,file) {
  check(typeof file === 'string' && /^[\p{L}\p{N}_ -][\p{L}\p{N}_ .-]{0,110}\.(?:json|nbt)$/u.test(file)
    && !file.includes('..') && !/^(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\s*\./i.test(file), 'Use a local blueprint filename (.json or .nbt).')
  const root = path.join(home,'blueprints'), target = path.join(root,file)
  try {
    check(fs.lstatSync(root).isDirectory() && fs.lstatSync(target).isFile(), 'Blueprint must be a regular file.')
    check(path.dirname(fs.realpathSync(target)) === fs.realpathSync(root), 'Invalid blueprint path.')
    const fd=fs.openSync(target,fs.constants.O_RDONLY | (fs.constants.O_NOFOLLOW || 0))
    let raw
    try {
      const st=fs.fstatSync(fd)
      check(st.isFile() && st.nlink===1 && st.size>0 && st.size<=MAX_BYTES, 'Invalid blueprint size or link.')
      raw=Buffer.alloc(st.size)
      check(fs.readSync(fd,raw,0,st.size,0)===st.size, 'Incomplete blueprint.')
    } finally { fs.closeSync(fd) }
    if (file.endsWith('.nbt')) return {blocks:parseStructure(raw).blocks}
    const decoded = JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(raw))
    return Array.isArray(decoded) ? {blocks:decoded} : decoded
  } catch (error) {
    if (error instanceof ClientError) throw error
    if (error instanceof StructureError) throw new ClientError(error.message)
    throw new ClientError('Cannot read blueprint. Check SeaLink/blueprints and file format.')
  }
}

function parseCommand(op,args) {
  if (op === 'batch' && args.length === 1) {
    try { return JSON.parse(args[0]) } catch { throw new ClientError('Expected one JSON object.') }
  }
  const coords = a => {
    check(a.every(s => /^[+-]?\d+$/.test(s)), 'Expected integer coordinates.')
    return a.map(Number)
  }
  if ((op==='blueprint'||op==='preview') && args.length===4) return {op,file:args[0],origin:coords(args.slice(1))}
  if (op==='inspect' && args.length===6) return {op,from:coords(args.slice(0,3)),to:coords(args.slice(3))}
  if (op==='progress' && !args.length) return {op}
  throw new ClientError('Invalid batch arguments. See --help.')
}

function getPlan(home, req) {
  if (req.op==='inspect') {
    keys(req,['op','from','to','states'])
    check(req.states===undefined || typeof req.states==='boolean','Expected states boolean.')
    const cells=[]
    region(req.from,req.to,LIMIT,p=>cells.push(p))
    return cells
  }
  if (req.op==='blueprint' || (req.op==='preview' && req.file!==undefined)) {
    keys(req,['op','file','origin'])
    return plan(readBlueprint(home,req.file),point(req.origin))
  }
  keys(req,['op','blocks','boxes'])
  return plan({blocks:req.blocks,boxes:req.boxes})
}
function decodeState(reply) {
  const state=reply?.state
  const m=typeof state==='string' && state.length<=2048 &&
    /^Block\{([a-z0-9_.-]+:[a-z0-9_./-]+)\}(?:\[[a-z0-9_,.=/-]+\])?$/.exec(state)
  check(m, 'Game returned an unknown block state.')
  return {id:m[1],state}
}
function matches(actual,expected) {
  if (actual.id!==expected) return false
  if (['minecraft:grass_block','minecraft:mycelium','minecraft:podzol'].includes(expected)) return actual.state.endsWith('[snowy=false]')
  // All axis blocks allowed by this builder use the vertical default.
  if (/(?:_log|_wood|_stem|_hyphae|basalt|bone_block|hay_block)$/.test(expected)) return actual.state.endsWith('[axis=y]')
  return !actual.state.includes('[')
}

function readProgress(dir) {
  try {
    const st=fs.lstatSync(path.join(dir,'batch-progress.json'))
    check(st.isFile() && st.size<=1024,'Invalid progress file.')
    const s=JSON.parse(fs.readFileSync(path.join(dir,'batch-progress.json'),'utf8'))
    check(['preflight','build','inspect','done','stopped'].includes(s.phase) &&
      [s.done,s.total,s.placed,s.verified,s.failed].every(x=>Number.isSafeInteger(x)&&x>=0&&x<=LIMIT),'Invalid progress.')
    const {phase,done,total,placed,verified,failed}=s
    return {ok:true,phase,done,total,placed,verified,failed,active:fs.existsSync(path.join(dir,'batch.lock'))}
  } catch (e) {
    if (e.code==='ENOENT') return {ok:true,phase:'idle'}
    throw new ClientError('Cannot read batch progress.')
  }
}
async function runBatch(client, req, {control=false,signal,progress}={}) {
  check(record(req) && ['build','blueprint','preview','inspect','progress'].includes(req.op),'Unknown batch operation.')
  const dir=path.join(client.home,'link')
  if (req.op==='progress') { keys(req,['op']); return readProgress(dir) }
  const write=req.op==='build'||req.op==='blueprint'
  check(!write || control,'Restart MCP with --allow-control and grant control in game.')
  const cells=getPlan(client.home,req)
  const total=cells.length
  const before=client.status()
  check(before.online && !before.paused,'Player offline or paused.')
  if (write) check(before.control && before.ready && !before.menu && before.mode==='creative','Creative mode and active control required.')
  const io=client.pin()
  const lock=path.join(dir,'batch.lock'), marker=randomBytes(12).toString('hex')
  try { fs.writeFileSync(lock,marker,{flag:'wx'}) }
  catch { throw new ClientError('Another batch is running or link is not writable.') }
  const stats={ok:false,total,placed:0,skipped:0,verified:0,failed:0}
  const issues=[]
  let current,phase='',done=0,previous=0
  function publish(next,n,force=false) {
    const changed=phase!==next
    phase=next;done=n
    const now=Date.now()
    if (!force && !changed && now-previous<1000) return
    previous=now
    const {placed,verified,failed}=stats
    const data={phase,done,total,placed,verified,failed}
    const temp=path.join(dir,marker+'.progress.tmp')
    fs.writeFileSync(temp,JSON.stringify(data),{flag:'wx'})
    try { fs.renameSync(temp,path.join(dir,'batch-progress.json')) }
    finally { fs.rmSync(temp,{force:true}) }
    if (progress) progress(data)
  }
  function guard() { check(!signal?.aborted,'Cancelled. Check any pending position before resuming.') }
  async function read(pos) {
    guard()
    return decodeState(await io.send('read',pos[0],pos[1],pos[2]))
  }
  function problem(pos,why) {
    stats.failed++
    if (issues.length<SAMPLE) issues.push({at:pos.slice(0,3),reason:why})
  }
  try {
    if (req.op==='inspect') {
      publish('inspect',0)
      const counts=new Map()
      for (const pos of cells) {
        current=pos
        const v=await read(pos)
        const key=req.states?v.state:v.id
        counts.set(key,(counts.get(key)||0)+1)
        publish('inspect',done+1)
      }
      const sorted=[...counts].sort((a,b)=>b[1]-a[1])
      const result={ok:true,total,counts:Object.fromEntries(sorted.slice(0,32))}
      if (sorted.length>32) result.other=sorted.slice(32).reduce((n,p)=>n+p[1],0)
      publish('done',total,true)
      return result
    }
    publish('preflight',0)
    const pending=[]
    for (const pos of cells) {
      current=pos
      const v=await read(pos)
      if (matches(v,pos[3])) {stats.skipped++;stats.verified++}
      else if (AIR.has(v.id)) pending.push(pos)
      else problem(pos,'Occupied: '+v.id)
      publish('preflight',done+1)
    }
    if (stats.failed || !write) {
      stats.ok=stats.failed===0
      publish(stats.ok?'done':'stopped',total,true)
      return {...stats,wouldPlace:stats.failed?0:pending.length,...(issues.length?{issues}:{})}
    }
    publish('build',stats.verified)
    for (const pos of pending) {
      current=pos
      guard()
      const reply=await io.send('build',...pos)
      check(reply.ok===true,'Build not acknowledged.')
      // Acknowledgement only means queued. A delayed server gets additional reads, never re-sends.
      let v=await read(pos)
      for (let retry=0;retry<3 && AIR.has(v.id);retry++) {
        await delay(120*(retry+1))
        v=await read(pos)
      }
      check(matches(v,pos[3]), 'Not verified. Check permissions or the block at this position.')
      stats.placed++;stats.verified++
      publish('build',stats.verified)
    }
    stats.ok=true
    publish('done',total,true)
    return stats
  } catch (e) {
    const why=e instanceof ClientError ? e.message : 'Local operation failed. Inspect the last position.'
    stats.ok=false
    if(current)problem(current,why)
    try { publish('stopped',done,true) } catch {}
    return {...stats,reason:why,issues}
  } finally {
    try { if(fs.readFileSync(lock,'utf8')===marker)fs.unlinkSync(lock) } catch {}
  }
}

module.exports={runBatch,parseCommand,plan,readBlueprint,decodeState}
