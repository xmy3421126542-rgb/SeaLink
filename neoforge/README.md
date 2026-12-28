# NeoForge 版本适配

仓库根目录的 Gradle 工程用于 Minecraft 1.21.1。其他九个 NeoForge 版本共用该工程的身份绑定、授权、指令和语言文件。此目录的脚本仅调整不同版本的游戏接口与模组元数据。

| Minecraft | NeoForge 编译依赖 | 运行时 Java |
| --- | --- | --- |
| 1.20.4 | 20.4.253 | 17 |
| 1.20.6 | 20.6.144 | 21 |
| 1.21 | 21.0.167 | 21 |
| 1.21.3 | 21.3.100 | 21 |
| 1.21.4 | 21.4.161 | 21 |
| 1.21.5 | 21.5.101 | 21 |
| 1.21.8 | 21.8.57 | 21 |
| 1.21.10 | 21.10.64 | 21 |
| 1.21.11 | 21.11.48 | 21 |

在仓库根目录用 Python 3.10 或以上版本生成对应的源码和资源。

~~~sh
python neoforge/build.py 1.21.8 build/neo
~~~

输出位于 `build/neo/1.21.8/src/main/`。可以在同版本的 NeoForge MDK 工程中用这个目录替换示例模组的源码与资源，然后运行该工程的 Gradle 构建。若 MDK 已有模板自动生成模组元数据，请关闭重复的模板任务。

已有本地编译依赖时，也可以直接用 JDK 21 运行下列命令。请把版本号和依赖列表一同换成目标版本，JDK 未加入 PATH 时另外传入 `--jdk` 和 JDK 根目录。

~~~sh
python neoforge/build.py 1.21.8 build/neo --classpath-file classpath.txt
~~~

`classpath.txt` 采用 UTF-8 编码，每行列一个本机 JAR 绝对路径。需要目标版本按 Mojang 官方命名映射的客户端、NeoForge universal、对应的 FML loader 和 bus、NeoForged mergetool API、该版本的游戏库与编译依赖。若使用原版客户端，须先在本地完成名称映射。不要把游戏文件或带本机路径的列表一并发布。

1.21.5、1.21.8、1.21.10 与 1.21.11 使用 [NeoForge 的访问转换器](https://docs.neoforged.net/docs/1.21.11/advanced/accesstransformers/) 设置移动向量。直接编译时，类路径还需 ASM 9.6 或以上版本。`PrepareInput.java` 只在临时编译目录内调整该字段的可见性。生成的模组 JAR 包含转换器配置、SeaLink 类与资源，游戏类留在编译环境内。

直接编译的成品放在 `build/neo/` 下。建议在单独的测试实例中检查改键、绑定、切换世界、暂停撤权和移动中断后再安装到常用实例。
