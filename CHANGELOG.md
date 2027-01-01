# 变更日志（CHANGELOG）与版本规范

> [!NOTE]
> **版本规范现行口径（2027-01-01 同步）**：`2.0.0-preview.1`–`2.0.0-preview.4` 为 2026-12-30 之前的历史提前跳号记录（仅作归档，不改写 Git 历史）。2027-01-01 经用户 m14213 明确同意正式进入 `v2.0.0`，其后依次推进 `v2.0.1 → v2.0.2 → v2.0.3 → v2.0.4 → v2.0.5`，并按用户明确指令晋升 `v2.1.0`（算法匹配）与收口修复 **`v2.1.1`**（鱼鱼独立只读审查整改）。商业加密游戏实机重打包仍须按具体标题回读验收。

## `v2.1.1`（当前 · 鱼鱼独立只读审查收口：临时清理、WARN 透传、风险降级与门禁加固）

- **来源**：接通 DSH CLI（`0.3.0-rc.3`，`deepseek-account` / `deepseek-flash`）后，鱼鱼对 `v2.1.0`（`a85acb3`）完成严格只读审查（Blocker `0` / High `3` / Minor `10`），本版本逐项修复全部发现（不改写已推送的 `v2.1.0` 标签）。
- **桥接安全与清理闭环（`dist/runtime/garbro-bridge/garbro_bridge.cs` + `garbro_bridge.exe`）**：
  - 新增 `--stage-dir` / `--tmp-out` 可选参数，由应用侧生成并传入专属暂存目录与同目录 `.tmp`，超时强杀进程树或异常退出后由应用侧兜底精确清理（H-1）。
  - 所有重打包模式（含非 `flatten`）统一安全复制到隔离暂存目录，复制期流式校验 `128 MB` 单文件与 `2 GB` 总量上限及目标无重解析点，消除 TOCTOU 窗口（M-5）。
  - 新增 Win32 `GetLongPathNameW` 路径规范化 `CanonicalPath`，拦截 8.3 短路径别名绕过 `IsUnderDir` 并提前拒绝同名目录（M-4）。
  - `SafeRelative` 对齐 `SafeMemberParts`，拒绝尾随点/空格及 `CON`/`PRN`/`AUX`/`NUL`/`COM1–9`/`LPT1–9` 保留设备名（M-6）。
- **协议、超时与 UI（`src/PatchWorkbench.cs`、`src/ArchiveExternal.cs`、`src/GarSchemeDialog.cs`、`src/ArchiveWorkshop.cs`）**：
  - `ParseBridgeRepackCount` 成功分支提取 stderr `WARN\t...` 并透传至 UI 警告弹窗；`RunProcess` 超时尝试 `taskkill /T /F` 杀进程树并附带 stderr 摘要；协议校验失败或异常时安全删除原本不存在的目标文件避免半成功残留（H-1 / M-7）。
  - 将 `PureMoreCrypt` 移出 `VerifiedXp3RepackTypes` 并显式降级为 `⚠ 文件名混淆风险（PureMoreCrypt 仅还原读取名，请回读校验）`（M-8）。
  - `ArchiveWorkshop` 保存 `curGarbroSchemeType`，预填方案时显示「正在校验方案支持状态…」，`dlg.Loaded` 异步预加载方案库并补齐加载失败提示（M-2）；`GarSchemeDialog` 仅在重打包模式显示「打包支持」列，拆分「可尝试重打包（含风险/未验证）」与「仅已验证无风险方案」筛选，失败提示直接展示实际原因（M-3）。
- **构建与门禁（`scripts/build.ps1`、`tests/TestRepackParity.ps1`、`tests/Features.cs`）**：
  - `scripts/build.ps1` 支持 `-RebuildBridge` 并在 `.cs` 新于 `.exe` 时自动重编 `garbro_bridge.exe`；`Features.cs` 在存在 `runtime\GARbro` 时不再静默跳过 `9802–9806`，新增 `9807` 协议/WARN 单测与 `PureMoreCrypt`/同名目录断言（M-9）。
  - `TestRepackParity.ps1` 每次从源码临时重编测试并比对已提交 `garbro_bridge.exe`；修复 Windows CRT 引号转义；消除 `SeitenCrypt` / `RhapsodyCrypt` 假阳性（断言唯一 `EXTRACT`、零 `SKIP`、精确文件数/长度），精确匹配桥接 `Encrypt` 守卫文案；补充 `PureMoreCrypt` 36 字符 `.tlg` 探针、`XP3` 嵌套 + `--no-compress-index` + `--compress-contents`、`ZIP` 嵌套 SHA-256、自定义 `--stage-dir` / `--tmp-out` 越界拒绝、junction 联接拒绝与 8.3 短路径实测拒绝（H-2 / M-10）。
- **文档口径同步与二轮收口（H-3 / M-1 / 二轮 Minor 1–4, 7–8）**：同步清理 `README.md`、`CHANGELOG.md`、`docs/HANDOFF.md`、`docs/ROADMAP-2.md`、`docs/ACCEPTANCE.md` 与 `AGENTS.md` 中的旧版本残留文字；放行后打包前顺手补齐应用侧 `SafeMemberParts` 保留设备名拦截、内置 `RepackDirectoryToXp3` 提前拒绝同名目录、失败回滚目标归属校验（防误删并发创建文件）、`PureMoreCrypt`/`RhapsodyCrypt` 精确载荷/哈希断言、空 Base64 协议错误与自愈 `WARN` 过滤、方案库独立 `try/catch` 及 `OnAutoClick` 类型赋值（仅保留非 flatten 暂存磁盘空间要求与内置 XP3 流式复制/窄竞态 2 项低风险设计备忘）。**边界**：以上仍为合成数据往返与自动化回归，未声称在所有商业加密游戏实机上完成重打包验收。
- **验证与发布产物（2027-01-01，鱼鱼 DSH CLI 两轮独立只读复审 **`✅ 可放行 v2.1.1`**；`scripts/package.ps1` `PASS`）**：
  - `WARNASERROR=PASS`、`TestRepackParity.ps1`（`generic=18/18`、`SHORT_PATH_ALIAS_CHECK=PASS`、`xp3_verified=42`、`unsup=8`、`risk=3`、`gated=3`、`zero_leaks=True`）、`TestLauncher.ps1`（含 `9801–9807` 与 RapidOCR `99/100`）及 6 套回归（`TestExtraction`、`TestApi`、`TestOffline`、`TestOcrSuite` 11/11、`TestMainline` 100%+rollback、`TestPatchRoundtrip -Offline`）全绿。
  - `dist\VNTranslate.exe`：`1,001,984 B` | `267495C7D3FCCE436603053458C531F1A6249D6CC6B90B06DB675CEF8E707614`
  - `dist\VNTranslate-Setup.exe`：`29,558,784 B` | `6083D9C9016E2F9628F91801EC84C67EA30FB569D937FA529AB4FB6394FBF513`
  - `dist\VNTranslate-Portable.zip`：`28,951,097 B` | `66B6BD68BEBF667182FDDAAD3EC38203D3F5510B3DEB4E662207086084755268`

## `v2.1.0`（上一版本 · 解包/重打包算法匹配：GARbro 19 种可写归档 + XP3 方案库重打包 · `a85acb3`）

- **回答背景与能力边界**：此前重打包仅支持 `none` + 4 个 `krkrxp3` 模式 + 1 个硬编码 `SakuCxScheme`；经对随包 `GARbro` 上游程序集实测，共检测到 **19 种**可直接尝试创建的归档格式（18 种通用 + `XP3`）、**3 种**受限格式（`AMI` 仅特定图像资源、`NPK` 需加密方案、`YPF` 需密钥）以及 **53 类** XP3 方案（含 **448 个**无加密标题）。**上游其余归档格式为只读，无法强行 1:1 补写；8 类 XP3 方案上游未实现 `Encrypt`（`ChainReactionCrypt` / `ChocolatCrypt` / `HachukanoCrypt` / `SisMikoCrypt` / `XanaduCrypt` / `HxCrypt` / `HxCryptLite` / `NinkiSeiyuuCrypt`）已双层拦截。**
- **桥接后端扩展（`dist/runtime/garbro-bridge/garbro_bridge.cs` + `garbro_bridge.exe`）**：新增 `writable-formats`、`repack-xp3`（支持 `KnownSchemes` 全量、`NoCryptTitles` 修复改用 `new NoCrypt()`、`--flatten` / `--no-compress-index` / `--compress-contents`）、`repack-arc`（18 种通用格式直接写入，拒绝 `XP3` 误走通用入口）。全部使用 `FileAccess.ReadWrite`、`Directory.Enumerate*` 渐进枚举、`MaxRepackDirs=50000`、遍历期早检查体积/重解析点、`flatten` 复制前二次校验、独立暂存目录与 `FileMode.CreateNew` 原子发布，清理异常显式输出 stderr `WARN`。保留 `garbro_cx_repack.exe` 与既有 5 个桥接命令不变。
- **应用层与 UI（`src/ArchiveExternal.cs`、`src/GarSchemeDialog.cs`、`src/ArchiveWorkshop.cs`）**：
  - 新增 `GarWritableFormat`、`LoadGarbroWritableFormats`、`RepackXp3WithGarbroScheme`、`RepackGenericArchive` 与严格 `ParseBridgeRepackCount`（要求唯一 `DONE`、`count>0`、`size>0`、路径与实际文件大小一致）。
  - `GetXp3RepackSupport` 区分精确无加密（`NoCrypt` / `NoCryptAlgorithm` / `PureMoreCrypt`）、40 类已通过合成往返加密、2 类风险（`SeitenCrypt` 不对称、`RhapsodyCrypt` 文件名畸形）、8 类未实现与未识别/未经验证类型。
  - `GarSchemeDialog` 新增 `repackMode` 与「打包支持」列（兼容原 3 参构造）。
  - `OpenRepackDialog` 支持全部 19 种可写归档 + GARbro XP3 方案库；可写格式清单移至 `dlg.Loaded` 异步加载；独立 `dlgClosed` / `dlgBusy` + `Closing` 拦截防重入；全部参数控件同步禁用；手动扩展名保护与 `try/catch`；区分引擎显示完成提示与准确风险文案。
- **验证与审查（2027-01-01）**：
  - 独立只读审查（说明：`鱼鱼` / DSH NEXT CLI 未在外部终端暴露直连入口，由 `龙龙` `gpt-6.3-astra` 执行三轮独立只读复审并完成全部整改）。
  - 新增严格发布门禁 [TestRepackParity.ps1](tests/TestRepackParity.ps1)（断言 `18/18` 通用往返、43/53 XP3 类别往返、8 预期不支持、2 已知风险、3 受限拒绝、子目录保留、`--flatten` 重名拒绝、空目录拒绝、覆盖拒绝与零 `vnt-stage-*` 泄漏）及 `tests/Features.cs` 加固断言 **`9801–9806`**（含 `CxEncryption` + `YuzuCrypt` 双往返）。
  - **发布产物（`scripts/package.ps1` `PASS`）**：
    - `dist\VNTranslate.exe`：`995,840 B` | `C62C7C1D3293167B831C2CBC10714AE0DD02E90CD186F5E40AFC23B86B3BEEB7`
    - `dist\VNTranslate-Setup.exe`：`29,550,080 B` | `4F668582E13EDD0EDFE376D8637701CCE285D2223305DC0E5DE2D30D8A05790A`
    - `dist\VNTranslate-Portable.zip`：`28,946,638 B` | `6DE300712CF4B7B6333C5C2D2BA1DD7E3E44C621736166638A19F038F0F64B42`
  - **边界**：以上为合成数据往返与自动化回归，未声称在所有商业加密游戏实机上逐一验收。

## `v2.0.5`（历史版本 · 独立审查全面收口、数据保护与脱敏加固 · `bb409f5`）

- **未保存工程与脏标记（B1 / B2 / H-01 / M-01）**：`ExtractPage`、`ScriptDiscovery`、`WorkflowWizard`、`PatchWorkbench` 全部统一走 `ConfirmUnsavedProject()`；抽取 `OpenProjectInteractive(bool skipUnsavedConfirm)` 与 `ImportPatchWorkbench(bool skipUnsavedConfirm)` 消除向导重复弹窗；选择「否 / 取消」保留 `projectDirty=true`，仅在新工程成功接管或存盘（`Batch` / `Transcript` / `WorkflowWizard` / `PatchWorkbench`）时清除；`Ready()` 首次保存失败回滚 `projectFile`。
- **校对筛选刷新防回写（龙龙首轮抓出 B-01）**：`FilterProof(bool flushEditor=true)` 与 `RefreshProofViewAfterMutation()` 改用 `FilterProof(false)`，避免 Undo / 批翻修改模型后被旧编辑框文本写回；补齐 `Batch.cs` 收尾、`ProofLock` 与 `Undo` 刷新。
- **异步提取互斥与原子提交（H1 / H-02 / H-03）**：`Extract()` 在 `try/finally` 内置 `busy=true` 并复用 `SetBatchControlsEnabled(false/true)`，禁用 `Scan` / `Batch` / `ProofBatch` / `SaveProject` 与全部工作流导航按钮；在 `finally` 恢复 `Export` 与 `ShowProof()`。读取异常、零对白且有错误或零对白且已有旧工程时保留原工程与脏标记。
- **脱敏与配置导入事务（H2 / H3 / H-04 / M-02）**：`RedactForLog` 覆盖 `user:pass@`、`?query`、独立 `#fragment`、`#token=`、`Bearer%20` 与含 `+/=` 的 `Bearer` / `sk-` 令牌；`SanitizeConfigUrl` 使用 `UriBuilder` 剔除凭据/参数并拒导出公网 HTTP 及 `/api_key/`、`/token/`、`/secret/`、`/key/` 路径；导入变更已有 DPAPI 密钥槽位 URL 前弹窗确认；`App.Save()` 将 `Say()` 移出磁盘写入 `try` 块并单独捕获异常，配合外层 `committed` 标志防止磁盘已提交后误回滚内存配置。
- **体验细节清理（M-03 / M-04 / M-05）**：`ArchiveWorkshop` 忙碌态禁用盘符、地址栏、前进/后退/上级/主目录/转到并拦截外部打开，重打包窗口 `Esc` 排除 `ComboBoxItem`；`PackLog` 优化超长单行截断提示并保留尾部；补齐 `HookEngine`、`WorkflowWizard`、`Batch.EditText` 的 `Esc` 关闭（`EditText` 同步深色风格）。
- **验证与发布（2027-01-01，`17 files, +286/-105`）**：经龙龙（`gpt-6.3-astra`）三轮只读复审签字 **`✅ 可提交 v2.0.5`**；`/warnaserror+` 零警告、`DIFF_CHECK=0`、`SECRET_HITS=0`；`TestLauncher`（含加固断言 `9701–9708`、真实 `Undo` 点击与精确脱敏断言）、`TestExtraction`、`TestApi`、`TestOffline`、`TestPatchRoundtrip`、`TestOcrSuite`（RapidOCR 11/11）、`TestMainline`（100% + rollback）全绿；`scripts/package.ps1` `PASS: install, shortcut, hash, uninstall, portable ZIP`：
  - `dist\VNTranslate.exe`：`977,408 B` | `7032344255C9FC18FBAF71004F53CBC35907E9D99DB73F2393DFCAC33C6ED54E`
  - `dist\VNTranslate-Setup.exe`：`29,524,480 B` | `FE4CD859A7E888ABBD489927B990AC3927FA9BDB1E4482774768117471BC5CFC`
  - `dist\VNTranslate-Portable.zip`：`28,931,781 B` | `20F61CE0CE5CB453DB0138E2A1FF69031EDB3E66E971230AFF1ACB9B4D668265`

## `v2.0.4`（模块 F · 实时页纯 UI 状态徽章 · `9f52fb3`）

- **纯 UI 提示（零改动 OCR / HOOK / MT 核心管线）**：新增 `LiveQuickWarn`（`Uri.TryCreate` + `IsLoopback` 校验，闲置态热切刷新）、`ClickThroughBadge` 与提示 Toast、`LiveEditPauseBadge`（HOOK 模式自动抑制，联动暂停/停止/启动与焦点事件）。
- **验证（`8 files, +88/-8`）**：经龙龙第三轮只读审查整改后通过；新增断言 `9601–9610`（含伪 `localhost.example.com` 负向测试、DeepL / Google / HOOK 抑制）；`scripts/package.ps1` 与 8 套回归全绿；`SECRET_HITS=0`。

## `v2.0.3`（模块 E · 归档浏览器 / BlueKiri / 打包日志 / 无密钥配置导入导出 · `d5d7f1f`）

- **`ArchiveWorkshop` 与 `BlueKiriTools`**：双击/回车打开（单击不自动加载）、盘符下拉、前进/后退历史、拖入与 `Esc` 保护、重打包浏览按钮且默认 `save-timestamps=false`、解包有写入才提示进入智能发现；`BlueKiri` 支持拖入路径、输出自动推导与清空下游路径、移除多余成功弹窗。
- **`PackLog` 与配置导出**：`PackLog` 改为时间正序并支持打开输出目录/复制/清空，折叠 Saku 专属按钮；设置页新增无密钥配置导出/导入/恢复默认，含 `version=1`、地址合法性与克隆保存失败回滚校验。
- **验证（`10 files, +299/-45`）**：经龙龙第二轮只读审查整改后通过；新增断言 `9501–9509`；8 套回归全绿；`SECRET_HITS=0`。

## `v2.0.2`（模块 A–D · 开发者主题、校对质量条、批量进度与全局 UX · `eb7cc92`）

