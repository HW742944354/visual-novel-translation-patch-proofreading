# 真实游戏验收与三方分工

> [!IMPORTANT]
> **版本状态说明（2027-01-01 同步）**：2026-12-30 之前曾严格执行 `v2.0.0` 正式门槛（历史 `2.0.0-preview.1~4` 仅作归档）。2027-01-01 经用户 m14213 明确同意进入 `v2.0.0`，其后依次推进至 `v2.0.5 → v2.1.0 → v2.1.1`（见 [AGENTS.md](../AGENTS.md) 与 [CHANGELOG.md](../CHANGELOG.md)）。后续未获用户明确同意前仍严禁擅自跳升大版本或未经验收晋升新小版本；`v2.1.0/v2.1.1` 的 GARbro 通用/加密重打包目前为合成往返校验，商业加密游戏实机重打包仍须按具体标题回读验收。

本表已于 **`v1.8.2`** 对齐实际代码基线（此前编号与 `v1.8.0`/`v1.8.1` 脱节问题已纠偏）。每一行必须具备真实游戏工程、提交号、运行指标与独立复核证据，合成测试仅用于回归。

## 已完成阶段（基线归档）

| 版本 | 核心完成内容 | 实测证据 |
| --- | --- | --- |
| `v1.7.1–v1.7.4` | 离线隔离与 `mt_worker` 并发回收、Low-IL 启动检测与保存回滚、HOOK/Argos 多句角括号对齐与双行分色字幕、在线↔离线无感热切 | `TestOffline`、`TestApi`、`TestLauncher` 1–70、`TestSakuPair` 173/173 |
| `v1.8.0–v1.8.1` | 9 种引擎通道（DeepSeek 独立 `Protocol=10`、OpenAI 兼容、Claude、Gemini、Google gtx、MyMemory、DeepL/Libre 独立槽位、Python `deep-translator` 扩展 `online_runtime\`、Argos 双向离线 4 套模型）、双向语言方向与快捷热切条 | `TestLauncher` 1–74、`TestOffline` 9 项、`TestSakuPair` 190/190；实测 DeepSeek/MyMemory/Python MyMemory 正常，限流与失效引擎友好提示 |

## 当前待验收与推进计划

| 工作项 | 主责 / 复核 | 状态与验收条件 |
| --- | --- | --- |
| **`v1.8.2` 文档对齐与实时主线基准** | 猫猫 / Codex | **部分完成**：已对齐文档、补齐离线路线预检（`Offline.CheckRouteReady`）、实时延迟显示与 `TestRealHook.ps1`（`MinLines`/`DurationSec`/`Scene`/`dup`/`overflow`）。已测 `Saku` **197 条**（`HOOK=38` / `OCR=159` / `Locked=1` / `DuplicateSources=0`）：离线 `197/197`（`avg=89.7ms` / `p50=75ms` / `p90=146ms` / `max=1086ms`）；DeepSeek `Protocol=10` 抽样 `6/6`（`avg=2505.2ms` / `p90=2984ms`）。**待用户还原最小化游戏窗口并推进 3–5 句（或 3 场景）完成连续 `HOOK` 实机验收。** |
| **`v1.8.3` 明文补丁基础设施（《三色绘恋》）** | 猫猫 / Codex | **已完成（编码/去噪/往返）**：已接通 `XpLegacy` 选择、`DecodeText`/`EncodeText` 严格保编码回写（禁静默 `?`）、`IsKagDialogueCandidate` 去噪与统计；实测 `203/203` 份 KS SHA256 与编码往返一致（`utf-16-le-bom: 201`, `cp932: 2`），`Raw=98111` / `Filtered=2656` / `Kept=95455` / `Errors=0`。`TestLauncher` 1–76 与 `TestPatchRoundtrip -Offline` 通过。 |
| **`v1.8.4` 离线批处理加速与补丁管线** | 龙龙 / 猫猫 | **已完成（引擎与管线）**：`mt_worker.py`/`Offline.cs`/`Batch.cs` 接入 `ctranslate2` `translate_batch` 批量推理与单句隔离，新增 `scripts/build-offline-patch.ps1` 无头补丁管线；`TestOffline`（含 `zh-ja`/`zh-en` 批处理、129 条跨分块）、`TestLauncher` 1–76、`TestPatchRoundtrip -Offline` 及合成双 XP3 续跑回滚均通过。 |
| **`v1.8.5` 《三色绘恋》序章日文补丁与说话人修复** | 龙龙 / 猫猫 | **已完成（序章 `97.87%`）**：修复 `【角色名】` 误转 ASCII `[Name]`，序章 `zh→ja` 达 **`1,241 / 1,268`（`VALIDATION=0`、`INVALID_OUTPUT=27`、`sanitized=0`）**；已生成 `.vnpatch`（`B13D97B9…`）+ `patch5.xp3`（`7BE890EB…`）并写入隔离副本 `F:\VNTranslate_Sanse_Ja_Test` 拉起游戏。**待用户点开序章目视确认日文字体/对话/存读档渲染。** |
| **v1.8.6 主线分片与回滚** | 龙龙 / 鱼鱼 | 主线八个范围共 46,403 条，实际改译 45,364 条（97.76%），1,039 条原文回退或未变。未纳入 *_en/。81 个 KS 的改译位置逐条回读一致。隔离工作区 204 个文件、独立游戏副本 371 个文件分别通过卸载前后 SHA256 清单对照。未进行游戏内字体、对话、选项和存读档验收。 |
| **`v1.9.0` 一体化补丁人工精修工作台与独立方向记录** | 猫猫 / 龙龙 | **已完成**：已落地 `PatchWorkbench.cs`（多 XP3 + `.vnpatch` 导入、10 项筛选、隔离重打包扁平 `patchN.xp3` 与回读校验、白名单 `report.json`、不可信 `workbench.json` 校验）与 `dialogues/<hash>.<pair>.vnproj` 独立记录。实测《三色绘恋》`203` 脚本 / `46,392/46,392` 精准回填、`81/81` 回读校验且导出 `patch5.xp3` SHA256 **`F43CD65D…DD2D16`** 与 `v1.8.8` 实机包字节一致；《Saku Saku》`v1.8.11` 实机最新 `227/227 Review 0`（`HOOK/000219–227` 零吞字母、角色精准）。 |
| **`v1.9.1` 一站式 4 步补丁向导与全按钮指引** | 猫猫 / 龙龙 | **已完成**：已落地 `WorkflowWizard.cs`（自动识别游戏类型与源 XP3/保护 `.sig`、自动发现旧工程/`dialogues` 记录、询问读旧或建新、可选批量/补丁/实时记录基础译稿、`④ 导出/应用` 智能分流、顶部统一 4 步进度条与全按钮 `ToolTip` 指引），通过断言 **81** 与龙龙只读 diff 审查。 |
| **`v1.9.2` 工作台整合「成片直翻」与 XP3 脚本包精筛** | 猫猫 / 龙龙 | **已完成**：已将 `ProofEngineQuick` / `ProofDirQuick` / `批量翻译初稿` / `ProofBatchStatus` 直接整合进「校对工作台」，与设置页/实时页同步并共享 `StartBatchTranslate()`；收紧 `MediaXp3Rx`（《三色绘恋》精确返回 `data.xp3, append_animate.xp3`）。通过断言 **82**。 |
| **`v1.9.3` 工作台效率、双候选与无保护剧本加固** | 猫猫 / 龙龙 | **已完成（待真实无保护章节试翻走查）**：已落地批量失败行汇总与一键「重试失败/查看失败」（严格隔离不误扩空行、重试绕过坏缓存、连续失败/401 保护）、递归目录/精确文件范围试翻与字数预估、内嵌并排双候选对比面板（按工程引用+路径隔离、不自动覆盖/锁定、严格 Argos 方向匹配）、`FastMt` SQLite 持久化缓存（校验 `responseStatus` 防污染、区分 `auto`/显式 `sl`）、KAG 嵌套/大小写无关脚本块与 `#` 复位旁白及 `.sig` 合规保护提示。龙龙（`gpt-6.3-astra`）5 项阻断与 7 项次要意见全部修复并通过断言 **83** 与 8 套回归。 |
| **`v1.9.4` 智能剧本发现与要素识别预览** | 猫猫 / 龙龙 | **已完成（待用户用无保护解包目录体验）**：新增 `ScriptDiscovery.cs` 与「智能发现文本」弹窗（跳过媒体/配置、严格编码识别、字符密度、`.ks`/`.rpy` 引用链、排除 `*_en`/`test`/`backup` 提示、预览样句与勾选导入）；增强 KAG `【角色】`/`角色「」`/嵌套 `[link][font]` 选项/`【角色】（心声）` 与 Ren'Py 心声识别（不动 `Text`/`Location`）。龙龙（`gpt-6.3-astra`）4 项阻断与 8 项次要意见全部修复并通过断言 **84** 与 8 套回归。 |
| **`v1.9.5` 合并「翻译与校对」并移除使用样例** | 猫猫 / 龙龙 | **已完成**：独立「文本翻译」整合进校对台统一为 **`翻译与校对`**（侧栏 6→5 项），内置 **`QuickTranslateExpander`**（无工程展开、有工程折叠、「填入当前行原文」防覆盖确认）；移除「雨后的车站」样例页与「体验校对示例」按钮（兼容旧 `profile.xml`）；修复 `tests/Features.cs` 与 `tests/RealGame.cs` 旧页签索引、空工程空指针守卫、`Btn("Use")` 未保存工程禁编辑与批翻/单句互斥。龙龙（`gpt-6.3-astra`）3 项阻断与 4 项次要意见全部修复，断言 **1–85** 与 8 套回归全绿。 |
| **`v1.9.6` 四阶段工作流重组（保留实时翻译不动）** | 猫猫 / 龙龙 | **已完成**：重构为 `1. 内容解包与文本搜索` / `2. 工程制作与自动翻译` / `3. 人工校对工作台` / `4. 重打包与还原验证`（`实时翻译` 页签与逻辑原样保留）；新增 `StageWorkbench.cs` 只读搜索、全量预检、备份检查与追加日志 `PackLog`。龙龙（`gpt-6.3-astra`）核验 `LiveScroll` 与实时逻辑零改动并修完审查意见，断言 **1–86** 与 8 套回归全绿。 |
| **`v1.9.7` 标题去序号、导航补齐与合规工坊工具集成** | 猫猫 / 龙龙 | **已完成**：去除四功能标题/弹窗步骤序号，为「工程与翻译」「重打包与验证」补齐 4 芯片跳转栏；原生 C# 集成无保护 XP3/ZIP 归档浏览器（`ArchiveWorkshop.cs`）与 BlueKiri 4 表单工具（`BlueKiriTools.cs`）及 `xp3.py` 时间戳/终止符选项；严格排除 `GARbro`/`krkrxp3`/`neko_vol*`/`CxEncryption`/`attempt`。龙龙（`gpt-6.3-astra`）10 项阻断全部修复，断言 **1–87** 与 8 套回归全绿。 |
| **`v1.9.8` 集成 KiriKiri 工坊 v2.3 全部功能（XP3 加密 / GARbro 方案库 / 通用归档 / runtime 随包）** | 猫猫 / 龙龙 | **已完成（自动化与安装验证；双主线实机验收未做）**：`ArchiveWorkshop.cs` 五种 XP3 加密方式（`none` / `neko_vol0` / `neko_vol0_steam` / `neko_vol1` / `neko_vol1_steam`）用于预览、解包选中/全部、多次批量解包与加密重打包；`GarSchemeDialog.cs` 方案库搜索 / 类型筛选 / 对前 240 个可见方案自动试探 / 解包全部或选中；`ArchiveExternal.cs` 支撑 GARbro 通用归档（XP3 / ZIP 优先内置，任一内置解析失败回退 GARbro；7z / rar 等走 GARbro）与本地浏览增强（单击打开、Ctrl/Shift 多选、双击目录或系统默认程序打开、批量解包到同名子文件夹）；`dist\runtime`（GARbro / garbro-bridge / krkrxp3，含 GARbro LICENSE）随安装版与便携包。**验证**：8 套回归全部 exit 0（本地隔离副本 `C:\Windows\TEMP\vn198_iso`）：TestApi 2.9s、TestExtraction 0.5s、TestLauncher 17.2s、TestPatchRoundtrip 3.1s、TestOffline 12.4s、TestRetryFlash 0.6s、TestMainline 13s、TestOcrSuite 4.7s；`TestLauncher` 断言 **1–88** 全过（第 88 条为 ZIP 前缀 / 内置 0 条→回退 GARbro 的 UI 级断言；RapidOCR R-EN 99,362 ms、R-JA 100,343 ms；Warm cache 0.985081 ms）；`scripts/package.ps1` 输出 `PASS: install, shortcut, hash, uninstall, portable ZIP`（安装测试改从本地 TEMP 副本运行），已去除 pdb、pycache。**发布（2026-12-31 04:38）**：`VNTranslate.exe` 638,464 B / 04:37:34 / SHA256 `D7684B11B2C413D914C9E9D12576E38D5CDD09C688D9D331929ADCA194942F83`；`VNTranslate-Setup.exe` 29,076,480 B / 04:37:40 / `FB553D50FC061A28AB7DD62B62D230C485ACFDA58B5C3B334A250D7F7A575B0D`；`VNTranslate-Portable.zip` 28,690,035 B / 04:38:02 / `E9009DA794E5C4D38DAD8DF511C03BFD1CA0AE6DBCE219CE6B22F1782BAFD086`。**独立只读审查 review-v198**：初查 B1（方案库空操作）、B2（ZIP 空/失败未回退 GARbro）、B3（旧哈希/旧包）已修复，主要建议已整改；**第二轮独立复审通过（无阻断项）**。 |
| **`v1.9.9` Saku Saku 剧情文本全量翻译与 UTF-16LE BOM 补丁闭环** | 龙龙 / 用户复核 | **已完成自动化与隔离验证（游戏内目视未做）**：`Extraction.cs` 增加 Saku `data\scenario\*.txt` 块解析（`Location` 起止行、`【角色】`、多行正文、`@`/`*`/`;` 过滤、896 条纯标点对白放行）；`Patch.cs` 增加 `.txt` 安全路径、块级替换并写 UTF-16LE BOM。实际产出 `F:\SteamLibrary\steamapps\common\Saku Saku\Saku Saku 中文翻译工程.vnproj`（49,721 行全部有 Target，12,430,004 B，SHA256 `658FDA11184E0E42E583E354039FCB8CB75B6BD00D138A303A63D0A6C40491B1`）与 `Saku Saku 中文翻译.vnpatch`（172 文件，5,076,949 B，`9DB2D63A271189DD7260BA536C7E63E113429642AC0BE824CD1251D07F526FA3`）。隔离验证安装后 BOM 172/186、重扫 49,805 行（工程 49,721 + test_stand.txt 62 + 3 个 .ks 22）errors=0、missing_locations=0 / mismatched_text=0、还原 changed=0。8 套回归 exit 0；`TestLauncher` 断言 **1–89** 全过；独立只读审查 review-v199 通过（无阻断项）；`scripts/package.ps1` PASS；发布：`VNTranslate.exe` 641,024 B / `D30ABAC0…5E5D9`，`VNTranslate-Setup.exe` 29,079,040 B / `0C4AE4D1…720E`，`VNTranslate-Portable.zip` 28,691,178 B / `FD73EA24…4843`。 |
| **`v1.9.10` Saku 中文补丁实机生效（Cx 加密 patch2.xp3 覆盖包）** | 鱼鱼 / 用户复核 | **已完成自动化 + 独立副本读档实测**：`ArchiveExternal.cs` 新增 `GarbroCxRepackPath` / `GarbroCxRepackAvailable` / `RepackXp3Cx`（scheme `Koi ga Saku Koro Sakura Doki`），随包新增 `garbro_cx_repack.exe`；`Patch.cs` 对全部 `data\scenario\*.txt` 补丁走 `patch2.xp3`：无原 patch2 创建并留 `.vn-created`，有则备份 `.vn-original` 再替换，恢复时回滚/移除。`G:\SakuSaku_Test_v199` 中由 v1.9.10 安装后启动读档，主对话中文正常（说话人「悠真」）；恢复后原哈希回来。8 套回归 exit 0；`TestLauncher` 断言 **1–90** 全过；`scripts/package.ps1` PASS；发布哈希见 CHANGELOG。已知：读档确认框文字仍乱码，待查；未做全流程实机验收。 |
| **`v1.9.11` Saku 全自动验收闭环（隔离副本 → Cx 补丁 → 实机读档 OCR → 自动还原）** | 鱼鱼 / 用户复核 | **已完成自动化 + 独立副本实机验证**：`src/AutoVerify.cs` 新增 `AutoVerifyWindow` 与 `AutoVerifyCreateTestCopy` / `RunAutoVerify` / `AutoVerifyClassify` 等；`Shell.xaml` 增「全自动验收（Saku）…」按钮（`SetupAutoVerify`）；UI 可打开。新副本 `G:\SakuSaku_AutoVerify_Test`（8172 文件 / 9.04 GB）跑通 Passed=True，OCR `「话题的后续啊，对了]`（Cjk=8、ratio=0.727），Installed/Restored/GameClosed=True，报告 `20270101-021537`；`G:\SakuSaku_Test_v199` 同跑通过。`tests/Features.cs` 断言 **91**；`TestLauncher` exit 0；8 套回归/package PASS。已知读档二次确认框仍乱码（自动流程两次 YES 通过），未做全流程对白/选项/存读档验收。 |
| **`v1.9.12` 读档确认框乱码修复 + Saku 全流程自动任务** | 鱼鱼 / 用户复核 | **已完成自动化 + 独立副本实机验证**：`custom.tjs getMessageMap` 补回 `yesnoMatch`（`AskLabelChanged` / `AskStartFail`），`patch2.xp3` 根内新增合并 `dialog.func` 与无 BOM `dialog.csv`（174 条目），`CustomYesNoDialog` 增加中文替换；`confirm2.png` 显示「剧本标签位置发生变化。是否仍要继续读取？」无叠字。`src/WorkflowOrchestrator.cs` + 「全流程自动任务（Saku）…」串起预检/复用或创建副本/构建 `.vnpatch`/自动验收/JSON-MD 报告；`AutoVerify` 补 `confirm.png`/`confirm2.png` 并在每轮更新 `dialogue.png`。全流程报告 `C:\Users\郝温\AppData\Local\VNTranslate\workflow\reports\20270101-032536`，auto `20270101-032619`，OCR「话题的后续啊，对了]」8/11=72.7%、restored/closed=true。`C:\Windows\TEMP\vn1912_iso` 8 套回归 exit 0；`TestLauncher` 断言 **92**；package PASS。发布哈希见 CHANGELOG。 |
| **`v2.0.0` 前双主线全流程验收与收口** | 三方 + 用户 | **已由用户明确同意进入 v2.0.0（2027-01-01，m14213）**：`Saku Saku` 全流程自动任务通过（报告 `20270101-060853`，OCR 8/11=72.7%，Installed/Restored/GameClosed=True）；本轮未在《三色绘恋》重新实施完整主线全流程。 |
| **`v2.0.0` 正式里程碑** | 鱼鱼 / Codex / Antigravity / 用户确认 | **已发布**：两份独立只读审查 27 个去重处理项、29 files 整改（Critical/High 已修）；`build.ps1` / `TestLauncher` / 8 套回归 exit 0 / package PASS；新装/升级/便携包验证通过，发布哈希见 CHANGELOG。 |

