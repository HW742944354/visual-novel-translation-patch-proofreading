> [!NOTE]
> **版本状态说明（2027-01-01 同步）**：2026-12-30 曾因提前跳号退回 `v1.7.1`；2027-01-01 经用户 m14213 明确同意正式进入 **`v2.0.0`**，其后依序推进 `v2.0.1 → v2.0.2 → v2.0.3 → v2.0.4 → v2.0.5`，并按用户明确指令（补齐解包/重打包匹配算法并由鱼鱼审查修复）推进 **`v2.1.0 → v2.1.1`**。历史 `2.0.0-preview.1`–`2.0.0-preview.4` 仅作归档保留。

# 当前基线 v2.1.1 · longlong/saku-flow & main

## 2027-01-01 猫猫完成 `v2.1.1`（鱼鱼 DSH CLI 独立只读审查全部发现整改收口）

- **整改范围**：逐项整改鱼鱼在 `v2.1.0`（`a85acb3`）首轮审查中提出的 `3 High + 10 Minor` 并完成二轮只读复审（**`Blocker 0 / High 0` · `✅ 可放行 v2.1.1`**），打包前顺手补齐应用侧 `SafeMemberParts` 保留设备名、内置 `RepackDirectoryToXp3` 拒绝同名目录、失败回滚目标归属校验、`PureMoreCrypt`/`RhapsodyCrypt` 精确断言、空 Base64 协议错误与自愈 `WARN` 过滤、方案库独立 `try/catch` 及 `OnAutoClick` 类型赋值，同步 `ROADMAP-2`/`ACCEPTANCE` 基线（不改写已推送的 `v2.1.0` 标签；仅保留非 flatten 暂存磁盘空间要求与内置 XP3 流式复制/窄竞态 2 项低风险设计备忘）。
- **验证状态**：`scripts/build.ps1 -RebuildBridge` 与 `/warnaserror+` 零新增警告；`TestRepackParity.ps1`（`generic=18/18`、`SHORT_PATH_ALIAS_CHECK=PASS`、junction 拒绝、`xp3_verified=42`、`unsup=8`、`risk=3`、`gated=3`、`zero_leaks=True`）、`TestLauncher`（含 `9801–9807`）及 6 套核心回归（`TestExtraction`、`TestApi`、`TestOffline`、`TestOcrSuite` 11/11、`TestMainline` 100%+rollback、`TestPatchRoundtrip -Offline`）共 7 套核心套件全部通过。
- **发布产物（`scripts/package.ps1` `PASS`）**：
  - `dist\VNTranslate.exe`：`1,001,984 B` | `267495C7D3FCCE436603053458C531F1A6249D6CC6B90B06DB675CEF8E707614`
  - `dist\VNTranslate-Setup.exe`：`29,558,784 B` | `6083D9C9016E2F9628F91801EC84C67EA30FB569D937FA529AB4FB6394FBF513`
  - `dist\VNTranslate-Portable.zip`：`28,951,097 B` | `66B6BD68BEBF667182FDDAAD3EC38203D3F5510B3DEB4E662207086084755268`
- **边界**：以上为合成数据往返与自动化回归，商业加密游戏实机重打包仍需按具体标题回读验证。

# 上一基线 v2.1.0 · longlong/saku-flow & main · `a85acb3`

## 2027-01-01 猫猫完成 `v2.1.0`（GARbro 19 种可写归档 + XP3 方案库重打包匹配）

- **能力与边界**：实测随包 `GARbro` 上游程序集支持 **19 种**直接可写归档（18 种通用 + `XP3`）、**3 种**受限格式（`AMI` / `NPK` / `YPF`）、**53 类** XP3 方案（含 **448** 无加密标题）；其中 **43 类**通过合成往返、**8 类**上游未实现 `Encrypt`（双层拦截）、**2 类**（`SeitenCrypt` / `RhapsodyCrypt`）标注风险。上游只读格式无法凭空补写。
- **改动**：扩展 `dist/runtime/garbro-bridge/garbro_bridge.cs`（重编 `garbro_bridge.exe`）支持 `writable-formats`、`repack-xp3`（修 `NoCryptTitles` 空引用改 `new NoCrypt()`、改 `FileAccess.ReadWrite`、渐进枚举/目录上限/双层拦截）、`repack-arc`；更新 `src/ArchiveExternal.cs`（精确状态分级、严格 `DONE` 协议校验）、`src/GarSchemeDialog.cs`（`repackMode` + 支持列）、`src/ArchiveWorkshop.cs`（异步加载清单、独立 `dlgClosed`/`dlgBusy`、全控件禁用、扩展名保护、准确风险与成功提示）；新增严格发布门禁 `tests/TestRepackParity.ps1` 与断言 `9801–9806`。
- **审查说明**：用户原要求交由 `鱼鱼`（DSH NEXT CLI）审查，但本机 DSH Desktop 未运行且 `dsh.cmd` 仅在其注入终端内可用，无法直接从外部调用；改由 `龙龙`（Codex / `gpt-6.3-astra`）执行三轮独立只读复审，问题全部整改。
- **发布产物（`scripts/package.ps1` `PASS`）**：
  - `dist\VNTranslate.exe`：`995,840 B` | `C62C7C1D3293167B831C2CBC10714AE0DD02E90CD186F5E40AFC23B86B3BEEB7`
  - `dist\VNTranslate-Setup.exe`：`29,550,080 B` | `4F668582E13EDD0EDFE376D8637701CCE285D2223305DC0E5DE2D30D8A05790A`
  - `dist\VNTranslate-Portable.zip`：`28,946,638 B` | `6DE300712CF4B7B6333C5C2D2BA1DD7E3E44C621736166638A19F038F0F64B42`
- **边界**：以上为合成数据往返与自动化回归，商业加密游戏实机重打包仍需按具体标题回读验证。

# 上一基线 v2.0.5 · longlong/saku-flow & main

## 2027-01-01 16:33 猫猫完成 `v2.0.5` 打包、本机原子部署与逐版本 Git 同步

- **逐版本标签链（不改写历史）**：
  - `d38ad81` (`v2.0.1`) — `MITNC-1.0` 协议、方案 C-v2 图标与启动动画
  - `eb7cc92` (`v2.0.2`) — 模块 A–D（开发者主题、日志抽屉、上下文栏、术语编辑器、批翻进度/ETA、校对范围查找替换/撤销/实时行检查）+ 首轮龙龙审查修复（`22 files, +1,283/-150`）
  - `d5d7f1f` (`v2.0.3`) — 模块 E（`ArchiveWorkshop` / `BlueKiri` / 正序 `PackLog` / 无密钥配置导出导入）+ 第二轮龙龙审查修复（`10 files, +299/-45`）
  - `9f52fb3` (`v2.0.4`) — 模块 F（实时页纯 UI 徽章，零改动 OCR/HOOK/MT）+ 第三轮龙龙审查修复（`8 files, +88/-8`）
  - `bb409f5` (`v2.0.5`) — 独立收口修复：B1/B2/H-01/M-01 未保存工程保护与延迟清脏、B-01 `FilterProof(false)` 防回写 Undo/批翻、H1/H-02/H-03 异步提取互斥与保留旧工程、H2/H3/H-04/M-02 脱敏与配置导入回滚隔离、`ArchiveWorkshop` 忙碌导航锁、`PackLog` 超长单行截断提示与子窗 `Esc` 绑定（`17 files, +286/-105`）