- **新增 `src/DevUx.cs`**：深色 `ComboBox`（`PART_Popup` XAML 模板）/`DataGrid`/`ToolTip`/`ContextMenu` 样式、300 条环形消息日志抽屉（含脱敏与导出）、Toast、上下文状态栏、`ConfirmUnsavedProject` / `ConfirmDiscardSettings`、术语表编辑器（实时校验/搜索/CSV 导入导出）、全局文件拖入分类、全局快捷键（`Alt` / `SystemKey` 兼容）与游戏库右键菜单。
- **校对、批翻与发现增强**：范围查找替换与一键撤销、行内实时质量条与保存状态、上下句上下文跳转、双候选展开记忆与行高联动、批翻进度条与 ETA、5 行试翻（保留在线计费确认）、章节范围上限扩至 `500/2000`、跨页面保留校对快照、`StageWorkbench` 单例窗口与回车搜索。
- **验证（`22 files, +1,283/-150`）**：经龙龙首轮只读审查整改后通过；修复 `CS0162` 并新增断言 `9401–9424`；8 套回归全绿；`SECRET_HITS=0`。

## `v2.0.1`（历史 · 协议切换 `MITNC-1.0`、方案 C-v2 图标与配套启动动画 · `d38ad81`）

- **双公开仓库协议切换**：`visual-novel-translation-patch-proofreading` 与 `kirikiri-toolkit` 的 `LICENSE` 均替换为 `https://github.com/the-shop/mitnc` 官方逐字 `MITNC-1.0` 原文（`SPDX-License-Identifier: LicenseRef-MITNC-1.0`，`Copyright (c) 2027 HW742944354`），并同步更新两仓库 `README.md` 与 `THIRD_PARTY_NOTICES.md`；明确标注为 Source-Available（非 OSI 开源），不改变第三方组件原许可。
- **应用图标全面接入（方案 C-v2）**：从 `vnt_icon_concept_c_v2` 裁切透明圆角方形，生成多尺寸 `src/app.ico`（16 / 24 / 32 / 48 / 64 / 128 / 256 px PNG-in-ICO）及 `src/app-icon.png`（256×256 RGBA）。写入 `build.ps1` / `package.ps1` / `TestLauncher.ps1` `/win32icon:src\app.ico`、`Setup.cs` 快捷方式 `IconLocation`，新增 `App.AppIconImage` / `App.ApplyAppIcon` 统一覆盖主窗口及所有独立工具窗口/对话框，侧边栏新增 `BrandIcon`（`28×28`，侧边栏加宽 `186 → 210` 防文字截断）。
- **配套 WPF 启动动画（`src/Splash.cs`）**：468×316 透明圆角卡片，含顶部青→绿→金光带、C-v2 图标弹性入场与环境光晕、`VNTranslate` 与琥珀菱形/`v2.0.1` 徽标滑入、进度条扫光与主窗口淡入淡出无缝交接（点击/按键立即跳过，`--test` 跳过）。
- **验证与发布（2027-01-01，`scripts/package.ps1` PASS）**：8 套回归全部 exit 0（含 `TestLauncher` 断言 **1–93**、`TestOcrSuite` 11/11）；视觉复核启动动画与主界面预览图无截断/黑边；`SECRET_HITS=0`。`dist\VNTranslate.exe` `900,096 B` `DA76DBAAE807131E358A2BD84C87795867B9EB4FD675C67D160B81E6AE28FA74`；`dist\VNTranslate-Setup.exe` `29,447,168 B` `56622FE094CB77DA5CBF04FB52CE775DFEF6DD3D4BE70CD175E1AA88391986D6`；`dist\VNTranslate-Portable.zip` `28,905,067 B` `B78F52D5FB2025FFEBA206037FE4FA1AB27F156822C4D46777DD0FE102C41B9A`。

## `v2.0.0`（正式里程碑 · 独立审查整改 + 全流程自动任务集成验证）

- **版本依据**：2027-01-01 用户 m14213 在复审后明确同意“完成后进入 v2.0.0 大版本”。本版基于 v1.9.12，把 Antigravity / Codex 两份独立只读审查共 35 项意见去重整合为 27 个处理后（涉及 29 个仓库文件）并完成整改；Critical/High 全部落实防御性修改与回归测试，未声称所有延后项已关闭。
- **主要整改（Codex 执行）**：测试副本递归清理增加盘符根目录/重解析点拒绝与 `.vntranslate-copy` 归属标记，先暂存再切换；GARbro 覆盖解包统一路径、输出目录与重解析点校验；统一 Windows 参数转义；移除 DevToolsRoot 硬编码（随包 runtime 优先，外部工具环境变量需 `VNTRANSLATE_ALLOW_EXTERNAL_TOOLS=1`）；Setup 解压暂存、条目/大小限制与失败回滚；Saku Cx 覆盖包增加 `.vn-state` / `.vn-created` SHA256 校验并拒绝恢复二次修改；Live CTS 归属修正、XP3 子进程并发读输出/超时/取消、工作流续跑重新预检；Workbook/SQLite/PE/RapidOcr/Batch/OnlineMt 等加固。
- **验证（2027-01-01）**：`scripts/build.ps1` PASS；`TestLauncher` PASS；`C:\Windows\TEMP\vn200_iso` 的 8 套回归全部 exit 0。完整 Saku 自动任务报告 `C:\Users\郝温\AppData\Local\VNTranslate\workflow\reports\20270101-060853`（`Result=通过`）→ auto `...\auto-verify\reports\20270101-060857`：49,721 行全部译文 → 5,076,949 B `.vnpatch` → Cx `patch2.xp3` 174 条目 → 实机 OCR「话题的后续啊，对了]」（8/11 汉字，72.7%）→ `Installed/Restored/GameClosed=True`；确认框/最终对话截图均正常。
- **发布（2027-01-01 06:13，`scripts/package.ps1` PASS）**：`dist\VNTranslate.exe` 718,336 B / 06:13:24 / `4BFE46B440470D96BDB5254419CF37588284C8595870EE1E5D3DAC503ED4EF52`；`dist\VNTranslate-Setup.exe` 29,163,520 B / 06:13:27 / `B681DE589D9F9BBF3F56BE7C7E395F3253BF6FBBB31D0E5F56D604517A8866C0`；`dist\VNTranslate-Portable.zip` 28,728,097 B / 06:13:37 / `3487D17DACD8623B610E95E02BB4B451706203D1D92D8985F7112CCFDF862068`；`dist/SHA256SUMS.txt` 已同步。版本字符串同步为 `2.0.0`。

## `v1.9.12`（已完成 · 读档确认框乱码修复 + Saku 全流程自动任务；其后经独立审查整改进入 v2.0.0）

- **读档确认框乱码根因**：翻译后的 `Scenario_*.txt` 换行位置变化，会让 KAG 在 Load 存档时弹出第二个确认（`シナリオのラベル位置変更が検出されました。…そのまま再開しますか？`）。`custom.tjs` 重写的 `getMessageMap` 只做 `yesnoMap` 精确匹配，未保留 `MyYesNoDialog.tjs` 的 `yesnoMatch` 部分匹配，于是把原始日文长句当作 `dialog` 图层名传给 `UILoader`；`dialog.func` 又没有 `AskLabelChanged` / `AskStartFail` 两个 part，过滤器不生效，`dialog@*%layer.png` 的所有文字层被叠出来，形成乱码。
- **修复**：`src/Patch.cs` 新增 `WriteSakuCxDialogCompat`：在 v1.9.10 的 Cx `patch2.xp3` 基础上，从原版 `data.xp3` 读 `main/dialog.func` 并在包根写入合并后的 `dialog.func`（原有 part + `part,AskLabelChanged,ask,` + `part,AskStartFail,ask,`）；把原 `dialog.csv` 改为无 BOM UTF-8 置于包根（`patch2.xp3` 现 174 条目 = 172 场景 + `dialog.func` + `dialog.csv`），并把 `custom.tjs` 的 `getMessageMap` 改为先 `yesnoMap` 再 `yesnoMatch`、最后返回原键。可见文字由 `CustomYesNoDialog` 的 `replace` 映射（`AskLabelChanged` →「剧本标签位置发生变化。是否仍要继续读取？」；`AskStartFail` →「剧本标签不匹配。是否从该场景开头重新开始？」）。小型无 `patch.xp3`/`data.xp3` 的合成 fixture 会跳过该附加层。
- **全流程自动任务**：新增 `src/WorkflowOrchestrator.cs`（`WorkflowOptions` / `WorkflowReport` / `WorkflowStepInfo` / `WorkflowGameProfile` / `WorkflowWindow`）及 `Shell.xaml` 的「全流程自动任务（Saku）…」入口。顺序：预检 → 复用或创建隔离副本 → 由 `.vnproj` 生成 `.vnpatch` 并校验 → 调用 `RunAutoVerify` → `workflow-report.json` / `workflow-report.md`；失败或取消可保留断点，下次可勾选「复用已有测试副本（断点续跑）」。原版目录只读。
- **自动验收增强**：`src/AutoVerify.cs` 在确认阶段保存 `confirm.png` / `confirm2.png`；`dialogue.png` 每次循环更新为最新对话栏截图（避免把确认框误当最终画面）。实测点击第一次 YES 后出现正确中文提示「剧本标签位置发生变化。是否仍要继续读取？」（不再乱码），第二次 YES 后正常进入中文对话。
- **实测（2027-01-01）**：`C:\Users\郝温\AppData\Local\VNTranslate\workflow\reports\20270101-032536` 全流程通过（reuse copy/build/verify 全 done；`AutoVerify` 报告 `auto-verify\reports\20270101-032619`，OCR「话题的后续啊，对了]」8/11=72.7%，`Installed/Restored/GameClosed=True`）。`C:\Windows\TEMP\vn1912_iso` 本地隔离副本 8 套回归全部 exit 0（TestMainline 需清除重复 `NO_PROXY/no_proxy` 环境后通过）；`TestLauncher` 断言 1–92 全过；`scripts/package.ps1` PASS。
- **发布（2027-01-01 03:42 收口）**：`dist\VNTranslate.exe` 704,000 B / 03:36:34 / `12684749F0A60CCBB12E8092D3E52904976423A48AD0DF2CD8EFFEE9A1F7A2D0`；`dist\VNTranslate-Setup.exe` 29,147,136 B / 03:36:39 / `B58A86773E0539C6BCE77F505E78E71DC66CB994E2A8EBF04492AD0C64E74073`；`dist\VNTranslate-Portable.zip` 28,721,325 B / 03:36:46 / `FDDC4AEDEB034B6D231F9E2C434FDB05B91DD88AC53BEF25075994BDE650C397`。

## `v1.9.11`（已完成 · Saku 全自动验收：独立副本隔离 → Cx 补丁 → 实机读档 OCR → 自动还原）