## 历史实测备注（保留追溯）

- `TestRealGame.ps1` / `TestSakuSakuWindow.ps1` 在 `v1.8.2` 已兼容 `Protocol=10` 独立 DeepSeek 槽。`sakusaku.exe` PID `19224` 在 `v1.8.2` 抓图探测时处于最小化，正确触发暂停采集保护。
- 《Saku Saku》历史记录 `TopRoles` 含早期残留 `乌玛:8` / `悠马悠马:2` / `澪澪:3`（非 `v1.6.1+` 新行），校对时需留意人工规整；新 `HOOK/` 行已达 38 条。
- 严禁将原文、截图、API 密钥和存档提交入仓库。

## v1.8.7 隔离验证

46,403 处中写入 46,392 处，保留 8 处纯标点和 3 处经核对的相同内容。原缺口 1,039 处中，最终采用离线 191、在线 820、复核改写 17、保留 11。81 个脚本回读通过，149 个标签无多译，正文术语修订涉及基线 1,705 处。游 Gothic、MS Gothic、Noto Sans SC 对补丁 2,079 个字符均无缺字。隔离安装卸载后 371 个文件哈希一致。

## v1.8.8 完整性审计、扁平封包修复与实机首帧验证

- **结构审计**：`81/81` 脚本 Adler32/UTF-16LE BOM/行号/EOL/控制符/`【】`/无 PUA 全部通过（`ISSUES={}`）；`CHANGED_LINES=40,490`（`KANA_LINES=38,132` / `HAN_ONLY_LINES=694`，其中 `unchanged_body=6`、`short_kanji_le6=322`、`longer_han_gt6=366`）。
- **修复致命加载缺陷**：定位 `main/Storages.tjs` + `system/Initialize.tjs` 要求 `patchN.xp3` 扁平化（`104/104` 裸文件名引用），原嵌套版 `patch5.xp3`（`35921102…`）不会覆盖 `data.xp3`。已新增 `xp3.py --flat`、`build-offline-patch.ps1 -FlatXp3` 与 `XpFlat` UI 选项，无损重打包 `patch5-flat.xp3`（`F43CD65D…`，81/81 字节一致）并覆盖至 `F:\VNTranslate_Sanse_Ja_187\TestGame\patch5.xp3`（旧包留存 `patch5-nested-bak.xp3`）。
- **实机验证**：在 `TestGame` 启动 `TricolourLovestory_chs.exe` 点击 `START` 推进序章 `00a.ks`，**已实机截获清晰日文渲染 `に変わります。`**（无缺字方块、原生光标正常）。

