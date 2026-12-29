# 龙龙工作交接 · Saku Saku / v1.6.1（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`。

## 已完成
- v1.2.0 – v1.6.0（RapidOCR、智能像素判停、无边框穿透/8向缩放/独立关闭键、全局热键、SSE 流式、固定译名、自动字号、快译窗、三色徽标、Textractor v5.2.0 HOOK 双通道、OCR 宽边距与前缀合并）。
- **`v1.6.1`（HOOK 内嵌姓名拆分、自动匹配正文线程与重复回声折叠）**：
  - 实机 `HOOK`（rows `124–131`）已 100% 精确无截断（格式 `Yuma「...」` / `Mio「...」`），已定位 `NAME::yumayuma` / `NAME::miomio` 系回声重复所致。
  - 新增 `SplitInlineSpeaker`（内嵌姓名优先，不再依赖/占用独立姓名线程）、`ScoreThread` 自动绑定正文线程、`NormalizeSpeakerKey` 折叠成对回声（`YumaYuma`→`Yuma`、`悠马悠马`→`悠马`）；清理 `translations.db` 中 `NAME::yumayuma` / `NAME::miomio`。
  - `Features.cs` 新增 64–66 号断言。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 实机验证 `v1.6.1` HOOK 模式：内嵌 `Yuma「...」`/`Mio「...」` 自动拆分、无冗余姓名占位、自动匹配正文线程与三色徽标准确度。
2. 下一步推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