- **审查与测试**：龙龙（`gpt-6.3-astra`）三轮只读复审终审结论 **`✅ 可提交 v2.0.5`**；`/warnaserror+` 零警告、`DIFF_CHECK=0`、`SECRET_HITS=0`；`TestLauncher`（含加固断言 `9701–9708`）、`TestExtraction`、`TestApi`、`TestOffline`、`TestPatchRoundtrip`、`TestOcrSuite`（RapidOCR 11/11）、`TestMainline`（100% + rollback）通过。
- **发布与部署（`scripts/package.ps1` `PASS`）**：
  - `dist\VNTranslate.exe`：`977,408 B` | `7032344255C9FC18FBAF71004F53CBC35907E9D99DB73F2393DFCAC33C6ED54E`
  - `dist\VNTranslate-Setup.exe`：`29,524,480 B` | `FE4CD859A7E888ABBD489927B990AC3927FA9BDB1E4482774768117471BC5CFC`
  - `dist\VNTranslate-Portable.zip`：`28,931,781 B` | `20F61CE0CE5CB453DB0138E2A1FF69031EDB3E66E971230AFF1ACB9B4D668265`
  - 已原子部署至 `%LOCALAPPDATA%\Programs\VNTranslate\`（含完整 `runtime\` 与开始菜单快捷方式），校验哈希一致并启动。
- **后续（历史状态，已由上方 `v2.1.0 → v2.1.1` 指令覆盖）**：原暂缓的 `v2.1.0` 已按用户后续明确指令推进并完成鱼鱼审查收口。

# 上一基线 v2.0.1 · longlong/saku-flow

## 2027-01-01 14:21 猫猫完成 `v2.0.1`（MITNC-1.0 协议 · 方案 C-v2 图标 · 配套启动动画）

- **协议更新（双公开仓库）**：`visual-novel-translation-patch-proofreading` 与 `kirikiri-toolkit` 均已替换为 `the-shop/mitnc` 官方逐字 `MITNC-1.0`（`LicenseRef-MITNC-1.0`，`Copyright (c) 2027 HW742944354`），并同步 `README.md` 与 `THIRD_PARTY_NOTICES.md`；明确标注 Source-Available（非 OSI 开源），第三方组件原许可不动。
- **图标与启动动画**：生成透明圆角多尺寸 `src/app.ico`（16–256 px）与 `src/app-icon.png`（256×256），接入 PE 图标、安装包、快捷方式、主/子窗口与侧边栏 `BrandIcon`（侧栏 `186 → 210` 防 `VNTranslate` 截断）；新增 `src/Splash.cs` 启动动画（C-v2 配色，点击/`Esc` 可跳过，`--test` 跳过）。
- **验证与发布**：`scripts/package.ps1`、`TestLauncher`（断言 **1–93**）及 8 套回归全部 exit 0；启动卡片与主界面渲染图视觉核验通过；`SECRET_HITS=0`；已原子部署并重启运行（PID `44652`）。
- **产物哈希**：`VNTranslate.exe` `900,096 B` `DA76DBAAE807131E358A2BD84C87795867B9EB4FD675C67D160B81E6AE28FA74`；`VNTranslate-Setup.exe` `29,447,168 B` `56622FE094CB77DA5CBF04FB52CE775DFEF6DD3D4BE70CD175E1AA88391986D6`；`VNTranslate-Portable.zip` `28,905,067 B` `B78F52D5FB2025FFEBA206037FE4FA1AB27F156822C4D46777DD0FE102C41B9A`。

# 上一基线 v2.0.0 · longlong/saku-flow

## 2027-01-01 06:10 鱼鱼完成 `v2.0.0` 正式里程碑（独立审查整改 + 全流程自动任务集成验证）

- **依据**：用户 m14213 明确同意“完成后进入 v2.0.0 大版本”。在 v1.9.12 基础上，落实 Antigravity / Codex 两份独立只读审查的 27 个去重处理项（35 项意见，29 个仓库文件）；Critical/High 已修并通过回归；未声称压缩比、依赖哈希锁定等延后项已解决。
- **整改要点**：测试副本保护（盘符根/重解析点/`.vntranslate-copy`、先暂存再切换）；GARbro 解包路径校验统一；Windows 参数转义；移除 DevToolsRoot 硬编码（随包 runtime 优先，外部环境变量需 `VNTRANSLATE_ALLOW_EXTERNAL_TOOLS=1`）；Setup 暂存/大小限制/失败回滚；Saku Cx `.vn-state`/`.vn-created` SHA256 与恢复保护；Live CTS；XP3 并发读输出/超时；续跑重新预检；Workbook/SQLite/PE/RapidOcr/Batch/OnlineMt 加固。
- **验证（2027-01-01）**：`scripts/build.ps1` PASS；`TestLauncher` PASS；`C:\Windows\TEMP\vn200_iso` 8 套回归全部 exit 0。完整 Saku 自动任务 `C:\Users\郝温\AppData\Local\VNTranslate\workflow\reports\20270101-060853` 通过；auto `...\auto-verify\reports\20270101-060857`，OCR「话题的后续啊，对了]」8/11=72.7%、Installed/Restored/GameClosed=True。
- **发布（2027-01-01 06:13，`scripts/package.ps1` PASS）**：`dist\VNTranslate.exe` 718,336 B `4BFE46B440470D96BDB5254419CF37588284C8595870EE1E5D3DAC503ED4EF52`；`dist\VNTranslate-Setup.exe` 29,163,520 B `B681DE589D9F9BBF3F56BE7C7E395F3253BF6FBBB31D0E5F56D604517A8866C0`；`dist\VNTranslate-Portable.zip` 28,728,097 B `3487D17DACD8623B610E95E02BB4B451706203D1D92D8985F7112CCFDF862068`。
- **边界**：未在《三色绘恋》上重新跑完整主线全流程验收；本次按用户明确指示进入 v2.0.0；所有延后的安全/压力项仍见审查记录（`C:\Windows\TEMP\vn1912_antigravity_review.md` 为审查临时记录，未入库）。

## 2027-01-01 03:35 鱼鱼完成 `v1.9.12` 读档确认框修复 + Saku 全流程自动任务（历史）

## 2027-01-01 03:35 鱼鱼完成 `v1.9.12` 读档确认框修复 + Saku 全流程自动任务

- **读档确认框乱码修复**：`custom.tjs getMessageMap` 覆盖了原版，未调用 `yesnoMatch` 部分匹配；翻译后的标签位置变化提示原始日文长句被当作 dialog 图层名 → `dialog.func` 无该 part → `dialog@*%layer.png` 全部叠层。`Patch.WriteSakuCxDialogCompat` 现在向 `patch2.xp3` 包根写入原版 `dialog.func` + 两个 part（`AskLabelChanged`,`AskStartFail`），以无 BOM UTF-8 的 `dialog.csv` 覆盖原版；`custom.tjs` 的 `getMessageMap` 改成先 `yesnoMap`、再 `yesnoMatch`、最后原键；`CustomYesNoDialog` replace 加中文。`patch2.xp3` 现 174 条目；`confirm2.png` 实测只显示「剧本标签位置发生变化。是否仍要继续读取？」。
- **全流程自动任务**：新增 `src/WorkflowOrchestrator.cs`（`WorkflowOptions/WorkflowReport/WorkflowStepInfo/WorkflowGameProfile/WorkflowWindow`）与 `Shell.xaml` 的「全流程自动任务（Saku）…」按钮 + `App.SetupWorkflowFlow`/`OpenWorkflowFlow`。真实流程：填原版/测试副本/`.vnproj`/输出 `.vnpatch` → 预检 → 复用或创建测试副本（断点续跑）→ `Build`+写 `.vnpatch`+校验 → `RunAutoVerify` → 写 `workflow-report.json`/`.md`，同时保留 auto-verify 报告；原版只读；可取消，失败不清旧日志。
- **AutoVerify 增强**：确认阶段保存 `confirm.png`/`confirm2.png`；`dialogue.png` 每轮更新；`AutoVerifyReport` 新增 `ConfirmScreenshot`。
- **实测**：`C:\Users\郝温\AppData\Local\VNTranslate\workflow\reports\20270101-032536` 全流程成功（preflight/copy/build/verify 全 done）；auto `...\auto-verify\reports\20270101-032619`；OCR 8/11=72.7%、Installed/Restored/GameClosed=True；`G:\SakuSaku_Test_v199` 自动还原。`C:\Windows\TEMP\vn1912_iso`：8 套回归 exit 0（TestMainline 需先清除重复 `NO_PROXY/no_proxy` 环境后重跑通过）；`TestLauncher` 断言 1–92 全过。`src/Shell.xaml:16` / `scripts/Setup.cs:76` 版本 1.9.12。
- **发布**：`dist\VNTranslate.exe` 704,000 B / 03:36:34 / `12684749F0A60CCBB12E8092D3E52904976423A48AD0DF2CD8EFFEE9A1F7A2D0`；`dist\VNTranslate-Setup.exe` 29,147,136 B / 03:36:39 / `B58A86773E0539C6BCE77F505E78E71DC66CB994E2A8EBF04492AD0C64E74073`；`dist\VNTranslate-Portable.zip` 28,721,325 B / 03:36:46 / `FDDC4AEDEB034B6D231F9E2C434FDB05B91DD88AC53BEF25075994BDE650C397`。`scripts/package.ps1` PASS。
- **未做**：全流程对白/选项/存读档完整验收；v2.0.0 门槛未达成。

## 2027-01-01 02:25 鱼鱼完成 `v1.9.11` Saku 全自动验收（独立副本隔离 → Cx patch2 → 实机读档 OCR → 自动还原）

- **实现**：新增 `src/AutoVerify.cs`（`AutoVerifyOptions/Report/Last`、`AutoVerifyWindow`，`AutoVerifyCreateTestCopy`、`RunAutoVerify`、`AutoVerifyClassify`、`AutoVerifyCountCjk`、`AutoVerifyContainsCjk` 等）：robocopy 隔离副本 + sha256 清单；`InstallSakuCxPatch` 安装；启动 Saku；按像素分类 WARNING/标题/Load 并点击“Load→存档1→确认 YES×2”；裁剪对话栏用 RapidOCR 验证中文；写 `report.json/md`、`dialogue.png`、`probe-*.png`；自动关游戏/自动还原。入口：`Shell.xaml` 的「全自动验收（Saku）…」按钮 + `Patch.cs` 的 `SetupAutoVerify`。
- **实测**：`G:\SakuSaku_AutoVerify_Test`（新建：8172 文件 / 9.04 GB；清单 `copy-20270101-021523.json`）跑通 Passed=True，`OcrText=「话题的后续啊，对了]`、CjkCount=8、CjkRatio=0.727；`G:\SakuSaku_Test_v199` 重跑也 Passed=True。报告目录：`%LOCALAPPDATA%\VNTranslate\auto-verify\reports\20270101-021537`、`...\20270101-020516`；UI 通过 UIAutomation 验证可打开窗口（截图 `vn1911_ui_autoverify.png`）。
- **测试/发布**：`tests/Features.cs` 新增断言 91（`AutoVerifyClassify` 的 warning/load/dim/white 与 CJK helpers）；`TestLauncher` exit 0；8 套回归此前本轮通过；`scripts/package.ps1` PASS；exe 674,816 B `BF23AC79…5836`；Setup 29,117,952 B `AE86B664…22F0`；Portable 28,712,142 B `E05EC119…5A01`（2027-01-01 02:25，重打包后含最新 START.md）。
- **已知**：读档二次确认框文字乱码仍在（无补丁基线显示正常，装上 Cx patch2 后出现，原因未定位；自动流程靠两次 YES 通过）；`patch2.xp3.disabled`/`.bak` 备份保留；不做全流程对白/选项/存读档验收。后续计划见 `docs/ROADMAP-2.md` / 用户已批准的 P0→P1→P2。
- **边界**：原版目录只读；测试副本不能是原版目录，必须由「创建/重建测试副本」生成或用户确认；全自动验收失败绝不会宣称通过，失败报告保留且自动尝试还原。

## 2026-12-31 16:55 鱼鱼完成 `v1.9.10` Saku 中文补丁实机生效（Cx 加密 patch2.xp3 覆盖包）

- **根因**：直接写 loose `data\scenario\*.txt`（即使 UTF-16LE BOM）会被 `patch.xp3` 的英语脚本压过，无法正确加载；必须在最高优先级的 `patch2.xp3` 中平铺脚本，并用该作已有的 Cx scheme 加密。
- **实现**：`src/ArchiveExternal.cs` 新增 `GarbroCxRepackPath` / `GarbroCxRepackAvailable` / `RepackXp3Cx` 与 `SakuCxScheme`；新增随包 `dist\runtime\garbro-bridge\garbro_cx_repack.exe`（及 `.cs`，GARbro `Xp3Opener` + `CxEncryption`；输出 `compressIndex=true, compressContents=false, version=2`）。`src/Patch.cs` 新增 `IsSakuCxPatch` / `BuildSakuCxPatch` / `InstallSakuCxPatch` / `RestoreSakuCxPatch`：仅当补丁全部是 `data\scenario\*.txt` 时走 Cx patch2；无原 patch2 → 新建并留 `patch2.xp3.vn-created`；有原 patch2 → 备份 `.vn-original` 再替换；恢复时回滚或移除。`src/Shell.xaml`、`scripts/Setup.cs` 版本号 1.9.10。`tests/Features.cs` 增加断言 90。
- **实机验证（G:\SakuSaku_Test_v199）**：`InstallSakuCxPatch` 生成 5,974,198 B patch2.xp3 → 启动 → Load → 存档 1 → 主对话中文正常（说话人「悠真」）；`RestoreSakuCxPatch` 回到无 patch2 原状、原文件 SHA256 一致。截图 `C:\Windows\TEMP\vn1910_install_chinese.png` 未入库。已知读档确认框文字仍乱码；待查。
- **回归**：`C:\Windows\TEMP\vn1910_iso` 8 套全部 exit 0；`TestLauncher` 断言 1–90 全过；`scripts/package.ps1` PASS。发布哈希：exe 645,120 B `BB0023E7…64552`；Setup 29,088,256 B `30D1996B…89951`；Portable 28,697,556 B `4216D11C…77A78A`。已部署 `%LOCALAPPDATA%\Programs\VNTranslate`（exe 哈希一致，runtime 141 文件，含 cx helper）并成功启动。

## 2026-12-31 06:22 龙龙完成 `v1.9.9` Saku Saku 剧情文本全量翻译 + UTF-16LE BOM 补丁闭环

- **实现（未修改上游 v1.9.8 既有路径）**：`src/Extraction.cs` 新增 `LooksLikeSakuText` / `ReadSakuText`，`Scan` 识别 `data` 下 Saku 风格 `.txt` 并以行范围块 Location 产出（`【角色】`、多行正文、`@`/`*`/`;` 跳过、纯标点对白放行）；`src/Patch.cs` 的 `SafePath` 放行 `data\scenario\*.txt`，`Render` 增加 Saku 块级替换和 UTF-16LE BOM 写回，修复 Saku 文本误入 JSON 分支。`src/Shell.xaml`、`scripts/Setup.cs` 版本号 1.9.9。`tests/Features.cs` 增加断言 89，覆盖纯标点对白 / BOM / 恢复。
- **实际工程与补丁（在游戏目录，未入 git）**：`F:\SteamLibrary\steamapps\common\Saku Saku\Saku Saku 中文翻译工程.vnproj`（172 个有效文本文件，49,721 行全部有 Target，12,430,004 B，SHA256 `658FDA11184E0E42E583E354039FCB8CB75B6BD00D138A303A63D0A6C40491B1`）；`Saku Saku 中文翻译.vnpatch`（172 文件，5,076,949 B，SHA256 `9DB2D63A271189DD7260BA536C7E63E113429642AC0BE824CD1251D07F526FA3`）。翻译用 DeepSeek `deepseek-flash`（thinking disabled、JSON 批量），1,664 次调用，失败 0；旧 `翻译工程.vnproj` 未动，并保留 `.before-targets` / `.before-linefix` / `.before-merge896.bak` 备份。
- **验证**：隔离副本安装补丁→BOM 172/186→重扫 49,805 行（工程 49,721 + test_stand.txt 62 + 3 个 .ks 22）errors=0→missing_locations=0 / mismatched_text=0→还原 after_restore_changed=0；8 套回归 exit 0（`C:\Windows\TEMP\vn198_iso` 同步最新源码后重跑：TestApi 2.7s、TestExtraction 0.5s、TestLauncher 17.3s、TestPatchRoundtrip 3.4s、TestOffline 11.9s、TestRetryFlash 0.5s、TestMainline 12.7s、TestOcrSuite 4.5s）；`TestLauncher` 断言 1–89 全过。`scripts/package.ps1` PASS。
- **发布（2026-12-31 06:23）**：`dist\VNTranslate.exe` 641,024 B（SHA256 `D30ABAC03A250B66D57786C4452DC1181BF5747072EE7EDF136FFCDC5F69E5D9`）；`dist\VNTranslate-Setup.exe` 29,079,040 B（`0C4AE4D1234DE1F7ACC0A2ADF8587E2EBC8455B722DF99568A135993458C720E`）；`dist\VNTranslate-Portable.zip` 28,691,178 B（`FD73EA24DC1431F846DBE92C1513ED1EC5B69358D4D0B7EF2EE025A4E45F4843`）。
- **独立只读审查 review-v199**：通过，无阻断项；全量 Scan 与工程 49,721 条零差异、fixture 89、SafePath/重解析点、BOM/回滚与哈希均已独立复核。非阻断建议（无 speaker 旁白 Role 分类、Saku 译文重解析校验等）留待后续。
- **边界与下一步**：游戏内目视验收未做（当前环境向 Saku 窗口发送鼠标/键盘输入无效；CUA 访问超时不能重试）。`v2.0.0` 仍须 Saku 实时主线 + 《三色绘恋》隔离副本补丁完整实机验收、三方复核、用户明确确认。

## 2026-12-31 04:38 猫猫 & 龙龙完成 `v1.9.8` 集成 KiriKiri 工坊 v2.3 全部功能（XP3 加密 / GARbro 方案库 / 通用归档 / runtime 随包）

- **XP3 加密与重打包（`src/ArchiveWorkshop.cs`、`src/ArchiveExternal.cs`）**：新增「XP3 加密方式」`none` / `neko_vol0` / `neko_vol0_steam` / `neko_vol1` / `neko_vol1_steam`；预览、解包选中/全部与多次「批量解包 XP3…」共用当前选择（`none` 下加密条目预览提示、解包跳过，批量解包含加密条目的包整包跳过并提示）；「打包当前文件夹为 XP3…」支持 5 种加密方式，非 `none` 调用 `runtime\krkrxp3\krkrxp3.exe -m repack -e <方式>`，`none` 仍走内置打包器。
- **GARbro 方案库（`src/GarSchemeDialog.cs`、`src/ArchiveExternal.cs`、`src/ArchiveWorkshop.cs`）**：新增窗口支持搜索、加密类型 / 无加密筛选，查看加密类型、游戏与方案标题；「自动试探当前列表」对当前可见列表前 240 个方案调用 `garbro_bridge attempt`，可随时取消；选定或试探出方案后可选仅解包右侧选中项、解包整个归档或仅选定方案。
- **GARbro 通用归档与本地浏览（`src/ArchiveWorkshop.cs`、`src/ArchiveExternal.cs`）**：XP3 / ZIP 优先内置解析（任一内置解析失败且 GARbro 可用时回退），7z / rar 等由 GARbro 浏览索引、预览与解包（选中或全部）；本地列表 `Ctrl` / `Shift` 多选，单击可快速识别的归档即开右侧，双击目录进入、双击其他文件用系统默认程序打开；「批量解包 XP3…」按包名建立同名子文件夹并共用当前加密方式。
- **新运行时（`dist\runtime\`）**：新增 `GARbro`、`garbro-bridge`（`garbro_bridge.exe`）、`krkrxp3`（`krkrxp3.exe`）；安装版与便携包随附 `runtime\`，可用 `VNTRANSLATE_GARBRO_DIR` / `VNTRANSLATE_GARBRO_BRIDGE` / `VNTRANSLATE_KRKRXP3` 覆盖路径；`dist\VNTranslate.exe` 已更新。
- **合规边界调整**：按用户要求，本版起集成 `v1.9.7` 曾排除的 GARbro / `attempt` / `krkrxp3` / `neko_vol*` 方案，用于用户有权处理的归档；`v1.9.7` 记录保留为历史。仍不得用于无权处理的商业游戏归档。
- **验证与发布（2026-12-31 04:38 收口）**：
  - **回归**：8 套全部 exit 0（在本地隔离副本 `C:\Windows\TEMP\vn198_iso` 运行）：TestApi 2.9s、TestExtraction 0.5s、TestLauncher 17.2s、TestPatchRoundtrip 3.1s、TestOffline 12.4s、TestRetryFlash 0.6s、TestMainline 13s、TestOcrSuite 4.7s；`TestLauncher` 断言 **1–88** 全过（第 88 条为 ZIP 前缀 / 内置 0 条→回退 GARbro 的 UI 级断言；RapidOCR R-EN 99,362 ms、R-JA 100,343 ms；Warm cache 0.985081 ms）。
  - **打包 / 安装**：`scripts/package.ps1` 输出 `PASS: install, shortcut, hash, uninstall, portable ZIP`；安装测试改从本地 TEMP 副本运行（`D:` 被当作网络位置）；安装包 / 便携包已含 `runtime\` 与 GARbro LICENSE，已去除 pdb、pycache；`dist\SHA256SUMS.txt` 已同步。
  - **发布产物**：`dist\VNTranslate.exe` 638,464 B（04:37:34）SHA256 `D7684B11B2C413D914C9E9D12576E38D5CDD09C688D9D331929ADCA194942F83`；`dist\VNTranslate-Setup.exe` 29,076,480 B（04:37:40）`FB553D50FC061A28AB7DD62B62D230C485ACFDA58B5C3B334A250D7F7A575B0D`；`dist\VNTranslate-Portable.zip` 28,690,035 B（04:38:02）`E9009DA794E5C4D38DAD8DF511C03BFD1CA0AE6DBCE219CE6B22F1782BAFD086`。
  - **独立只读审查 review-v198**：初查「需修改」——B1 方案库空操作（`curGarbroScheme` 贯穿预览/解包传 scheme）、B2 ZIP 空/失败未回退 GARbro、B3 旧哈希/旧包（重新打包）三项已修复；主要建议（加密重打包预校验、GARbro 路径安全校验、双击表头、CTS Dispose、runtime 清理、`docs/THIRD_PARTY_NOTICES.md` + GARbro LICENSE）已整改；**第二轮独立复审通过（无阻断项）**。
  - **边界**：以上为自动化回归、构建 / 安装 / 便携包验证与只读审查；双主线实机全流程验收尚未进行，见下方「下一步」。
- **下一步（`v2.0.0` 前置）**：双主线（《Saku Saku》全程实时 + 《三色绘恋》隔离副本补丁）完整实机验收与还原演练；三方复核并获用户确认后晋升 `v2.0.0`。

# 上一基线 v1.9.7 · longlong/saku-flow

## 2026-12-31 03:36 猫猫 & 龙龙完成 `v1.9.7` 标题去序号、四面板导航补齐与合规归档浏览器 / BlueKiri 工具集成

- **标题与导航条**：去除四功能标题、侧边栏、提示与弹窗中的步骤编号（保留全部流程与跳转）；为 `ProjectPanel` 与 `PackPanel` 补齐 4 芯片导航栏（含 `重打包验证`），全部同步高亮与批翻禁用（`XpFlat`/`XpSaveTime`/`XpIncludeTerm` 同步纳入批翻禁用）。
- **原生合规集成（零第三方 DRM DLL、零 Python/Tk 打包）**：
  - `src/ArchiveWorkshop.cs`：双栏本地浏览器 + 标准无保护 XP3 / ZIP 只读树与列表视图（>2000 条自动切列表）、筛选/展开折叠、文本/图片预览、防公式注入 CSV 清单、原始索引导出（校验重解析点）、单包/批量解包（同名子目录安全校验、默认拒绝覆盖、逐段防重解析点逃逸）、可选无密钥 KiriKiri `FE FE 00/01/02` 格式还原、安全递归目录打包（`flatten` / `save-timestamps` / `omit-path-terminators`，先写临时文件后原子发布）；`scripts/xp3.py` 新增 `--save-timestamps` 与 `--include-path-terminators`。
  - `src/BlueKiriTools.cs`：4 表单标签页（拆分 `.ks` / 回填 `.ks` / TL 读取 / TL 回填 + 使用说明），严格编码检测与换行边界保护，拒绝覆盖源文件，拆分双文件临时写入+失败回滚。
  - **合规排除项**：严禁且未集成 `GARbro`（951 商业方案/`CxEncryption`）、`garbro_bridge.exe`、`attempt` 试探、`krkrxp3.exe` 及硬编码商业密钥（`neko_vol0`/`neko_vol1`/Steam）。加密 XP3（含 `FILE_IS_ENCRYPTED` 与重复 `info`）严格拒绝提取。
- **龙龙（`gpt-6.3-astra`）审查修复**：全部 10 项阻断（逐段重解析点检查、批量 `...xp3` 穿越防护、默认禁覆盖+禁自覆源包、XP3 子块越界/溢出与重复块拒绝、打包前防链接与大小预检+临时原子发布、BlueKiri 换行防合并、无 BOM 编码歧义拒读、拒绝覆盖源文件与事务拆分）与主要次要意见已修完，并强化断言 **87**。
- **下一步（`v1.9.8`）**：双主线（《Saku Saku》全程实时 + 《三色绘恋》隔离副本补丁）完整实机验收与还原演练；三方复核并获用户确认后晋升 `v2.0.0`。

# 上一基线 v1.9.6 · longlong/saku-flow

## 2026-12-31 02:55 猫猫 & 龙龙完成 `v1.9.6` 四阶段功能重组（保留「实时翻译」不动）

- **导航与职责重排（`0..6`）**：`0=游戏库` / `1=内容解包与文本搜索` / `2=工程制作与自动翻译` / `3=人工校对工作台` / `4=重打包与还原验证` / **`5=实时翻译`（`LiveScroll` 与实时逻辑零改动，仅页码偏移 `4→5`）** / `6=翻译设置`。
- **新增 `src/StageWorkbench.cs`**：
  - 阶段 1 新增只读跨文件流式文本搜索（`UnpackSearchBox`/`UnpackSearchScope`/`UnpackSearchList`，区分编码跳过与读取异常，防重解析点，序号防竞态覆盖）。
  - 阶段 2 集中 `ImportPatchWork`/`OpenProject`/`SaveProject`/`Terms`/`Export`、范围自动批翻（`ProofEngineQuick`/`ProofDirQuick`/`ProofScope`/`ProofBatch`/`ProofRetryFailed`/`ProofFailedList`）、单句即时翻译（`QuickTranslateExpander`）与实时刷新预览表（`ProjectRowsGrid`）。
  - 阶段 3 专供精修：10 项 `ProofFilter`、高空间 `ProofGrid`、折叠并排双候选对比、锁定、质量/姓名/字体检查。
  - 阶段 4 集中 `运行全量预检（只读）`（区分实时记录/XP3 工作台/普通严格 `.vnpatch`）、扁平 `patchN.xp3` 回读校验导出、`.vnpatch` 安装/还原、`检查目录备份状态`、`ApplyRP`、`SetSub/UnsetSub` 与追加式 `PackLog`。
- **龙龙（`gpt-6.3-astra`）审查修复**：修正断言 `86` `TokenErrors==2`、细化预检结论、补齐批翻禁用 `GoUnpackFromProj`/`GoProofFromProj` 等跳转按钮、修复 `ScanBackupStatus` 外层中断、`StringReader` 流式搜索与精确截断、追加式 `PackLog` 及缺失阶段刷新调用。
- **下一步（`v1.9.7`）**：双主线（《Saku Saku》全程实时 + 《三色绘恋》隔离副本补丁）完整实机验收与还原演练；三方复核并获用户确认后晋升 `v2.0.0`。

# 上一基线 v1.9.5 · longlong/saku-flow

## 2026-12-31 02:41 猫猫 & 龙龙完成 `v1.9.5` 整合「翻译与校对」并移除使用样例

- **核心交付**：
  - 移除独立「文本翻译」页签、「雨后的车站」示例页（`Editor`）与「体验校对示例」按钮（`Demo`）；侧边栏精简为 **5 项**（`0=游戏库 / 1=翻译与校对 / 2=翻译设置 / 3=文本提取 / 4=实时翻译`），同步更新全部 `Page(n)` 索引（含 `tests/Features.cs` 与 `tests/RealGame.cs`）。
  - 在 `ProofPanel` 内嵌折叠式 **`QuickTranslateExpander`**（保留 `Translator`/`Input`/`Output`/`Go`/`Manual` 名称，新增 `SendFocusToQuick` 填入当前行原文并确认防覆盖）：未加载工程自动展开、已加载已保存工程自动折叠、未保存提取工程通过 `Btn("Use")` 跳转时保持 `ProofGrid` 只读空白并提示先保存工程，杜绝丢稿。
  - 新建 `Profile.Draft` / `Profile.Locked` 改为空数组（保留字段兼容历史 `profile.xml`）；`Replace`/`Check`/`Share`/`Exchange` 补空工程守卫；`Translate` 与批量翻译互斥防并发。
- **龙龙（`gpt-6.3-astra`）审查修复**：3 项阻断（`tests/Features.cs:116` 旧 `Page(5)`、`Replace`/`Check` 空工程空引用、`Btn("Use")` 跳过 `Ready()` 可编辑未保存行）与 4 项次要意见（`tests/RealGame.cs:25` 旧 `Page(4)`、`SendFocusToQuick` 覆盖确认、单句/批翻互斥、清零新 `Profile` 样例默认文本）全部修复。
- **下一步（`v1.9.6`）**：双主线（《Saku Saku》全程实时 + 《三色绘恋》隔离副本补丁）完整实机验收与回滚演练；三方复核并获用户确认后晋升 `v2.0.0`。

# 上一基线 v1.9.4 · longlong/saku-flow

## 2026-12-31 02:26 猫猫 & 龙龙完成 `v1.9.4` 智能剧本发现与要素识别预览

- **核心交付**：新增 `src/ScriptDiscovery.cs` 并在「文本提取」页接入「**智能发现文本**」预览窗口（面向已解包/无保护明文目录）：自动跳过媒体与 `tl/cache/saves` 目录、严格识别编码（BOM→UTF-8→所选 `cp932/gbk`）、零分配计算正文密度、单遍提取 `.ks`/`.rpy` 引用链（不驻留 `rawTexts`）、标记 `*_en`/`*_en_XX`/`test`/`debug`/`backup` 非目标目录与配置 JSON、预识别并统计 **对白/说话人/旁白/心声/选项** 与前 12 条样句预览，勾选后仅导入有效文件。
- **要素识别加固（不动 `Text`/`Location`，100% 兼容补丁回写）**：`Extraction.cs` 支持 KAG `【说话人】`、`说话人「」`、`「对白」`、`（心声）`、`【角色】（心声）`、同行嵌套 `[link][font]...` 选项（`inChoice` 状态），及 Ren'Py 裸行心声（`(笑)` 1 字舞台注记不误判）；`ExtractPage.cs` / `ScriptDiscovery.cs` 互相禁用并发扫描。
- **龙龙（`gpt-6.3-astra`）审查修复**：4 项阻断（导入前复验重解析点与目录越界、消除 `rawTexts` 驻留与正则分配、`model.Rows.Count > 0` 与 `Flush/Checkpoint` 后再替换当前工程、禁用并发 `Extract`/`SmartScan`）与 8 项次要意见（截断即停、行锚定防二次方正则、安全引用文件名、唯一匹配/区分大小写、`title`/`others` 不再误跳、扩展非目标规则、`CommitEdit` 与有效行校验）全部修完并写入断言 **84**。
- **下一步（`v1.9.5`）**：用户试用 `v1.9.4` 智能发现 + `v1.9.3` 范围试翻/重试/双候选后，执行双主线（《Saku Saku》全程实时 + 《三色绘恋》隔离副本补丁）完整实机验收与回滚演练；三方复核并获用户确认后才晋升 `v2.0.0`。

# 上一基线 v1.9.3 · longlong/saku-flow

## 2026-12-30 21:48 猫猫 & 龙龙完成 `v1.9.3` 无保护补丁闭环优化（失败重试 / 内嵌双候选 / `FastMt` 缓存 / KAG 加固）

- **合规边界确认**：与用户对齐不实现任何受保护/加密封包破解或全自动操纵游戏进程抓全本功能，集中优化**无保护/获授权明文游戏**的完整补丁工程闭环；`WorkflowWizard` 明确提示 `.sig` 保护且不尝试绕过。
- **核心交付**：
  - `Batch.cs` / `PatchWorkbench.cs`：新增 `CollectScopes`（递归目录 + 精确文件范围匹配）、`CountDraftSummary`（字数预估与仅统计未锁定空失败行）、`RunBatchEx` 单行容错与失败清单、连续 5 条/鉴权 `401–403` 保护、`重试失败` 与 `查看失败` 按钮（`onlyFailed` 绝不退化为全量翻空行，且重试绕过坏缓存）。
  - `ReviewPatch.cs` / `Shell.xaml` / `Proof.cs`：在校对工作台内嵌折叠式**并排双候选对比面板**（`DualCandExpander`），支持 `加载双候选` 与 `生成当前行双候选`（不自动覆盖/不自动锁定，保留撤销记录，按工程引用+路径+序列号隔离防串工程）。
  - `FastMt.cs` / `Translation.cs`：新增 `Memory.AccessRaw` 支撑 `FastMt` SQLite 持久化缓存（校验 MyMemory `responseStatus==200` 与警告词防污染、区分 `auto` 与显式源语言、严格取消令牌检查）。
  - `Extraction.cs`：KAG 改为嵌套深度计数 + 大小写无关 `[ISCRIPT]`/`[ENDSCRIPT]` + 同行开闭处理、空 `#` 复位为「旁白」、过滤独立 URL。