- **入口**：`src/Shell.xaml`「重打包与还原验证」页新增「全自动验收（Saku）…」按钮，`src/Patch.cs` 的 `SetupPatch` 调 `SetupAutoVerify` 弹出 `AutoVerifyWindow`；`src/AutoVerify.cs` 新增 `AutoVerifyOptions` / `AutoVerifyReport` / `AutoVerifyLast`、`AutoVerifyWindow`，以及 `AutoVerifyCreateTestCopy` / `RunAutoVerify` / `AutoVerifyClassify` 等流程。
- **全自动验收**：原版目录、测试副本、`.vnpatch` 三项路径 + 选项（验收结束自动关闭测试游戏、成功后自动还原原版；失败时始终尝试还原）。「创建/重建测试副本」从原版 robocopy 全量隔离并生成 sha256 清单 `%LOCALAPPDATA%\VNTranslate\auto-verify\manifests\`；「安装并全自动验收」走 `InstallSakuCxPatch` → 启动 Saku → 像素分类 `warning/load/dim/white` → 自动点击 WARNING、Load Game、存档 1、两次读档确认 YES → 裁剪对话栏 → `RapidOcr` 中文 OCR → 判定（CJK 计数/占比）→ 关游戏 → 自动还原。报告和 `dialogue.png` 落盘 `auto-verify\reports\<时间戳>\`；设置保存 `auto-verify\last.json`。
- **实测（2027-01-01）**：从 `F:\SteamLibrary\steamapps\common\Saku Saku` 新建 `G:\SakuSaku_AutoVerify_Test`（8172 文件 / 9.04 GB，清单生成），跑完整自动验收 **Passed=True**，OCR `「话题的后续啊，对了]`（Cjk=8、ratio=0.727），Installed/Restored/GameClosed=True，报告 `20270101-021537`；`G:\SakuSaku_Test_v199` 同样通过（`20270101-020516`）。UI 用 UIAutomation 点按钮实测 `AutoVerifyWindow` 能打开；`AutoVerify.cs` 的 `AutoVerifyClassify`/`AutoVerifyCountCjk`/`AutoVerifyContainsCjk` 加入 `tests/Features.cs` 断言 **91**。
- **已知**：读档二次确认框文字仍乱码（无补丁基线显示正常，装上 Cx patch2 后出现，原因未定位），自动流程能识别状态并点两次 YES 通过；测试副本仍会留 `patch2.xp3.disabled` 等恢复备份；全流程对白/选项/存读档验收未做。8 套回归与 `TestLauncher` 断言 1–91 全过（本轮）；`scripts/package.ps1` PASS。
- **发布（2027-01-01 02:25；重打包后含最新 START.md）**：`dist\VNTranslate.exe` 674,816 B / 02:25:44 / `BF23AC79FD8FA060F17505BFF774FD7BAC78C93FC6B78F4618D444D93EB55836`；`dist\VNTranslate-Setup.exe` 29,117,952 B / 02:25:49 / `AE86B66479F1A2B47B944F48D5A0F9427447F3332152D3AA85C08247E37422F0`；`dist\VNTranslate-Portable.zip` 28,712,142 B / 02:25:56 / `E05EC1191A6AA60F503DCAE99264CC784CE072257A167B7BFD682D39AF1D5A01`。

## `v1.9.10`（已完成 · Saku 中文补丁实机生效：Cx 加密 patch2.xp3 覆盖包）

- **根因与方案**：v1.9.9 的 loose UTF-16LE BOM 场景文件在 `patch.xp3` / `patch2.xp3` 多层覆盖下无法正确读取。v1.9.10 改用该作原版覆盖层相同的方式：172 个 `data\scenario\*.txt` 平铺于 `patch2.xp3` 根目录，并使用 Cx scheme `Koi ga Saku Koro Sakura Doki` 加密。
- **实现**：`src/ArchiveExternal.cs` 新增 `SakuCxScheme`、`GarbroCxRepackPath`、`GarbroCxRepackAvailable`、`RepackXp3Cx`；`dist\runtime\garbro-bridge\` 新增 `garbro_cx_repack.exe` 及源码。`src/Patch.cs` 新增 `IsSakuCxPatch`、`BuildSakuCxPatch`、`InstallSakuCxPatch`、`RestoreSakuCxPatch`：所有 `data\scenario\*.txt` 补丁走 Cx patch2 分支；无原 patch2 时创建并写 `patch2.xp3.vn-created`；有原 patch2 时备份为 `patch2.xp3.vn-original` 再替换；恢复时回滚或移除；其他补丁走原逻辑。
- **实机验证**：在 `G:\SakuSaku_Test_v199`（原版 data/patch、无 patch2）运行 v1.9.10 的 `InstallSakuCxPatch` → 生成 5,974,198 B `patch2.xp3` 并启动游戏 → Load → 存档 1 → 主对话中文正常显示（说话人「悠真」）。`RestoreSakuCxPatch` 后恢复原状、哈希一致。本地截图：`C:\Windows\TEMP\vn1910_install_chinese.png`（未入库）。已知：读档确认框文字仍乱码。
- **回归与打包（2026-12-31 16:55）**：本地隔离副本 `C:\Windows\TEMP\vn1910_iso` 的 8 套回归全部 exit 0，`TestLauncher` 新增断言 **90** 全过；`scripts/package.ps1` 输出 `PASS: install, shortcut, hash, uninstall, portable ZIP`。发布：`dist\VNTranslate.exe` 645,120 B / 16:54:50 / `BB0023E7DC9EC4BDD54FA59C6A800389A4491656BAA2BA3705C03F0BE4964552`；`dist\VNTranslate-Setup.exe` 29,088,256 B / 16:55:00 / `30D1996B58C025148B97D8712749526BFCF8F8D5E2BC9F8BB7035D9096869951`；`dist\VNTranslate-Portable.zip` 28,697,556 B / 16:55:08 / `4216D11C046286984767631277EBA533F172BDFD7E38027DDF9E9D83A877A78A`。已部署安装版（exe 哈希一致，runtime 141 文件，含 `garbro_cx_repack.exe`，启动标题正常）。

## `v1.9.9`（ Saku Saku 剧本文本解析、全量翻译与 UTF-16LE 补丁闭环）

- **Saku Saku 剧情文本提取（`src/Extraction.cs`）**：新增 `LooksLikeSakuText` / `ReadSakuText`。`Scan` 对 `data` 下 `.txt` 做 Saku 语法嗅探（至少 2 个 `【角色】` 标记 + 2 个 `@` 指令）；按块读取：`@` / `*` / `;` 指令行跳过，`【角色】` 作为说话人，正文多行合并为一块，`Location` 为 `相对路径:起始行-结束行`（如 `data\scenario\Scenario_an01.txt:12-13`）；空行/指令/下一角色处结束块。`HasSakuLanguage` 继续排除纯 `[振動]` 等指令块，但放行 `「……？」` / `「…………」` 这类纯标点对白与旁白（896 条）。
- **Saku 文本补丁回写（`src/Patch.cs`）**：`SafePath` 仅额外允许 `data\scenario\*.txt`（仍做段级非法路径与重解析点检查）；`Render` 增加 `sakuText` 分支：按 `Location` 的起止行核对原文后整块替换，保留原换行风格；因 CP932 无法编码简体中文，Saku 文本改以 KiriKiri2 原生可读的 UTF-16LE BOM 写回；修复 Saku 文本分支误入 JSON 反序列化的问题。
- **Saku 全量翻译与工程（本机实际）**：在 `F:\SteamLibrary\steamapps\common\Saku Saku\` 创建 `Saku Saku 中文翻译工程.vnproj`（172 个有效文本文件：155 个 `Scenario_*.txt` + 17 个 `sr_*.txt`；49,721 行，全部 Target 已填；含 896 条纯标点对白）。API 用 DeepSeek `deepseek-flash`（thinking disabled，JSON 批量，前两行上下文、术语、角色名、控制符约束），1,664 次调用，prompt 2,621,851 / completion 815,275 / cached 635,776 tokens；失败 0。工程 SHA256 `658FDA11184E0E42E583E354039FCB8CB75B6BD00D138A303A63D0A6C40491B1`。
- **补丁生成与自验**：`Saku Saku 中文翻译.vnpatch` 172 文件 / 5,076,949 B / SHA256 `9DB2D63A271189DD7260BA536C7E63E113429642AC0BE824CD1251D07F526FA3`。隔离副本安装→BOM 172/186→重扫 49,805 行（工程 49,721 + test_stand.txt 62 + 3 个 .ks 22）errors=0→missing_locations=0 / mismatched_text=0→还原 after_restore_changed=0。8 套回归全部 exit 0（本地隔离副本）：TestApi 2.7s、TestExtraction 0.5s、TestLauncher 17.3s、TestPatchRoundtrip 3.4s、TestOffline 11.9s、TestRetryFlash 0.5s、TestMainline 12.7s、TestOcrSuite 4.5s；`TestLauncher` 断言 **1–89** 全过（第 89 条覆盖 Saku block 解析、纯标点对白、UTF-16LE BOM 写回与恢复；RapidOCR R-EN 99,461 ms / R-JA 100,392 ms）。未做游戏内目视验收（Saku 游戏窗口输入在本环境被阻断）。
- **版本与发布（2026-12-31 06:23）**：`src/Shell.xaml`、`scripts/Setup.cs` 同步 1.9.9；`scripts/package.ps1` 输出 `PASS: install, shortcut, hash, uninstall, portable ZIP`；`dist\VNTranslate.exe` 641,024 B（06:22:50，`D30ABAC03A250B66D57786C4452DC1181BF5747072EE7EDF136FFCDC5F69E5D9`）；`dist\VNTranslate-Setup.exe` 29,079,040 B（06:22:56，`0C4AE4D1234DE1F7ACC0A2ADF8587E2EBC8455B722DF99568A135993458C720E`）；`dist\VNTranslate-Portable.zip` 28,691,178 B（06:23:04，`FD73EA24DC1431F846DBE92C1513ED1EC5B69358D4D0B7EF2EE025A4E45F4843`）。

- **独立只读审查 review-v199**：通过（无阻断项）。审查复核了 Saku 全量 Scan（49,805 行 / errors=0；工程 49,721 与全量 Scan 的 Location/Text/Role 零差异、missing=0）、fixture 89 实跑、SafePath/重解析点与 UTF-16LE BOM 写回/回滚、版本与发布哈希；提出非阻断建议（无 speaker 的旁白 Role 分类、Saku 译文重解析安全校验等）留待后续。

## `v1.9.8`（集成 KiriKiri 工坊 v2.3 全部功能：XP3 加密与重打包、GARbro 方案库 / 通用归档、runtime 随包）

- **XP3 加密集成（`src/ArchiveWorkshop.cs`、`src/ArchiveExternal.cs`）**：
  - 「归档浏览器」右侧新增「XP3 加密方式（预览 / 解包 / 重打包共用）」，可选 `none` / `neko_vol0` / `neko_vol0_steam` / `neko_vol1` / `neko_vol1_steam`；预览、解包选中/全部与多次「批量解包 XP3…」均使用当前选择。`none` 下遇到加密条目时，预览会提示选择方案，解包会跳过并在汇总中列出；批量解包含加密条目的包会整包跳过并提示。加密条目解密按 XP3 索引中的明文 Adler-32 派生密钥。
  - 支持加密重打包：「打包当前文件夹为 XP3…」可选上述 5 种方式，`none` 走内置打包器，其余调用 `runtime\krkrxp3\krkrxp3.exe -m repack -e <方式>`（保留 `flatten` / `save-timestamps` / `omit-path-terminators`）；`krkrxp3` 缺失时明确报错。
- **GARbro 方案库（`src/GarSchemeDialog.cs`、`src/ArchiveExternal.cs`、`src/ArchiveWorkshop.cs`）**：
  - 新增「GARbro 方案库 — 选择 XP3 专用方案」窗口：支持搜索（匹配方案标题/加密类型）、按加密类型或「全部类型 / 全部加密方案 / 仅无加密方案」筛选，查看加密类型、游戏与方案标题。
  - 「自动试探当前列表」对当前可见列表的前 240 个方案调用 `garbro_bridge attempt`，显示试探进度与评分，可随时取消；选定或试探出方案后，可选择仅解包右侧选中项、解包整个归档，或先只选定方案。
- **GARbro 通用归档（`src/ArchiveWorkshop.cs`、`src/ArchiveExternal.cs`）**：XP3 / ZIP 优先使用内置解析（任一内置解析失败且运行时可用时回退 GARbro）；7z / rar 等 GARbro 支持的格式经 `garbro_bridge` 浏览索引、预览与解包（选中或全部，按已存在文件跳过/覆盖策略处理）。打开这些格式需要 `runtime\GARbro` 与 `garbro-bridge`。
- **本地浏览与批量解包（`src/ArchiveWorkshop.cs`）**：左侧列表支持 `Ctrl` / `Shift` 多选；单击可快速识别的归档即在右侧打开；双击目录进入，双击非归档文件用系统默认程序打开；「批量解包 XP3…」可为多选（或文件对话框多选）的每个包按包名建立同名子文件夹，并统一采用当前加密方式。
- **新运行时与新发布包**：新增 `dist\runtime\`（`GARbro`、`garbro-bridge`、`krkrxp3`），安装版与便携包随附 `runtime\`；路径解析支持 `VNTRANSLATE_GARBRO_DIR` / `VNTRANSLATE_GARBRO_BRIDGE` / `VNTRANSLATE_KRKRXP3` 及开发机工具目录回退。版本号更新为 `1.9.8`。
- **合规边界调整（相对 `v1.9.7`）**：按用户要求，本版起集成此前被 `v1.9.7` 列为排除项的 `GARbro`、`garbro_bridge.exe` / `attempt` 试探、`krkrxp3.exe` 与 `neko_vol0` / `neko_vol1` / Steam 加密方案，用于用户有权处理的 XP3 归档；`v1.9.7` 条目中的排除描述保留为当时的历史记录，不再代表 `v1.9.8` 的边界。仍仅处理用户有权修改的资源。
- **审查与测试**：8 套回归全部 exit 0（本地隔离副本 `C:\Windows\TEMP\vn198_iso` 运行）：TestApi 2.9s、TestExtraction 0.5s、TestLauncher 17.2s、TestPatchRoundtrip 3.1s、TestOffline 12.4s、TestRetryFlash 0.6s、TestMainline 13s、TestOcrSuite 4.7s；`TestLauncher` 断言 **1–88** 全过（第 88 条为 ZIP 前缀 / 内置 0 条→回退 GARbro 的 UI 级断言；RapidOCR R-EN 99,362 ms、R-JA 100,343 ms；Warm cache 0.985081 ms）。上述为自动化回归与安装验证，双主线实机全流程验收尚未进行。
- **独立审查整改**：独立只读审查 review-v198 初查「需修改」——B1 方案库空操作（`curGarbroScheme` 贯穿预览/解包）、B2 ZIP 空/失败未回退 GARbro、B3 旧哈希/旧包（重新打包）三项已修复；主要建议（加密重打包预校验、GARbro 路径安全校验、双击表头、CTS Dispose、runtime 清理、`docs/THIRD_PARTY_NOTICES.md` 与 GARbro LICENSE）已整改；**第二轮独立复审通过（无阻断项）**。
- **发布包（2026-12-31 04:38）**：`dist\VNTranslate.exe` 638,464 B（04:37:34，SHA256 `D7684B11B2C413D914C9E9D12576E38D5CDD09C688D9D331929ADCA194942F83`）；`dist\VNTranslate-Setup.exe` 29,076,480 B（04:37:40，`FB553D50FC061A28AB7DD62B62D230C485ACFDA58B5C3B334A250D7F7A575B0D`）；`dist\VNTranslate-Portable.zip` 28,690,035 B（04:38:02，`E9009DA794E5C4D38DAD8DF511C03BFD1CA0AE6DBCE219CE6B22F1782BAFD086`）。`scripts/package.ps1` 输出 `PASS: install, shortcut, hash, uninstall, portable ZIP`（安装测试改从本地 TEMP 副本运行，因 `D:` 被当作网络位置）；安装包 / 便携包已含 `runtime\` 与 GARbro LICENSE，已去除 pdb、pycache。

## `v1.9.7`（去除标题步骤编号、补齐四模块跳转栏、原生集成合规归档浏览器与 BlueKiri 文本工具）

- **标题与导航条统一（`src/Shell.xaml`、`src/App.cs`、`src/Proof.cs`、`src/StageWorkbench.cs`、`src/WorkflowWizard.cs`、`src/Batch.cs`）**：
  - 去除四个功能标题、侧边栏、提示与向导弹窗中的步骤序号（`1.`–`4.` / `第 N 步` / `①`–`④`），保留全部业务流程与跳转功能。
  - 为「工程与翻译」（`ProjectPanel`）与「重打包与验证」（`PackPanel`）补齐完整的 **4 芯片导航栏**（含此前缺失的 `重打包验证`），全部四个面板同步高亮与批翻互斥禁用。
- **原生合规集成 `KiriKiri工坊.exe` 的安全生产力功能（零第三方 DLL / 零 Python/Tk 打包依赖）**：
  - **归档浏览器（`src/ArchiveWorkshop.cs`）**：双栏本地目录 + 右侧只读索引树/列表视图（>2000 条自动切列表）、文件名筛选、展开/折叠全部、文本与图片预览、CSV 清单导出（防公式注入）、XP3 原始索引导出、单包/批量解包（同名子目录安全校验、默认拒绝覆盖、逐段防重解析点逃逸）、可选 KiriKiri 内置无密钥文本格式还原（`FE FE 00/01/02 FF FE`）、目录重打包为标准无保护 XP3（`flatten` / `save-timestamps` / `omit-path-terminators`，先写临时文件再原子发布）；同步扩展 `scripts/xp3.py` 支持 `--save-timestamps` 与 `--include-path-terminators` 及 `PackPanel` 对应开关。
  - **BlueKiri 文本工具（`src/BlueKiriTools.cs`）**：原生 C# 四表单标签页（拆分 `.ks` / 回填 `.ks` / TL 读取 / TL 回填 + 说明），兼容 BlueKiri 0.6 `IsScriptLine` 规则，严格编码检测与换行边界保护，拒绝覆盖输入源文件，拆分双文件临时写入并带失败回滚。
  - **严格排除合规红线组件**：未集成、未打包亦不调用 `GARbro`（951 条商业加密方案/`CxEncryption`）、`garbro_bridge.exe`、`attempt` 密钥试探、`krkrxp3.exe` 及硬编码商业密钥（`neko_vol0`/`neko_vol1`/Steam）。加密 XP3 条目（含 `FILE_IS_ENCRYPTED` 与重复 `info` 歧义块）严格只读提示并拒绝提取。
- **审查与测试**：经龙龙（`gpt-6.3-astra`）只读 diff 审查（确认 `LiveScroll`/`Live.cs`/`Overlay.cs` 零改动、`ProofFilter=10`、`JournalFile`/`Build` 单声明及 5 参 `ExportUpdatedPatch` 保留），修完 **10 项阻断与多项次要意见**；`tests/Features.cs` 扩充断言 **87**；[Setup.cs](scripts/Setup.cs) 与界面版本同步为 `1.9.7`。

## `v1.9.6`（四阶段工作流重构：解包搜索 / 工程翻译 / 人工校对 / 重打包验证，保留实时翻译不动）

- **重构为清晰四阶段（`src/Shell.xaml`、`src/App.cs`、`src/StageWorkbench.cs`、`src/WorkflowWizard.cs`）**：
  - 侧边栏更新为：`游戏库 (0)` / **`1. 内容解包与文本搜索 (1)`** / **`2. 工程制作与自动翻译 (2)`** / **`3. 人工校对工作台 (3)`** / **`4. 重打包与还原验证 (4)`** / **`实时翻译 (5)`（原样保留不动，仅更新页码索引）** / `翻译设置 (6)`。
  - **1. 解包与搜索**：集中 `智能发现文本`、导入明文、旧编码回退与无保护 XP3 提取、Ren'Py 接口开关，以及新增只读跨文件流式 **文本搜索**（`当前列表` / `指定明文目录`，防重解析点与并发覆盖）。
  - **2. 工程与翻译**：集中 `导入补丁工作台`、`打开/保存工程`、`工程术语`、`导出 JSON`、自动批量翻译与重试（含实时刷新的 `ProjectRowsGrid`）及 `单句即时翻译` 折叠卡。
  - **3. 人工校对**：腾出更大垂直空间专供 10 项 `ProofFilter`、双候选并排对比、锁定、质量/姓名/字体检查。
  - **4. 重打包与验证**：新增只读 **全量预检**（区分实时记录/XP3 工作台/严格 `.vnpatch`）与 **检查目录备份状态**，集中扁平 `patchN.xp3` 回读校验导出、`.vnpatch` 安装备份与原版还原、Ren'Py/字幕出口及追加式 **`PackLog`** 操作日志。
- **审查与测试**：经龙龙（`gpt-6.3-astra`）只读审查确认 `LiveScroll` 与实时翻译逻辑零改动，并修复 3 项阻断与 7 项次要意见；`tests/Features.cs` 新增断言 **86**（`tests/RealGame.cs` 同步至 `Page(2)`）；[Setup.cs](scripts/Setup.cs) 与界面版本同步为 `1.9.6`。

## `v1.9.5`（整合「文本翻译」与「校对工作台」为「翻译与校对」并移除使用样例）

- **合并「文本翻译」与「校对工作台」（`src/Shell.xaml`、`src/App.cs`、`src/ExtractPage.cs`、`src/Proof.cs`、`src/Batch.cs`、`src/Translation.cs`）**：
  - 侧边栏由 6 项精简为 **5 项**（`游戏库` / `文本提取` / **`翻译与校对`** / `实时翻译` / `翻译设置`），同步重排 `Page(n)` 索引（`Library=0, Review=1, Settings=2, ExtractPage=3, LivePage=4`），包括 `Library.cs`、`Live.cs`、`Overlay.cs`、`WorkflowWizard.cs`、`tests/Features.cs` 与 `tests/RealGame.cs`。
  - 在 `ProofPanel` 内嵌折叠式 **`单句即时翻译`**（`QuickTranslateExpander`，保留 `Translator`/`Input`/`Output`/`Go`/`Manual` 控件名并新增 `填入当前行原文` `SendFocusToQuick` 含防覆盖确认）：无工程时自动展开直接使用，已保存工程自动折叠保持表格空间；`Btn("Use")` 改名「送至翻译与校对」，跳转未保存提取工程时不开放可编辑 `ProofGrid` 以防丢稿。
- **移除「雨后的车站」使用样例**：删除 `Editor`（`Lines`/`Count`/`Original`/`Draft`/`Next`/`Lock`）与游戏库 `体验校对示例`（`Demo`）；`Profile.Draft` / `Profile.Locked` 保留字段名以兼容旧 `profile.xml`，但新配置默认置空数组不再带样例文本。
- **加固与审查**：补齐 `Replace`/`Check`/`Share`/`Exchange` 空工程守卫与单句/批翻互斥；经龙龙（`gpt-6.3-astra`）只读审查并修复 **3 项阻断**与 **4 项次要意见**；`tests/Features.cs` 更新旧检查并新增断言 **85**；[Setup.cs](scripts/Setup.cs) 与界面版本同步为 `1.9.5`。

## `v1.9.4`（智能剧本发现与要素识别预览：自动筛查/评分/调用链/对白·旁白·心声·选项）

- **新增智能剧本发现与预览窗口（`src/ScriptDiscovery.cs`、`src/ExtractPage.cs`、`src/Shell.xaml`、`src/WorkflowWizard.cs`）**：
  - 在「文本提取」页新增 **`智能发现文本`** 入口（仅面向已解包/无保护的明文目录）：自动跳过媒体、`.tjs` 与 `tl/cache/saves` 目录，严格识别编码并计算无分配正文密度，单遍提取 `.ks` `storage=` 与 `.rpy` `label`/`jump`/`call` 引用链，自动标注入口/已引用/未见引用/疑似非目标（`*_en`/`*_en_XX`/`test`/`debug`/`backup`）与配置 JSON。
  - 提供交互式预览弹窗：按推荐度排序、支持筛选与 `全选推荐/全选可读/全不选`、实时汇总 **对白/旁白/心声/选项** 与前 3 位说话人，点击任意文件即预览前 12 条 `[要素/角色] 样句`，确认勾选后安全导入（校验重解析点、目录越界、空结果不覆盖旧工程、与普通 `Extract` 互斥）。
- **增强无保护剧本要素识别（`src/Extraction.cs`，保持 `Text` 与 `Location` 零改动）**：
  - KAG `.ks` 新增识别 `【说话人】`、`说话人「/『」`、`「/『/“` 无名对白、`（心声）`、`【角色】（心声）` 及同行嵌套 `[link][font]...` 选项（`inChoice` 状态跟踪）；Ren'Py 无说话人行支持识别 `（...）` 心声（过滤单字注记如 `(笑)` 与分离括号组）。
- **协同审查与测试**：经龙龙（`gpt-6.3-astra`）只读代码审查并修复 **4 项阻断**与 **8 项次要意见**；`tests/Features.cs` 新增断言 **84**（同时覆盖路径越界拦截、恶意 `storage=` 字符、注释引用不误标、嵌套选项与 `scenario_en_US`/`backup_2026` 排除规则）。[Setup.cs](scripts/Setup.cs) 与界面版本同步为 `1.9.4`。

## `v1.9.3`（无保护补丁闭环优化：范围试翻/失败重试、内嵌并排双候选、`FastMt` 持久化与 KAG 加固）

- **范围试翻、预估与失败行重试（`src/Batch.cs`、`src/PatchWorkbench.cs`、`src/Proof.cs`、`src/Shell.xaml`、`src/App.cs`）**：
  - 在「校对工作台」`成片直翻` 工具条新增 **`ProofScope`**（按递归目录或精确脚本文件筛选试翻，含待译数与预估字符数）、**`重试失败`**（`ProofRetryFailed`）与 **`查看失败`**（`ProofFailedList`）。
  - `RunBatchEx` / `RunOfflineBatch` 改为单行容错并记录失败原因（校验控制符与空译文；遇到 `HTTP 401/402/403`、密钥/缺包/请求上限立即中止，瞬态错误连续 5 条自动暂停防浪费）。仅重试失败行时绕过损坏缓存，且当无合规未锁定空失败行时直接返回 `0`，**绝不静默扩大为全量翻译**。
- **内嵌并排双候选对比面板（`src/ReviewPatch.cs`、`src/Shell.xaml`、`src/Transcript.cs`、`src/ExtractPage.cs`）**：
  - 在 `ProofSource` 与 `ProofText` 之间新增可折叠 **`DualCandExpander`**（左离线 Argos / 右在线或已有候选），支持一键 `采纳离线` / `采纳在线`（经 `TryAdoptCandidate` 校验锁定状态、控制符与当前编辑文本，保留撤销历史，**绝不自动覆盖或自动锁定**）。
  - `LoadAlignedCandidates` 与 `CompareLine` 统一写入面板并按 `AlignmentKey` + 工程引用/路径 + `candGenSeq` 严格隔离；切工程（含 `OpenRecordedLines` / `LoadJournal`）同步清理失败表与候选状态；移除无条件 `en-zh` 错方向离线回退，改用归一化 `TranslationProfile` 校验协议/地址/模型/方向变化。
- **`FastMt` SQLite 持久化缓存（`src/FastMt.cs`、`src/Translation.cs`）**：
  - 新增 `Memory.AccessRaw` 与 `FastMt.TranslateWithCache`，将 `Google gtx` / `MyMemory` 快译结果持久化至 `translations.db`（`mt://fast-google` / `mt://fast-mymemory`），校验 MyMemory `responseStatus==200` 与警告词防缓存污染，区分 `auto` 与显式源语言缓存键，并在缓存命中与写入前严格检查取消令牌。
