# 龙龙工作交接 · Saku Saku / v1.4.2（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.4.0`），逐步迭代与修复用第三位次版本（`v1.4.1`、`v1.4.2`）。

## 已完成
- v1.2.0 `d4556e8`（XP3 + 英文 OCR）、v1.3.0 `20ed128`（渲染窗口定位 + 裁剪记忆 + 预览/稳定帧）、v1.4.1 `1f584d0`（混合路径描边 OCR + 双预览 + 稳定性加固 + 版本规范）。
- **`v1.4.2`（已修复独立运行时 TLS 1.2/1.3 握手失败并同步 GitHub）**：
  - 根因：独立 `.NET Framework 4.x` 进程默认 `Ssl3, Tls`（TLS 1.0），导致双击 `VNTranslate.exe` 时请求 `https://api.deepseek.com` 报 `未能创建 SSL/TLS 安全通道`。在 PowerShell 反射测试中被宿主 TLS 配置掩盖。
  - 修复：`src/Translation.cs` 新增 `EnsureTls()`（强制 `Tls12` + try `Tls13`），`App.Main()` 和 `Request()` 均调用；`Live.cs` / `Transcript.cs` / `Translation.cs` 透出 `InnerException.Message`。
  - 验证：独立 `.exe` 宿主（非 PowerShell）实测调用 `dist/VNTranslate.exe` 真实连接 DeepSeek 成功。
  - `src/OutlinedText.cs`：升级为混合路径（纯灰防光晕 + 局部干净背景色差保留粉/蓝/金彩色描边字 + 深底无描边兼容），增强 `Normalize`（修复 `「」` 常见误读与 `|`→`I` 混淆，保护 `[tag]` 与单引号）。
  - `src/Launcher.cs` / `src/GameCapture.cs` / `src/Shell.xaml` / `src/Live.cs` / `src/Ocr.cs`：新增 `PlayRecord.Outlined` 与独立「描边增强（彩字/抗背景）」勾选开关（不再写死仅 `sakusaku.exe` 生效）；「本地预览」改为**左原图 · 右黑白识别图**双预览。
  - 含 `v1.4.0` 全部加固：`ClearSession()`、`Flush()` 防丢编辑、`StoreLine` 锁译保护、`Receive()` 失败重置 `last`、换源拦截、抓图瞬态重试 3 次、`ClearKey` 优先级修复与 HTTP `402` 提示。
  - 新增 `tests/TestOcrSuite.ps1`（9 类纯合成边缘场景 + `Normalize` 防护 + 可选 `crop.png` 指标）与 `tests/TestSakuSakuWindow.ps1`（无文本泄漏指标测试）。
  - **MSIX 环境修复**：已将原 Codex `LocalCache\Local\VNTranslate` 中的 `ocr-jpn`（4 项 SHA256 校验通过）、`profile.xml` 与 `translations.db` 同步到真实 `%LOCALAPPDATA%\VNTranslate\`；DeepSeek `deepseek-flash` 已通过 `dist/VNTranslate.exe` 实测。
  - **本轮验证结果**：`TestOcrSuite.ps1` 9/9 全过（`crop.png` `conf=94`，粉字 `95`，蓝字 `95`，金字 `90`，`「」` `69`，多行 `I` `95`，深底无描边 `95`）；`scripts/package.ps1`、`TestApi`、`TestExtraction`、`TestLauncher`（含 33–38 断言与中/英/日 OCR）、`TestSakuSaku.ps1` 均通过。
- 真实游戏 `sakusaku.exe` 未运行；XP3 脚本受保护，未修改游戏资源。原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 启动 `sakusaku.exe` 与 `dist/VNTranslate.exe`，绑定 `sakusaku.exe`（确认「描边增强」已勾选、范围 `20,82,86,98`、`English · 本地`），利用新增**右图黑白识别预览**连续实测：多行对白、人名/彩色字、选项菜单、场景切换、悬浮窗、即时纠错锁定与重启复用；若仍有误识别（如不同字体/艺术字/背景贴图），继续按 `v1.4.2` 小步迭代。
2. 下一步阶段规划见 `CHANGELOG.md`：`v1.5.0` 无边框悬浮窗与全局热键 → `v1.6.0` 实时上下文/术语库 → `v1.7.0` 完整汉化补丁实战闭环 → `v1.8.0` 日语游戏实机与长时稳定性 → 两条主线全部通过后再晋级 **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议在后台轮换，切勿提交到 Git。