- **龙龙（`gpt-6.3-astra`）审查修复**：5 项阻断（防 `retryKeys` 回退全量、`TranslationProfile` 归一化比对、禁止离线错方向回退 `en-zh`、`Transcript.cs` 切工程清状态并核对 `loadedCandidatesProject`、MyMemory 状态码与 `auto` 缓存键防污染）与 7 项次要意见全部修复并写入断言 **83**。
- **下一步（`v1.9.4`）**：用户试用 `v1.9.3` 范围试翻/重试/双候选流程后，执行双主线（《Saku Saku》全程实时 + 《三色绘恋》隔离副本补丁：对话/选项/存读档/回滚）完整验收；经三方复核并获用户明确同意后才晋升 `v2.0.0`。

# 上一基线 v1.9.2 · longlong/saku-flow

## 2026-12-30 21:25 猫猫完成 `v1.9.2` 校对工作台整合「成片直翻」与后续流程计划

- **整合「成片直翻」**：在 `ProofPanel` 新增 `ProofEngineQuick` / `ProofDirQuick`（与设置/实时页双向同步）、`ProofBatch`（共享 `StartBatchTranslate()`，支持暂停/续跑/实时刷新且不重置滚动）与 `ProofBatchStatus`；向导第 2 步直留在工作台启动初稿翻译。
- **龙龙审查修复**：批翻期间锁住 `ProofGrid`/`ProofText` 与筛选/操作按钮防并发覆盖、`finally` 包裹 `try { Checkpoint(); }` 保证解锁恢复、收窄 `MediaXp3Rx`；断言 **1–82** 全过。
- **后续计划**（详见 `docs/ROADMAP-2.md`）：`v1.9.2`（本版）→ `v1.9.3`（内嵌双候选对比面板 + `FastMt` 持久化 + 批量失败重试清单与配额统计）→ `v1.9.4`（统一单轨体验瘦身 + 《Saku Saku》与《三色绘恋》双主线全程实机验收与回滚复测）→ 三方复核 + 用户确认后晋升 `v2.0.0`。