- **KAG 剧本解析加固与合规保护提示（`src/Extraction.cs`、`src/WorkflowWizard.cs`）**：
  - KAG `[iscript]/[html]/[macro]` 改为大小写无关嵌套深度计数并兼容同行开闭；空 `#` 复位说话人为「旁白」；过滤独立 `http(s)://` URL。
  - 在向导与解包提示中明确 `.sig` 签名保护状态，声明仅支持标准无保护封包或已授权明文脚本，不会破解或绕过保护。
- **协同审查与测试**：经龙龙（`gpt-6.3-astra`）只读代码审查并修复 **5 项阻断**与 **7 项次要意见**；`tests/Features.cs` 新增断言 **83**（保持 `ProofFilter` 10 项、`JournalFile` 与 `Build` 单签名不变）。

## `v1.9.2`（校对工作台整合「成片直翻」与 XP3 脚本包精确过滤）

- **「成片直翻」整合进校对工作台（`src/Shell.xaml`、`src/SettingsUi.cs`、`src/Batch.cs`、`src/Proof.cs`、`src/App.cs`、`src/WorkflowWizard.cs`）**：
  - 在「校对工作台」顶部 4 步引导条下方新增紧凑 **`成片直翻`** 工具条：`ProofEngineQuick`（10 种引擎：DeepSeek / OpenAI / Claude / Gemini / Google / MyMemory / DeepL / LibreTranslate / Python 扩展 / 离线 Argos）+ `ProofDirQuick`（7 种常用语言方向，与设置页及实时翻译双向同步）+ **`批量翻译初稿`**（`ProofBatch`）+ 实时待译/进度提示 **`ProofBatchStatus`**。
  - 抽取共享 `StartBatchTranslate()`（支持随时暂停与断点续跑，开始前先 `Flush()` 保护当前编辑框，期间禁用切换引擎/方向/页签/导出，完成后刷新 `ProofGrid` 与引导条状态而**不重置滚动位置**）。
  - 向导第 2 步选择「用当前引擎批量生成初稿」后直接留在「校对工作台」启动翻译，不再跳回「文本提取」页。
- **修复 `v1.9.1` XP3 媒体包过滤不全（`src/WorkflowWizard.cs`）**：
  - 收紧 `MediaXp3Rx` 排除 `bgimage*` / `bgm*` / `evimage*` / `fgimage*` / `image*` / `se\d*` / `sound*` / `voice*` / `video*` / `movie*` / `sysui*` / `rule*` / `title*` / `others*` / `patch\d*`，实测Steam《三色绘恋》目录精确只返回 **`data.xp3, append_animate.xp3`**。
- **路线图更新与审查**：在 `docs/ROADMAP-2.md` 按用户规划重排 `v1.9.2 → v1.9.3 → v1.9.4 → v2.0.0` 四阶段闭环工作流；经龙龙（`gpt-6.3-astra`）只读审查修复 2 项阻断（批翻期间禁用校对编辑与筛选控件防并发覆盖、`finally` 中 `try { Checkpoint(); }` 防异常跳过解锁）并收窄 `MediaXp3Rx` 规则；`tests/Features.cs` 新增断言 **82**。

## `v1.9.1`（一站式 4 步补丁向导、自动检测旧工程/游戏类型、基础初稿衔接与全按钮指引）

- **一站式补丁向导（`src/WorkflowWizard.cs`、`src/Shell.xaml`、`src/App.cs`、`src/ExtractPage.cs`、`src/Proof.cs`、`src/Batch.cs`、`src/Transcript.cs`）**：
  - 在「游戏库」主操作栏新增 **`补丁向导`** 主入口，并在「文本提取」与「校对工作台」顶部统一嵌入 **4 步引导条**（`① 识别/开工程 → ② 生成初稿 → ③ 人工精修 → ④ 导出/应用`），根据当前工程状态实时高亮步骤并显示动态下一步提示。
  - **自动判定游戏类型与旧工程**：只读扫描 `%LOCALAPPDATA%\VNTranslate\patch-work-*\project.vnproj`、`dialogues\<hash>*.vnproj`（含非默认方向）与游戏根目录顶层 `*.vnproj`（拒绝重解析点与超 32 MB 文件）；自动筛选源脚本 XP3（跳过 `patch*`、`bgm`/`bgimage`/`evimage`/`voice`/`video*` 等媒体包，把 `data.xp3` 排在首位并检测同名 `.sig` 保护标记）。有旧工程时询问「**① 读取选中旧工程继续** / **② 解包或扫描生成新工程** / 手动浏览」，无脚本/加密包时引导转入「实时翻译」。
  - **基础翻译稿衔接**：当工程仍有未译空行时，弹窗引导「**用当前引擎批量生成初稿** / **导入已有 `.vnpatch` 严格回填** / **用本机实时翻译记录精确填充空行**（`BackfillFromJournal`：只填未锁定空行，跳过冲突重复源，校验控制符一致）/ **跳过直接人工校对**」。
  - **智能导出与全按钮提示**：点步骤 `④ 导出/应用` 会按工程类型自动走正确出口（XP3 工作台→扁平 `patchN.xp3` 隔离导出；实时记录→应用锁定字幕；明文散装→生成 `.vnpatch`）；折叠低频「高级 · 手动补丁制作与恢复」区域，并为「文本提取」与「校对工作台」核心按钮补齐简洁中文 `ToolTip` 指引。
- **验证与审查**：`tests/Features.cs` 新增断言 **81**（覆盖 XP3 过滤、`.sig` 保护探测、旧工程自动发现、`BackfillFromJournal` 防覆盖/防冲突/控符校验、4 步引导文案与控件 `ToolTip` 完备性）；经龙龙（`gpt-6.3-astra`）只读代码 diff 审查（3 项阻断：当前方向/工程归属隔离并先合并再检冲突、`RunDraftStepDialog` 互斥与 `Flush`、`RunNewProjectFromWizard` 退出 `finally` 后再弹初稿框；外加目录访问异常捕获、防时间戳碰撞、禁用非 XP3 回填与统一 `patchN` 文案），全部修完并复验通过。

## `v1.9.0`（一体化补丁人工精修工作台 + 非默认语言方向独立记录）

- **一体化补丁人工精修工作台（`src/PatchWorkbench.cs`、`src/Proof.cs`、`src/Batch.cs`、`src/Patch.cs`、`src/Shell.xaml`）**：
  - 新增「**导入补丁工作台**」：在 GUI 内多选源 `.xp3`（如 `data.xp3` + `append_animate.xp3`）并可选载入已有 `.vnpatch`，复用 `XpLegacy` 编码回退，在隔离新目录提取合并、显式拒绝同名冲突并保留 `scenario-encodings.json`；回填严格要求位置、文件 SHA256 与唯一键三匹配。
  - 新增旁路 `<project>.workbench.json`（按不可信输入处理：`Version==1`、大小限制、规范路径限制在工程目录或本机数据目录内、逐级拒绝重解析点），下次「打开工程」自动恢复关联工作副本。
  - 新增 `ProofFilter` **10 项筛选**（`全部` / `未锁定` / `已锁定` / `缺译文` / `同文未改` / `含简中独有字` / `纯汉字` / `疑问/标点差异` / `控制符/质量异常` / `有修改历史`）与显示计数 `ProofCount`。`含简中独有字` 采用 249 个经 `iso2022_jp` 校验的非 JIS 常用简中独有字，避免误伤日文汉字与角色名（如 `芷`/`縐`）。
  - 新增「**导出更新补丁**」：切换/导出前强制 `Flush()` + `Checkpoint()`，始终基于完整工程调用 `BuildEx(workDir, project, true)`（跳过未译空行，严格校验全部非空译文控制符与编码往返），复制至临时隔离目录 `Install` → `xp3.py pack --flat` → **回读解包逐文件 SHA256 对账**，全部通过后才创建新产物（`patch.vnpatch` + `patchN.xp3` + 无原文白名单 `report.json`）。
  - 保留原有 `Build(root, project)` 与 `JournalFile(path)` 单签名，确保既有反射测试 100% 兼容。
- **非默认语言方向独立记录（`src/Transcript.cs`、`src/Live.cs`）**：
  - 新增 `JournalFileFor(path, srcLang, dstLang)`：默认方向保持 `dialogues/<hash>.vnproj`，非默认方向使用白名单 `pairKey` 隔离为 `dialogues/<hash>.<pairKey>.vnproj`（如 `.zh-ja.vnproj` / `.zh-en.vnproj`）。
  - 解除 `StoreLine`/`LoadJournal`/`PrepareLive` 对非默认方向的硬跳过限制，新增 `sessionDirTag` 防串写校验；`HotSwitchLiveProfile` 切换方向时先落盘再清空内存并重载对应记录。
- **真实《三色绘恋》端到端验证**：
  - 读取 Steam 原版 `data.xp3` + `append_animate.xp3`（只读，`cp932`）与 `mainline.vnpatch`（只读）导入隔离目录：`203` 份脚本（`utf-16-le-bom:201, cp932:2`）、`95,455` 条（过滤 `2,656`），回填 **`46,392 / 46,392`（`hashMismatch=0 / missingLoc=0 / srcMismatch=0 / ambiguous=0`）**；筛选检出 `缺译文: 49,063`、`纯汉字: 1,187`、`疑问/标点差异: 5,127`；重打包扁平 `patch5.xp3` **`81/81` 回读校验通过**，产物 SHA256 **`F43CD65DCE6D94DD64375A3EC00E902ED570A023C34E9C404BB44F9D39DD2D16`** 与 `v1.8.8` 实机已验证包字节级完全一致。
- **协作者审查**：已由龙龙（`gpt-6.3-astra`）完成设计审查（5 项）与代码 diff 审查（3 项阻断：跨文件回填绑定校验、三产物发布失败回滚、`workbench.json` `ProjectId` 与工作副本目录标记校验，外加导出前深拷贝与严格 `DirectionTag`）；全部修复并写入断言 **80** 复验通过。

## `v1.8.11`（修复 `sakusaku.exe` KiriKiri2 双写字母/省略号丢失：广义 2×/3×/4× 回显折叠与无损 `KiriKiri1` 线程优选）

- **实机抓包根因定位（`sakusaku.exe` `TVP(KIRIKIRI) 2.31` 对比 6 条实时 Textractor 线程）**：
  - `GetTextExtentPoint32W`（`5251CA`）与 **`KiriKiri2`（`52C313`）两条线程本身都会吞掉连续双写字母与省略号**（`nagging`→`naging`、`slipped`→`sliped`、`looks`→`loks`、`really`→`realy`、`telling`→`teling`、`...`→`.`），且 `KiriKiri2` 还会截断说话人（`Yuri「`→`i「`、`Yuma「`→`a「`）。
  - 同进程内的 **`KiriKiri1`（`52A905` 逐字 2× / `52A8C6` 逐字 3×）100% 无损保留全部双写字母与省略号**（如 `llooookkss`、`rreeaallllyy`、`nnaaggggiinngg`、`sslliippppeedd`、`......`、`.........`），且 `52AEB8`（整词 2×）/ `52AE4A`（整词 3×）无损输出说话人（`Yuma`/`Mio`/`Yuri`）。
  - 旧 `CollapseCharEcho` 仅支持逐字 2×，导致 `KiriKiri1` 显示为重影；且 `ScoreThread` 未区分 `KiriKiri1` 与 `KiriKiri2`，同时先到达的 `GetTextExtentPoint32W`（80 分）抢先锁定了 `profile.xml`。
- **修复内容（`src/HookEngine.cs`、`tests/Features.cs`）**：
  - 泛化 `CollapseCharEcho` 支持 2×/3×/4× 逐字回显折叠（含单/多空格兼容与 `「「??」」` 短句）并新增 `CollapseWholeEcho` 处理整词 2×/3×/4× 说话人回显（保护 `Haha` 等自然叠词）。
  - `ScoreThread` 调整优先级：`KiriKiri1`（`+50`）> `TextOut/ExtTextOut/DrawText/KAG/KiriKiriZ`（`+35`）> `KiriKiri2`（`+15`）> `GetTextExtentPoint`（`+10`）；`OnHookText` 对低分有损线程延迟 `1.5s` 自动兜底并支持自动升级至 `KiriKiri1`，`pendingHookSpeaker` 切回 UI 线程顺序投递；线程选择器按评分降序排列。
  - 同步将本机 `profile.xml` 的 `Saku` 记忆线程从有损 `GetTextExtentPoint32W|5251CA` 切换至无损 `KiriKiri1` 正文（`52A905`）+ 姓名（`52AEB8`）（保留备份 `.before-v1811`）。
  - `tests/Features.cs` 新增断言 **79** 覆盖 2×/3×/4× 逐字/整词回显折叠、自然词保护、`KiriKiri1` 解析与线程评分优先级。

## `v1.8.10`（实机诊断修复：双行角括号对齐、防 Argos 缓存污染、角色标签提示冲突与 `GetTextExtentPoint32W` 丢双写字母警示）

- **现场实测诊断出的 4 处真实根因（对照 `live_overlay.png`、`translations.db` 与 `Saku.vnproj`）**：
  1. **`good eye`→`god eye`、`childhood`→`childhod`、`all`→`al`、`Really?`→`Realy?`**：`sakusaku.exe` 当前绑定的 `GetTextExtentPoint32W`（`HQ8@0`，字宽测量函数）在 `#141–#207` 连续丢弃双写字母（`60+` 行零双写），且 `#162` 实测变成 `giving it her al.`（对比 `OCR/000208–210` 均正常保留双写字母）。
  2. **`love`→`爱情`、`god eye`→`神眼`、`childhod`→`小孩子的朋友`、`airhead`→`空头`**：`#156`/`#161`/`#162`/`#164` 等 `23` 条记录缓存于 `offline://argos`（`Protocol=3`），`LoadJournal` 原先不区分引擎将未锁定旧译文全量预载进 `liveMemory`，切回 DeepSeek Flash（`Protocol=10`）后仍永久命中旧 Argos 译文。
  3. **双语开头未对齐与字幕截切**：实测 `live_overlay.png` 窗口高度仅 `799×89 px`，白字下半截被裁切；且蓝字（`~12px`）与白字（`~20px`）均以全角 `「` 开头，`YaHei` 的全角左空白随字号放大导致视觉起点错开。
  4. **角色标签提示冲突**：`BuildSystemPrompt` 强加的 `"Return only the translation."` 与无引号 `askRoleTag` 的 `[旁白]/[心声]/[对白]` 前缀要求冲突，且 `LiveRequestProfile` 写死了简体中文。
