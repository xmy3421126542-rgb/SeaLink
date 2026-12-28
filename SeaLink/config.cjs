'use strict'
// Print a configuration for the current installation. Never modify another app.
const path = require('node:path')
const args = process.argv.slice(2)
if (args.length > 1 || (args.length === 1 && args[0] !== '--allow-control')) {
  console.error('node config.cjs [--allow-control]')
  process.exitCode = 2
} else {
  const home = path.resolve(process.env.SEALINK_HOME || __dirname)
  const command = process.execPath
  const server = path.resolve(__dirname, 'mcp.cjs')
  console.log(JSON.stringify({ mcpServers: { sealink: {
    command, args: [server, '--home', home, ...args]
  } } }, null, 2))
}