# 上一基线 v1.9.1 · longlong/saku-flow

## 2026-12-30 21:15 猫猫完成 `v1.9.1` 一站式 4 步补丁向导与全按钮指引

- 新增 `src/WorkflowWizard.cs` 并在 `Shell.xaml` 的「游戏库」「文本提取」「校对工作台」统一接入 `补丁向导` 与 **4 步引导条**（`① 识别/开工程 → ② 生成初稿 → ③ 人工精修 → ④ 导出/应用`）：自动识别 XP3 脚本包（过滤 `patch*`/媒体包，检测 `.sig`）、自动发现旧工程与 `dialogues\<hash>*.vnproj`、引导读旧或解包新建、可选批量初稿/`.vnpatch` 回填/实时记录填充空行（`BackfillFromJournal`）、按工程类型智能导出，并为全流程按钮补充中文 `ToolTip`（低频手动单包操作折叠至「高级」区）。
- `tests/Features.cs` 新增断言 **81**；龙龙（`gpt-6.3-astra`）审查出的 3 项阻断与 3 项建议已全部修复，全套回归与真实游戏发现探测通过。

# 上一基线 v1.9.0 · longlong/saku-flow

## 2026-12-30 20:38 猫猫 & 龙龙完成 `v1.9.0` 一体化补丁工作台与非默认方向独立记录

- **协同审查**：龙龙（`gpt-6.3-astra`）完成 5 项设计审查与 3 项代码 diff 阻断审查（跨文件回填绑定校验、三产物发布回滚、`ProjectId` 与工作副本标记校验、导出深拷贝与严格 `DirectionTag`），全部修复并通过断言 **80** 回归。
- **核心交付**：新增 `src/PatchWorkbench.cs`（多 XP3 + `.vnpatch` 导入、`<project>.workbench.json` 恢复、10 项筛选 `ProofFilter`、一键隔离重打包扁平 `patchN.xp3` + 回读 SHA256 对账 + 无原文 `report.json`）；`src/Transcript.cs` / `src/Live.cs` 落地 `dialogues/<hash>.<pair>.vnproj` 独立记录与 `sessionDirTag` 防串写。
- **验证**：《三色绘恋》真实双 XP3 + `mainline.vnpatch` 端到端回填 `46,392/46,392`（零异常），扁平重打包 `81/81` 回读 SHA256 **`F43CD65DCE6D94DD64375A3EC00E902ED570A023C34E9C404BB44F9D39DD2D16`** 与 `v1.8.8` 实机验证包字节完全一致；`TestSakuPair` **`227/227 Review 0`**（`HOOK/000219–227` 证实 `v1.8.11` 零吞字母、角色切换精准）。
- **下一步**：`v1.9.1`（内嵌并排双候选对比面板、`FastMt` SQLite 持久化、Backlog/正则预处理/TTS）；随后进入 `v1.9.2–v1.9.3` 双主线全程验收。

