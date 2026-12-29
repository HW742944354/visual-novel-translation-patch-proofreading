# 龙龙工作交接 · Saku Saku / v1.5.8（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.1`–`v1.5.8`）。

## 已完成
- v1.2.0 – v1.5.7（RapidOCR PP-OCRv4/v5、单边角括号、差分跳检、无边框穿透/8向缩放悬浮窗、全局热键、框选对白区/姓名框、SSE 流式、固定角色译名、自动字号铺满、Google/MyMemory 快译窗、智能判别对白/心声/旁白三色徽标）。
- **`v1.5.8`（智能像素判停防打字机半句抢翻）**：
  - 实机 `v1.5.7` rows `67–79` 中 8/13 行因 `rapidFast` 抢跑停在字母 `y/s/t/g/e`；同时确认 `Role` 已干净无 `由梨+` 噪点（`美绪`/`旁白`/`由梨`/`悠马`）。
  - 移除 `rapidFast` 抢跑，改用「`200 ms` 快轮询 + `lastSig`/`lastOcrSig` 分离 + `EndsSentence` 句尾判定 + 动效背景 `8` 周期（`~1.6 s`）兜底放行」：吐字时跳过 OCR/API，完整句停下即刻触发，无标点再多稳 1 帧确认。
  - `Features.cs` 新增 57 号断言。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 实机验证 `v1.5.8` 在《Saku Saku》打字机推进时的句尾完整性、响应速度与 Token 节省效果（建议游戏内把文字显示速度调至最大/瞬显体验最佳）。
2. 按 `CHANGELOG.md` 推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