- **修复内容**：
  - `src/Transcript.cs` + `src/Translation.cs`：新增 `Memory.IsMtCached`，在 LLM 模式下 `LoadJournal` 跳过未锁定的 `offline://` / `mt://` 历史译文预载（保留锁定行与人工修改行）；`BuildSystemPrompt` 在存在 `[旁白]/[心声]/[对白]` 时不再强加 `"Return only the translation."`。
  - `src/Overlay.cs`：双行均以全角引号 `「『（“` 开头时按字号差补偿 `sourceCaption` 左缩进（`(fs-sFs)*0.45`）并顶部对齐 `caption`；同步将本机 `profile.xml` 过扁的 `OverlayHeight` 从 `89.3` 恢复至 `145`（备份 `.before-v1810`）。
  - `src/Live.cs`：`LiveRequestProfile` 使用 `Lang.DstName(liveProfile.TargetLang)`。
  - `src/HookEngine.cs`：`ScoreThread` 优先 `TextOut|ExtTextOut|DrawText|KiriKiri|KAG`（`+35`），降权 `GetTextExtentPoint`（`+15`），并在绑定该线程时于状态栏提示改选完整文本线程或 `RapidOCR`。
  - `tests/Features.cs`：新增断言 **78** 覆盖角色标签提示词不冲突、线程评分优先级与 `IsMtCached` 防污染。

## `v1.8.9`（采集验证收口、HOOK 逐字重影修复与 `retry-flash.ps1` 离线审计加固）

- **HOOK 逐字双倍回显修复（`src/HookEngine.cs`、`tests/Features.cs`）**：
  - 复跑《Saku Saku》最新 `216` 条记录（`HOOK=51` / `OCR=165`）捕获到 `HOOK/000214–000216` 三行失败（`TestSakuPair.ps1` 报 `213/216`）：根因为 Textractor 钩子对非空格字符逐字双倍回显（`「「HH..」」`，词间单空格），导致 Argos 输出异常。
  - 新增 `HookEngine.CollapseCharEcho` 并在 `ParseLine` 源头清洗（严格要求成对且 `pairs>=4`、`uniqueChars>=3`，绝不误伤正常英文单词或连续省略号），新增断言 **77** 覆盖单/双空格及误伤保护；已备份原记录（`.before-v189-echo-fix`）并修复 `214–216` 原文。
- **`retry-flash.ps1` 离线对齐审计与加固（`scripts/retry-flash.ps1`、`tests/TestRetryFlash.ps1`）**：
  - 抽取 `Test-RetryCheckpoint` 与 `Resolve-RetryBatch` 并新增 `-LoadHelpersOnly` 离线单测模式；加固断点恢复空译文/缺字段/超长校验。
  - 离线复核 `sanse-ja-187` 全部 `456` 条 `online-results.json`（`31` 批 × `15`）：`SOURCE_MISMATCH=0`、`EMPTY_TARGET=0`、`EXTREME_LEN_RATIO=0`、`OPEN_QUOTE_MISMATCH=0`、`LENTICULAR_MISMATCH=0`、`ASCII_BRACKET_IN_TGT=0`、`POSSIBLE_NEIGHBOR_SHIFT=0`、`HAS_KANA=439/456`、长度比 `0.89 / 1.10 / 2.00`，仅 `1` 处 `QMARK_MISMATCH`（`idx=97`）。
- **《三色绘恋》补丁全量术语与漏译复核**：`SPEAKER_AUDIT` **`149/149` 说话人无多译**、`04e_select.ks` `3` 项选项已改译；`694` 行纯汉字中 `683` 行合法日文汉字/短语、仅 `5` 行含简中独有字待 `v1.9.0` 工作台人工精修。
- **诚实待办（进入 `v1.9.0` 前提醒）**：`sakusaku.exe` 本次未运行，待用户启动游戏推进 5 句即可执行 `tests/TestRealHook.ps1` 完成实时连续 `HOOK` 现场采集留证；`v1.9.0` 将按需求建设「加载已有工程 / `.vnpatch` → 筛查与人工精修 → 直接更新导出扁平 `patch5.xp3`」一体化人工校对工作台。

## `v1.8.8`（修复 Kirikiri `patchN.xp3` 扁平封包缺陷并打通《三色绘恋》实机加载）

- **根因定位（`v1.8.5`–`v1.8.7` 补丁未在游戏内生效的真凶）**：
  - 审查 `data.xp3` 内 `main/Storages.tjs`（L49–62）与 `system/Initialize.tjs`（L203–215）：游戏显式登记 `scenario/prologue`、`scenario/chapter1`–`chapter5m`、`append_animate/scenario` 等子路径，全部 `104/104` 条脚本引用均为裸文件名（如 `00a.ks`、`side_chapter_winter.ks`）；而 `patchN.xp3` 按 Kirikiri 约定仅挂载包根目录（`patch5.xp3>`），**严禁嵌套子文件夹**。
  - 原 `patch5.xp3`（SHA256 `35921102…`）内为 `scenario/prologue/00a.ks` 等嵌套路径，导致游戏静音回落原版中文脚本，未加载任何译文。
- **结构完整性审计（`v1.8.7` `patch5.xp3` 与 `mainline.vnpatch`）**：
  - `81/81` 份 KS 文件 Adler32/段长/UTF-16LE BOM/字节往返 100% 通过；`CHANGED_LINES=40,490`（含假名 `38,132` / 纯汉字 `694` / 空说话人 `0`）；零行号/换行偏移、零 `[iscript]`/`[macro]`/`[html]` 误改、零 `;*@/#` 命令误改、零 KAG 标签不匹配、零方括号失衡、零 PUA/U+FFFD/`\0`、零 `【】` 失配。
  - `81` 份脚本扁平化后 basename `100%` 唯一（`UNIQUE_BASENAMES=81`，与原库及非 KS 资源零冲突）。
- **代码修复**：
  - `scripts/xp3.py`：新增 `pack(..., flat=False)` 与 `--flat` 参数（按完整原路径查编码保留 `utf-16-le-bom`/`cp932`/`gbk`，写扁平文件名并在重名时严格抛错）。
  - `scripts/build-offline-patch.ps1`：新增 `-FlatXp3` 开关并写入报告 `flatXp3`。
  - `src/Shell.xaml` / `src/Patch.cs`：新增「扁平覆盖包」复选框（`XpFlat`，默认勾选），导出 XP3 时透传 `--flat`。
  - `tests/TestPatchRoundtrip.ps1` 与 `tests/Features.cs`：新增 `--flat` 扁平路径、编码保留与同名冲突拒绝测试及 `XpFlat` UI 断言。
- **实机验证与产物**：
  - 将 `v1.8.7` 的 81 份脚本无损字节级重打包为 **`patch5-flat.xp3`**（`7,241,778` 字节，SHA256 `F43CD65DCE6D94DD64375A3EC00E902ED570A023C34E9C404BB44F9D39DD2D16`，81/81 内容 SHA256 与原包完全一致），旧嵌套包留存为 `patch5-nested-bak.xp3`。
  - 写入 `F:\VNTranslate_Sanse_Ja_187\TestGame\patch5.xp3` 后实机启动 `TricolourLovestory_chs.exe` 并推进至序章 `00a.ks`：**成功直接渲染日文正文 `に変わります。`**（无乱码、无缺字方块、原生光标正常）。
  - 回归测试：`scripts/package.ps1`（`Setup` `A07526DE…` / `exe` `7D68B295…` / `Portable` `1258AFD6…`）、`TestPatchRoundtrip.ps1 -Offline`、`TestExtraction.ps1`、`TestApi.ps1`、`TestLauncher.ps1`（`Warm cache ms: 0.855124`）全部 `PASS`。
  - 边界提醒：完整章节、选项、新槽存读档与《Saku Saku》连续 HOOK 仍待用户实机走查。

## v1.8.7 · 日文补译与校对

新增姓名核对、字体预检、离线重试、显式授权的在线补译和回读报告。支持按工程术语统一未锁定的姓名标签。实机显示待验收。

## v1.8.6 · 分章并行构建与回滚验收

主线八个范围共 46,403 条，实际改译 45,364 条（97.76%），1,039 条原文回退或未变。未纳入 *_en/。81 个 KS 的改译位置逐条回读一致。隔离工作区 204 个文件、独立游戏副本 371 个文件分别通过卸载前后 SHA256 清单对照。未进行游戏内字体、对话、选项和存读档验收。

- 并行进程使用校验过的同版本工作脚本，避免相互截断。续跑重新处理未锁定的原文回退行。
- 加入分片检查、实际回填与解包回读、逐文件回滚及无原文报告。参见 [构建说明](docs/MAINLINE.md)。

## `v1.8.5`（ `【角色名】` 说话人防误转、`VALIDATION` 清零与《三色绘恋》序章 97.87% 日文补丁实测）

- **真实脚本缺陷修复（`src/mt_worker.py`、`src/Offline.cs`，由龙龙 Codex 实现）**：
  - 首轮实测《三色绘恋》`scenario/prologue/`（`1,268` 条，`zh→ja`）发现 `98` 条跳过项中有 **`90` 条（91.8%）**是行首 `【角色名】对白` 被 Argos `zh→en` 误转为 ASCII `[Name]` 触发 KAG 控制符校验。
  - `OUTER_PAIRS` 新增 `('【','】')` 与 `('“','”')`；新增 `split_speaker_prefix` 在单句和批量两条链路中拆离行首 `【角色名】` 独立翻译并保真包裹；无源方括号时守卫式将误生 `[` / `]` 归位为 `「` / `」`；支持 `VN_MT_THREADS`（1–16，默认 4）调控线程数。
- **补丁构建性能与统计（`scripts/build-offline-patch.ps1`）**：新增 `-CheckpointEvery`（默认 4，循环收尾强制落盘），报告新增 `sanitized` 与 `coveragePct`（零原文）。
- **本轮验证通过（`v1.8.5`，隔离构建目录）**：
  - `scripts/package.ps1`：`PASS`（`Setup` `15645936…` / `exe` `DA775DF3…` / `Portable` `EC26A4A6…`）
  - `tests/TestOffline.ps1`（新增 `【小春】「早上好！」` 单句/批量 `zh-ja` 与 `zh-en` 验证）、`TestApi.ps1`、`TestPatchRoundtrip.ps1 -Offline`、`TestLauncher.ps1`（`Warm cache ms: 0.875186`）：全部 `PASS`
  - **《三色绘恋》`scenario/prologue/` 日文补丁（`zh→ja`）复测对比**：
    - `v1.8.4`：`1,170 / 1,268`（`92.27%`），`errors={"INVALID_OUTPUT":26,"VALIDATION":72}`，`165.94 s`
    - **`v1.8.5`**：**`1,241 / 1,268`（`97.87%`）**，**`errors={"INVALID_OUTPUT":27}`（`VALIDATION` 从 `72` 降至 `0`）**，`sanitized=0`，`180.38 s`
    - 产物：`tricolour-prologue-ja.vnpatch`（SHA256 `B13D97B9…`）、`patch5.xp3`（SHA256 `7BE890EB…`，`8/8` 份 `utf-16-le-bom`）。已写入隔离硬链接测试副本 `F:\VNTranslate_Sanse_Ja_Test\patch5.xp3`（未修改原 Steam 目录，成功拉起 `TricolourLovestory_chs.exe`）。

## `v1.8.4`（离线 `ctranslate2` 批处理加速与无头补丁构建管线）

- **离线批处理推理（`src/mt_worker.py`、`src/Offline.cs`、`src/Batch.cs`，由龙龙 Codex 实现）**：
  - `mt_worker.py` 保留单句协议兼容，新增 `["batch", route, texts]` 批量协议：按步执行真正的 `ctranslate2` `translate_batch(beam_size=2, max_batch_size=64, max_decoding_length=512)`，批内去重、保留外层角括号与多句切分，单句超长/异常隔离返回 `{"error": ...}`，绝不拖垮整批。
  - `Offline.cs` 新增 `OfflineBatchItem` 与 `RunBatchRoute`（128 条分块、180s 单块超时、复用 `gate`/`stateLock`/`ReleaseIdle` 安全回收）。
  - `Batch.cs` 在离线模式下自动按目标路由分组走批处理、先查 SQLite 缓存、每批断点保存，并在 `ProgressInfo` 汇总跳过数。
- **无头离线补丁构建脚本（`scripts/build-offline-patch.ps1`）**：
  - 支持多 XP3 隔离解压合并与 `scenario-encodings.json` 汇总、`-IncludePrefix`/`-ExcludeContains` 精准选章、全量去重批翻、断点续跑、严格控制符/KAG 字符校验、`Build`/`Install` 导出 `.vnpatch` + 覆盖 `.xp3` 与无原文 JSON 统计报告。
- **仓库卫生**：移除误提交的 `scripts/__pycache__/xp3.cpython-312.pyc` 并在 `.gitignore` 补充 `__pycache__/` 与 `*.pyc`。
- **本轮验证通过（`v1.8.4`，隔离构建目录）**：
  - `scripts/package.ps1`：`PASS`（`Setup` `B60F125B…` / `exe` `C3CD25BC…` / `Portable` `5689E7E3…`）
  - `tests/TestOffline.ps1`（含 `zh-ja` / `zh-en` 批处理角括号、去重、超长隔离、129 条跨分块及零残留回收）：`PASS`
  - `tests/TestApi.ps1`、`tests/TestPatchRoundtrip.ps1 -Offline`、`tests/TestLauncher.ps1`（断言 **1–76**，`Warm cache ms: 0.735938`）：全部 `PASS`
  - Codex 合成双 XP3 合并/去重/编码保留/续跑哈希一致性/回滚验证：`PASS`；Secret 扫描 `0` 命中。

## `v1.8.3`（明文 XP3 编码选择 UI、直扫保编码严格回写与 KAG 候选去噪）

- **明文脚本保编码回写与旧编码选择（`src/Extraction.cs`、`src/Patch.cs`、`src/Shell.xaml`、`scripts/Setup.cs`）**：
  - `Extraction.DecodeText` / `EncodeText` 统一支持 `utf-16-le-bom`、`utf-16-be-bom`、`utf-8-bom`、`utf-8` 及显式严格 `cp932` / `gbk`（拒绝 UTF-32 并验证传统编码字节级无损往返）。
  - `PatchFile` 与 `Build` / `Render` 逐文件记录并校验编码与原换行；当 `cp932`/`gbk` 无法表示译文字符（如简体字）时立即报错定位，**严禁静默替换为 `?`**。
  - 在补丁面板新增「旧编码回退」下拉框（`自动严格` / `cp932（日文）` / `gbk（中文）`），解包 XP3 时仅追加白名单 `--legacy` 参数，直扫与手动导入同步生效。
- **KAG 候选去噪与统计（`src/Extraction.cs`、`src/Patch.cs`、`src/ExtractPage.cs`）**：
  - 提取与回写共用 `SplitKagParts`，新增 `IsKagDialogueCandidate` 过滤注释、资源路径、变量赋值、TJS 残片及纯标点/引号/省略号/数字，保留所有真实对白、假名与原始行号/`parts` 下标。
  - `Summary` 汇总显示文件数、编码分布、原始候选数、过滤数与保留条目数。
- **本轮验证通过（`v1.8.3`，隔离构建目录）**：
  - `scripts/package.ps1`：`PASS`（`Setup` `2C57D523…` / `exe` `7180ABB3…` / `Portable` `24EF20A2…`）
  - `tests/TestPatchRoundtrip.ps1 -Offline`：新增 `utf-16-le-bom` / `cp932` / KAG 去噪往返用例，全部 `PASS`
  - `tests/TestExtraction.ps1`、`tests/TestApi.ps1`、`tests/TestLauncher.ps1`（断言 **1–76** + RapidOCR EN `99`/JA `100`，`Warm cache ms: 0.802453`）：全部 `PASS`
  - **《三色绘恋》真实脚本实测（只读原目录，隔离解压）**：`203/203` 份 KS 往返 SHA256 与编码 100% 一致（`utf-16-le-bom: 201`, `cp932: 2`）；`data.xp3`（`Files=202`, `Raw=97432`, `Filtered=2630`, `Kept=94802`, `Errors=0`）、`append_animate.xp3`（`Files=1`, `Raw=679`, `Filtered=26`, `Kept=653`, `Errors=0`），合计 `Raw=98111` / `Filtered=2656` / `Kept=95455`。两份 `cp932` 文件已核实为日文插件/系统脚本（`plugin_kag/particle.ks` 与 `system/autolabel.ks`）。

## `v1.8.2`（规划文档对齐、离线路线预检、延迟指标与 `HOOK` 验收脚本加固）