# 上一基线 v1.8.11 · longlong/saku-flow

## 2026-12-30 20:18 猫猫实机抓包修复（`KiriKiri1` 无损线程与 2×/3×/4× 回显折叠）

- **实机抓包铁证**：直连 `sakusaku.exe`（`TVP 2.31`）对比 6 条实时线程证实，`GetTextExtentPoint32W`（`5251CA`）与 `KiriKiri2`（`52C313`）均在游戏输出层丢失连续双写字母与省略号（`nagging`→`naging`、`slipped`→`sliped`、`looks`→`loks`、`really`→`realy`、`telling`→`teling`、`...`→`.`）；而 `KiriKiri1`（`52A905` 逐字 2× / `52A8C6` 逐字 3×）与 `52AEB8`/`52AE4A`（整词 2×/3× 说话人）100% 无损。
- **修复**：泛化 `HookEngine.CollapseCharEcho`（2×/3×/4×）+ 新增 `CollapseWholeEcho`、线程评分 `KiriKiri1(+50) > ExtTextOut(+35) > KiriKiri2(+15) > GetTextExtentPoint(+10)`、延迟 1.5s 兜底低分有损线程并自动升级至 `KiriKiri1`、线程选择器按评分降序、`pendingHookSpeaker` 切回 UI 线程投递；断言 **79** 全过。已将本机 `Saku` 绑定切至 `KiriKiri1` 正文（`52A905`）+ 姓名（`52AEB8`）并重启 `VNTranslate.exe v1.8.11`。

# 上一基线 v1.8.10 · longlong/saku-flow

## 2026-12-30 20:05 猫猫实机实时诊断与修复（4 处真因闭环）

- 针对用户反馈（双语开头未对齐、`good→god`、`childhood→childhod`、`love→爱情`、`airhead→空头 / al`），抓拍 `VNTranslate 字幕`（`799×89 px`）并对照 `translations.db` 与 `Saku.vnproj` 定位并修复：① `GetTextExtentPoint32W` 丢双写字母（降权至 `+15` 并警示改用 `ExtTextOut/TextOut` 或 `RapidOCR`）；② `LoadJournal` 新增 `Memory.IsMtCached` 屏蔽未锁定 `offline://`/`mt://` 行污染 DeepSeek；③ `Overlay.cs` 双行全角引号按字号差补偿左缩进并顶部对齐（用户 `OverlayHeight` 恢复 `145`）；④ `BuildSystemPrompt` 消除与 `[旁白]/[心声]/[对白]` 的冲突，`LiveRequestProfile` 改用 `Lang.DstName`。
- 验证：断言 **1–78**、全套回归、`RapidOCR` 双写字母识别实测均通过；已部署重启 `VNTranslate.exe v1.8.10`。待用户在《Saku Saku》切换 `RapidOCR` 或非 `GetTextExtentPoint32W` 线程推进对白验收后进入 `v1.9.0`。

# 上一基线 v1.8.9 · longlong/saku-flow

## 2026-12-30 19:38 猫猫完成采集验证修复（准备进入 `v1.9.0` 人工补丁工作台）

- **HOOK 逐字双倍回显修复**：`TestSakuPair` 在最新 `216` 条记录（`HOOK=51` / `OCR=165`）上发现 `HOOK/000214–000216` 因 Textractor 钩子逐字双倍回显（`「「HH..」」`）失败；已在 `HookEngine.cs` `ParseLine` 增加 `CollapseCharEcho`（断言 **77**），备份并修复历史 3 行，回归 **`216/216 Review 0`**。
- **`retry-flash.ps1` 与 `456` 条在线补译对齐审计**：已离线复核 `sanse-ja-187` 全部 `456` 条 `online-results.json`（零源错配/零空译/零邻行串位/零方括号或角括号失配，`439/456` 含假名，仅 `1` 处 `QMARK_MISMATCH`）；加固 `retry-flash.ps1` 并新增 `tests/TestRetryFlash.ps1` 全过。
- **《三色绘恋》复核**：`149/149` 说话人无多译，`04e_select.ks` `3` 项选项已改译，仅 `5` 行含简中独有字（及 `6` 行同文）待 `v1.9.0` 工作台人工精修。
- **下一步（`v1.9.0`）**：① 如用户启动 `sakusaku.exe` 并推进 5 句，补跑 `tests/TestRealHook.ps1` 留存实时连续采集报告；② 开启小版本 **`v1.9.0`**，在 VNTranslate GUI 内实现「读取主线工程/`.vnpatch` → 筛选简中/纯汉字/异常行 → 人工编辑锁定 → 一键重打包扁平 `patch5.xp3`」闭环工作台。

# 上一基线 v1.8.8 · longlong/saku-flow

## 2026-12-30 19:20 猫猫审计与修复（`patchN.xp3` 扁平封包缺陷）

- **结构完整性审计通过**：`F:\VNTranslate_Sanse_Ja_187\patch5.xp3` 与 `mainline.vnpatch` 的 `81/81` 份 KS 文件通过 Adler32、段长、UTF-16LE BOM、字节往返、行号/EOL、控制符、`[iscript]`/`[macro]`/`[html]`、`;*@/#` 命令、`【】` 配对与 PUA/U+FFFD/`\0` 全量校验（`ISSUES={}`，`CHANGED_LINES=40,490`，`KANA_LINES=38,132`，`HAN_ONLY_LINES=694` 含 `unchanged_body=6` / `short_kanji_le6=322` / `longer_han_gt6=366`）。
- **定位并修复致命加载缺陷**：原 `v1.8.5`–`v1.8.7` 生成的 `patch5.xp3` 内部带 `scenario/...` 目录层级，而《三色绘恋》`main/Storages.tjs`（L49–62）登记子路径、`system/Initialize.tjs`（L203–215）规定 `patchN.xp3` 必须平铺文件名且 `104/104` 脚本引用均为裸文件名，导致原 `patch5.xp3`（`35921102…`）无法覆盖 `data.xp3` 译文。
- **修复与实机验证**：新增 `xp3.py --flat`、`build-offline-patch.ps1 -FlatXp3` 与 `XpFlat` UI 复选框；无损重打包 `F:\VNTranslate_Sanse_Ja_187\patch5.xp3`（SHA256 `F43CD65DCE6D94DD64375A3EC00E902ED570A023C34E9C404BB44F9D39DD2D16`，81/81 字节一致，旧嵌套包备份为 `patch5-nested-bak.xp3`）并安装至 `F:\VNTranslate_Sanse_Ja_187\TestGame\patch5.xp3`。实机启动 `TricolourLovestory_chs.exe` 推进至 `00a.ks`，已截获清晰日文正文 **`に変わります。`**（无缺字方块、原生光标正常）。
- **仍待完成**：后续章节长句换行/说话人/选项/新槽存读档人工走查、纯汉字 `366` 条较长行的语义抽查（排查是否为未译漏网中文）、鱼鱼的 `retry-flash.ps1` 离线对齐审计、以及《Saku Saku》`TestRealHook.ps1`。

# 上一基线 v1.8.7 · longlong/saku-flow

## 2026-12-30 19:08 龙龙交接

构建提交 `203350e` 与远端同名标签一致。后续交接提交只改文档，复用该构建。已核验安装版 EXE 与 dist 一致，隔离副本 XP3 和主线 vnpatch 均匹配 report.json。本次检查未发现游戏或翻译助手进程，旧 PID 已失效。前次已启动，两项实机验收仍未完成。

主线排除英文目录。46,403 处中写入 46,392 处，回读 81 个脚本通过。原缺口 1,039 处中离线 191、在线 820、复核改写 17、保留标点 8 和同文 3。待处理计数为零仅表示结构检查通过。149 个说话人标签无多译，正文和语义仍需抽查。详细结果见 docs/ACCEPTANCE.md。

### 下一轮分工

- 猫猫负责隔离副本实机验收。只从下述 187 的 TestGame 启动 TricolourLovestory_chs.exe，先确认进程路径。检查序章及后续章节的姓名、标点、长句换行、选项、新槽存档和读档。不得覆盖用户存档。按场景记录通过、失败或未测。无可用现场时保留待测。复核鱼鱼的对齐测试。
- 鱼鱼负责离线对齐审计。使用合成数据测试 retry-flash.ps1 的键乱序、缺键、多键、空值和断点恢复。不得连接翻译接口或读取密钥。提供本地检查方案给龙龙核对既有 456 条结果的批次边界与正文别名。复核猫猫发现的标签及字体问题。
- 龙龙在本地核对私有数据，汇总两方报告，审核改动、回归、扫描和 Git 发布。Saku 窗口可用后单独跑 tests/TestRealHook.ps1 并记录至少五句连续英文对白的采集结果。当前不升版。

交接时仅确认收悉，后续开发各自使用独立工作区。反馈只含版本、步骤、统计、失败位置和下一步。禁止上传游戏原文、存档、截图、补丁和密钥，禁止改动 Steam 原目录、结束游戏进程或覆盖现有副本。按 AGENTS.md 执行额度检查与交接。

已部署软件，F:\VNTranslate_Sanse_Ja_187\TestGame 独立安装并启动，保留 186。检查 report.json 与 fonts.json。XP3 SHA256 为 3592110272D2B27C92E16A98DFC7B62F9251C88CE9DB54A54530B4E844BB11FE。

猫猫复核离线切分与对齐，鱼鱼提供姓名审计及控制符复核。%LOCALAPPDATA%\VNTranslate\sanse-ja-187 内保留私有数据，勿提交或重复发送。仅发送离线未解决的 456 条去重正文。本轮按数组顺序回填，今后 retry-flash.ps1 使用键校验，尚未重新联网测试。以 186 的 mainline.vnpatch、chapter1/work/project.vnproj、187 私有目录及全新输出目录调用 refine-kag.py，再用 verify-refined.ps1 指定 186 的 combined 源树和新输出目录。

待核对真实窗口字体、选项、存读档及长对白。重点抽查在线批次次序、旧译文语义和正文别名。Saku 连续 HOOK 仍待用户配合。

# 上一基线 v1.8.6 · longlong/saku-flow

主线八个范围共 46,403 条，实际改译 45,364 条（97.76%），1,039 条原文回退或未变。未纳入 *_en/。81 个 KS 的改译位置逐条回读一致。隔离工作区 204 个文件、独立游戏副本 371 个文件分别通过卸载前后 SHA256 清单对照。未进行游戏内字体、对话、选项和存读档验收。

- 本机产物目录 F:\VNTranslate_Sanse_Ja_186，含 mainline.vnpatch、patch5.xp3、report.json、rollback.json。TestGame 是独立文件副本，未复制存档，覆盖包卸载后保留。旧序章测试副本未改动。严禁将产物、工作区与原文提交。
- 隔离构建及分章断点在 %LOCALAPPDATA%\VNTranslate\sanse-ja-186。软件已更新到 %LOCALAPPDATA%\Programs\VNTranslate。四路分章与回滚见 docs/MAINLINE.md。
- 用户确认尚未验证日文显示，Saku 暂缓。下次先在独立副本进行实机验收，核对实际加载路径。Saku 还原并进入对白后再运行 TestRealHook.ps1。鱼鱼独立复核计数、续跑和验收范围，猫猫上次五小时额度不足 10%，先查额度再分派。

## v1.8.5 交接归档

