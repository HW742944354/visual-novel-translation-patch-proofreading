# 龙龙工作交接 · Saku Saku / v1.5.4（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.1`–`v1.5.4`）。

## 已完成
- v1.2.0 `d4556e8`、v1.3.0 `20ed128`、v1.4.1–v1.4.3、v1.5.0 `2d69067`（RapidOCR 离线深度学习 OCR）、v1.5.1 `73bb8e6`（单边角括号修复 + Worker 进程树清理）。
- **`v1.5.2` `d7f6bc2`**：`64×16` 帧像素差分跳检 + `RapidOCR` 轮询提速至 `300 ms`、`PID/HWND` 句柄缓存、`canonicalKeys` 规范词条隔离与长句模糊去重、「暂停/继续监听」按钮与右上角全局状态徽标、修复 `total_tokens` 兼容双计风险。
- **`v1.5.3` `80bbc0d`**：`src/Overlay.cs` 无边框圆角半透明悬浮窗（拖动记忆、字号/透明度、鼠标穿透 `WS_EX_TRANSPARENT`、右键菜单）+ 系统级全局热键（`F8` 双语、`F9` 暂停/继续、`F10` 显隐、`Alt+L` 穿透）。
- **`v1.5.4`**：可视化「框选对白区」、实时页「本游戏术语」快捷编辑、`CancellationToken` 最新句抢占取消旧请求、大记录（>200 行）延迟原子落盘、可选「跳过监听弹窗」。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 实机连续游玩《Saku Saku》验证 `v1.5.4` 整套实时体验（`300 ms` 差分跳检、无边框穿透悬浮窗、全局热键 `F8/F9/F10/Alt+L`、可视化框选、本游戏术语、快速翻页抢占取消）。
2. 如体验需要，后续可考虑 `v1.5.5` 流式（SSE）译文输出或独立说话人名框，再按 `CHANGELOG.md` 推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
