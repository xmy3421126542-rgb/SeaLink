# SeaLink Tools 1.3.0 Beta · 批量施工与区域检查

本版升级本机工具和安装器。游戏内沿用 SeaLink 1.2.1 或 1.2.0 客户端模组，同一实例只安装一个 JAR。AI 助手使用本地 MCP 或函数调用适配器即可发起任务。脚本需要 Node.js 18+，Windows 安装器可附带便携运行时。

## 安装与权限

1. 关闭目标游戏和使用 SeaLink 的本机工具。在安装器 1.1 Beta 中选中 PCL 或 HMCL 的游戏实例，推荐 JAR 1.2.1，确认游戏目录后安装。已有相同 JAR 也可以更新工具。纯脚本升级可先备份原脚本，再将工具包中 `SeaLink/` 里的六份脚本复制到游戏实例内的同名目录，保留原有绑定、运行时和蓝图。仅升级工具时不必更换同一版本的 JAR。
2. 在实例的 `SeaLink/` 下新建 `blueprints/` 文件夹，将蓝图放进去。蓝图和脚本都留在本机。不要把下载包直接导入游戏启动器。
3. 重启 AI 工具的本机 MCP 进程，确认出现 `sealink_batch`。默认可以预检、查看进度和检查区域。进入游戏后首次绑定用 Ctrl+F8。便携运行时请把下方命令里的 `node` 换成 `.\runtime\node.exe`。
4. 实际施工要求创造模式、管理员指令权限和游戏内授权。MCP 还要使用 `node config.cjs --allow-control` 生成的配置并重启宿主。请在测试世界里使用，确认位置后按 Ctrl+F9，完成后再按一次撤权。macOS 将 Ctrl 换成 Cmd。多人服务器请先确认允许自动化。

## 本机命令

在游戏实例的 `SeaLink/` 目录运行。三个坐标是蓝图相对坐标原点在世界中的 X、Y、Z。用同一坐标先预检，再施工。预检不会发出放置操作。

```sh
node main.cjs preview pavilion.nbt 10 80 10
node main.cjs blueprint pavilion.nbt 10 80 10
node main.cjs inspect 10 80 10 14 85 14
node main.cjs progress
node main.cjs pause
```

`progress` 可以在第二个终端查询。紧急停止可按 Ctrl+F9 或执行 `pause`。已提交的单格请求可能完成。执行 `node main.cjs resume` 只恢复读取。重新授权后可用相同计划重跑，已经匹配的方块会跳过。

## 给 AI 工具使用的接口

向 `sealink_batch` 传入一个对象，也可通过 `node main.cjs batch` 传入一整个 JSON 字符串。

| op | 字段 | 行为 |
| --- | --- | --- |
| preview | 与 build 或 blueprint 一致 | 只读检查目标、冲突、可放置数量 |
| build | blocks 和/或 boxes | 按世界绝对坐标施工，包含预检与回读 |
| blueprint | file 和 origin | 读取指定本机蓝图，按相对坐标施工，包含预检与回读 |
| inspect | from、to，可选 states | 扫描两端均含的长方体，按类型统计。states 为 true 时按完整方块状态统计 |
| progress | 无 | 查看本机最近一次任务的阶段、计数及是否还在运行 |

- `blocks` 的每个元素为 `[x,y,z,"minecraft:stone"]`。`boxes` 的每个元素为 `[x1,y1,z1,x2,y2,z2,"minecraft:stone"]`，两角均包含。坐标必须为整数。重复位置和重叠区域会在写入前被拒绝。
- `origin`、`from`、`to` 均为三个整数的数组。蓝图文件名只能指定 `SeaLink/blueprints/` 下的单个 .json 或 .nbt 文件。JSON 文件支持含 blocks 或 boxes 的对象，也支持纯 blocks 数组。文件内坐标相对 origin。
- 单次最多 32,768 个位置。普通 MCP 单条输入上限 64 KiB。大任务请拆段，通过本机文件执行。文件输入上限 8 MiB。只处理客户端已加载且在世界范围内的格子。
- 巡检返回最多 32 类及其他数量。建造只返回总数、放置数、已匹配数、验证数和失败数。出错时返回最多五个异常坐标和原因。提供 MCP progressToken 可接收节流的阶段进度。无该标记时只有最终回复。
- 批量任务固定当前游戏会话与维度。预检发现占位冲突时不启动施工。逐格写入后只重读，不自动重发。施工途中断开、取消、权限变化、暂停或验证失败都会停止后续操作。已放置的格子保留，未检查的位置不会算作成功。务必先备份重要世界。
- 如宿主限制工具调用时间，优先使用本机命令或缩小分块。每个格子都要通过客户端核对，大型蓝图需要时间。在所有工具和游戏进程已确认关闭后，如异常退出遗留 `link/batch.lock`，可先将锁文件移至私有备份目录。

## 蓝图范围

支持 Java 结构和机械动力导出的单调色板 .nbt，接受原始 NBT 和 gzip。每边至多 512 格，解压上限 16 MiB。跳过空气和结构空位。保留默认朝向的竖直原木。其他特殊状态、方块实体、实体、多个调色板和不支持的方块会在写入前拒绝。仅支持 `batch.cjs` 允许清单中的原版实心建筑材料，最终还须通过游戏当前版本的方块注册与权限检查。

带有容器、红石元件、机械动力或 AE2 设备配置的机器蓝图不能完整还原。对这类结构可先用 `inspect` 检查已有方块。生成建筑外壳时请单独导出符合限制的部分。

## English quick reference

SeaLink Tools 1.3.0 Beta works with the existing client JAR. Place supported vanilla building plans in `SeaLink/blueprints/`. Use `preview` before `blueprint`. The local worker checks all targets, skips exact matches, rejects occupied positions and verifies each placement. It stops on cancellation, session changes and failures. Existing placements remain. Use `progress` to check status and `pause` to stop. The `inspect` action reports counts for an inclusive box. Writes require creative mode, operator permissions, in-game consent and an enabled control host. Back up important worlds before building.
