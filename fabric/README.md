# SeaLink 的 Fabric 客户端

每个 JAR 只匹配一个正式版。构建目标覆盖 1.19 至 1.19.4、1.20 至 1.20.6、1.21 至 1.21.11，共 24 个版本。首个正式版的版本号写作 `1.19`、`1.20` 或 `1.21`。

## 从源码构建

在仓库根目录执行命令。准备 JDK 21 和 Python 3.9 或更高版本，把 `JAVA_HOME` 指向 JDK 21。首次构建需要联网下载 Gradle、Fabric Loom 和对应的 Minecraft 依赖。

Windows PowerShell

```powershell
.\gradlew.bat -p fabric "-Pmc=1.21.1" clean build
```

Linux 或 macOS

```sh
sh ./gradlew -p fabric -Pmc=1.21.1 clean build
```

将 `1.21.1` 换为目标版本。默认值为 `1.21.1`。构建脚本在 Windows 调用 `python`，在其他系统调用 `python3`。可以用 `"-Ppython=/path/to/python"` 指定解释器。脚本只使用 Python 标准库。

上例的产物为 `fabric/build/libs/sealink-fabric-1.21.1-1.2.1.jar`。再次执行 `clean` 会清空这个构建目录。如果需要保留多个版本，请先把每次生成的 JAR 复制到其他目录。

## 安装与控制

使用与游戏版本完全一致的 JAR，放入客户端实例的 `mods` 目录，只保留一个 SeaLink 模组。构建使用 Fabric Loader 0.18.4，无需额外安装 Fabric API。1.19 至 1.20.4 生成 Java 17 字节码，从 1.20.5 起生成 Java 21 字节码。

进入世界后按 **Ctrl+F8** 绑定当前角色，初始权限为只读。按 **Ctrl+F9** 切换本次会话的本地控制。macOS 使用 **Command** 代替 Ctrl。Fabric 版使用固定快捷键。控制开启时，画面左上角会显示提示，隐藏游戏 HUD 时提示也会隐藏。

## 维护说明

`sources.py` 按版本选择输入、HUD 和注册表适配代码，从仓库根目录复用 `LocalAccess.java`、`Protocol.java` 和语言资源。生成的 Java 源码位于 `fabric/build/generated/sources/<版本号>/`。请修改 `fabric/src`、`sources.py` 或共享源文件，下次构建会重新生成代码。

四个客户端 Mixin 分别处理游戏刻、快捷键、移动输入和 HUD。注入点同时列出 Mojang 开发名和 Fabric intermediary 运行名。新增版本时，先核对目标方法、参数和继承字段，再启动对应版本验证绑定、暂停、控制撤销和切换世界。
