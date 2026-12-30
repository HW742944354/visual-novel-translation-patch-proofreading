# 1.8 至 2.0 路线图与实施方案

当前基线：**`v1.8.2`**（分支 `longlong/saku-flow`）。严格遵循 [AGENTS.md](../AGENTS.md) 版本号红线：完整游戏实时翻译 + 真实明文原生补丁两主线全部通过并经用户同意前，严禁使用 `v2.0.0` 或任何 `2.x` 预发布号。

参考设计：[LunaTranslator](https://github.com/HIllya51/LunaTranslator)（输入与翻译引擎分离）与 [Argos Translate](https://github.com/argosopentech/argos-translate)（SentencePiece + CTranslate2 CPU 推理，不打包权重）。

## 已完成能力（至 `v1.8.2`）

- **实时采集**：DPI 物理像素窗口 OCR（Tesseract / RapidOCR ONNX）+ 可选 Textractor v5.2.0 `HOOK` 双通道、智能判停防抢翻、三色角色/旁白/心声徽标、双行分色联合自适应字幕窗与琥珀色副窗快译。
- **全可配翻译架构**：DeepSeek 独立通道（`Protocol=10`，零前缀兼容旧 `Saku` 缓存）、OpenAI 兼容（含 Ollama / llama.cpp / 硅基流动预设）、Claude、Gemini、Google gtx、MyMemory（HTML 解码）、DeepL / LibreTranslate 独立槽位、可选 Python `deep-translator==1.11.4` 扩展（`online_runtime\`）、Argos 双向离线 4 套模型（`en→zh`、`ja→zh`、`zh→en`、`zh→ja`、`ja→en`、`en→ja`）、快捷热切条、离线路线预检（`Offline.CheckRouteReady`）及逐句延迟提示。
- **稳定性与安全**：低完整性沙盒检测、保存失败完整回滚、在线↔离线无感热切与 `mt_worker` / `online_mt_worker` 原子并发回收。

## `v1.8.2` 实时翻译收口（当前待实机推进）

- **已落地**：`Offline.CheckRouteReady` 启动前预检（区分运行时缺失/单包缺失/中转包缺失/不支持方向）、`Receive()` 逐句耗时统计、LLM 外层 `「」`/`『』` 保真提示、`TestRealHook.ps1` 增加 `-MinLines`/`-DurationSec`/`-Scene` 与 `dup`/`overflow` 统计并补齐嵌入资源、`TestSakuSakuWindow.ps1` 兼容 `Protocol=10`。
- **最新实测（`Saku Saku` `197` 条）**：离线 `197/197`（`avg=89.7ms` / `p50=75ms` / `p90=146ms` / `max=1086ms`，`0` 丢角括号）；DeepSeek `Protocol=10` 抽样 `6/6`（`avg=2505.2ms` / `p90=2984ms`，发现 `1` 条丢角括号，已在提示词补充保真指令）。
- **待用户实机配合**：还原最小化的《Saku Saku》窗口进入对白，运行 `tests/TestRealHook.ps1 -GameExe "F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe" -OutputDirectory "$env:LOCALAPPDATA\VNTranslate\hook-verify-182" -MinLines 5 -DurationSec 180 -Scene opening` 并手动推进 5 句。

## `v1.8.3` 明文补丁闭环实施清单（《三色绘恋》· Codex 勘查结论）

`scripts/xp3.py` 已实现 UTF-16LE/BE BOM、`cp932`、`gbk` 元数据往返；最小工作量为**接通 UI + 补齐直扫保编码回写 + KAG 候选去噪**：

| 优先级 | 文件与位置 | 具体最小改动 |
| --- | --- | --- |
| P0 | `src/Patch.cs:149–175`、`scripts/xp3.py:264–272` | `Archive(false)` 增加编码下拉（自动严格 / `cp932` / `gbk`），仅解包追加白名单参数 `--legacy cp932` / `--legacy gbk`（注意两份传统文件若分属不同编码需支持逐文件覆盖）。 |
| P0 | `src/ExtractPage.cs:25–45`、`src/Extraction.cs:55,72–84,130–139` | 传入编码选择；统一按 BOM → 严格 UTF-8 → 指定传统编码解码并记录每文件实际编码。 |
| P0 | `src/Patch.cs:10–12,25–39,47–53,83` | 为 `Render` / `Build` 增加每文件编码标识与严格写回（保留 BOM/原换行；**cp932 无法表示简体字时必须报错定位文件与行号，禁止静默 `?`**）。 |
| P1 | `src/Extraction.cs:73–84`、`src/Patch.cs:59–67` | 新增 `IsKagDialogueCandidate` 过滤脚本残片/赋值/路径/纯控制符，保留短对白、假名与有效标点；提取与回写共用分段逻辑，保留原始行号与 `parts` 下标。 |
| P1 | `src/ExtractPage.cs:42–45` | 汇总显示文件数、编码分布、原始候选数、过滤数、有效候选数、异常文件数。 |

- **验收门槛**：203/203 份 KS 读取（201 UTF-16LE BOM + 2 传统编码）、未改脚本往返 SHA256 一致、98,111 候选去噪抽查无误删、隔离副本走通提取→续翻→校对→`.vnpatch`→XP3 回封→实机运行→卸载恢复原哈希。

## `v1.9.x` 与 `v2.0.0`

- **`v1.9.0–v1.9.1`**：非默认语言方向独立 `dialogues/<hash>.<pair>.vnproj`；校对台内嵌并排双候选对比面板；`FastMt` SQLite 持久化；按需轻量增强（历史对白抽屉 / 正则预处理 / TTS）。
- **`v1.9.2–v1.9.3`**：《Saku Saku》全程覆盖与《三色绘恋》补丁全流程回归复测。
- **`v2.0.0`**：全部验收记录经三方复核且用户明确确认后晋升。