- **规划文档对齐（`docs/ACCEPTANCE.md`、`docs/ROADMAP-2.md`）**：修正此前文档编号与实际 `v1.8.0`/`v1.8.1` 脱节的问题，归档已完成项，并落盘 Codex 只读勘查得出的 `v1.8.3`（《三色绘恋》明文 XP3 编码回写 + KAG 候选去噪）最小改动清单。
- **离线路线预检与实时延迟（`src/Offline.cs`、`src/Live.cs`、`src/Translation.cs`）**：
  - 新增 `Offline.CheckRouteReady(srcLang, dstLang)` 并在 `StartLive()` 启动前拦截缺失运行环境/单包/中转包/不支持方向，给出具体安装指引。
  - `Receive()` 增加逐句耗时统计并在状态栏显示 `缓存命中` / `相似复用` / `xx ms`。
  - LLM `BuildSystemPrompt` 补充外层 `「」`/`『』` 保真指令（回应抽样实测 DeepSeek 1/6 条丢角括号）。
- **验收脚本加固（`tests/TestRealHook.ps1`、`tests/RealHook.cs`、`tests/TestSakuSakuWindow.ps1`）**：
  - `TestRealHook.ps1` 补齐缺失资源嵌入，新增 `-MinLines` / `-DurationSec` / `-Scene` 参数，统计 `dup` / `overflow` 并显式设置 `SourceLang=2, TargetLang=0, LangConfigured=1`。
  - `TestSakuSakuWindow.ps1` 兼容 `Protocol=10` 独立 DeepSeek 槽。
- **本轮实测基线（`v1.8.2`）**：
  - `Saku Saku` 对白库最新 **`197` 条**（`HOOK=38` / `OCR=159` / `Locked=1` / `DuplicateSources=0`）：离线 Argos **`197/197`**（`0` 错、`0` 丢角括号、`0` 长句漏译，`avg=89.7ms` / `p50=75ms` / `p90=146ms` / `max=1086ms`）；DeepSeek `Protocol=10` 抽样 `6/6`（`avg=2505.2ms` / `p90=2984ms`）。
  - 实窗抓图探测时 `sakusaku.exe` PID `19224` 处于最小化，正确触发暂停保护；待还原游戏窗口推进 5 句完成 `TestRealHook.ps1` 连续验收。
  - `scripts/package.ps1`：`PASS`（`Setup` `3994525A…` / `exe` `565A97C0…` / `Portable` `5B2E0B1F…`）；`TestApi.ps1`、`TestOffline.ps1`（9 项）、`TestLauncher.ps1`（断言 **1–75** + RapidOCR EN `99`/JA `100`）、`TestSakuPair.ps1` **`197/197 Review 0 ElapsedMs 13453`** 全部通过。

## `v1.8.1`（DeepSeek 独立分离、多通道配置槽隔离与在线扩展报错修复）

- **诊断实测出的 3 类问题**：
  1. **`deep-translator 1.11.4`（`Protocol=9`）报错**：实测 `google` 触发网页限流（`TooManyRequests`）、`pons` 因第三方网页改版损坏（`AttributeError`）、公共 `libretranslate` 强制 API Key（`ApiKeyException`），且默认 `OnlineMtSub=0`（Google）开箱易撞限流。
  2. **多通道配置串槽与密钥相互覆盖**：`DeepSeek` 与 `OpenAI 兼容` 共用同一组 `Url/Model/BackupModel/Secret`，`DeepL`/`LibreTranslate`/Python `libre` 也共用同一字段，切换即可能覆盖配置或把 DeepSeek Key 发往第三方。
  3. **已确认正常**：本机 DeepSeek API（`HTTP 200`，支持 `deepseek-flash`/`deepseek-v4-pro`）、内置 Google gtx（`Protocol=5`）、MyMemory（`Protocol=6`）、`deep-translator` MyMemory（`Protocol=9 sub=1`）及双向 Argos 离线全部正常。
- **核心修复与架构升级**：
  - **DeepSeek 彻底从 OpenAI 分离（`Protocol=10`）**：在 `Profile` 中新增独立 `DsUrl`、`DsModel`、`DsBackupModel`、`DsSecret` 槽位（`src/App.cs`、`src/SettingsUi.cs`、`src/Translation.cs`、`src/Shell.xaml`、`src/Live.cs`、`src/Batch.cs`），启动时凭 `DsSeparated==0` 自动将历史 `api.deepseek.com` 配置无损迁出；`Memory.Access` 对 `Protocol=10` 保持零前缀，**100% 兼容既有 `Saku` 缓存**；`RequestStream` 支持 DeepSeek SSE 流式输出。
  - **DeepL / LibreTranslate 专属槽位隔离**：新增 `DeepLUrl`/`DeepLSecret`、`LibreUrl`/`LibreSecret`，切换通道绝不互相覆盖或串发 DeepSeek 密钥；UI 新增 `KeyStatusHint` 实时显示当前通道独立密钥状态。
  - **在线扩展错误处理优化（`src/online_mt_worker.py`、`src/OnlineMt.cs`）**：默认 `OnlineMtSub=1`（`MyMemory` 稳定免密钥），精准捕获 `TooManyRequests` / `ApiKeyException` 并拦截已知改版失效的 `PONS`，返回清晰中文引导提示；`ApiPreset` 移除 DeepSeek（改由顶级独立通道 `10` 承担）。
- **验证通过（`v1.8.1`，隔离构建目录）**：
  - `scripts/package.ps1`：`PASS`（`Setup` `32ADFFB0…` / `exe` `3A8864E9…` / `Portable` `48D9D64D…`）
  - `tests/TestApi.ps1`：`PASS`
  - `tests/TestOffline.ps1`（9 项含双向路由与零残留回收）：`PASS`
  - `tests/TestLauncher.ps1`（断言 **1–74** + Tesseract + RapidOCR EN `99`/JA `100`）：`PASS`（`Warm cache ms: 0.840491`）
  - `tests/TestSakuPair.ps1 -MinExpected 150`：`Total 190 Expected 190 Skipped 0 Chinese 190 Review 0 PriorPairs 190 Identical 13 NewDeepSeek 0 ElapsedMs 12821`

## `v1.8.0`（全可配翻译引擎、双向语言方向与快捷热切条）

- **全可配翻译引擎通道（`src/App.cs`、`src/Translation.cs`、`src/OnlineMt.cs`、`src/SettingsUi.cs`、`src/Shell.xaml`）**：
  - 将原单一 `Protocol` 扩展为清晰分类的 **9 个可选通道**（保留 `Protocol=0..4` 向后兼容与 `IsOfflineProtocol` / `IsOnlineMtProtocol` / `IsLlmProtocol` 严格分流）：
    - **在线 LLM API**：OpenAI 兼容（含 DeepSeek / OpenAI / Ollama / llama.cpp / 硅基流动快捷预设）、Claude Messages、Gemini GenerateContent；新增独立可配 **采样温度（`0.0–1.5`）**、**请求超时（`5–180s`）**、**流式输出开关** 及 **翻译风格预设按钮**（自然流畅 / 雅致文学 / 保留敬语 / 直译校对）。
    - **在线翻译引擎**：内置免密钥 **Google 翻译（gtx）** / **MyMemory**（含 HTML 实体解码与 429 友好中文提示）、自备密钥 **DeepL API**（Free/Pro 自动识别）、自定义端点 **LibreTranslate**，以及可选安装的 **Python 扩展 `deep-translator==1.11.4`**（独立安装至 `%LOCALAPPDATA%\VNTranslate\mt\online_runtime\`，附 `src/online_mt_worker.py` 与 `scripts/install-online-mt.ps1`，支持 Google / MyMemory / PONS / Linguee / LibreTranslate）。
    - **离线翻译（Argos 本地 CTranslate2）**：扩充为 **英→中 / 日→中（自动检测）/ 中→英 / 中→日 / 日→英 / 英→日** 全双向路由（`src/mt_worker.py`、`src/Offline.cs`、`scripts/install-mt.ps1` 固化 `zh_en-1_9` 与 `en_ja-1_1` 官方 SHA256 并优先使用 `System32\curl.exe` / `tar.exe` 避免 MSYS2 CA 冲突）。
- **语言方向与无感快捷条（`src/Lang.cs`、`src/Live.cs`、`src/Overlay.cs`）**：
  - 新增 `SrcLang`（自动/日语/英语/简体中文/繁体中文）、`DstLang`（简体中文/英语/日语/繁体中文）、一键互换 `⇄` 与快捷方向按钮（日→中 / 英→中 / 中→日 / 中→英 / 自动→中）；实时翻译页顶部新增 `LiveEngineQuick` / `LiveDirQuick` 快捷条，切换立即无感热切且不断开 `HOOK`；副窗 `FastEngine` 新增「离线 Argos 快译」选项（在线主译可用；离线主译严格拦截外网快译）。
- **审查整改（Codex CLI `gpt-6.3-astra low`）**：
  - 新增 `[XmlIgnore] CacheKeyPrefix` 专供 SQLite 缓存隔离，避免非默认方向前缀污染请求 `Model` 名及二次叠加；
  - `Transcript.cs` 与 `Live.cs` 限制仅默认中文方向回填旧对白缓存与锁定字幕，杜绝跨方向串译；
  - `OnlineMt.cs` 增加 `exiting` 同步标志并将 `TerminateProcess` 移至锁外，`gate.WaitAsync()` 后全部复查纳入 `try/finally` 确保信号量零泄漏，中止启动时先入 `cleaningProcs` 并在写入前核验 `curWorker == worker`；`Translation.cs` 在 `SendAsync` 前复查 `IsOfflineMode` 与 `linked.Token`；`Transcript.cs` `StoreLine()` 在非默认方向跳过写入与锁定拦截（断言 69 已覆盖）。
- **本轮验证通过（`v1.8.0`，隔离构建目录）**：
  - `scripts/package.ps1`：`PASS`（`Setup` `6B0D93F7…` / `exe` `8173E25A…` / `Portable` `90A4548F…`，便携包已纳入 `install-online-mt.ps1`）
  - `tests/TestApi.ps1`（含 Claude/Gemini 流式路由与 429 回退）：`PASS`
  - `tests/TestOffline.ps1`（9 项，含 `zh-en` / `zh-ja` / `ja-en` / `en-ja` 双向路由、多句角括号对齐与并发 `ReleaseIdle()` 零残留）：`PASS`
  - `tests/TestLauncher.ps1`（断言 **1–73** + Tesseract 中/英/日 + RapidOCR EN `99` / JA `100`）：`PASS`（`Warm cache ms: 0.838436`）
  - `tests/TestExtraction.ps1` & `tests/TestPatchRoundtrip.ps1 -Offline`：`PASS`（修订前跑通，相关模块未改）
  - `tests/TestSakuPair.ps1 -MinExpected 150`：`Total 182 Expected 182 Skipped 0 Chinese 182 Review 0 PriorPairs 182 Identical 12 NewDeepSeek 0 ElapsedMs 8688`
  - 在线扩展实测：`online_runtime\` 已安装 `deep-translator==1.11.4`，`Protocol=6`（MyMemory）与 `Protocol=9`（mymemory）均返回正常译文且 `ReleaseIdle()` 零残留；Google gtx 当前代理 IP 返回 429（已加友好提示）。
- **诚实待验收边界**：用户桌面实点 `v1.8.0` 新界面与真实 DeepSeek `zh→ja`/`zh→en` 实测、以及《Saku Saku》连续实机验收（`ACCEPTANCE.md`）仍待继续确认；未达成双主线验收前严禁跨入 `v2.0.0`。

## `v1.7.4`（在线/离线无感热切与离线引擎自动回收）

- **无感热切（`src/Live.cs`、`src/Translation.cs`）**：切换协议/地址/模型保存时不再调用 `StopLive()` 强制 `detach` 并杀掉 `TextractorCLI.exe`，改为 `HotSwitchLiveProfile()`：取消在途正文/快译/说话人请求、递增 `epoch`、刷新本轮内存缓存并重建带 `MemoryScope` 的 `liveProfile`，保持 `HOOK` 监听不断开、不丢失会话、避免 `Textractor` 反复 `detach → attach` 卡顿。
- **离线引擎内存回收（`src/Offline.cs`）**：新增非阻塞 `ReleaseIdle()`（原子接管并在后台销毁进程树），切回在线模式时自动释放闲置的 `mt_worker` Python 进程内存。
- **回归扩展**：`Features.cs` 新增 70 号断言（验证 `HOOK` 热切不掉线、`epoch` 递增、`liveProfile` 密钥隔离与 `MemoryScope` 保留）。

## `v1.7.3`（HOOK 原文与译文全链路对齐）

- **离线多句分段与外层引号对齐（`src/mt_worker.py`）**：诊断最近 9 条实机 `HOOK + Argos` 记录发现 `9/9` 条丢失外层 `「」` 引号、含 2 句的 97 字符长句被漏译至 9 字符（117 字符仅 22 字符）。新增 `split_outer_brackets()` 保留外层 `「」`/`『』`/`（）`/`()`，并新增 `split_en_sentences()` / `split_ja_sentences()` + `join_zh_segments()` 按句分段翻译并保真句间标点（实测 97 字符行从 `9` 字恢复至 `26` 字、117 字符行从 `22` 字恢复至 `34` 字、`9/9` 完整保留 `「」`）。
- **主字幕窗原文/译文双行分色视觉对齐（`src/Overlay.cs`）**：新增独立 `sourceCaption`（淡青灰 `#B8D4EE`，`0.72×` 字号）位于亮白主译文 `caption` 上方，左侧严丝对齐、间距 `3 px`；新增 `FitDualFontSize()` 联合二分求解双行字号，保证双语模式永不溢出、单语模式自动折叠释放全部空间。
- **来源记录标签对齐（`src/Transcript.cs`）**：新建对白记录按实际来源写入 `HOOK/000xxx`（不再混写为 `OCR/`），历史行保持不变以兼容 `AlignedPatch` 校验。
- **回归扩展**：`Features.cs` 新增 69 号断言（`HOOK/` 标签校验）；`TestOffline.ps1` 新增第 8 项多句+角括号对齐断言。

## `v1.7.2`（低完整性启动检测、配置保存失败回滚与官方目录部署）