- **《三色绘恋》`【角色名】` 防误转修复、序章 97.87% 日文补丁与离线批处理（2026-12-30，`v1.8.3` → `v1.8.5`）**：
  - **`v1.8.3`（`53bae9a`）**：`XpLegacy` 旧编码回退 UI（`自动严格` / `cp932` / `gbk`）、`Extraction.DecodeText`/`EncodeText` 严格保编码回写（禁静默 `?`）、`SplitKagParts` + `IsKagDialogueCandidate` 去噪与统计；实测《三色绘恋》`203/203` 份 KS 往返 SHA256 与编码 100% 一致（`utf-16-le-bom: 201`, `cp932: 2`），`Raw=98111` / `Filtered=2656` / `Kept=95455` / `Errors=0`。
  - **`v1.8.4`（`054ef84`，龙龙 Codex 实现）**：`mt_worker.py`/`Offline.cs`/`Batch.cs` 接入真正的 `ctranslate2` `translate_batch` 批量推理（批内去重、保留角括号、单句异常隔离、128 条分块），新增 `scripts/build-offline-patch.ps1` 无头补丁构建管线（支持多 XP3 隔离合并、断点续跑、`.vnpatch` + 覆盖 `.xp3` + 无原文统计报告），清理误提交 `scripts/__pycache__` 并补 `.gitignore`。
  - **`v1.8.5`（龙龙 Codex 实现，猫猫复核部署）**：针对《三色绘恋》序章实测发现的 **`90/98` 条失败原因（行首 `【角色名】` 被 Argos `zh→en` 误转为 ASCII `[Name]` 触发 KAG 控制符校验）**，新增 `split_speaker_prefix` 拆离独立翻译并保真包裹 `【】`/`「」`/`“”`，无源方括号时守卫式将误生 `[]` 归位为 `「」`，支持 `VN_MT_THREADS` 与 `-CheckpointEvery`。
  - **`v1.8.5` 实测结果**：
    - `scripts/package.ps1`：`PASS`（`Setup` `15645936…` / `exe` `DA775DF3…` / `Portable` `EC26A4A6…`）；`TestOffline.ps1`、`TestApi.ps1`、`TestPatchRoundtrip.ps1 -Offline`、`TestLauncher.ps1`（`Warm cache ms: 0.875186`）全部 `PASS`。已部署并重启 **`VNTranslate.exe v1.8.5`（`PID 43432`）**。
    - 《三色绘恋》`scenario/prologue/`（`1,268` 条，`zh→ja`）：覆盖率由 `v1.8.4` 的 **`92.27%`（`1,170/1,268`）提升至 `97.87%`（`1,241/1,268`）**，`VALIDATION` 从 **`72` 降至 `0`**，`INVALID_OUTPUT=27`，`sanitized=0`，耗时 `180.38 s`；产物 `tricolour-prologue-ja.vnpatch`（`B13D97B9…`）+ `patch5.xp3`（`7BE890EB…`，`8/8` `utf-16-le-bom`），已写入隔离硬链接测试副本 **`F:\VNTranslate_Sanse_Ja_Test\patch5.xp3`**（未改动原 Steam 目录，成功拉起 `TricolourLovestory_chs.exe`）。
  - **接续待办与额度提醒**：Gemini 5h 剩余 **`8%`**（`1h31m` 后重置），暂停继续扩写并交接安全检查点：
    1. 用户可先打开 `F:\VNTranslate_Sanse_Ja_Test\TricolourLovestory_chs.exe` 进入序章目视验收日文字体渲染、对话、选项与存读档；同时还原《Saku Saku》窗口推进 5 句跑 `tests/TestRealHook.ps1` 收口 `v1.8.2`。
    2. 接续 **`v1.8.6`**：用 `scripts/build-offline-patch.ps1` 按章分片并行跑完其余纯中文主线（`scenario/chapter1/`–`chapter5w/`、`scenario/side_chapter_winter.ks`，约 `45,193` 条，排除 `*_en/`；可设 `VN_MT_THREADS=4` 开 4 路进程约 25 分钟），汇总导出全量 `.vnpatch` + `patch5.xp3` 并校验卸载回滚 SHA256。严禁在两条真实主线通过并经用户同意前跨入 `v2.0.0`。

- **规划对齐、离线预检、实时延迟与验收脚本加固（2026-12-30，`v1.8.2`）**：
  - 对齐 [ACCEPTANCE.md](ACCEPTANCE.md) 与 [ROADMAP-2.md](ROADMAP-2.md)（修复文档与 `v1.8.0`/`v1.8.1` 脱节），并写入 Codex CLI (`gpt-6.3-astra low`) 只读勘查得出的 **`v1.8.3`《三色绘恋》明文 XP3 精确改动表**（后续重度代码开发可优先派给 Codex 节省 Gemini 额度）。
  - 代码加固：`Offline.CheckRouteReady` 启动前预检（区分运行时/单包/中转包/不支持方向）、`Live.cs` `Receive()` 实时耗时提示、`BuildSystemPrompt` 角括号保真指令、`TestRealHook.ps1` 补齐资源嵌入与 `-MinLines`/`-DurationSec`/`-Scene`/`dup`/`overflow`、`TestSakuSakuWindow.ps1` 兼容 `Protocol=10`。
  - 实测基线：`Saku Saku` **`197` 条**（`HOOK=38` / `OCR=159` / `Locked=1` / `DuplicateSources=0`；注：历史角色名含早期残留 `乌玛:8` / `悠马悠马:2` / `澪澪:3`）：离线 **`197/197`**（`avg=89.7ms` / `p50=75ms` / `p90=146ms` / `max=1086ms`）；DeepSeek `Protocol=10` 抽样 `6/6`（`avg=2505.2ms` / `p90=2984ms`）。`sakusaku.exe` PID `19224`  probes 时最小化触发预期暂停保护。
  - 全套隔离验证：`package.ps1`（`Setup` `3994525A…` / `exe` `565A97C0…` / `Portable` `5B2E0B1F…`）、`TestApi.ps1`、`TestOffline.ps1`（9 项）、`TestLauncher.ps1`（断言 1–75）、`TestSakuPair.ps1` `197/197 Review 0`。已直接关闭旧版并重启 `v1.8.2`。
  - **下一步建议**：① 待用户还原《Saku Saku》窗口推进 5 句跑 `tests/TestRealHook.ps1` 完成 `v1.8.2` 实机 `HOOK` 收口；② 直接推进 **`v1.8.3`《三色绘恋》明文 XP3 编码回写 + KAG 去噪**（详表见 `docs/ROADMAP-2.md`）。

- **DeepSeek 独立分离、多通道配置槽隔离与在线扩展报错修复（2026-12-30，`v1.8.1`）**：
  - 实测诊断 `v1.8.0` 报错：`deep-translator 1.11.4` 的 `google`（`TooManyRequests`）、`pons`（`AttributeError` 网页改版）、`libre`（`ApiKeyException` 公共站需密钥）报错；且 `DeepSeek` 与 `OpenAI`/`DeepL`/`Libre` 共用 `Url/Model/Secret` 槽位。
  - 修复：DeepSeek 拆为顶级独立通道 **`Protocol=10`**（`DsUrl`/`DsModel`/`DsBackupModel`/`DsSecret`，`Memory.Access` 零前缀无缝继承历史 `Saku` 缓存，自动迁移 `DsSeparated==0` 并保留 `profile.xml.before-ds-split`）；`DeepL` 与 `LibreTranslate` 亦拆分专属槽位；默认 `OnlineMtSub=1`（MyMemory）并映射全部友好中文错误码；UI 新增 `KeyStatusHint`。
  - 回归验证：`package.ps1`（`Setup` `32ADFFB0…` / `exe` `3A8864E9…` / `Portable` `48D9D64D…`）、`TestApi.ps1`、`TestOffline.ps1`（9 项）、`TestLauncher.ps1`（断言 1–74）、`TestSakuPair.ps1` `190/190 Review 0`。已直接关闭旧进程并重启 `v1.8.1`。

- **全可配翻译引擎、双向语言方向与快捷热切条（2026-12-30，`v1.8.0`）**：
  - 9 种引擎通道：`0..2`（OpenAI 兼容含 DeepSeek/OpenAI/Claude/Gemini/Ollama/llama.cpp/硅基流动预设、Claude、Gemini）、`5..9`（Google gtx / MyMemory 含 HTML 解码 / DeepL API / LibreTranslate / 可选安装 Python `deep-translator==1.11.4` 扩展至 `online_runtime\`）、`3`（Argos 双向离线，已补齐并固化 `zh_en-1_9`、`en_ja-1_1` 官方 SHA256，`System32\curl.exe` 防 MSYS2 CA 冲突）。
  - 全可配参数：源/目标语言（自动/日/英/简中/繁中互转 + `⇄` + 快捷按钮）、采样温度（`0.0–1.5`）、超时（`5–180s`）、流式开关、风格预设、实时页顶部快捷条（无感热切不掉 `HOOK`）、副窗快译新增离线 Argos。
  - 经两轮 Codex CLI (`gpt-6.3-astra low`) 审查整改：`CacheKeyPrefix` 与 `Model` 分离、`Transcript`/`Live`（含 `StoreLine`）仅默认中文方向回填/匹配锁定字幕与缓存、`OnlineMt.cs` `exiting` 同步与锁外 `TerminateProcess`、`gate.WaitAsync()` 后全包 `try/finally` 防泄漏、写入前核验 `curWorker == worker`、`SendAsync` 前复查 `IsOfflineMode`。
  - 全套隔离验证通过：`package.ps1`（`Setup` `6B0D93F7…` / `exe` `8173E25A…` / `Portable` `90A4548F…`）、`TestApi.ps1`、`TestOffline.ps1`（9 项含双向路由）、`TestLauncher.ps1`（断言 1–73 + RapidOCR EN `99`/JA `100`）、`TestExtraction.ps1`、`TestPatchRoundtrip.ps1 -Offline`、`TestSakuPair.ps1` `182/182 Review 0 ElapsedMs 8688`（前一轮等价翻译模块）；`online_runtime\` 实测 `Protocol=6/9` 通过且零残留。
  - **协作更新约定**：用户要求**后续每次更新均直接关闭旧 `VNTranslate.exe` 并部署重启新程序**以加快测试（勿杀游戏进程）。
  - **待验收项**：用户桌面实点 `v1.8.0` UI 与 `zh→ja`/`zh→en` 实机体验、以及 `ACCEPTANCE.md` 《Saku Saku》连续 OCR/HOOK 验收。

- **在线/离线无感热切与进程回收（2026-12-30，`v1.7.4`）**：`Configure()` 切换协议/地址/模型/密钥/备用模型/提示词不再 `detach` `HOOK` 进程，在 `Save()` 成功后调用 `HotSwitchLiveProfile()` 无感热切（取消在途正文/快译/说话人请求、先 `epoch++` 并清旧缓存再重建带 `MemoryScope` 的 `liveProfile`、`FlushSession()` 独立 `try/catch`）；切回在线自动 `Offline.ReleaseIdle()`（`stateLock` 内原子摘取并登记 `cleaningProcs`/`pendingCleanups`，`ProcessExit` 等待 2500ms 且超时强杀兜底）。经 `gpt-6.3-astra (low)` 复核整改；全套回归通过（`TestOffline` 8 项含并发 `Run()+ReleaseIdle()` 与重启、`TestLauncher` 1–70、`TestSakuPair` `173/173 Review 0`；SHA256：`Setup` `6765A559…` / `exe` `B06D3B84…` / `Portable` `F9CBBE08…`）。

- **HOOK 原文与译文全链路对齐（2026-12-30，`v1.7.3`）**：`mt_worker.py` 新增外层引号剥离/还原与按句分段翻译（修复 `Argos` 漏译第 2 句与丢 `「」` 引号）；`Overlay.cs` 拆出 `sourceCaption`（`#B8D4EE`, `0.72×`）+ `caption`（`#FFFFFF`）双行分色联合自适应对齐；`Transcript.cs` 新 `HOOK` 记录改为 `HOOK/000xxx`。`v1.7.3` 全套回归通过（`TestOffline` 8 项含多句+角括号、`TestLauncher` 1–69、`TestSakuPair` **`159/159 Review 0 ElapsedMs 10861`**；SHA256：`Setup` `F4F0F061…` / `exe` `70DDCA3C…` / `Portable` `BC996FC2…`）。

