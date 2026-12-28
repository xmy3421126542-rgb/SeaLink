'use strict'
// This function also runs offline in the selector. Use launch metadata, never a folder name.
function detectInstance(text) {
  const result = (reason, mc = '', loader = '') => ({ mc, loader, reason })
  if (typeof text !== 'string' || text.length > 4 * 1024 * 1024) return result('invalid')
  let p
  try { p = JSON.parse(text.replace(/^\uFEFF/, '')) } catch { return result('invalid') }
  if (!p || typeof p !== 'object' || Array.isArray(p)) return result('invalid')
  const versions = new Set(), loaders = new Set()
  const add = v => {
    if (typeof v === 'string' && /^(?:1\.\d{1,3}(?:\.\d{1,3})?|[2-9]\d\.\d{1,3}(?:\.\d{1,3})?)$/.test(v)) versions.add(v)
  }
  const array = a => Array.isArray(a) ? a : []
  const inspect = data => {
    if (!data || typeof data !== 'object') return
    for (const k of ['inheritsFrom','clientVersion','minecraftVersion','mcVersion','jar']) add(data[k])
    const args = array(data.arguments?.game).slice()
    if (typeof data.minecraftArguments === 'string') args.push(...data.minecraftArguments.split(/\s+/))
    for (let i=0;i<args.length;i++) {
      if (typeof args[i] !== 'string') continue
      const [key,inline] = args[i].split('=',2)
      const v = inline ?? args[i+1]
      if (key === '--fml.mcVersion') add(v)
      if (key === '--fml.neoForgeVersion' || (key === '--fml.forgeGroup' && v === 'net.neoforged')) loaders.add('NeoForge')
      if (key === '--fml.forgeVersion' || (key === '--fml.forgeGroup' && v === 'net.minecraftforge')) loaders.add('Forge')
    }
    if (typeof data.mainClass === 'string') {
      if (data.mainClass.startsWith('net.fabricmc.loader.')) loaders.add('Fabric')
      if (data.mainClass.startsWith('org.quiltmc.loader.')) loaders.add('Quilt')
    }
    for (const lib of array(data.libraries)) {
      const name = typeof lib === 'string' ? lib : lib?.name
      if (typeof name !== 'string') continue
      const [group,artifact,version=''] = name.split(':',3)
      if (group === 'net.fabricmc' && artifact === 'fabric-loader') loaders.add('Fabric')
      if (group === 'net.fabricmc' && artifact === 'intermediary') add(version)
      if (group === 'org.quiltmc' && artifact === 'quilt-loader') loaders.add('Quilt')
      if (group === 'net.minecraftforge' && artifact === 'forge') {
        loaders.add('Forge')
        add(version.split('-')[0])
      }
      if (group === 'net.neoforged' && artifact === 'neoforge') loaders.add('NeoForge')
      if (group === 'net.neoforged' && artifact === 'neoform') add(version.split('-')[0])
    }
    for (const item of array(data.components)) {
      if (item?.uid === 'net.minecraft') add(item.version)
      const names = { 'net.neoforged': 'NeoForge', 'net.minecraftforge': 'Forge', 'net.fabricmc.fabric-loader': 'Fabric', 'org.quiltmc.quilt-loader': 'Quilt' }
      if (Object.hasOwn(names,item?.uid)) loaders.add(names[item.uid])
    }
  }
  inspect(p)
  for (const patch of array(p.patches)) inspect(patch)
  if (!versions.size && (p.mainClass || Array.isArray(p.libraries))) add(p.id)
  if (loaders.size > 1 || versions.size > 1) return result('conflict')
  if (loaders.has('Quilt')) return result('invalid')
  const mc = [...versions][0] || '', loader = [...loaders][0] || ''
  return result(mc && loader ? 'ok' : mc || loader ? 'partial' : 'invalid', mc, loader)
}
if (typeof module !== 'undefined' && module.exports) module.exports = { detectInstance }

