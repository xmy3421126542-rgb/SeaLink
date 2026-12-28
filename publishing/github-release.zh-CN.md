## 1.3.0 Beta 更新了什么

这次更新的是 **SeaLink Tools 1.3.0 Beta** 和 **Windows 安装器 1.1 Beta**。已有匹配的 1.2.1 客户端模组时，只需升级工具，保留原来的 JAR 和绑定。

1. **批量建造**　一次提交方块清单或多个长方体，由本机脚本逐格施工。AI 无需对每一格单独发指令。
2. **本地蓝图**　可以先预览，再指定原点施工。支持本地 JSON 和符合限制的 Java 版或机械动力单调色板 NBT，蓝图文件留在玩家电脑上。
3. **区域检查**　选定两个对角坐标，按方块类型或状态统计整个区域，包含边界。检查时无需开启控制。
4. **自动核验**　动工前检查全部位置，跳过已经正确的方块。遇到占位冲突就不动工。放置后逐格回读，默认只向 AI 返回汇总和最多 5 个异常坐标。中途失败会停止，已放置的方块保留。

批量施工仅支持允许清单内的原版实心建筑材料，需要创造模式、管理员权限和控制授权。无法复原机器配置、容器或实体。[查看蓝图格式、权限与限制](https://github.com/xmy3421126542-rgb/SeaLink/blob/v1.3.0-beta/docs/batch.md)

### 同一座 71 块方亭，改版前后用了多少 token？

本地 Minecraft Java 1.21.1 沙盒使用 NeoForge 21.1.256 和同一版 SeaLink 1.2.1 模组。服务端逐格对照了 150 个位置，三种建法的 71 个方块和 79 个空气格都与参照一致。

| 建造方式 | MCP 调用 | 请求 + 回复 | 合计 token | 较旧版节省 | 含一次工具列表 | 耗时 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1.2.1 · 逐格放置和读取 | 142 | 3,563 + 1,824 | **5,387** | — | 5,672 | 14.484 s |
| 1.3.0 · 一次提交 7 个长方体 | 1 | 146 + 26 | **172** | **96.8%** | 771 | 21.531 s |
| 1.3.0 · 使用已有的本地 NBT | 1 | 30 + 26 | **56** | **99.0%** | 655 | 22.609 s |

**统计范围**　用 `o200k_base` 分别统计每条 MCP 请求（工具名和参数组成的紧凑 JSON）与每条文本回复的 token 数。合计不含工具列表。若首次加载一次完整控制工具列表，旧版加 285，新版加 599，两种新版用法分别节省 **86.4%** 和 **88.5%**。蓝图一行假设文件已在本机。测试没有调用模型，未计设计、生成或传输蓝图、对话历史、推理、宿主封装和额外进度通知。实际 AI 账单会因模型和上下文而变。

**游戏内耗时**　三组都放了 71 块。新版增加施工前检查，游戏内读取从 71 次增至 142 次，所以这次用时更长。旧版仅统计成功完成的一轮，未计两阶段间固定等待的 0.6 秒。另做的 150 格区域检查只读不写，用了 79 个 token，未计入建造。

[两套分词器的原始数据](https://github.com/xmy3421126542-rgb/SeaLink/blob/v1.3.0-beta/docs/benchmarks/1.3.0-beta.csv) · [下载离线对比图](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Token-Comparison.html) · [下载调用记录和复算脚本](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Benchmark.zip)

**[Windows x64 安装器](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Setup-1.1-beta-x64.exe)** · [手动安装完整包](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-1.3.0-beta-full.zip) · [只升级工具](https://github.com/xmy3421126542-rgb/SeaLink/releases/download/v1.3.0-beta/SeaLink-Tools-1.3.0-beta.zip) · [发行文件与 SHA-256](https://github.com/xmy3421126542-rgb/SeaLink/releases/tag/v1.3.0-beta) · [AI 安装说明](https://github.com/xmy3421126542-rgb/SeaLink/blob/v1.3.0-beta/docs/ai-install.md)

Windows 安装器未签名，需要 .NET Framework 4.8。手动安装请从完整包中只选择一个与版本和加载器匹配的 JAR。仅 1.21.1 NeoForge 做过部分游戏内测试。
