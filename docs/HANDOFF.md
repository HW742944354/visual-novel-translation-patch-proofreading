# 龙龙工作交接 · Saku Saku / v1.5.7（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.1`–`v1.5.7`）。

## 已完成
- v1.2.0 – v1.5.6（RapidOCR PP-OCRv4/v5、单边角括号、差分跳检、无边框穿透/8向缩放悬浮窗、全局热键、框选对白区/姓名框、SSE 流式、固定角色译名、自动字号铺满、Google/MyMemory 快译窗）。
- **`v1.5.7`（智能判别对白 / 心声 / 旁白 + 三色徽标 + 姓名角标噪点清理）**：
  - 实机验证 `v1.5.6` 已准确捕捉 `由梨→悠马→由梨` 切换，但无引号旁白/心声（rows 58/59/63/65）误延续了 `由梨` 且出现 `由梨+`。
  - `src/Live.cs`：新增 `ClassifyAndApplySpeaker` 条件延续状态机（仅带引号/续句引号时延续说话人；括号归 `【心声】`；无引号纯文本归 `【旁白】` 并支持可选「智能判别旁白/心声」零额外请求 LLM `[旁白]`/`[心声]` 轻标签，流式隐藏未完成标签前缀并剥离入库）。
  - `src/Overlay.cs`：三色徽标（对白青色、心声淡紫、旁白浅灰）；`NormalizeSpeakerKey` 剥离 `+`/`*`/`~` 等装饰噪点；清理 `translations.db` 中含装饰符号的 `NAME::` 记录。
  - `Features.cs` 新增 53–56 号断言。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 用户实机测试 `v1.5.7` 连续剧情中「对白（青）/ 心声（紫）/ 旁白（灰）」三色判别准确率、多页引号续句延续与 `由梨+` 清理效果。
2. 后续按 `CHANGELOG.md` 推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
