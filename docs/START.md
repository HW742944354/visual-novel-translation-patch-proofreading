# VNTranslate 1.8.1（逐版本验收中）

Windows 10/11 x64。请将程序安装到 `%LOCALAPPDATA%\Programs\VNTranslate` 或解压便携包到桌面/普通目录后运行 `VNTranslate.exe`（勿在受沙盒保护的仓库 `dist\` 目录直接启动，否则可能因低完整性级别无法写入配置与缓存）。配置、对白与模型位于 `%LOCALAPPDATA%\VNTranslate`。请保护本地记录。

1. 翻译设置 → 自由选择 **翻译引擎**（在线 LLM API 预设 / 在线免密引擎 Google・MyMemory / DeepL・LibreTranslate / 可选安装 Python `deep-translator` 扩展 / 离线 Argos 本地模型）与 **语言方向**（自动・日・英・简中・繁中 互转，支持一键互换）→ 保存并测试。高级参数（采样温度、超时、流式、风格预设、备用模型、上限）均可自定义；实时翻译页顶部也可无感热切引擎与方向（不断开 HOOK）。英中/日中/中英日反向离线安装使用 `install-mt.ps1`（需 64 位 Python 3.12），在线 Python 扩展使用 `install-online-mt.ps1`。在线模式会向所选服务发送文本，离线模式严格拦截外网请求。
2. 游戏库 → 添加游戏 → 实时翻译 → 显式选择来源。OCR 需框选对白并本地预览，HOOK 需启动游戏并选择正文线程。确认后开始监听。可选的 install-rapidocr.ps1 / install-ja.ps1 / install-hook.ps1 用于增强识别，先检查脚本内容和游戏规则。
3. 文本提取页可「打开所选游戏对白」，无需启动游戏。这里只显示已记录内容。XP3 扫描会检查索引，条目数不代表句数。校对游戏记录 → 逐句锁定 → 应用锁定字幕 → 重新监听。仅助手显示，可停用。请核对所选游戏。
4. 明文游戏先复制测试目录，识别并提取后保存工程，批量续翻并校对。生成差异补丁，关闭游戏再安装。保留 .vnpatch 和 .vn-original 以便恢复。XP3 仅限标准、无保护 UTF-8 KS，先提取再向工作副本应用差异补丁，最后导出新包。不要覆盖原包。

完整说明见私有仓库 README.md 和 docs/ROADMAP-2.md。尚未完成全游戏验收。
