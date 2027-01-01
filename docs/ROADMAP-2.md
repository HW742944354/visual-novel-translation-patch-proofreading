# 1.8 至 2.0 路线图与实施方案

当前基线：**`v2.1.1`**（分支 `longlong/saku-flow` & `main`；`v2.0.0` 已于 2027-01-01 经用户明确同意进入正式里程碑，`v2.0.1–v2.0.5` 完成图标/UX/审查收口，`v2.1.0` 完成 GARbro 19 种可写格式与 XP3 方案库重打包匹配，`v2.1.1` 完成鱼鱼 DSH CLI 两轮独立只读审查整改）。

## 用户定型四段式主流程计划（`v1.9.2 → v2.0.0`）

> 目标体验：**① 提取解包游戏对话生成 `.vnproj` 工程 → ② 在同一工作台选择在线 API / 在线引擎 / 离线本地生成初版译文 → ③ 筛选精修锁定人工校对 → ④ 按游戏格式一键导出补丁并自动回读校验。**

| 阶段版本 | 对应主流程环节与交付项 | 验收标准 |
| --- | --- | --- |
| **`v1.9.2`（已完成）** | **②→③ 同屏整合**：在「校对工作台」内嵌 `成片直翻` 工具条（10 种引擎 + 7 种方向同步 + `批量翻译初稿`/暂停 + 实时待译计数）；向导第 2 步直留工作台启动；收紧 XP3 媒体包过滤，精确锁定 `data.xp3, append_animate.xp3`。 | 断言 **1–82** 全过；《三色绘恋》精准识别 2 份脚本包；《Saku Saku》`227/227`。 |
| **`v1.9.3`（已完成）** | **② 初稿质量与 ③ 校对效率（仅面向无保护/授权明文闭环）**：(1) 批量初稿失败行追踪、连续失败/鉴权错误保护、按目录/文件范围试翻与字符预估、一键「重试失败/补译空行」与「查看失败」；(2) 校对台内嵌**并排双候选对比面板**（不自动覆盖/不自动锁定、保留撤销记录、严格对齐工程与语言方向）；(3) `FastMt` SQLite 持久化缓存（检查 MyMemory `responseStatus` 防污染、区分 `auto` 与显式源语言、尊重取消令牌）；(4) KAG 嵌套/大小写无关 `[ISCRIPT]`/`[ENDSCRIPT]`、空 `#` 复位旁白、独立 URL 过滤与 `.sig` 合规保护提示。 | 断言 **1–83** 全过；龙龙 `gpt-6.3-astra` 5 项阻断与 7 项次要意见全部修完；8 套回归全绿。 |
| **`v1.9.4`（已完成）** | **① 智能剧本发现与要素识别预览（仅限已解包/无保护明文目录）**：新增 `ScriptDiscovery.cs` 与「文本提取 → 智能发现文本」预览窗口，自动过滤媒体与 `tl/cache/saves` 目录、检测编码与文本密度、解析 `.ks`/`.rpy` 只读入口引用链、标记疑似 `*_en`/`test`/`backup` 废案、预识别并统计 **对白/说话人/旁白/心声/选项** 与示例样句；强化 KAG 嵌套 `[link][font]...` 选项、`【角色】（心声）` 与 Ren'Py 心声识别（**绝不改写 `Text`/`Location`**）。 | 断言 **1–84** 全过；龙龙 `gpt-6.3-astra` 4 项阻断与 8 项次要意见全部修复；8 套回归全绿。 |
| **`v1.9.5`（已完成）** | **界面精简整合**：将独立「文本翻译」页整合进校对工作台并统一命名为 **`翻译与校对`**（侧边栏 6 项 → **5 项**）；内置可折叠 **`单句即时翻译`** 面板（未加载工程自动展开、加载工程自动折叠、支持「填入当前行原文」防覆盖确认）；彻底移除「雨后的车站」使用样例与「体验校对示例」按钮（保留 `Profile.Draft/Locked` 兼容旧 `profile.xml`，新配置不再预填样例文案）；同步重排页面索引并补齐空工程空指针守卫与批翻/单句互斥。 | 断言 **1–85** 全过；龙龙 `gpt-6.3-astra` 3 项阻断与 4 项次要意见全部修复；8 套回归全绿。 |
| **`v1.9.6`（已完成）** | **四阶段清晰重组（保留「实时翻译」不动）**：侧边栏重构为 `游戏库` + **`1. 内容解包与文本搜索`** + **`2. 工程制作与自动翻译`** + **`3. 人工校对工作台`** + **`4. 重打包与还原验证`** + **`实时翻译`（原样保留）** + `翻译设置`。新增 `StageWorkbench.cs`（只读跨文件流式文本搜索、全量静态预检报告、`.vn-original` 备份状态检查、追加式操作日志 `PackLog`）。 | 断言 **1–86** 全过；龙龙 `gpt-6.3-astra` 确认 `LiveScroll` 与实时逻辑零改动，审查阻断与次要项全部修完；8 套回归全绿。 |
| **`v1.9.7`（已完成）** | **标题去序号 + 四面板导航补齐 + 原生合规归档浏览器 & BlueKiri 工具**：去除四标题/提示/弹窗步骤编号并保留全部跳跃；为「工程与翻译」「重打包与验证」补齐 4 芯片导航栏（含 `重打包验证`）；原生 C# 集成 `KiriKiri工坊.exe` 合规非破解功能（`ArchiveWorkshop.cs` + `BlueKiriTools.cs` + `xp3.py` 时间戳/终止符选项），严格排除 `GARbro`/`krkrxp3`/`neko_vol*`/`CxEncryption`/`attempt`。 | 断言 **1–87** 全过；龙龙 `gpt-6.3-astra` 审查 10 项阻断全部修复；8 套回归全绿。 |
| **`v1.9.8`（自动化与安装验证通过，实机验收未做）** | **集成 KiriKiri 工坊 v2.3 全部功能 + 新运行时**：五种 XP3 加密方式（`none` / `neko_vol0` / `neko_vol0_steam` / `neko_vol1` / `neko_vol1_steam`）用于预览、解包与加密重打包（多次批量解包共用当前选择，`none` 下含加密条目的包跳过并提示）；新增 `GarSchemeDialog.cs` 方案库（搜索 / 类型筛选 / 对当前可见列表前 240 个方案调用 `garbro_bridge attempt` 自动试探 / 解包全部或选中）；新增 `ArchiveExternal.cs` 支撑 GARbro 通用归档（XP3 / ZIP 优先内置，任一内置解析失败回退 GARbro；7z / rar 等走 GARbro）；本地浏览单击快速打开、`Ctrl` / `Shift` 多选、双击目录或系统默认程序打开、批量解包 XP3 按包名同名子文件夹；新增随包 `dist\runtime`（GARbro、garbro-bridge、krkrxp3）。 | 8 套回归全部 exit 0；`TestLauncher` 断言 **1–88** 全过；`scripts/package.ps1` 输出 `PASS: install, shortcut, hash, uninstall, portable ZIP`；发布哈希与验证记录见 [ACCEPTANCE.md](ACCEPTANCE.md)；独立只读审查初查 B1/B2/B3 及主要建议已整改，第二轮独立复审通过（无阻断项）。双主线实机全流程验收尚未进行。 |
| **`v1.9.9`（已完成 · Saku 文本翻译+补丁，自动化与隔离验证通过）** | **Saku Saku `data\scenario\*.txt` 块级提取 / 全量翻译 / UTF-16LE BOM 补丁**：`Extraction.cs` 增加 Saku 块解析（`【角色】` + 多行正文、`@`/`*`/`;` 过滤、纯标点对白放行）；`Patch.cs` 增加 `data\scenario\*.txt` 安全路径与块级 `Render`（按行范围校验原文、保留换行、写 UTF-16LE BOM）；实测 172 文件 / 49,721 行全部有译文，生成 `.vnpatch`（172 文件，5,076,949 B）并完成安装→重扫→还原验证（missing=0、mismatch=0、restore changed=0）。 | 8 套回归全部 exit 0；`TestLauncher` 断言 **1–89** 全过；package PASS；未做游戏内目视验收。 |
| **`v1.9.10`（已完成 · Saku 中文补丁实机生效：Cx 加密 patch2.xp3 覆盖包）** | `ArchiveExternal.cs` 新增 `GarbroCxRepackPath` / `GarbroCxRepackAvailable` / `RepackXp3Cx`；随包新增 `garbro_cx_repack.exe`；`Patch.cs` 全部 Saku 场景补丁改为 `patch2.xp3` Cx 覆盖分支（`.vn-created` / `.vn-original` 标记、纯 Cx 恢复）。`G:\SakuSaku_Test_v199` 安装→Load→存档读档显示中文。 | 8 套回归 exit 0；`TestLauncher` 断言 **1–90** 全过；package PASS；实机读档中文，读档确认框乱码待查；全流程验收未做。 |
| **`v1.9.11`（已完成 · Saku 全自动验收：隔离副本 → Cx 补丁 → 实机读档 OCR → 自动还原）** | 新增「全自动验收（Saku）…」入口；`AutoVerify.cs` 实现 robocopy 隔离副本+sha256 清单、Cx 补丁安装、像素状态机、自动读档、对话栏 RapidOCR 中文判定、自动关闭与还原；`tests/Features.cs` 增断言 91。 | 新副本 `G:\SakuSaku_AutoVerify_Test` 自动验收 Passed=True（OCR 8 汉字 / 72.7%）；`G:\SakuSaku_Test_v199` 复跑通过；TestLauncher 1–91、8 套回归与 package PASS；读档确认框乱码已知。 |
| **`v1.9.12`（已完成 · 读档确认框断点修复 + Saku 全流程自动任务）** | 修 `custom.tjs getMessageMap` 丢 `yesnoMatch` 的根因：包根合并 `dialog.func`（原 part + `AskLabelChanged`/`AskStartFail`）+ 无 BOM `dialog.csv` → 174 条目 Cx patch2；`CustomYesNoDialog` 用中文 replace。新增 `src/WorkflowOrchestrator.cs` + Shell「全流程自动任务（Saku）…」：预检 → 复用/创建副本 → 生成 `.vnpatch` → 自动验收 → JSON/MD 报告；`AutoVerify` 保存 `confirm.png/confirm2.png`，`dialogue.png` 只取最终对话截图。 | 全流程真实验收 `workflow\reports\20270101-032536` / auto `20270101-032619`：OCR 8/11=72.7%，还原=通过；`confirm2.png` 中文提示无乱码；8 套回归 + TestLauncher 1–92 全过；package PASS。 |
| **`v2.0.0`（正式里程碑 · 独立审查整改 + 全流程自动任务集成验证）** | 合并 Antigravity / Codex 两份独立只读审查 27 个去重处理项（29 files）：副本保护、GARbro 路径检查、Windows 参数转义、runtime 路径来源、Setup 回滚、Saku Cx 校验、Live CTS、XP3 超时、续跑预检等；`build.ps1` / `TestLauncher` / 8 套回归 / 完整 Saku 自动任务 / package 全部通过。 |
| **验收收口（`v2.0.0` 前置）** | **双主线实机验收**：完整验收《Saku Saku》实时主线 + 《三色绘恋》隔离副本补丁（解包/智能发现→建工程/批翻→精修→预检与导出扁平 `patchN.xp3`→实机对话/选项/存读档/还原验证）。 | 问题单清零，形成完整实机验收报告。 |
| **`v2.0.0`（已发布 · 2027-01-01）** | 用户 m14213 明确同意进入 v2.0.0 大版本；双独立审查整改、自动回归、完整 Saku 自动验收与安装/便携包验证完成。 | 用户确认；新装/升级/便携包校验通过；发布哈希见 CHANGELOG。 |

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
- **`v1.9.10`**：Saku 中文补丁改用 Cx 加密 `patch2.xp3` 覆盖包；独立副本实机读档显示中文（说话人「悠真」）；8 套回归 exit 0、断言 1–90、package PASS；读档确认框乱码待查。
- **`v1.9.12`**：读档确认框乱码修复（包根 `dialog.func` / `dialog.csv` + `getMessageMap` 补丁）+ 全流程自动任务（`WorkflowOrchestrator.cs`）；全流程实测通过，OCR 8/11=72.7%，8 套回归、断言 1–92、package PASS。
- **`v1.9.11`**：新增 Saku 全自动验收（新建隔离副本→安装 Cx patch2→启动读档→RapidOCR 中文验证→自动还原）；新副本自动验收通过（8 汉字 / 72.7%）；TestLauncher 1–91、8 套回归与 package PASS；读档确认框乱码待查。
- **`v1.9.9`**：新增 Saku Saku 剧本文本块提取、全量翻译、UTF-16LE BOM 补丁写回与回滚；172 文件 49,721 行全覆盖，隔离验证 missing=0/mismatch=0/restore=0；8 套回归 exit 0、断言 1–89、package PASS。未做游戏内目视验收。
- **`v1.9.8`**：集成 KiriKiri 工坊 v2.3 全部功能（XP3 五种加密与重打包、GARbro 方案库、GARbro 通用归档、本地浏览增强），安装版与便携包随附 `runtime\`；8 套回归 exit 0、断言 1–88、安装 / 便携包验证 PASS，发布哈希与审查记录见 [ACCEPTANCE.md](ACCEPTANCE.md)；双主线实机验收未做。
- **`v2.0.0`**：全部验收记录经三方复核且用户明确确认后晋升。

## v1.8.7–v1.8.8 补译核对与 `patchN.xp3` 扁平封包修复（已完成）

- `v1.8.7` 完成离线重试、在线补缺、字体与标签检查和独立副本回滚（`46,392 / 46,403` 写入）。
- `v1.8.8` 审查 `main/Storages.tjs` 与 `system/Initialize.tjs` 发现 `patch5.xp3` 嵌套子路径导致游戏无法命中译文，已补齐 `xp3.py --flat`、`build-offline-patch.ps1 -FlatXp3` 与 `XpFlat` UI 选项；重打包 `F:\VNTranslate_Sanse_Ja_187\patch5.xp3`（`F43CD65D…`）并在 `TestGame` 实机截获 `00a.ks` 日文正文 **`に変わります。`**。下一步由用户完整走查对话/选项/新槽存读档，并复核 `retry-flash.ps1` 与《Saku Saku》`TestRealHook.ps1`。