- **根因定位**：仓库目录 `D:\学习\毕业设计\ai学习\视觉小说翻译,补丁及校对整合软件开发` 带有 Codex 沙盒写入的 `Mandatory Label\Low Mandatory Level:(OI)(CI)(NW)` 标签，导致从 `dist\` 直接双击启动的 `VNTranslate.exe` 继承 `IL=0x1000`（低完整性），无法写入 `IL=0x2000` 的 `%LOCALAPPDATA%\VNTranslate\`（表现为 `profile.xml.tmp` 访问被拒绝与 `SQLite 错误码 8` `SQLITE_READONLY`）。不改动仓库目录 ACL，改由官方安装路径 `%LOCALAPPDATA%\Programs\VNTranslate\VNTranslate.exe` 正常运行（`IL=0x2000`）。
- **低完整性启动提示（`src/App.cs`）**：新增 `IsLowIntegrity()` 检测（`OpenProcessToken` / `GetTokenInformation`）；若程序以 `IL < 0x2000` 启动，立即在状态栏与弹窗明确提示安装至 `%LOCALAPPDATA%\Programs\VNTranslate` 或解压至普通目录。
- **保存失败状态回滚（`src/Translation.cs`）**：`Configure()` 在 `Save()` 失败时完整回滚 `p.Protocol` / `p.Model` / `p.Url` / `p.Secret` / `p.BackupModel` / `p.Prompt` / `p.RequestLimit` 并恢复 `UpdateModelBadge()`，防止内存状态与磁盘配置不一致。
- **文档提示（`README.md`、`docs/START.md`）**：补齐避免在受沙盒标记的仓库 `dist\` 直接启动的说明。
- **验收诚实边界**：`ACCEPTANCE.md` 所列《Saku Saku》实机 OCR/HOOK 连续正文与姓名验收仍标为**待验收**，本次 `v1.7.2` 仅记录上述权限诊断与稳定性修复。

## `v1.7.1`（退回重置并完成三轮复核收口）

- **版本号回调**：保留现有代码与修复（不强推篡改 Git 历史），将 `Shell.xaml`、`Setup.cs`、`README.md`、`docs/START.md` 与发行物统一由 `2.0.0-preview.4` 回调至 **`1.7.1`**；后续按 `1.7.1 → 1.7.2 → 1.7.3 → 1.8.x → 1.9.x` 逐项实机确认通过后再晋升。
- **本机离线运行环境补齐**：发现此前 `Argos` 离线引擎（`mt\`，533.2 MB）仅落在 Codex MSIX `LocalCache` 而未同步至用户真实 `%LOCALAPPDATA%\VNTranslate\mt\`；已完成同步并核验双模型 SHA256（`en_zh-1_9.zip` / `ja_en-1_1.zip`），同时将 `scripts/install-mt.ps1` 补入 `VNTranslate-Portable.zip` 便携包。
- **`v1.7.1` 本轮实测通过**：
  - 隔离目录 `scripts/package.ps1`：`PASS`（含安装/快捷方式/哈希/卸载/便携包）。
  - `tests/TestOffline.ps1`：`PASS`（`mode=3` 英中、`mode=4` 日→英→中均输出自然中文）。
  - `tests/TestSakuPair.ps1`（0 在线调用）：`Total 150 / Chinese 150 / Review 0 / ElapsedMs 9352`（约 `62 ms/句`）。
  - `tests/TestApi.ps1`、`tests/TestExtraction.ps1`、`tests/TestLauncher.ps1`（断言 1–67 + Tesseract 中/英/日 + RapidOCR EN `99` / JA `100`）、`tests/TestPatchRoundtrip.ps1 -Offline`（合成）全部 `PASS`；退出后 `mt_worker` 无残留进程。
- **`v1.7.1` 收口修复（响应 Codex CLI `gpt-6.3-astra` 三轮只读复核）**：
  - **N1 / N2 说话人回归修复（`src/Live.cs`）**：将 `CancelSpeakerRequest()` 从正文 `CancelLiveRequest()` 拆分（仅在暂停/停止/切协议时取消，避免 HOOK 模式下刚启动的姓名翻译被正文取消）；仅在 `p.Protocol >= 3 && liveProfile.Protocol < 3` 时拦截在线姓名快照，保留合法离线姓名翻译。
  - **R1 协议 1/2 实时流路由回归修复（`src/Translation.cs`、`src/App.cs`、`tests/TestApi.ps1`）**：恢复 `RequestStream` 中 `config.Protocol != 0` 转交 `Request()`（避免 Claude/Gemini 误入 OpenAI SSE 接口），并新增 `TestApi.ps1` 对 Claude/Gemini 流式路由的回归断言。
  - **C1 / C2 离线隔离硬阻断（`src/Translation.cs`、`src/Live.cs`、`src/FastMt.cs`、`src/ReviewPatch.cs`）**：保存设置切换协议/地址/模型时自动停止旧监听、失效 `liveProfile`、取消独立 `speakerCts`/`fastCts` 在途请求、清空旧快译显示与缓存；`Request`、`RequestStream` 及 `FastMt` 主/备请求前均二次校验 `IsOfflineMode`，`CompareLine` 在本地翻译返回后重核协议/地址/模型。
  - **A1–A3 离线引擎加固（`src/Offline.cs`、`src/mt_worker.py`）**：`Stop(forceFirst)` 使用 `Interlocked.Exchange` 并发保护，异常路径先执行 `taskkill /PID ... /T /F` 再关闭管道以防阻塞，正常退出 400ms 限时关闭管道；统一 linked `CancellationTokenSource(60000)` 覆盖 `WriteLineAsync` + `FlushAsync` + `ReadLineAsync`；`mt_worker.py` 捕获全部依赖初始化异常、将 Base64/JSON 解析错误归类为 `BAD_REQUEST`、输出纯 ASCII JSON 及 `U+E000..U+F8FF`/`U+FFFD` 乱码拦截，且 C# 端同步二次校验 `HasBadGlyph`（已知 Argos `en_zh-1_9` 会把 `Good evening.`/`Good night.` 误译为含 `U+E6DD` 乱码）。
  - **B2 安装脚本预检与回滚（`scripts/install-mt.ps1`）**：增加 `curl.exe`、`tar.exe`、64 位 Python 3.12（支持无 `py` 回退）、venv 位数与 `pip --version` 校验；`.part` 先过 SHA-256 再替换正式包，模型解包通过 `.bak-*` 备份目录实现失败自动回滚。
  - **E1 / E2 严格测试与回归（`tests/TestSakuPair.ps1`、`tests/TestOffline.ps1`、`tests/Features.cs`）**：`TestSakuPair.ps1` 增补 `$expected >= $MinExpected` 与零容忍断言；`TestOffline.ps1` 精确断言 `ArgumentException` / `ArgumentOutOfRangeException` / `OperationCanceledException`、3 路并发逐句防串句、重启与零残留进程；`Features.cs` 含 68 号隔离断言。
- **尚待后续逐步确认**：离线 UI 断网/缺包实机提示、`v1.7.2`《Saku Saku》HOOK 连续正文与姓名验收、`v1.7.3` 多场景译质/延迟统计、`v1.8.x` 获授权明文游戏真实补丁闭环、`v1.9.x` 整部游戏全程验收。

## 2.0.0-preview.3（历史归档，非正式大版本）

- XP3 目录清点，区分标记、保护声明和未解析包。支持从提取页直接打开所选游戏的历史对白。
- Saku 全部 8 个包读取索引成功，未读取受保护脚本正文。150 条现有记录可直接打开。DeepSeek Flash 新在线请求 2 条通过。

## 2.0.0-preview.2

- 游戏库进入实时翻译时不默认绑定 OCR。OCR 与 HOOK 并列选择，监听期间返回保留来源。预览和框选不能隐式重绑。
- 统一监听状态检查，修正 HOOK 姓名被清空和误用 OCR 提示。应用字幕前验证当前工程归属。
- [分工与验收](docs/ACCEPTANCE.md) 记录各次版本条件和 Saku 实测局限。

## 2.0.0-preview.1

- 实时翻译、补丁与模型页按任务折叠，统一翻译请求配置，离线请求不携带云端密钥。便携包改附快速上手，长文档保留在仓库。
- 1.9.0 校对候选对照、按游戏加载锁定字幕及停用回退。
- 1.8.0 明文 KAG 标签回填、RPG 数据库字段、标准 XP3 工作副本。
- 1.7.0 可选 Argos 英中离线模型和实验性日语转译。

## 版本号规范（`vX.Y.Z` · 重要原则）

- **第 1 位 · 大版本（`vX.0.0`）**：严格按**实际工程完整里程碑**定义，必须有真实游戏端到端验收，并经三方复核与**用户明确同意**。
  - **`v1.x.x`**：基础能力构建、集成调试与真实游戏逐模块验收（**当前阶段，包括未完成验收前的全部迭代**）。
  - **`v2.0.0` 正式门槛**（两条主线**必须全部跑通**）：
    1. **实时翻译一部完整真实游戏**（如《Saku Saku》：稳定抓取多行对白/人名/选项、场景切换不崩、悬浮窗可读好用、即时纠错锁定、重启复用缓存与记录、完成连续游玩验证）。
    2. **制作并验证一款真实游戏的完整汉化补丁**（提取 → 批量上下文翻译 → 人工校对与质检 → 导出/打包安装 → 实机游玩验证 → 卸载回滚恢复）。
  - **`v3.0.0`（远期）**：插件化协议、可选 Python 独立工作进程、离线高精度 OCR / 多模型协作分工等架构级跃迁。
  - **禁止变相跨越**：`v2.0.0` 门槛未全部达成前，**严禁打 `v2.0.0` 标签，也严禁提前使用 `2.0.0-preview.N`、`alpha`、`beta`、`rc`、`2.0 预览版` 或提前把软件/文档版本号改为 `2.x`**。历史已产生的 `2.0.0-preview.1~4` 不再延续，当前已退回 **`v1.7.1`** 逐项重验。
- **第 2 位 · 小版本（`vX.Y.0`）**：**阶段功能改进**（完成一个完整的子阶段能力模块并跑通对应验证；不得跳过验收连续跃升多个小版本）。
- **第 3 位 · 次版本（`vX.Y.Z`）**：**阶段功能的逐步实现**、集成调试、实机校准与缺陷修复（每次小步可编译、可验证、可回滚）。

> 纪律：每个版本必须通过对应回归与打包哈希校验，且 Git 提交零敏感信息（无密钥、游戏原文或截图）。发现误跳版本号时保留原提交记录、在文档纠偏并在下次提交回到 `v1.x.y`。未达成大版本里程碑且未经用户确认前，严禁跨大版本号。

---

## 阶段路线图（`v1.4` → `v2.0.0`）

| 版本 | 阶段定位 | 核心目标 / 验收标志 |
| :--- | :--- | :--- |
| `v1.4.0` | 独立记录、DPI 与稳定性基线 | 独立 `.vnproj` 对白记录、DPI 物理像素、`OutlinedText` 预处理、锁译/防丢编辑/换源拦截/重试/`ClearKey` 修复 + 实测基础回归 |
| `v1.4.x` | `v1.4` 实机逐步打磨 | 混合路径描边 OCR、TLS 1.2/1.3 修复、模糊稳定帧去重与语境/大模型纠错（`v1.4.1`–`v1.4.3`） |
| `v1.5.0`–`v1.5.9` | 离线深度学习 OCR 与实时游玩体验 | RapidOCR（PP-OCRv4/v5）、穿透 8 向缩放双悬浮窗、自动字号、快译窗、全局热键、SSE 流式、固定译名、三色对白/心声/旁白判别、智能打字机判停 |
| **`v1.6.2`（当前）** | **HOOK 双通道引擎 + 自动字号与防溢出修复** | 可选官方 `Textractor v5.2.0` 文本钩子（自动匹配/内嵌姓名拆分）+ 修复悬浮窗自动字号上限锁死 `40pt`、空姓名顶栏漏算与四舍五入跨行溢出 |
| `v1.7.0` | 完整汉化补丁实战闭环 | 选定 1 款可合法修改/支持接口的真实游戏，走完提取→翻译→校对质检→补丁打包安装→实机运行→回滚恢复 |
| `v1.8.0` | 日语游戏实机与稳定性收口 | 至少 1 款日语视觉小说实测 `RapidOCR`/`jpn` OCR，全流程长时游玩与兼容性回归 |
| **`v2.0.0`** | **双主线工程里程碑** | **同时完成「实时翻译一部完整游戏」+「制作并验证一款真实游戏补丁」全部验收** |

---

## 历史记录

### `v1.6.2`（修复悬浮窗自动字号上限锁死、顶栏漏算与跨行溢出）
- **放宽自动字号上限（`src/Overlay.cs`）**：`ApplyFittedFont` 原上限写死 `40 pt`，导致窗口放大至 `873×154` 及以上时，单译文/快译窗中 `6–40` 字句子几乎全卡在 `39.9 pt`、缩放窗口也无变化。调整为 `Math.Min(72.0, Math.Max(18.0, availH * 0.78))`，使字号随句长与窗口大小平滑伸缩。
- **修复顶栏高度漏算**：`v1.6.1` 折叠空 `speakerLabel` 后，未计入仍可见的 `dragHint` 顶栏高度（`18 px`），导致实机最近 10 行双语字幕中有 6 行纵向溢出；现新增 `hint` 参数按实际可见状态精准预留顶栏高度，并将 `speakerLabel` 字号上限与预留高度绑定（`spkMaxFs`）。
- **消除四舍五入跨行溢出**：`FitFontSize` 二分精度从 8 轮提高至 14 轮，结果改用 `Math.Floor(best * 10.0) / 10.0` 向下取整并附 `0.2 pt` 兜底回退校验，避免取整恰好越过换行临界点导致裁切。
- **测试扩展**：`Features.cs` 新增 67 号断言。

### `v1.6.1`（HOOK 内嵌姓名自动拆分、自动匹配正文线程与重复回声折叠）
- **内嵌姓名拆分（`src/HookEngine.cs`）**：实机 `HOOK` 正文（rows `124–131`）已 100% 零截断零错字，格式为 `Name「...」`。新增 `SplitInlineSpeaker` 自动拆出说话人（`Yuma「Hello!」` → 说话人 `Yuma` + 正文 `「Hello!」`）且优先级高于独立姓名线程，避免无用的姓名线程占位或污染。
- **自动匹配正文线程**：新增 `ScoreThread` 自动评分（优先 `GetTextExtentPoint`/`TextOut`/`KiriKiri`/`KAG` 且含 `「」` 的正文线程，过滤路径/封包/脚本杂音），首次切换 HOOK 模式推进一句即可自动绑定并记忆，无需手动挑选（仍保留手动按钮）。
- **重复姓名回声折叠（`src/Live.cs`）**：`NormalizeSpeakerKey` 自动折叠成对回声（如 `YumaYuma`→`Yuma`、`悠马悠马`→`悠马`）；清理 `translations.db` 中 `NAME::yumayuma` / `NAME::miomio`。
- **测试扩展**：`Features.cs` 新增 64–66 号断言。

### `v1.6.0`（可选 HOOK 文本钩子双通道 + OCR 防截断前缀合并）
- **接入官方 `Artikash/Textractor v5.2.0`（方案 A，`src/HookEngine.cs` / `scripts/install-hook.ps1`）**：
  - 自动检测目标游戏 EXE PE 位宽（`x86` / `x64`），无 BOM UTF-16LE 管道驱动 `TextractorCLI.exe`，过滤 `Console` / `Clipboard` 内部杂音线程，退出/停止自动 `detach` 清理。
  - 新增「HOOK 模式（Textractor）」与「选择 HOOK 线程」弹窗（支持刷新、手动注入 `HookCode`、按游戏记忆 `HookTextKey` 正文线程与 `HookSpeakerKey` 姓名线程），`120 ms` 突发防抖合并；实机验证已成功附加 `sakusaku.exe`（`x86`）。
  - 复用 `v1.5.x` 全套 SSE 流式、快译窗、自动字号、三色徽标、固定译名与独立 `.vnproj` 记录。
- **OCR 防截断加固（方案 B，`src/GameCapture.cs` / `src/Live.cs` / `src/Transcript.cs`）**：
  - 《Saku Saku》默认对白范围放宽为 `16,80,92,99`（减少右侧 `!` / `」` 切边）。
  - 动态背景强制放行阈值从 `8` 提高至 `12` 周期（约 `2.4 s`）。
  - 新增 `IsPrefixContinuation` 前缀原地合并：6 秒内抓到更长的完整句时原地覆盖上一条未锁定的半句记录。
- **测试扩展**：`Features.cs` 新增 61–63 号断言（HOOK 行解析、杂音线程过滤、前缀合并判定）。

### `v1.5.9`（角括号与情绪符号修复、纯符号句直通、姓名/心声精确分流与独立关闭键）
- **角括号误识修复（`src/OutlinedText.cs`）**：基于 `v1.5.8` 实机 `80–114` 行统计，修复 `┌`→`「`、句尾 `.J`/`!J`/`?J`→`.」`/`!」`/`?」`（实机出现 4 次）、已开 `「` 句尾 `.!`→`.」`（出现 2 次）及右闭合 `」` 时句首粘连 `I+大写词`→`「...`。
- **纯符号情绪句放行（`src/GameCapture.cs`）**：新增 `IsExpressiveLine`，允许 `!` / `!?` / `...` / `……` / `「…!」` 等纯符号情绪句（`conf>=50`）跳过「至少 2 个英文字母」的过滤并直接译出。
- **姓名框残影与心声/旁白分流优化（`src/Live.cs`）**：当姓名框仍有文字但正文无任何引号时，启用 LLM 零额外请求三分类（`[旁白]` / `[心声]` / `[对白]`）并明确要求完整保留感叹号/问号/省略号等情绪标点；`NormalizeSpeakerKey` 剥离粘连在首字母前的单个小写装饰字（如 `cYuma`→`Yuma`）；扩展 `IsSpokenQuote` 识别 `┌` 与未闭合 `[ ` 对白；清理本机 `NAME::cyuma`。
- **双悬浮窗独立关闭键（`src/Overlay.cs`）**：主字幕窗与快译窗右上角各新增独立 `×` 关闭按钮（位于 `ZIndex=10` 不触发拖动，鼠标穿透时自动隐藏）。
- **测试扩展**：`TestOcrSuite.ps1` 新增 4 条符号/角括号回归断言；`Features.cs` 新增 58–60 号断言。

### `v1.5.8`（智能像素判停防打字机半句抢翻）
- **根因修复**：实机 `v1.5.7` 最近 13 行记录中有 8 行停在未完字母（`y/s/t/g/e`），系 `rapidFast` 首帧抢跑导致半句提前发出并产生作废 Token。
- **像素级智能判停（`src/GameCapture.cs` / `src/Live.cs`）**：保持 `200 ms` 快速轮询，拆离「上帧差分 `lastSig`」与「已识别帧 `lastOcrSig`」；文字仍在吐字变化时直接跳过 OCR 与 API（显示「等待文字显示完成…」）；像素静止后若句尾含完整标点（`.!?…~—。！？」』”)` 等）**立即触发（零额外等待）**，若句尾为字母/逗号则再多稳 1 个周期（`~200 ms`）确认未继续变化再发出；连续动态背景超过 `8` 周期（约 `1.6 s`）自动兜底放行防卡死。
- **测试扩展**：`Features.cs` 新增 57 号断言（`EndsSentence` 句尾判定）。

### `v1.5.7`（智能判别对白 / 心声 / 旁白、三色徽标与姓名角标噪点清理）
- **条件延续状态机（`src/Live.cs`）**：修复无姓名框的旁白/心理描写被强制套用上一位说话人（如 rows 58/59/63/65 误标 `由梨`）的问题。仅当姓名框为空且本句带有 `「」『』“”"` 或 `...」` 续句引号时才延续上一位说话人；`(...)` / `（...）` 自动归为 **`【心声】`**；无引号纯文本自动清空延续归为 **`【旁白】`**。
- **零额外请求语义轻标签（可选开关「智能判别旁白/心声」，默认开启）**：仅对「无姓名框且无引号」的纯文本行附带 `[旁白]` / `[心声]` 前缀提示；SSE 流式输出时隐藏未完成前缀并在收到标签后实时切色并剥离，缓存与 `.vnproj` 译文保持干净，`Role` 列记录 `旁白` / `心声` / 角色译名。
- **三色角色徽标与噪点清理（`src/Overlay.cs` / `src/GameCapture.cs`）**：对白青色 `#7CDAF5`、心声淡紫 `#D2A8FF`、旁白浅灰 `#B8C7D9`；扩展 `NormalizeSpeakerKey` 与姓名框正则剥离 `+`/`*`/`~` 等装饰符，修复 `由梨+` 噪点；同步修复静态帧姓名框由有变空时的刷新检测。
- **测试扩展**：`Features.cs` 新增 53–56 号断言。

