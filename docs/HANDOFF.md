# 龙龙工作交接 · Saku Saku / v1.5.1（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.1`）。

## 已完成
- v1.2.0 `d4556e8`、v1.3.0 `20ed128`、v1.4.1 `1f584d0`、v1.4.2 `9cabab0`、v1.4.3 `41b5003`、v1.5.0 `2d69067`（RapidOCR 离线深度学习 OCR）。
- **`v1.5.1`（孤立角括号修复与进程树强杀保护）**：
  - 依据 `v1.5.0` 实机 12 行自检数据（无 `|`/`€`/`%`/`/`/`}`/`”`，仅剩跨段或右括号缺失造成的 3 处 `[` 与 1 处 `]`），在 `OutlinedText.Normalize` 增加严格防护的单边 `[`→`「` 与 `]`→`」` 规则，保留 `[player_name]`、行内 `[note]`、`Section 2]` 等防护。
  - `RapidOcr.KillLocked` 在崩溃/超时强杀 `venv` 启动壳时执行 `taskkill /T /F /PID`，杜绝底层 Python 3.12 子进程残留。
  - `TestOcrSuite.ps1` 新增 6 条孤立括号与防护断言。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 继续在《Saku Saku》多场景验证 `v1.5.1`；按需推进实时翻译体验优化（帧像素差分跳检降低空转 CPU 与提速轮询、无边框穿透悬浮窗 + 系统级全局热键、可视化拖拽框选、暂停/忽略菜单、长句/打字机防抢翻与异步取消旧请求、术语与角色名分离编辑）。
2. 长期路线见 `CHANGELOG.md`：`v1.6.0` 实时体验闭环 → `v1.7.0` 完整汉化补丁实战闭环 → `v1.8.0` 日语游戏实机与稳定性 → 两条主线完成后晋级 **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
