# 龙龙工作交接 · Saku Saku / v1.5.9（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.1`–`v1.5.9`）。

## 已完成
- v1.2.0 – v1.5.8（RapidOCR、智能像素判停、无边框穿透/8向缩放、全局热键、SSE 流式、固定译名、自动字号、快译窗、三色徽标）。
- **`v1.5.9`（角括号与情绪符号修复、纯符号句直通、姓名/心声分流与独立关闭键）**：
  - 实机 `80–114` 行定位：`「` 误识为 `┌`/`[`/`I`，`」` 误识为 `J`（`.J`/`!J` 4 次）/`.!`（2 次）；纯符号句（`!`/`!?`/`...`）被 `>=2` 字母规则过滤；无引号心声因残影姓名框误归角色；存在 `NAME::cyuma`。
  - 已在 `OutlinedText.cs`、`GameCapture.cs`、`Live.cs`、`Overlay.cs` 逐项修复并加双窗独立 `×` 关闭键；清理 `translations.db` 中 `NAME::cyuma`；扩展 `TestOcrSuite.ps1` 与 `Features.cs`（58–60 号断言）。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 实机验证 `v1.5.9`：感叹号/角括号完整性、纯符号情绪句翻译、姓名框与心声/旁白切换准确度、双悬浮窗右上角 `×` 关闭键。
2. 按 `CHANGELOG.md` 推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
