# 龙龙工作交接 · Saku Saku / v1.5.5（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.1`–`v1.5.5`）。

## 已完成
- v1.2.0 – v1.5.4（RapidOCR PP-OCRv4/v5、单边角括号修复、进程树清理、差分跳检、无边框穿透悬浮窗、全局热键、框选对白区、本游戏术语、取消过期请求、大记录防抖）。
- **`v1.5.5`（悬浮窗拖动/8向缩放、说话人姓名延续与 SSE 流式低延迟）**：
  - `src/Overlay.cs`：移除拦截鼠标的 `ScrollViewer`，任意位置拖动 + 8 向 `Thumb` 边缘/角缩放（`◢` 提示，穿透模式隐藏）+ 青色 `【姓名】` 标题显示。
  - `PlayRecord.SpeakerRegion`（《Saku Saku》默认 `14,72,38,82`，实机 `14–17 ms` / `conf=99–100`）：新增「框选姓名框 / 清除姓名框 / 清空延续」；无姓名截图自动延续上一位说话人；术语优先、`NAME::` 缓存 + 异步并行翻译（不阻塞对白），并写入 `.vnproj` `Role` 列与请求语境。
  - `src/Translation.cs` / `src/Live.cs`：新增 OpenAI 兼容 **SSE 流式 `RequestStream`**（兼非流式回退）、关闭 `UseNagleAlgorithm` / `Expect100Continue`、`RapidOCR` `200 ms` 轮询 + 高置信度单帧快启。
  - `Features.cs` 新增 47–49 号断言。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 实机连续游玩《Saku Saku》体验 `v1.5.5`（拖动/缩放字幕窗、说话人 `【姓名】` 显示与延续、`SSE` 流式响应速度）；如希望进一步压到 `100–300 ms`，可接入本地量化模型（Ollama / `llama.cpp` + SakuraLLM / HY-MT）或可选传统快译接口（Google/DeepL/Bing）。
2. 按 `CHANGELOG.md` 推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
