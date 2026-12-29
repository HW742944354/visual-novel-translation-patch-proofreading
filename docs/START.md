# VNTranslate 2.0 预览版

Windows 10/11 x64。解压到独立目录，运行 VNTranslate.exe。配置、对白与模型位于 %LOCALAPPDATA%\VNTranslate。请保护本地记录。

1. 翻译设置 → 选择协议 → 保存并测试。英中离线安装需要 Python 3.12 x64、py、tar、curl 和联网。日语转译可能误译。在线模式会向所选服务发送文本，可能产生费用。
2. 游戏库 → 添加游戏 → 实时翻译 → 显式选择来源。OCR 需框选对白并本地预览，HOOK 需启动游戏并选择正文线程。确认后开始监听。可选的 install-rapidocr.ps1 / install-ja.ps1 / install-hook.ps1 用于增强识别，先检查脚本内容和游戏规则。
3. 校对游戏记录 → 逐句锁定 → 应用锁定字幕 → 重新监听。仅助手显示，可停用。请核对所选游戏。
4. 明文游戏先复制测试目录，识别并提取后保存工程，批量续翻并校对。生成差异补丁，关闭游戏再安装。保留 .vnpatch 和 .vn-original 以便恢复。XP3 仅限标准、无保护 UTF-8 KS，先提取再向工作副本应用差异补丁，最后导出新包。不要覆盖原包。

完整说明见私有仓库 README.md 和 docs/ROADMAP-2.md。尚未完成全游戏验收。