## v1.8.9 采集验证修复与 `retry-flash.ps1` 审计

- **《Saku Saku》最新 `216` 条复验与修复**：发现 `HOOK/000214–000216` 逐字双倍回显（`「「HH..」」`）致 `TestSakuPair` 报 `213/216`；已在 `HookEngine.ParseLine` 接入 `CollapseCharEcho`（断言 **77**），备份并修复历史 3 行原文，`TestSakuPair` 恢复 **`216/216 Review 0`**。
- **`sanse-ja-187` 在线 `456` 条对齐审计**：零源错配、零空译、零方括号/角括号失配、零邻行串位（长度比 `0.89/1.10/2.00`，`439/456` 含假名，仅 `1` 处 `QMARK_MISMATCH`）；`retry-flash.ps1` 已加固并补 `tests/TestRetryFlash.ps1` 离线全过。
- **《三色绘恋》一致性复核**：`SPEAKER_AUDIT` **`149/149` 无多译**，`04e_select.ks` `3` 项选项已译，仅 `5` 行含简中独有字待 `v1.9.0` 人工精修。

## v1.8.10 实机实时诊断与 4 项修复

- 对照用户实时窗口（`sakusaku.exe` PID `43904` + `VNTranslate 字幕` `799×89 px`）与 `translations.db` 定位并修复：① `GetTextExtentPoint32W` 丢双写字母（`good→god`、`all→al`、`childhood→childhod`），已降权并警示改选 `TextOut/ExtTextOut` 或 `RapidOCR`；② `LoadJournal` 跳过未锁定的 `offline://`/`mt://` 缓存防止污染 DeepSeek Flash；③ 双行全角 `「` 字号差左缩进对齐 + 恢复 `OverlayHeight=145` 防截切；④ `BuildSystemPrompt` 消除与 `[旁白]/[心声]/[对白]` 的指令冲突。断言 **78** 与全套回归通过。
- 待用户推进《Saku Saku》确认新画面（切换 `RapidOCR` 或非 `GetTextExtentPoint32W` 线程）后进入 `v1.9.0` 人工补丁精修工作台。