- **低完整性故障闭环（2026-12-30）**：实机诊断确认 `dist\VNTranslate.exe` 因仓库目录继承 Codex 沙盒 `Low Mandatory Level` 标签（`IL=0x1000`）导致写 `profile.xml.tmp` 拒绝访问及 `SQLite 错误码 8`（`SQLITE_READONLY`）；现已不动仓库 ACL，安装至官方目录 **`%LOCALAPPDATA%\Programs\VNTranslate\VNTranslate.exe`**（`IL=0x2000`）并创建开始菜单快捷方式；同时在 `App.cs` 新增低完整性启动检测提示、`Translation.cs` 新增 `Save()` 失败完整回滚。
- **验收边界提醒**：`v1.7.2` 尚未完成原计划《Saku Saku》实机 OCR/HOOK 连续正文、姓名、切换、暂停与重启验收（见 `ACCEPTANCE.md`），下一项按此继续实测。

- **代码策略**：保留既有真实代码修复（显式来源选择、离线隔离、XP3 索引清点、双候选校对等），仅将产品/界面/安装包/文档版本号从 `2.0.0-preview.4` 回调至 **`1.7.1`**，并将 `scripts/install-mt.ps1` 补入 `VNTranslate-Portable.zip`。
- **关键环境修复**：已将 `Argos` 离线翻译组件 `mt\`（533.2 MB，`ctranslate2 4.6.0` / `sentencepiece 0.2.1`，双模型 SHA256 校验通过）从 Codex MSIX `LocalCache` 同步至用户真实 `%LOCALAPPDATA%\VNTranslate\mt\`。
- **`v1.7.1` 已验证（2026-12-30，本机隔离目录构建 · 含三轮 Codex CLI 复核整改）**：
  - 已修复：N1/N2（拆分 `CancelSpeakerRequest()` 防 HOOK 误取消 + 放行合法离线姓名翻译）、R1 协议 1/2 实时流路由回归（恢复 `config.Protocol != 0` 转交 `Request()`，补 Claude/Gemini 流式路由回归断言）、C1/C2 离线切换硬隔离（`Configure` 自动停监听 + 独立 `speakerCts`/`fastCts` + `Request`/`RequestStream`/`FastMt` 主备全拦截 + `CompareLine` 复核）、A1–A3 `Interlocked.Exchange` 并发保护 + 异常先 `taskkill /T` 再关管道 + 全程 60s 超时 + 全异常依赖检测 + `BAD_REQUEST` 归类 + ASCII JSON/UTF-8 编码 + Python/C# 双端乱码拦截、B2 工具与 venv 位数/`pip` 预检 + `.part` 校验后覆盖 + `.bak-*` 失败回滚、E1/E2 严格断言（`-MinExpected 150`、精确异常类型、3 路并发防串句、重启零残留）。
  - `scripts/package.ps1`：`PASS`（`v1.7.2` SHA256：`Setup` `F4EE6653…` / `exe` `25C5C71C…` / `Portable` `333F1B96…`）
  - `tests/TestApi.ps1`（含 Claude/Gemini 流式路由回归）：`PASS`
  - `tests/TestOffline.ps1`（7 项严格检查 + 并发防串句 + 重启零残留）：`PASS`
  - `tests/TestSakuPair.ps1`（`-MinExpected 150` 严格零容忍，0 在线请求）：`Total 150 / Expected 150 / Skipped 0 / Chinese 150 / Review 0 / ElapsedMs 10251`
  - `tests/TestExtraction.ps1`、`tests/TestLauncher.ps1`（断言 1–68 + OCR）、`tests/TestPatchRoundtrip.ps1 -Offline`（合成）：全部 `PASS`
  - 已知模型局限：Argos `en_zh-1_9` 会把 `Good evening.` / `Good night.` 误输出为含 `U+E6DD` 的乱码，现已由双端 `INVALID_OUTPUT` 主动拦截提示复核（未命中 Saku 150 行）。
- **待按顺序逐步确认（未完成不得跳号）**：
  1. `v1.7.1` 收口：已在代码侧完成三轮 Codex CLI 复核整改（N1/N2/R1/C1/C2/A1-A3/B2/E1-E2）；尚待完成用户桌面手动手测（离线冷启、断网推理、缺包提示）。
  2. `v1.7.2`：《Saku Saku》实机 OCR 与 HOOK 分别跑通连续正文、姓名、切换、暂停与重启（`tests/TestRealHook.ps1` 推进 3–5 句，不拿旧工程/OCR 冒充 HOOK）。
  3. `v1.7.3`：多场景逐句对照译质与延迟统计，修复后复测同一段。
  4. `v1.8.x`：清点受保护资源 + 获授权明文真实游戏完成完整回填、安装、关键流程运行与哈希回滚。
  5. `v1.9.x`：双路真实候选、整部游戏全程验收与质量回归；全部通过且用户确认后方可升 `v2.0.0`。

---
# 龙龙、猫猫、鱼鱼 · Saku 连续采集阶段（历史记录）

基于 5bbfa05，开发分支 longlong/saku-flow。先读 docs/SURVEY.md。龙龙协调与复核，猫猫负责 HOOK 验收和编码兼容，鱼鱼负责候选对齐。CLI 无写权限时输出补丁供审核，无需更改权限设置。

- Saku 真实进程 120 秒观测 bound=1 events=0 rows=0 exit=124。游戏是否推进无法确认，不可宣称连续采集成功。桌面控制工具未暴露 Saku 窗口。等到游戏进入英文剧情，使用 tests/TestRealHook.ps1 并正常推进 3–5 句，再对 capture.vnproj 运行 tests/TestAlignedPatch.ps1 -Online。核实姓名、逐句校对、锁定、命中、停用与回退。禁止把旧工程或 OCR 冒充 HOOK 结果。
- 历史工程三句助手复核产物仅在工作区上一级的 Saku本地校对成果。不是原生文本替换，不得公开。下一步优先审核翻译对齐与无正文原因，再用真实明文副本验证安装。不要绕过保护或修改原版。
- Windows PowerShell 若把 D 盘判为网络位置，复制本次自行编译的 dist 和测试到本地隔离目录测试；不更改安全策略。鱼鱼的 CLI 缺少可核实额度，避免长时间反复调用。五小时额度低于 10% 须交接。

# 龙龙交接 · 2.0.0-preview.3（历史归档）

DeepSeek Flash 本机连接通过，TestSakuPair.ps1 -OnlineSamples 2 返回两条中文。密钥只保留在用户本机受保护配置中。TestRealGame.ps1 -GameExe <路径> -JournalOnly 已验证 8 个包、597 个候选条目带标记、7 条保护声明、可直接打开 150 条记录。下一步优先实测 HOOK 连续正文和双候选校对，保留全剧情与原生包验收门槛。按 AGENTS.md 执行 40% 指挥和 10% 交接规则。

# 龙龙交接 · 2.0.0-preview.2（历史归档）

先看 [次版本分工和实测](ACCEPTANCE.md)。用户明确要求龙龙、猫猫、鱼鱼协作互审。两轮 CLI 审查已落实。Saku 原工程 150 条、锁定 1 条，隔离副本验证保护原记录。窗口 OCR 和来源选择已测，HOOK 进程连接成功，未验证连续正文。DeepSeek 再次返回 401，模型 CLI 可用不等于 API 认证通过。未验证的次版本不打标签。

# 龙龙交接 · 2.0.0-preview.1 · 2026-12-30（历史归档）

猫猫 1c14508 基线上，1.7.0 0190193，1.8.0 63a3fa1，1.9.0 84e7d5b，预览 c54f590。Antigravity CLI 新会话复核同意仅作预览。原对话未列出。后续请以本段及 ROADMAP-2.md 为准，旧交接仅供历史参考。

- 已验证 package、TestOffline、TestApi（模拟）、TestLauncher（含锁定字幕命中及停用）、TestExtraction、TestPatchRoundtrip -Offline，发行物三份 SHA256 均通过。安装语言包见 START.md。便携包 117355 字节，长文档在仓库。
- Saku 实窗两次 RapidOCR 93/99，后一次离线输出含中文。游戏进程留给用户，末次复测窗口未就绪或已最小化而暂停。恢复窗口进入对白后，Windows PowerShell 执行 tests/TestSakuSakuWindow.ps1 -GameExe <路径> -Offline。TestSakuPair.ps1 对本地 150 条做统计；不可将有中文当准确率。data 与 patch XP3 的 KS 遇保护位，禁止强行回填。
- 已保存 DeepSeek API 实测 401，等待用户在翻译设置换有效密钥，保存测试后再用 TestSakuPair.ps1 -GameExe <路径> -OnlineSamples 2。请勿在对话或提交中放凭据。鱼鱼 DSH NEXT CLI 独立只读探测两次成功，未确认具体模型。仅当龙龙与猫猫额度均不足或用户明确要求时再调用。任何窗口低于 10% 先交接。
- 未完成完整剧情、真实游戏原生补丁和在线双候选实测。下一步恢复 API 后跑多场景，用获得授权的真实明文游戏副本独立验证打包、加载与回滚。不要打 v2.0.0。

---
# 龙龙工作交接 · VNTranslate / `v1.6.2`（`v2.0.0` 里程碑推进中）

> **交接原因**：2026-12-30 04:06 检查 Antigravity 额度时，Gemini Models 5h 剩余 **`8.9%`**（低于 10% 安全阈值，约 37 分钟后重置；周额度剩余 `59.9%`）。按仓库纪律**立即停止扩展开发**，封存干净检查点并完整交接，待额度重置后由龙龙直接接续。

---

## 一、当前仓库与运行环境快照

- **仓库路径**：`D:\学习\毕业设计\ai学习\视觉小说翻译,补丁及校对整合软件开发`
- **远程公开库**：`https://github.com/HW742944354/visual-novel-translation-patch-proofreading.git`
- **分支 / 基线版本**：`main` @ **`4e98fb5`**（annotated tag **`v1.6.2`**，已同步 `origin`，工作区干净）
- **实测游戏**：`F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe`（Kirikiri/KAG，PE `0x014C` x86 32-bit，**严禁破解或修改 `.xp3` 与游戏文件**）
- **当前运行状态**：
  - `dist\VNTranslate.exe`（`v1.6.2`，上次重启 PID `2732`）
  - `sakusaku.exe`（PID `32444`，测试时可能处于最小化）
