# 1.8 至 2.0 路线图与实施方案

当前基线：**`v1.8.9`**（分支 `longlong/saku-flow`）。严格遵循 [AGENTS.md](../AGENTS.md) 版本号红线：完整游戏实时翻译 + 真实明文原生补丁两主线全部通过并经用户同意前，严禁使用 `v2.0.0` 或任何 `2.x` 预发布号。

参考设计：[LunaTranslator](https://github.com/HIllya51/LunaTranslator)（输入与翻译引擎分离）与 [Argos Translate](https://github.com/argosopentech/argos-translate)（SentencePiece + CTranslate2 CPU 推理，不打包权重）。

## 已完成能力（至 `v1.8.2`）

- **实时采集**：DPI 物理像素窗口 OCR（Tesseract / RapidOCR ONNX）+ 可选 Textractor v5.2.0 `HOOK` 双通道、智能判停防抢翻、三色角色/旁白/心声徽标、双行分色联合自适应字幕窗与琥珀色副窗快译。
- **全可配翻译架构**：DeepSeek 独立通道（`Protocol=10`，零前缀兼容旧 `Saku` 缓存）、OpenAI 兼容（含 Ollama / llama.cpp / 硅基流动预设）、Claude、Gemini、Google gtx、MyMemory（HTML 解码）、DeepL / LibreTranslate 独立槽位、可选 Python `deep-translator==1.11.4` 扩展（`online_runtime\`）、Argos 双向离线 4 套模型（`en→zh`、`ja→zh`、`zh→en`、`zh→ja`、`ja→en`、`en→ja`）、快捷热切条、离线路线预检（`Offline.CheckRouteReady`）及逐句延迟提示。
- **稳定性与安全**：低完整性沙盒检测、保存失败完整回滚、在线↔离线无感热切与 `mt_worker` / `online_mt_worker` 原子并发回收。

## `v1.8.2` 实时翻译收口（当前待实机推进）

- **已落地**：`Offline.CheckRouteReady` 启动前预检（区分运行时缺失/单包缺失/中转包缺失/不支持方向）、`Receive()` 逐句耗时统计、LLM 外层 `「」`/`『』` 保真提示、`TestRealHook.ps1` 增加 `-MinLines`/`-DurationSec`/`-Scene` 与 `dup`/`overflow` 统计并补齐嵌入资源、`TestSakuSakuWindow.ps1` 兼容 `Protocol=10`。
- **最新实测（`Saku Saku` `197` 条）**：离线 `197/197`（`avg=89.7ms` / `p50=75ms` / `p90=146ms` / `max=1086ms`，`0` 丢角括号）；DeepSeek `Protocol=10` 抽样 `6/6`（`avg=2505.2ms` / `p90=2984ms`，发现 `1` 条丢角括号，已在提示词补充保真指令）。
- **待用户实机配合**：还原最小化的《Saku Saku》窗口进入对白，运行 `tests/TestRealHook.ps1 -GameExe "F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe" -OutputDirectory "$env:LOCALAPPDATA\VNTranslate\hook-verify-182" -MinLines 5 -DurationSec 180 -Scene opening` 并手动推进 5 句。

## `v1.8.3` 明文补丁基础设施闭环（已完成）

- 已完成 `XpLegacy` 旧编码回退 UI（`自动严格` / `cp932` / `gbk`）、`Extraction.DecodeText`/`EncodeText` 严格保编码回写（禁静默 `?`）、`SplitKagParts` + `IsKagDialogueCandidate` 去噪与汇总统计。
- 《三色绘恋》真实脚本只读验证通过：`203/203` 份 KS SHA256 与编码往返一致（`utf-16-le-bom: 201`, `cp932: 2`），`Raw=98111` / `Filtered=2656` / `Kept=95455` / `Errors=0`。

## `v1.8.4` 批处理离线翻译加速与无头补丁构建管线（已完成）

- `src/mt_worker.py` / `src/Offline.cs` / `src/Batch.cs` 接入 `ctranslate2` `translate_batch` 批量推理（批内去重、角括号保留、单句超长错误隔离、断点续翻）。
- 新增 `scripts/build-offline-patch.ps1` 无头补丁构建管线（多 XP3 隔离合并、`scenario-encodings.json` 保留、`.vnpatch` + 覆盖 `.xp3` + 无原文统计报告）。

## `v1.8.5` 《三色绘恋》`【角色名】` 修复与序章 97.87% 日文补丁（已完成）

- 修复行首 `【角色名】` 被 Argos 误转为 `[Name]` 的问题，增加 `VN_MT_THREADS` 与 `-CheckpointEvery`；序章 `zh→ja` 覆盖率由 **`92.27%` → `97.87%`**（`1,241 / 1,268`，`VALIDATION` `72 → 0`），生成 `patch5.xp3`（`7BE890EB…`）并在隔离硬链接副本 `F:\VNTranslate_Sanse_Ja_Test` 成功拉起游戏。

## v1.8.6 全主线构建与回滚

主线八个范围共 46,403 条，实际改译 45,364 条（97.76%），1,039 条原文回退或未变。未纳入 *_en/。81 个 KS 的改译位置逐条回读一致。隔离工作区 204 个文件、独立游戏副本 371 个文件分别通过卸载前后 SHA256 清单对照。未进行游戏内字体、对话、选项和存读档验收。 详见 [构建与实测](MAINLINE.md)。

## `v1.9.x` 与 `v2.0.0`

- **`v1.9.0–v1.9.1`**：一体化补丁人工精修工作台（支持读取已有 `.vnproj` 或导入 `.vnpatch` + 源 XP3、快速筛选「纯汉字/简中残留/疑问号差异/未锁定/角色名」、编辑锁定并一键生成与更新扁平 `patchN.xp3`）；非默认语言方向独立 `dialogues/<hash>.<pair>.vnproj`；校对台内嵌并排双候选对比面板；`FastMt` SQLite 持久化。
- **`v1.9.2–v1.9.3`**：《Saku Saku》全程覆盖与《三色绘恋》补丁全流程回归复测。
- **`v2.0.0`**：全部验收记录经三方复核且用户明确确认后晋升。

## v1.8.7–v1.8.8 补译核对与 `patchN.xp3` 扁平封包修复（已完成）

- `v1.8.7` 完成离线重试、在线补缺、字体与标签检查和独立副本回滚（`46,392 / 46,403` 写入）。
- `v1.8.8` 审查 `main/Storages.tjs` 与 `system/Initialize.tjs` 发现 `patch5.xp3` 嵌套子路径导致游戏无法命中译文，已补齐 `xp3.py --flat`、`build-offline-patch.ps1 -FlatXp3` 与 `XpFlat` UI 选项；重打包 `F:\VNTranslate_Sanse_Ja_187\patch5.xp3`（`F43CD65D…`）并在 `TestGame` 实机截获 `00a.ks` 日文正文 **`に変わります。`**。下一步由用户完整走查对话/选项/新槽存读档，并复核 `retry-flash.ps1` 与《Saku Saku》`TestRealHook.ps1`。
