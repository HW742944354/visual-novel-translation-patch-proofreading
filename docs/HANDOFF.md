# 龙龙工作交接 · Saku Saku / v2.0 开发快照

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。此次因 5 小时额度剩 1% 交接，无须重新设计。

## 已完成
- v1.2.0 d4556e8 加入 XP3 识别和英文 OCR，v1.3.0 20ed128 解决主窗口为空，通过同路径进程最大有效窗口绑定。两个版本已分别通过当时的安装包和部分回归测试。
- v2.0 开发中。src/Transcript.cs 为每个游戏保存独立 vnproj，支持校对锁定和本地记忆。tests/Features.cs 覆盖记录、锁定和重新载入。测试程序先前已通过，最新 DPI 和描边调整后还要再跑。
- 真实游戏由之前的测试启动，交接时仍在运行。Steam 版是吉里吉里/KAG，XP3 内脚本标记为受保护，未修改游戏资源，不要尝试破解或替换封包。游戏自行写入运行日志和自动记录。原始 savedata 备份在 %LOCALAPPDATA%\VNTranslate\testing\SakuSaku-120\before，不要自动覆盖恢复。
- 实机诊断发现 DPI 虚拟化导致 1280×720 被截成 853×480。GameCapture.Grab 现在线程级切换到物理像素并恢复。Saku Saku 默认范围改为 20,82,86,98，English · 本地，白字增强开启，走 OutlinedText.Prepare 和 Normalize。实测可读真实首句，置信度 86，DeepSeek 正确返回中文，SQLite 二次读取约 2.8 ms。仅验证了一句，走编译产物中识别、请求和缓存方法，未验证连续剧情和完整 UI。未将游戏对白写入仓库。本机 crop.png 仅作局部校准，在上述测试目录。测试时 Computer Use 只能找到游戏的空主窗口，用户手动翻页，软件本身可读实际渲染窗口。
- dist/VNTranslate.exe 已编译最新开发版。ZIP、安装包和 SHA256SUMS 仍是 1.3，不能直接发布。当前快照不打 2.0 标签。DeepSeek 已通过本机 DPAPI 配置，不打印配置，不重复索要密钥。

## 下次按顺序进行
1. 先查额度及 git status、git log、远程标签。查 sakusaku 是否已在运行，不要重复启动。用游戏库添加该 EXE，实时翻译 → 绑定所选游戏 → 本地预览。调整过的旧范围可能优先于新默认值，手动检查。确认原文匹配后再测试少量翻译，避免后台持续计费和捕获桌面。测试多行、菜单、场景切换、悬浮窗、校对与重启复用，特别留意样本不足导致的描边误识别。
2. 修复已知问题。tests/TestSakuSaku.ps1 仍用旧裁剪 8,73,92,93 和普通 LightText，它会清空内存位图后绘自写句子，仅能作为字体样例。需另加真实窗口测试，用新版范围和 OutlinedText，不将游戏文本或图像提交。检查 OCR 收录项目与手动打开同一工程的写入冲突、监听中换源及错误恢复。校验游戏记录打开时不会丢失已有编辑。
3. 在根目录使用 powershell -NoProfile -ExecutionPolicy Bypass -File 分别运行 scripts/build.ps1、tests/TestApi.ps1、tests/TestExtraction.ps1、tests/TestLauncher.ps1、tests/TestSakuSaku.ps1 -GameExe "F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe"。可选 tests/TestRenpy.ps1 -Sdk "$env:TEMP\VNT110-check-69a7\renpy-8.6.2-sdk"。更新仍为 1.1 的 README，运行 scripts/package.ps1 重新生成安装包、便携包和哈希，再做最终回归。检查 git diff 和敏感数据，完成后提交，正式标签 v2.0.0 并同步 origin main。保留现有用户工程与存档。