- **已安装的可选运行组件**（均位于 `%LOCALAPPDATA%\VNTranslate\`，不污染系统环境）：
  - `ocr-jpn\`：Tesseract 5.0 + `eng` + `jpn`
  - `ocr-rapid\`：独立 Python 3.12 venv + `rapidocr_onnxruntime==1.4.4` + `onnxruntime 1.32.0` + SHA256 校验 `ch_PP-OCRv5_rec_mobile.onnx`（`PP-OCRv4` 检出/中英 + `PP-OCRv5` 日文混合选型）
  - `hook\textractor\`：官方 `Artikash/Textractor v5.2.0`（x86 + x64，SHA256 已校验，`TextractorCLI.exe` 无 BOM UTF-16LE 管道驱动）
- **用户本机数据与备份**：
  - `profile.xml` 备份：`.bak`、`.before-sync`、`.before-keyfix`、`.before-rapidocr`、`.before-v156`、`.before-v160`
  - 当前 `profile.xml` 关键值：`OverlayAutoFont=true`、`OverlayWidth=872.67`、`OverlayHeight=154`、`SmartRole=true`、`Ocr=RapidOCR · 离线中英`、`Region=16,80,92,99`、`SpeakerRegion=20,76,41,81`、`HookTextKey=GetTextExtentPoint32W|HQ8@0:gdi32.dll:GetTextExtentPoint32W|5251CA`、`HookSpeakerKey=""`
  - `translations.db` 已清理干净：`NAME::Yuma`（悠马）、`NAME::yuri`（由梨）、`NAME::mio`（美绪）；已删除历史脏词条 `uma`/`yuri+`/`cyuma`/`yumayuma`/`miomio`
  - 独立对白记录：`.vnproj` 当前共 `139` 行（`wNulIHFKElBjYE847N3sz0w793hBtIxKjBAMIWnpF9M.vnproj`）
  - 原始存档备份：`Codex LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`

---

## 二、已完成里程碑汇总（`v1.5.0` → `v1.6.2`）

| 版本 | 核心提交 | 关键成果与验证 |
| :--- | :--- | :--- |
| `v1.5.0` | `2d69067` | 离线深度学习 OCR（`RapidOCR` 常驻 ONNX worker），`Saku Saku` 实帧 `conf=98, weird=0` |
| `v1.5.1`–`v1.5.4` | `73bb8e6`–`c236a05` | 未闭合括号修复、进程树清理、帧差跳过、无边框穿透悬浮窗、全局热键、拖拽框选、术语表、过期请求取消与防抖落盘 |
| `v1.5.5`–`v1.5.7` | `9c966eb`–`b1469ec` | 8 向缩放字幕窗、说话人延续、SSE 流式、2× 姓名框 OCR、固定译名、自动字号、琥珀色 **`快译窗`**（`Google gtx` + `MyMemory` 兜底）、三色徽标（对白/心声/旁白）与 LLM 零额外请求分类 |
| `v1.5.8`–`v1.5.9` | `57ad94c`–`f559f32` | 智能像素判停防打字机半句抢翻、角括号修复强化、纯符号情绪句直通、双悬浮窗独立 `×` 关闭键 |
| `v1.6.0` | `3b0cd74` | 接入官方 `Textractor v5.2.0` `HOOK` 双通道（自动 PE 位宽检测、无 BOM UTF-16LE 管道、`120 ms` 防抖、线程选择器）；OCR 宽边距 `16,80,92,99` 与 `IsPrefixContinuation` 前缀原地合并 |
| `v1.6.1` | `2cc620d` | `HOOK` 内嵌姓名拆分（`SplitInlineSpeaker`，兼容 `Name「...」` / `[Name]「...」` / `【Name】...`）、`ScoreThread` 自动绑定正文线程、重复回声折叠（`YumaYuma`→`Yuma`） |
| **`v1.6.2`** | **`4e98fb5`** | **修复悬浮窗自动字号**：① `maxFs` 从硬编码 `40 pt` 放宽为 `Math.Min(72.0, Math.Max(18.0, availH * 0.78))`；② 传入 `hint` 精准计算 `dragHint`/`speakerLabel` 顶栏高度并绑定 `spkMaxFs`，消除 `v1.6.1` 折叠空姓名后的 6/10 纵向溢出；③ `FitFontSize` 升级为 14 轮二分 + `Math.Floor` 向下取整及 `0.2 pt` 防溢出回退；实测 15 行真实长度溢出 `6 → 0`，纯译文动态范围 `71.9 → 41.1 pt`，双语 `41.3 → 21.2 pt` |

- **最新测试状态（`v1.6.2`）**：`scripts/package.ps1`、`tests/TestApi.ps1`、`tests/TestExtraction.ps1`、`tests/TestLauncher.ps1`（断言 **1–67** + Tesseract 中/英/日 + RapidOCR EN `99` / JA `100`）全部 `PASS`；Secret 扫描 `0` 命中。
- **尚未重跑（按需）**：`tests/TestOcrSuite.ps1`（上次于 `v1.6.0` 全过）、`tests/TestSakuSakuWindow.ps1`（需 `sakusaku.exe` 未最小化）。

---

## 三、龙龙下一步任务（用户最新明确需求）

用户反馈：`v1.6.2` 实时读取方面已基本解决，下一步要求**参考 LunaTranslator 补全其他翻译功能**，重点是**离线翻译功能与主流离线翻译引擎整合（内置可选安装）**。

### 推荐实施方案（遵循 `vX.Y.Z` 3 级版本规范）
> [!IMPORTANT]
> 按现有版本规则，`v2.0.0` 仍必须等 **① 完整实时翻译一部真实游戏** 与 **② 真实游戏汉化补丁提取→校对→安装→游玩→回滚闭环** 两条主线全部验收后才打标签。本轮「离线翻译引擎与 LunaTranslator 风格增强」建议作为阶段小版本 **`v1.7.0`** 推进（并在 `CHANGELOG.md` 同步更新路线图顺序：可将完整补丁闭环顺延至 `v1.8.0`，日语实机收口至 `v1.9.0`；执行前可与用户快速确认编号）。

#### A. 核心模块：内置可选安装的离线翻译引擎（镜像 `RapidOCR` / `Textractor` 模式）
全部安装至 `%LOCALAPPDATA%\VNTranslate\mt\`（不改系统环境、支持卸载清理、安装脚本纳入 `scripts/package.ps1` 便携包）：
1. **常驻本地离线 MT Worker（类似 `src/ocr_worker.py` + `src/RapidOcr.cs`）**：
   - 新增 `src/mt_worker.py`（嵌入 exe manifest 资源）与 `src/OfflineMt.cs`（UTF-8 无 BOM JSON-line 协议、崩溃自动重启、退出 `taskkill /T /F /PID` 清理进程树）。
   - 新增 `scripts/install-offlinemt.ps1`（提供 `-Engine` 参数按需安装，校检版本与文件哈希，不强绑大体积模型）：
     - **方案 1（轻量通用推荐）**：`CTranslate2` + `sentencepiece`（或 `Argos Translate` 离线包，EN↔ZH / JA↔ZH，CPU `<150 ms`）——可参考 **Helsinki-NLP `opus-mt-en-zh`** / **`opus-mt-ja-zh`** 或 **`NLLB-200-distilled-600M`** 量化 int8 模型。
     - **方案 2（日语 VN 专项）**：**Sugoi**（JA→EN，适合转译或双语参考） / **JBeijing7 或 LecPower 桥接**（仅适配用户合法自备的本地 DLL/目录，**不内置任何盗版商业引擎**）。
     - **方案 3（高质量本地大模型预设）**：零额外安装包，复用现有 `Protocol=0` OpenAI 兼容客户端，增加 **Ollama / llama.cpp 一键预设**（如 `http://127.0.0.1:11434/v1` + **SakuraLLM** / **HY-MT** / **Qwen** 推荐参数、连接检测与延迟统计，满足 `<300 ms` 实时离线翻译）。
2. **接入 `src/FastMt.cs`、`src/Overlay.cs`、`src/Shell.xaml`、`src/Live.cs`**：
   - 将现有 `FastMt` 下拉扩展为：`Google 快译` / `MyMemory 快译` / `离线 · CTranslate2 (MarianMT)` / `离线 · Argos Translate` / `自定义本地接口 (Ollama/llama.cpp)`（未安装时在 UI 给出清晰引导与一键打开安装脚本/说明，不报错崩溃）。
   - 为 `FastMt` / 离线快译增加 **SQLite 持久化缓存**（目前 `fastMemory` 仅驻留内存，重启即丢！）。
   - 保留主窗 LLM 与快译/离线窗**并行对照**，并支持离线模式下**主字幕窗直出离线译文（零 API 消耗）**。

#### B. LunaTranslator 风格高价值配套功能（按优先级分次版本 `v1.7.x` 迭代）
1. **译前/译后正则替换与专有词修正规则编辑器**（保护占位符、人名统称、去除多余控制符）。
2. **历史记录 / Backlog 悬浮或抽屉面板**（快速回看最近 N 句原文、译文、说话人并支持一键重译/纠错）。
3. **离线词典划词 / 悬停查词**（可选导入公开 `JMDict` / `ECDICT` 离线 SQLite，不随仓库提交大文件）。
4. **可选本地 TTS 语音朗读**（优先复用 Windows `System.Speech` 零安装朗读，预留 `VOICEVOX` 本地端口 `127.0.0.1:50021`）。
5. **剪贴板监听来源模式**（兼容不支持 `HOOK` 且不想开 OCR 的游戏/外部钩子）。

#### C. 需先在实机顺手核对的小细节
1. 实机验证 **`v1.6.2` 主字幕窗 & 快译窗自动字号**：短句 / 长句、拖拽放大缩小、开启/关闭双语、开启/关闭鼠标穿透，确认无裁切且字号随窗口平滑变化。
2. 核对 **`HOOK` 说话人状态**：`rows 129–131` 为 `v1.6.1` 重启前记录（`Text` 仍带 `AAAAJ...`），`rows 134–138` 已剥离 `「` 前缀但 `Role` 为 `对白`——确认是无内嵌姓名的续句还是某类前缀未匹配 `SplitInlineSpeaker`。
3. 如用户反馈“直接读出的文本是固定大小”还指主界面里的 `LiveSource`/`LiveTarget` 输入框，按需补充字号自适应或字号控制。

---

## 四、纪律与安全约束（务必遵守）

- **版本与提交**：每次迭代跑通 `scripts/package.ps1`、`TestApi.ps1`、`TestExtraction.ps1`、`TestLauncher.ps1`，`git diff` 做 Secret 扫描（`0` 命中）后再打 `vX.Y.Z` tag 推送。
- **Shell 与编译**：Windows PowerShell 5.1（禁 `&&`/`||` 及 POSIX 旗标），`csc.exe` 兼容 C# 5 语法。
- **隐私与版权**：严禁将 API Key、UUID、Bangumi Token、游戏原文、截图、存档或商业引擎二进制提交至 Git。历史对话中曾出现旧 DeepSeek API Key / UUID，提醒用户后台轮换。
- **Playnite 与工作区**：不要卸载用户的 Playnite 插件或删除其 11 个本地游戏条目；不要改动 `Saku Saku` `.xp3` 或覆盖既有存档备份。
- **额度纪律**：开工与切换阶段先查 `cat-quota-panel_quota:get_quota_status`，`<10%` 立即停扩并更新本文件交接。

## 预览版 4 交接状态
鱼鱼候选载入、锁定映射导出已接入校对页。龙龙补充定位校验，改用局部按钮事件。隔离目录打包及安装卸载、Launcher、PatchRoundtrip、Api 通过。D 盘直接构建的安装测试失败，采用本地隔离目录同源构建并验证哈希。未通过连续 HOOK 和原生文本替换验收。龙龙在 11% 提前向 Antigravity 猫猫下达接续任务，CLI 回执以会话为准。
Antigravity 猫猫 CLI 已确认接续 0bae78d 并读完交接。首项建议为区分零事件、过滤和未推进，记录聚合计数，避免输出正文与线程标识。该会话已结束，后续需重新唤起。
