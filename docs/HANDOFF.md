# 龙龙工作交接 · Saku Saku / v1.5.6（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.1`–`v1.5.6`）。

## 已完成
- v1.2.0 – v1.5.5（RapidOCR PP-OCRv4/v5、单边角括号修复、差分跳检、无边框穿透悬浮窗、8向缩放、全局热键、框选对白区、本游戏术语、取消过期请求、SSE 流式）。
- **`v1.5.6`（固定角色译名、姓名框防切字/切换监测、自动字号铺满与传统快译窗）**：
  - 实机诊断发现 `14,72,38,82` 切掉了 `Yuma` 首字母 `Y` 导致 `NAME::uma`→「乌玛」（7 行）且漏读 `Yuma`→`Yuri`；已扩宽默认为 `4,71,42,82` 并清除 `translations.db` 中错误的 `NAME::uma` 记录。
  - `ocr_worker.py` / `RapidOcr.cs` 新增 `speaker=True` 模式（小框 `2×` 放大、`18 px` 填充、低检测阈值 `0.28`）；`Live.cs` 增加姓名框独立像素差分监测，自动译名同步写入 `.vnproj` `session.Terms` 固定统一，新增「改译名」按钮及右键菜单。
  - `src/Overlay.cs` 新增 `OverlayAutoFont`（默认开启，二分测量 `9–40 pt` 自动铺满直至末行）与独立琥珀色「**快译窗**」（热键 `Alt+K`）。
  - 新增 `src/FastMt.cs`（`Google gtx` 优先、自动回退 `MyMemory`），与主字幕并行刷新；`Features.cs` 新增 50–52 号断言。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 恢复《Saku Saku》窗口实机验证 `v1.5.6`：`Yuma` / `Yuri` 姓名完整识别与切换、固定译名一致性、超长句自动字号铺满、「快译窗」并行响应速度（`Alt+K`）。
2. 按 `CHANGELOG.md` 推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