### `v1.5.6`（固定角色译名、姓名框防切字与切换监测、自动字号铺满与传统快译窗）
- **固定人名译名与一致性修复（`src/Live.cs` / `src/Transcript.cs`）**：自动译出的说话人译名同步写入 `.vnproj` 的 `session.Terms`（如 `Yuma=悠马`）并标准化大小写/标点查找，确保姓名栏与对白正文始终统一；新增「改译名」按钮与悬浮窗右键菜单一键锁定，并自动回填刚写入行的 `Role`。
- **修复姓名框切字与切换漏读（`src/GameCapture.cs` / `src/ocr_worker.py` / `src/RapidOcr.cs`）**：诊断确认原 `14,72,38,82` 左边界切掉了 `Yuma` 首字母 `Y` 导致识别为 `uma`（误译「乌玛」7 次），现将《Saku Saku》默认范围扩宽为 **`4,71,42,82`**；`ocr_worker.py` 增加专用 `speaker=True` 模式（小框 `2×` 放大、`18 px` 填充、`det_box_thresh=0.28` / `unclip_ratio=2.5`）；`watcher.Tick` 在对白静止帧也监测姓名框像素差分，及时捕捉 `Yuma`→`Yuri` 变化。
- **自动字号铺满窗口（`src/Overlay.cs`）**：新增 `OverlayAutoFont`（默认开启），通过 `TextBlock.Measure` 二分求解 `9–40 pt` 最大字号，短句放大饱满、超长句自动缩小直至最后一行完整显示；拖放缩放窗口或切双语时即时重算。
- **传统快译对照窗（`src/FastMt.cs` / `src/Overlay.cs`）**：新增琥珀色独立「**快译窗**」（热键 `Alt+K`，支持拖动/8 向缩放/自动字号/鼠标穿透），默认选用实测质量与速度较优的 **`Google gtx`**（自动回退 **`MyMemory`**），与主 LLM 字幕并行请求、互不阻塞。
- **测试扩展**：`Features.cs` 新增 50–52 号断言（术语持久化与归一化查找、自动字号缩放、快译 JSON 解析）。

### `v1.5.5`（悬浮窗拖动与 8 向缩放修复、说话人姓名识别延续与 SSE 流式低延迟优化）
- **修复悬浮窗拖动与缩放（`src/Overlay.cs`）**：移除吞掉点击事件的 `ScrollViewer`（文本层设为 `IsHitTestVisible=False`，点击卡片任意位置即可 `DragMove()` 拖动，双击切双语）；新增 **8 个 WPF `Thumb` 边缘/角落缩放手柄**与右下角 `◢` 视觉角标（鼠标穿透时自动隐藏），拖完立即记忆尺寸与位置。
- **说话人姓名识别、翻译与延续（`src/Launcher.cs` / `src/GameCapture.cs` / `src/Live.cs` / `src/Overlay.cs` / `src/Transcript.cs`）**：`PlayRecord` 新增可选 `SpeakerRegion`（《Saku Saku》默认 `14,72,38,82`），新增「框选姓名框 / 清除姓名框 / 清空延续」按钮；新句子出现时顺带识别姓名框（实机约 `14–17 ms`），**截图无姓名时自动延续上一位说话人**；优先命中术语表与 `NAME::` 缓存，未命中时异步并行翻译（不拖慢对白），悬浮窗顶部以青色 `【姓名】` 高亮显示并传入 `LiveRequestProfile` 与 `.vnproj` `Role` 列。
- **低延迟优化（借鉴 LunaTranslator / SakuraLLM 实践）**：
  - `Translation.cs` 新增 OpenAI 兼容 **SSE 流式输出 `RequestStream`**（`stream: true` + `ResponseHeadersRead` + `stream_options.include_usage`），逐块刷新字幕并兼容非流式代理回退；同时关闭 `UseNagleAlgorithm` 与 `Expect100Continue` 并设置 `DefaultConnectionLimit=8`。
  - `Live.cs` 将 `RapidOCR` 轮询进一步缩短至 `200 ms`，并对 `conf>=95 && len>=8` 的高置信度帧启用单帧快启（省去冗余二次等待约 `300–400 ms`）。
- **测试扩展**：`Features.cs` 新增 47–49 号断言（说话人延续与清空）。

### `v1.5.4`（可视化框选对白区、本游戏术语编辑、旧请求抢占取消与大记录防抖落盘）
- **可视化框选对白区（`src/GameCapture.cs`）**：点击「框选对白区」直接抓取游戏窗口全图并弹窗拖拽矩形，自动换算归一化百分比、保存记忆并触发预览；新增 `RectToCrop` 工具函数。
- **本游戏术语快捷编辑（`src/Transcript.cs`）**：实时页新增「本游戏术语」按钮，直接编辑并原子保存当前游戏 `.vnproj` 术语表，实时翻译即刻生效。
- **最新句抢占取消旧请求（`src/Translation.cs` / `src/Live.cs`）**：`Request` 支持 `CancellationToken`；`watcher.Tick` 在 OCR 完成后立即释放抓图锁，检测到玩家翻到新句子时自动取消上一句尚未返回的过期请求，防止旧译文回写与无谓等待。
- **大记录延迟落盘与跳过弹窗**：`session.Rows.Count > 200` 的自动新增行改为每 5 秒或停止/关闭/校对时统一落盘（手动纠错仍立即落盘）；新增「跳过监听弹窗」可选项（默认关闭）。
- **测试扩展**：`Features.cs` 新增 45/46 号断言（取消令牌保护、`RectToCrop` 坐标换算）。

### `v1.5.3`（无边框半透明穿透悬浮窗与系统级全局热键）
- **升级字幕悬浮窗（`src/Overlay.cs`）**：改为无边框圆角半透明深色底框 + 投影描边清晰文字，支持拖动定位并自动记忆位置/大小/字号/透明度（写入 `profile.xml`），新增「鼠标穿透」（`WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW`）与字号 `−/+`、透明度滑块及右键菜单。
- **系统级全局热键**：通过 `RegisterHotKey` + `HwndSource` 注册全局热键，**游戏获得焦点时同样生效**：`F8` 切换双语、`F9` 暂停/继续监听、`F10` 显隐字幕窗、`Alt+L` 切换鼠标穿透；冲突时优雅降级并提示已启用数量，退出自动注销。
- **测试扩展**：`Features.cs` 新增 44 号断言验证悬浮窗参数归一化与穿透开关。

### `v1.5.2`（帧像素差分跳检、进程句柄缓存、暂停监听与去重/计数修复）
- **帧差分跳检与提速轮询**：`GameCapture` 新增 `64×16` 缩略图灰度签名 `FrameSignature`/`SignatureDiff`，静止画面直接跳过 OCR（CPU 接近 0%），`RapidOCR` 绑定模式轮询周期从 `650 ms` 缩短至 **`300 ms`**，新句子响应更快。
- **游戏进程句柄缓存**：`GameCapture.FindCached` 缓存匹配 `PID` 与窗口句柄 `HWND`，避免每次轮询枚举进程与读取 `MainModule`。
- **规范词条与长句模糊去重**：`Live.cs` 拆分 `canonicalKeys` 与模糊别名，防止长时间游玩中错词 key 污染后续匹配；长句（`>=36` 字）支持 `sim>=0.92` 模糊去重（覆盖先前 3–4 字符差异的重复行）。
- **暂停监听与全局徽标**：新增「暂停监听 / 继续监听」按钮（菜单界面随时停抓防误费 Token），主窗口右上角 `ModelLabel` 全局显示 `● 监听中 · <model>` / `已暂停 · <model>`，切离实时页也不再无感计费。
- **Token 统计兼容修复**：`Translation.cs` 改为 `total_tokens > 0 ? total_tokens : input_tokens + output_tokens`，避免兼容中转接口返回三项字段时双倍计数。
- **测试扩展**：`Features.cs` 新增 42/43 号断言（长句模糊去重、帧差分、`canonicalKeys` 隔离）。

### `v1.5.1`（孤立角括号修复与 RapidOCR 进程树清理）
- **跨段/单边角括号修复**：`OutlinedText.Normalize` 新增严格防护的单边 `[`→`「` 与 `]`→`」` 规则（要求含空格、不成对、且符合句末标点或 `...` 特征），消除实机 `RapidOCR` 12 行测试中剩余的 4 处孤立括号（同时保护 `[player_name]`、行内 `[note]`、`Section 2]` 与成对 `[A] [B]`）。
- **子进程树强杀保护**：`RapidOcr.KillLocked` 在超时/崩溃强杀 `venv` 启动壳时调用 `taskkill /T /F /PID` 清理整个进程树，防止底层 Python 3.12 子进程意外残留。
- **测试扩展**：`TestOcrSuite.ps1` 新增 6 条孤立括号与误改防护断言。

### `v1.5.0`（接入 RapidOCR 离线深度学习 OCR：PP-OCRv4 中英 + PP-OCRv5 日文）
- **根因驱动升级**：实机 30 行统计发现 Tesseract `eng`（`tessdata_fast` 4.1 MB）不含 `「」` 等 CJK 标点，频繁产生行首 `(`/`)`/`/`/`[` 与行尾孤立 `|`（7 次）/ `.}` / `.;` / `€` / `%` 误读。
- **独立常驻 Worker（`src/ocr_worker.py` + `src/RapidOcr.cs`）**：将 `ocr_worker.py` 内置为程序资源，自动释放至 `%LOCALAPPDATA%\VNTranslate\ocr-rapid\`；使用隔离 Python 虚拟环境（`rapidocr_onnxruntime==1.4.4`）通过 UTF-8 JSON 行常驻通信，模型热驻留、单帧约 45–130 ms CPU、崩溃自动重启一次、退出自动清理进程。
- **混合模型策略（经实机与合成测试择优）**：
  - `RapidOCR · 离线中英`：使用 `PP-OCRv4` 检出与识别（`6,623` 字库含 `「」「」é…—`），`det_limit_side_len=736 / limit_type=max / unclip_ratio=2.2 / intra_op_num_threads=4` + `12 px` 边界复制填充 + 单字符圆点翻页图标过滤；直读彩色原图，无需易脆的描边阈值二值化。
  - `RapidOCR · 离线日文`：使用 `PP-OCRv4` 检出 + **`PP-OCRv5` 移动端识别**（`18,383` 字库，ModelScope 官方源 SHA256 校验，合成描边日文带图标测试精确率 `100%` / `conf=99.5%`）。
- **UI 与安装脚本**：`GameCapture.cs` / `Ocr.cs` / `Live.cs` 全面接入 `RapidOCR` 置信度与自动首选（《Saku Saku》未指定语言时默认优选 `RapidOCR · 离线中英`），本地预览直显原图并展示置信度与毫秒耗时；新增 `scripts/install-rapidocr.ps1` 并打包进便携 ZIP。
- **测试扩展**：`TestOcrSuite.ps1` 新增 `RapidOCR` 全套合成回归（含日文描边+图标）；`TestSakuSakuWindow.ps1` 支持 `-Engine Auto|Rapid|Tesseract` 对比指标与异常符号计数；`Features.cs` 新增 40/41 号 `RapidOCR` 实跑断言。

### `v1.4.3`（抗高饱和/重阴影、模糊稳定帧去重与语境/大模型纠错）
- **抗高饱和与重阴影**：`OutlinedText.Prepare` 提高深底切换阈值（`>72%` 暗像素），避免阴影 CG 导致模式乱跳；彩色描边字路径限制为高亮度粉彩文字（`lv>=155, max>=200, ch<=135`），过滤高饱和霓虹背景色块。
- **低置信度自适应双通道回退**：`GameCapture.GameText` 在描边模式置信度 `<78` 或字母 `<3` 时自动以重阴影参数再识一轮，择优（置信度减异常符号惩罚）采用。
- **动态画面模糊稳定与相似去重**：`Live.cs` 帧稳定判定支持 `EditDistance<=2` / 相似度 `>=88%` 并取高分帧，避免动态背景导致单标点闪烁卡死在「等待画面稳定…」；重复/仅差 1–2 个标点的相似行（`>=90%`）直接复用记忆与译文，不再重复入表或重复扣费；抓图瞬态重试提升至 5 次。
- **语境纠错预测（零额外请求）**：实时 OCR 模式向模型附带**最近 2 句前文语境 + 匹配术语 + OCR 静默纠错提示**（SQLite 缓存键保持原 `liveProfile.Prompt` 不变），借助大模型自带的海量语料库修复阴影/花体导致的个别错漏。
- **引号与噪点清理增强**：`OutlinedText.Normalize` 覆盖 `/...|` 与 `(...|` 破损角括号（不破坏正常 `(...)` 和 `[tag]`）并清理背景噪点符号（`€£¥¢®©™§°¤`，保留 `é` 等合法变音字母）。
- **测试扩展**：`TestOcrSuite.ps1` 增至 **11 类**合成场景（新增高饱和霓虹 CG 与 `>55%` 重阴影测试）并校验模糊距离与防护断言；`Features.cs` 新增 39 号相似去重测试。

### `v1.4.2`（修复独立运行时 TLS 1.2/1.3 握手失败）
- **严重缺陷修复**：无 `.exe.config` 的独立 `.NET Framework 4.x` 进程默认 `ServicePointManager.SecurityProtocol` 为过时的 `Ssl3, Tls`（TLS 1.0），在 PowerShell 宿主内测试被掩盖，但用户直接双击 `dist/VNTranslate.exe` 请求 DeepSeek/Claude/Gemini/OpenAI 时会报错 `发送请求时出错。 / 未能创建 SSL/TLS 安全通道。`。
- 在 `App.Main()` 与 `Request()` 入口显式启用 `EnsureTls()`（`Tls12` + 兼容条件下启用 `Tls13`），无需外置 `.config` 文件，保持单文件便携分发；同时透出 `InnerException.Message` 以便定位网络/代理异常。
- 已通过独立 `.exe` 宿主（非 PowerShell）实测直连 `https://api.deepseek.com` 通过。

### `v1.4.1`（OCR 准确度加固与双预览）
- **升级 `OutlinedText.Prepare`（混合路径）**：
  - 保留纯灰白字路径（防渐变背景外沿光晕），新增基于**局部干净背景色差**的彩色描边字路径（解决粉/米白/浅蓝/金色对白在原纯灰限制下 `conf=0` 整句丢失的问题），并兼容深色底框无描边文字、过滤无黑边翻页图标。
  - 真实《Saku Saku》`crop.png`（不提交原文/图片）置信度由 `86` 提升至 **`94`**；暖粉/浅蓝/浅金模拟场景由 `0` 提升至 **`90–95`**。
- **增强 `OutlinedText.Normalize`**：稳妥修复 `「」` 常见变体（`[~..._]`、`['...|]`、`[...|]` 等）与句首/句中 `|`→`I` 混淆，同时保护 `[player_name]` 变量标签与正常单引号。
- **去硬编码与双预览**：`PlayRecord` 新增 `Outlined` 字段并在 UI 提供独立「描边增强（彩字/抗背景）」开关（不再写死仅 `sakusaku.exe` 生效，老配置打开默认 `Saku Saku` 自动启用）；「本地预览」并排展示**原图 + 实际送入 OCR 的黑白识别图**及置信度/字数。
- **测试套件**：新增 `tests/TestOcrSuite.ps1`（9 类纯合成视觉小说边缘场景 + `Normalize` 防护断言 + 可选真实 `crop.png` 指标检查）。

### `v1.4.0`（独立记录、DPI 与稳定性基线，原误标 `v2.0` 检查点已回正）
- 新增：每款游戏独立 `dialogues/<hash>.vnproj` 对白记录、独立 SQLite 记忆作用域、单句确认翻译、一键转入校对工作台。
- 修复：DPI 虚拟化导致 1280×720 被截成 853×480；增加 `OutlinedText` 英文白字黑描边预处理与置信度过滤。
- 加固：统一 `ClearSession()`，切换工程/打开记录前自动 `Flush()` 防丢编辑；`StoreLine` 尊重锁定行；请求失败重置 `last` 支持重试；拦截 `fetching` 中换源并清理旧会话；窗口抓图瞬态失败自动重试最多 3 次。
- 修复：`ClearKey` 勾选优先级高于新输入 Key 的交互 Bug（输入新 Key 自动取消勾选），补充 HTTP `402` 余额不足提示。
- 测试与文档：新增 `tests/TestSakuSakuWindow.ps1`（无文本泄漏指标测试）及 `Features.cs` 33–38 号回归断言；更新 `README.md` 并记录 MSIX `LocalCache` 说明；完成 `dist/` 重打包与全套自动化回归。

### `v1.3.0` (`20ed128`)
- 按进程路径定位真实最大有效渲染窗口，支持记忆对白范围、离线预览和稳定帧过滤。

### `v1.2.0` (`d4556e8`)
- 识别吉里吉里/KAG XP3 封包并为英文游戏接入本地英文 OCR。

### `v1.1.0` (`4fd969d`)
- 深色游戏库与封面管理、独立本地日语 OCR、Ren'Py 8 接口译文映射、Claude/Gemini 协议适配与备用模型、自定义适配规则入口。

### `v1.0.0` (`b36ea9e`)
- 安装包与便携版 ZIP、Excel/CSV 校对导出导回、请求上限、综合回归。

### `v0.1.0` – `v0.9.0`
- `v0.9` 区域 OCR 与 KAG/TyranoScript 明文提取；`v0.8` 实时文件监听与悬浮窗；`v0.7` 补丁生成/安装/回滚；`v0.6` 双语校对工作台；`v0.5` 批量翻译与术语上下文；`v0.4` 引擎识别与文本提取（及目录重构）；`v0.3` 游戏启动器与时长统计；`v0.2` OpenAI 兼容 API 与 SQLite 缓存；`v0.1` 双模式框架与本地配置。
