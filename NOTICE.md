# Distribution notes / 分发说明

SeaLink Tools 1.3.0 Beta, SeaLink Client 1.2.1 & SeaLink Setup 1.1 Beta · All Rights Reserved

The source is available for inspection. No open-source license has been granted. SeaLink is an independent project. Neither Mojang nor the named platforms endorse it.

本项目保留所有权利，源码可供查阅。SeaLink 是独立制作的非官方项目。

The client JARs contain the SeaLink classes, resources and loader metadata. The separate Windows setup program includes the official Node.js 24.19.0 x64 executable for optional, per-instance use. See [Node.js and bundled dependencies](LICENSES/Node-LICENSE.txt). The Gradle wrapper is build tooling under the [Gradle license](LICENSES/Apache-2.0.txt) with [notices](LICENSES/Gradle-NOTICE.txt).

客户端 JAR 不附带游戏、加载器、AI 客户端或模型密钥。单独的 Windows 安装器内置便携版 Node.js，安装时只写入目标实例。Gradle Wrapper 仅用于编译。

AI assistance was used extensively for the implementation, tests, translations and release documentation. The product can be connected to a local AI tool host. It never contacts a model by itself.

本项目的代码、测试、翻译和说明大量使用生成式 AI 辅助制作。模组可以通过本机工具接入 AI，自身不会请求模型服务。
