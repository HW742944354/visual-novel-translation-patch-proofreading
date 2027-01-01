# VNTranslate · 视觉小说翻译、补丁与校对工作台

**当前版本：`v2.1.1`（2027-01-01）** · Windows 10/11 x64 · .NET Framework 4.8.1 · Windows SQLite

VNTranslate 是一套面向视觉小说汉化的 Windows 桌面工作台：从文本提取、工程制作、批量翻译、人工校对，到补丁生成、安装 / 还原确认，再到实机自动验收，放在同一条工作流内；内置归档浏览器（XP3 加密 / GARbro 通用归档与方案库）、BlueKiri 文本工具、游戏库，以及 OCR / Textractor HOOK 实时翻译与 9 类翻译引擎通道。

## 开源引用与致谢

VNTranslate 是个人非盈利性的学习与技术交流作品，**不销售软件、不收取授权费用，也不以本项目名义接受商业赞助**。本软件的实现离不开以下由社区无偿维护的开源项目（**三款工具与 LunaTranslator**），谨向原作者和所有贡献者致以诚挚感谢：

| 项目 | 作者 / 上游 | 许可 | 在本项目中的借鉴与使用 |
|---|---|---|---|
| [GARbro](https://github.com/morkt/GARbro) / [GARbro-Mod](https://github.com/crskycode/GARbro) | morkt / crskycode | MIT | 归档格式识别、XP3 加密方案库与解包引擎；随包 `runtime/GARbro` 与 `garbro-bridge` 调用 `GameRes.dll`、`ArcFormats.dll`。 |
| [krkrxp3](https://github.com/DarlingGoose/krkrxp3) | DarlingGoose | 上游未附明确许可证，按原样收录 | XP3 解包 / 重打包后端；随包 `runtime/krkrxp3`。 |
| [BlueKiri](https://github.com/BlueM2ST/BlueKiri) | BlueM1ST（GitHub：BlueM2ST） | 上游未附明确许可证，按原样收录并集成 | 拆分 / 回填 `.ks` 与 TL（机器翻译）读取 / 回填的原始脚本与思路；归档浏览器的「BlueKiri 文本工具」为其同功能的界面化集成。 |
| [LunaTranslator](https://github.com/HIllya51/LunaTranslator) | HIllya51 与贡献者 | GPL-3.0 | 实时翻译模块在「输入采集与翻译引擎分离」、OCR / HOOK 文本采集与翻译工作流等交互设计上的主要参考；未复制其源代码。 |

上述项目均由作者与社区以**非盈利方式**维护，并非商业软件；本仓库同样不通过上述项目的名称或代码营利，与各上游项目之间不存在商业合作或授权关系。第三方组件的版权与许可仍归原作者所有，详见 [`docs/THIRD_PARTY_NOTICES.md`](docs/THIRD_PARTY_NOTICES.md)。

本项目作者原创的代码与文档按 **MIT + NO CLAUDE License（MITNC-1.0，`LicenseRef-MITNC-1.0`，Source-Available 非 OSI 开源协议）** 发布，显式排除 Anthropic / Claude 及其关联方与爬虫/训练评估管线使用，完整条款见 [`LICENSE`](LICENSE)；随附的第三方组件不在此范围内。

## 从这里开始

[三方分工与实机验收](docs/ACCEPTANCE.md) · [实机抽查](docs/SURVEY.md) · [快速上手](docs/START.md) · [阶段能力和限制](docs/ROADMAP-2.md) · [第三方组件与许可](docs/THIRD_PARTY_NOTICES.md) · [软件许可（MITNC-1.0）](LICENSE)

## v2.1.1 更新摘要（2027-01-01）

- **鱼鱼（DSH CLI）独立只读审查收口**：经过两轮独立只读复审（首轮 `3 High + 10 Minor`，二轮 **`Blocker 0 / High 0` · `✅ 可放行 v2.1.1`**），并在打包前补齐应用侧 `SafeMemberParts` 保留设备名、失败回滚防误删并发文件、`PureMoreCrypt`/`RhapsodyCrypt` 精确断言、空 Base64 协议错误与自愈 `WARN` 过滤、方案库独立 `try/catch` 及 `OnAutoClick` 类型赋值。核心加固涵盖 `WARN` 透传、超时杀进程树及可控 `--stage-dir` / `--tmp-out` 兜底清理、非 `flatten` 模式隔离复制、`GetLongPathNameW` 拦截 8.3 短路径并拒绝同名目录、`PureMoreCrypt` 风险降级、`ArchiveWorkshop`/`GarSchemeDialog` 状态与筛选修正、`build.ps1` 自动重编桥接及严格门禁 `TestRepackParity.ps1`（`generic=18/18`、`xp3_verified=42`、`unsup=8`、`risk=3`、`gated=3`、`zero_leaks=True`）。
- **边界**：以上为合成数据往返与自动化回归，商业加密游戏实机重打包仍须按具体标题回读验证。

## v2.1.0 更新摘要（2027-01-01 · `a85acb3`）

- **解包与重打包算法匹配（基于随包 GARbro 运行时）**：在原有内置 / `krkrxp3` 5 种 XP3 模式基础上，扩展 `garbro_bridge.exe` 支持 **`writable-formats`、`repack-xp3`、`repack-arc`**：
  - **19 种**可直接尝试创建的归档格式（18 种通用：`ARC/AI6WIN`、`ARC/Will`、`ARC/WillV2`、`DAT/EGO/1`、`INT`、`MAJIRO`、`NPA`、`NPA-SG`、`NSA`、`PAK/HyPack`、`PAK/KCAP`、`PAK/LAC`、`PD`、`RPA`、`SAR`、`XFL`、`YKC`、`ZIP` + `XP3`），均通过真实打包→解包 SHA-256 往返。
  - **43 / 53 类** XP3 方案（含 `NoCryptAlgorithm` 448 无加密标题、`CxEncryption`、`YuzuCrypt`、`HashCrypt` 等）通过合成往返校验；**8 类**上游未实现 `Encrypt` 双层拦截；**2 类**（`SeitenCrypt` / `RhapsodyCrypt`）显式标注风险提示；**3 种**受限格式（`AMI` / `NPK` / `YPF`）拒绝无参数一键打包。其余上游只读格式无法凭空补写。
- **UI 与安全加固**：重打包对话框异步加载格式清单、独立关闭/忙碌守卫防重入、扩展名保护、准确状态分级（精确匹配无加密与未识别提示）、严格 `DONE` 协议校验。新增严格发布门禁 `tests/TestRepackParity.ps1` 与断言 `9801–9806`。

## v2.0.2 – v2.0.5 更新摘要（2027-01-01）

- **`v2.0.5`（`bb409f5`）**：全面收口 `v2.0.2–v2.0.4` 独立审查问题——统一未保存工程保护与延迟清脏、修复筛选刷新覆盖 Undo / 批翻结果（B-01）、提取忙碌态锁定工作流导航并保留异常/空结果原工程、加固 URL 与日志脱敏、导入密钥变更前确认并隔离 `Save()` 磁盘提交与日志异常、补齐 `ArchiveWorkshop` 忙碌导航锁与子窗 `Esc` 绑定。龙龙三轮复审签字通过，`7/7` 核心回归全绿，`scripts/package.ps1` 通过。
- **`v2.0.4`（`9f52fb3`）**：实时翻译页纯 UI 状态徽章（未配置密钥警告、鼠标穿透徽章、编辑暂挂徽章），零改动 OCR / HOOK / MT 核心管线。
- **`v2.0.3`（`d5d7f1f`）**：归档浏览器双击打开/盘符/历史/重打包浏览、`BlueKiri` 自动推导输出路径、正序 `PackLog` 与导出/导入无密钥配置（含合法性校验与克隆回滚）。
- **`v2.0.2`（`eb7cc92`）**：开发者深色主题（`ComboBox`/`DataGrid`/`ContextMenu`/`ToolTip`）、消息日志抽屉、上下文状态栏、全局拖入与快捷键、术语编辑器校验/CSV、校对范围查找替换与一键撤销、实时行级质量条、上下文跳转与批翻进度条/ETA。

## v2.0.1 更新摘要（2027-01-01）

- **协议迁移至 `MITNC-1.0`**：主仓库与工具仓库（`kirikiri-toolkit`）原创代码及文档改用官方 `the-shop/mitnc` 的 **MIT + NO CLAUDE License（`LicenseRef-MITNC-1.0`，Source-Available 非 OSI 开源协议）**，显式排除 Anthropic / Claude / ClaudeBot 及其训练评估管线；第三方组件原许可保持不变。
- **VNT 应用图标（方案 C-v2）**：采用青蓝→青绿折带 `VN` + 琥珀菱形图标，裁切透明圆角并生成多尺寸 `src/app.ico`（16–256 px）与 `src/app-icon.png`（256×256），接入 `VNTranslate.exe`、`VNTranslate-Setup.exe`、主/子窗口、开始菜单快捷方式及侧边栏品牌徽章（侧边栏加宽至 `210px` 防止文字截断）。
- **配套启动动画（`src/Splash.cs`）**：新增无边框深海夜蓝玻璃卡片启动动画（图标弹性缩放、光晕扩散、琥珀菱形脉动、青→绿→金进度条、淡入淡出无缝切换主窗口，点击或 `Esc` 可跳过；`--test` 模式自动跳过不影响测试速度）。
- **回归验证**：`scripts/package.ps1`、`TestLauncher`（断言 **1–93**）及全部 8 套回归测试通过；`SECRET_HITS=0`。

## v2.0.0 更新摘要（2027-01-01）

- **读档二次确认框乱码修复**：`patch2.xp3` 合并 `dialog.func` / `dialog.csv`，并恢复 `custom.tjs` 的 `yesnoMatch` 部分匹配；读档时会正确显示「剧本标签位置发生变化。是否仍要继续读取？」等中文提示。
- **Saku 全流程自动任务**：`重打包与还原验证 → 全流程自动任务（Saku）…` 串联预检 → 隔离测试副本 → 由 `.vnproj` 生成并校验 `.vnpatch` → Cx `patch2.xp3` 安装 → 启动、读档并 OCR 验证中文 → 关闭并还原。报告写入 `%LOCALAPPDATA%\VNTranslate\workflow\reports\`。
- **自动验收增强**：确认框截图（`confirm.png` / `confirm2.png`）、最终对话截图 `dialogue.png` 与 OCR 指标落盘到 `auto-verify\reports\`。
- **独立只读审查整改**：Antigravity / Codex 共 35 项意见去重为 27 个处理项（29 个仓库文件），涵盖测试副本保护、GARbro 路径与参数校验、Setup 回滚、Saku Cx 状态校验、Live / XP3 / RapidOcr / Workbook 加固等。
- **实测**：`scripts/build.ps1`、`TestLauncher`（断言 1–92）、8 套回归、`scripts/package.ps1` 通过；完整 Saku 自动任务在 `...\workflow\reports\20270101-060853` 通过，OCR 汉字 8/11（72.7%），`Installed/Restored/GameClosed=True`。
- **兼容性提示**：从 v2.0.0 起，外部工具路径环境变量仅在 `VNTRANSLATE_ALLOW_EXTERNAL_TOOLS=1` 时生效；默认只使用随包 `runtime\`。

## 下载与安装

发布产物位于 `dist\`（校验值见 [dist/SHA256SUMS.txt](dist/SHA256SUMS.txt) 与 [CHANGELOG.md](CHANGELOG.md) 的 `v2.1.1` 段）：

| 文件 | 大小 | SHA256 |
| --- | ---: | --- |
| `VNTranslate-Setup.exe` | 29,558,784 B | `6083D9C9016E2F9628F91801EC84C67EA30FB569D937FA529AB4FB6394FBF513` |
| `VNTranslate-Portable.zip` | 28,951,097 B | `66B6BD68BEBF667182FDDAAD3EC38203D3F5510B3DEB4E662207086084755268` |
| `VNTranslate.exe` | 1,001,984 B | `267495C7D3FCCE436603053458C531F1A6249D6CC6B90B06DB675CEF8E707614` |

**安装 / 升级**：关闭旧版本 → 运行 `VNTranslate-Setup.exe` 选择「是」，安装到 `%LOCALAPPDATA%\Programs\VNTranslate`；再次运行同版本安装包选「否」可卸载（保留用户数据）。便携包请解压到普通目录运行，不要直接在带低完整性沙盒标签的仓库 `dist\` 目录双击启动。v1.9.8 起安装版与便携包都随附 `runtime\`（GARbro、garbro-bridge、krkrxp3；v1.9.10 起含 `garbro_cx_repack.exe`），请保持与主程序相对位置；覆盖升级请完整保留 `runtime\`。发布文件未签名，请核对 SHA256。

## 版本规则（重要原则，全体协作者必须遵守）
- **大版本（`vX.0.0`）**：严格按实际工程完整里程碑定义，须跑通对应真实游戏验收并经**用户明确同意**（2027-01-01 已正式进入 `v2.0.0`；历史 `2.0.0-preview.1~4` 仅作归档，不改写 Git 历史）。
- **小版本（`vX.Y.0`）**：阶段功能改进（一个完整子阶段能力模块并跑通对应验证，经审查及用户确认后再晋升，如已完成的 `v2.1.0` 算法匹配）。
- **次版本（`vX.Y.Z`）**：阶段功能的逐步实现、集成调试、实机校准与缺陷修复（如 `v2.0.2`–`v2.0.5`、`v2.1.1`）。
详见 [AGENTS.md](AGENTS.md) 与 [CHANGELOG.md](CHANGELOG.md)。

## 1.2 – 1.6 新增功能
- **可选 HOOK 文本钩子模式（v1.6.0 · 方案 A，治本推荐）**：接入官方 `Artikash/Textractor v5.2.0`（`scripts/install-hook.ps1` 自动校验 SHA256 安装至 `%LOCALAPPDATA%\VNTranslate\hook\`，不破解/不修改 `.xp3` 游戏文件）。自动识别目标 EXE 位宽（`x86` / `x64`），使用无 BOM UTF-16LE 管道驱动 `TextractorCLI.exe`，过滤 `Console`/`Clipboard` 杂音线程；提供「选择 HOOK 线程」弹窗与手动 `HookCode` 注入，支持按游戏记忆 **正文线程 + 姓名线程**，零截断、零 OCR 符号误差、`<1 ms` 抓取。若杀毒软件误报钩子 DLL，请将组件目录加入信任。
- **OCR 防截断与前缀合并加固（v1.6.0 · 方案 B，零注入兜底）**：《Saku Saku》默认对白范围放宽至 `16,80,92,99`（防右侧 `!`/`」` 切边），动态背景强制放行阈值增至 `12` 周期（约 `2.4 s`）；新增 `IsPrefixContinuation`，6 秒内捕捉到更长的同前缀完整句时直接原地覆盖上一条半句记录，不再产生重复残行。
- **实时游玩体验增强（v1.5.2 – v1.5.9）**：**智能像素判停防打字机半句抢翻**、**纯符号情绪句直通**（`!` / `!?` / `...` / `……` 不再被字母过滤丢弃）、**强化角括号误识修复**（`┌` / `.J` / `!J` / `.!` / `I+大写` 归位为 `「」「」`）、**姓名框残影与心声/旁白精确区分**（无引号纯文本即使姓名框仍在也经 LLM 三分类 `[旁白]/[心声]/[对白]` 校验并保真保留情绪标点，清洗 `cYuma` 前缀噪点）、**主/快译双窗右上角独立 `×` 关闭键**、拖动 + 8 向缩放 + 自动字号铺满 + `Alt+L` 鼠标穿透、`Google gtx`/`MyMemory` 快译窗（`Alt+K`）、SSE 流式译文、系统级全局热键、可视化框选与术语表。
- **离线深度学习 OCR · RapidOCR（v1.5.0）**：可选独立 Python 3.12 虚拟环境 + `rapidocr_onnxruntime`（`PP-OCRv4` 检出/中英识别 + `PP-OCRv5` 日文识别），直接读取彩色原图，显著消除 Tesseract `eng` 因字符集缺失导致的「英文↔符号」乱跳与描边阈值脆弱问题，CPU 单帧约 45–130 ms；`ocr_worker.py` 内置嵌入程序，通过常驻 stdin/stdout JSON 通道保持模型热驻留，崩溃自动重启、退出自动清理。运行 `scripts/install-rapidocr.ps1`（或便携包同目录 `install-rapidocr.ps1`）即可安装至 `%LOCALAPPDATA%\VNTranslate\ocr-rapid\`，卸载仅需删除该目录。
- **吉里吉里 / KAG XP3 封包识别（v1.2）**：检测游戏目录下受保护的 `.xp3` 封包并提示推荐使用窗口 OCR 实时翻译，绝不破解或修改原封包。
- **本地英文 OCR（v1.2）**：`scripts/install-ja.ps1` 同步下载并校验 `eng.traineddata`（保存于 `%LOCALAPPDATA%\VNTranslate\ocr-jpn\tessdata`），在实时翻译页可选“English · 本地”。
- **进程绑定渲染窗口抓图与 DPI 物理像素校准（v1.3 / v1.4）**：按游戏 EXE 路径匹配真实最大有效渲染客户区（解决空主窗口问题）；抓图时线程级切换至 Per-Monitor v2 物理像素再恢复，避免 Windows 缩放导致 1280×720 被截成 853×480。
- **描边白字/彩字预处理与双预览（v1.3 / v1.4.1）**：支持按游戏记忆归一化百分比裁剪范围（`Saku Saku` 默认 `20,82,86,98`）、本地双预览（左原图 · 右实际送入 OCR 的黑白图）与稳定帧防抖；独立「描边增强（彩字/抗背景）」开关不再写死单一游戏，混合路径兼顾纯灰白字防光晕与局部背景色差分离的彩色描边字（粉/蓝/金）及深色无描边底框，并修复 `「」` 误读与句首 `|`→`I` 混淆。
- **独立游戏对白记录与校对锁定（v1.4）**：为每款绑定游戏单独维护 `dialogues/<hash>.vnproj` 与独立 SQLite 记忆作用域；支持“翻译预览文字”单句确认翻译（避免后台持续计费），一键“校对游戏记录”转入校对工作台；已锁定译文优先于缓存与新请求。
- **一致性与错误恢复加固（v1.4）**：切换工程 / 打开记录 / 重启监听前自动 `Flush` 未失焦编辑，杜绝丢失已有修改；`StoreLine` 与 `liveMemory` 严格尊重锁定行；网络请求失败时重置 `last` 允许重试；拦截请求进行中的换源并清空旧会话状态；窗口抓图瞬态失败自动重试最多 3 次；修复「清除已保存的密钥」优先级高于新输入 Key 的交互问题并补充 HTTP `402` 余额不足提示。

## 1.1 游戏库与功能
游戏库支持拖放 EXE、搜索、收藏、按名称/时长/最近启动排序、网格与列表切换。封面使用本地图片路径，重命名只改显示名称。示例图片见仓库 docs/library.png。

### 日语 OCR
安装了可选日语组件的电脑可在实时翻译页选择“日本語 · 本地”，横排对白建议留足边距。其他电脑可在仓库中运行 powershell -NoProfile -ExecutionPolicy Bypass -File scripts/install-ja.ps1，便携包中使用同目录的 install-ja.ps1。脚本从 NuGet Tesseract 5.2.0 和 github.com/tesseract-ocr/tessdata_fast 下载并校验 x64 组件与日语数据，保存到当前用户的 VNTranslate/ocr-jpn，需 VC++ 运行库。识别在本机完成，调用在线翻译时发送识别文本。退出软件后可单独移除该组件目录。

### Ren'Py 8 编译与封装工程
使用可信、有权修改且支持外部 .rpy 的工程副本。关闭游戏，在游戏库选择主 EXE，进入文本提取页点击“启用 Ren’Py 接口”。启动一次游戏再关闭，点击“识别并提取”。确认来源为“Ren’Py 接口”，保存工程、翻译并校对，点击“应用游戏内译文”，再启动游戏。映射按原文匹配，同文不同译将提示冲突。未覆盖的句子保留原文。源资源和封装包不改写。停用时会把接口脚本及相关文件移到游戏根目录下的独立备份目录。此路径使用映射按钮，无需生成 .vnpatch。接口使用引擎加载完成后的对白表和 say_menu_text_filters，无需反编译。已通过官方 SDK 8.6.2 自建脚本、编译文件、归档及发言函数验证，不保证其他版本、字体和自定义脚本效果。
可选测试命令为 powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestRenpy.ps1 -Sdk "SDK目录"。

### 模型与资源规则
翻译设置支持自由组合 **9 种翻译引擎通道** 与 **双向语言方向**：
- **在线 LLM API**：OpenAI 兼容（含 DeepSeek / OpenAI / Ollama / llama.cpp / 硅基流动预设）、Claude Messages（`https://api.anthropic.com/v1`）、Gemini GenerateContent（`https://generativelanguage.googleapis.com/v1beta`），并可独立配置 **采样温度（`0.0–1.5`）**、**请求超时（`5–180s`）**、**流式输出开关**、**翻译风格预设**、**备用模型** 与 **请求上限**。
- **在线翻译引擎**：内置免密钥 **Google 翻译（gtx）** / **MyMemory**、自备密钥 **DeepL API**（Free/Pro 自动识别）、自定义端点 **LibreTranslate**，以及可选安装的 **Python 翻译扩展（`deep-translator`，运行 `scripts/install-online-mt.ps1` 安装至独立 `online_runtime\`）**（支持 Google / MyMemory / PONS / Linguee / LibreTranslate）。
- **离线翻译（Argos 本地 CTranslate2）**：支持 **英→中 / 日→中（自动检测） / 中→英 / 中→日 / 日→英 / 英→日**（`scripts/install-mt.ps1` 支持 `-Japanese` / `-Reverse` / `-All` 按需安装与 SHA256 校验）。
- **语言转换方向与实时页快捷条**：支持 `自动 / 日语 / 英语 / 简体中文 / 繁体中文` → `简体中文 / 英语 / 日语 / 繁体中文` 及一键互换 `⇄`；实时翻译页顶部提供引擎与方向快捷条，切换立即无感热切不断开 `HOOK`；副窗快译支持 `Google` / `MyMemory` / `离线 Argos`。切换服务地址前请保留自己的密钥。非默认语言方向自动隔离 SQLite 缓存键，不破坏历史 `Saku` 中文缓存。Claude 和 Gemini 使用本地模拟接口验证。

“翻译设置 → 适配规则目录”支持放置 UTF-8 JSON 文件，例如
```json
{"Name":"My Novel","Marker":"Story.exe","Files":["assets/story.txt","lang/ja.json"]}
```
当未知引擎或 Unity 无内置提取结果时，将按文件名顺序匹配标记文件并读取明确列出的相对路径。仅限明文 txt、csv、json、ks、rpy，不执行外部插件代码。

## 第一次翻译
在“翻译设置”填写 OpenAI 兼容根地址、模型和密钥。DeepSeek 可填 https://api.deepseek.com 和 deepseek-flash。接口自动追加 /chat/completions，使用非流式文本响应。远程使用 HTTPS，回环地址允许 HTTP。相同地址留空沿用密钥。建议先设置单次运行请求上限，0 表示不限。连接测试、重试操作和翻译均可能收费，计数按尝试次数，token 仅统计服务实际返回的用量。需要限制金额时在服务商后台设置。

“文本翻译”可以直接输入一段文字。缓存按地址、模型、提示词和原文区分。点击“保存校对结果”更新本地记忆。

## 建立汉化工程
1. 游戏库添加可信的本地 EXE。双击可普通启动，统计直接启动的进程时长，每 30 秒保存。退出助手或启动器切换到子进程会停止计时。
2. 选中 EXE 后点击“识别并提取”，或者在“文本提取”手动导入。只处理有权修改的资源。留意跳过的文件和错误详情。
3. “保存工程”创建 .vnproj。重新提取会替换当前列表，需要继续时用“打开工程”。JSON 是可读导出，继续编辑请保留 vnproj。每次保存保留一份 .bak，可复制并改回 .vnproj 打开。
4. 工程术语和设置中的全局术语均按每行 原文=译名 填写。批量续翻仅处理未锁定的空译文，每次向模型发送当前句、角色、前两句和匹配术语。每 10 条保存一次，暂停等待当前请求完成。已缓存结果可恢复。未覆盖的译文需先清空再续翻。
5. 进入“校对工作台”，选择行后编辑，切换行时保存。支持锁定、逐条撤销、按角色、位置和文本筛选、对全工程未锁定译文做字面替换。质量检查会筛出空译、控制符、数字、术语、长度等问题，点击“全部”重置。可导出 Excel 或 CSV，仅编辑 Target 列后导回。按来源位置和原文匹配，锁定行及空白译文不会被导入覆盖。
6. 对支持补丁的引擎，先在游戏副本验证。游戏库选中目标，关闭游戏，在提取页生成 .vnpatch，选择同一补丁安装或恢复。程序校验文件摘要及对白位置，安装时在资源旁保留 .vn-original。请同时保留原始游戏、备份和补丁。恢复遇到二次修改会停止。升级补丁前请先恢复原版。

## 归档浏览器与 GARbro 运行时（v1.9.8）

「内容解包与文本搜索」页的「归档浏览器」为左本地目录、右归档索引/列表视图。左侧**单击**可快速识别的归档（.xp3 / .zip 等）即在右侧打开；**Ctrl/Shift** 多选多个 XP3；**双击**目录进入，双击其他文件交给系统默认程序打开；「批量解包 XP3…」可为多选的每个包在输出目录下建立**与包名同名的子文件夹**。请仅对有权修改的归档使用加密解包、重打包与方案库功能。

- **XP3 加密方式**：右侧「XP3 加密方式（预览 / 解包 / 重打包共用）」可选 `none` / `neko_vol0` / `neko_vol0_steam` / `neko_vol1` / `neko_vol1_steam`。预览、解包选中/全部、重复执行的「批量解包 XP3…」，以及「打包当前文件夹为 XP3…」的加密选项，均沿用当前选择。`none` 下遇到加密条目，预览会提示选择方案，解包会跳过加密条目并在汇总中列出，批量解包含加密条目的包会整包跳过并提示；未知方案请使用 GARbro 方案库。
- **GARbro 方案库**：先在归档浏览器打开一个 XP3，再点顶栏「GARbro 方案库」。可搜索、按加密类型或「全部类型 / 全部加密方案 / 仅无加密方案」筛选，查看方案的加密类型、游戏与方案标题；「自动试探当前列表」对当前可见列表的前 240 个方案调用 `garbro_bridge attempt` 自动试探，可随时取消。选定或试探出方案后，可选择「解包右侧选中项」「解包整个归档」，或仅选定方案。
- **GARbro 通用归档**：XP3 / ZIP 优先使用内置解析（任一内置解析失败且运行时可用时回退 GARbro），7z / rar 等 GARbro 支持的格式直接通过 GARbro 浏览索引、预览与解包（选中或全部）。其他归档请用「选择归档…」的「所有文件（GARbro 自动识别）」打开。
- **运行时**：发布包的 `runtime\` 含 `GARbro`（`GameRes.dll`、`GameData\Formats.dat`）、`garbro-bridge\garbro_bridge.exe`、`krkrxp3\krkrxp3.exe`；`dist\runtime\` 为开发目录下的同一套位置。缺少 GARbro 时，GARbro 通用归档与方案库不可用，标准 XP3 / ZIP 内置浏览与 `none` 打包不受影响；缺少 krkrxp3 时加密重打包不可用。v2.0.0 起，若需用环境变量 `VNTRANSLATE_GARBRO_DIR`、`VNTRANSLATE_GARBRO_BRIDGE`、`VNTRANSLATE_KRKRXP3` 指定外部路径，必须同时设置 `VNTRANSLATE_ALLOW_EXTERNAL_TOOLS=1`；默认只使用随包 runtime。GARbro 的许可与来源见 [docs/THIRD_PARTY_NOTICES.md](docs/THIRD_PARTY_NOTICES.md)，发布包随附其 LICENSE。

## Saku Saku 剧情文本补丁（v1.9.10）

对已解包/可写的 Kirikiri2 游戏，`data\scenario\*.txt` 中的 Saku 风格剧本（`【角色】` 标记 + `@` 指令）可由「文本提取 / 智能发现」识别为块级文本（`Location` 记录起止行）。翻译后导出 `.vnpatch`。

v1.9.10 起，在「重打包与还原验证」点「安装补丁」时，若补丁全部是 `data\scenario\*.txt`，会自动把脚本平铺、按该作 Cx 方案 `Koi ga Saku Koro Sakura Doki` 重打包为 `patch2.xp3`：原有 patch2 先备份为 `patch2.xp3.vn-original`；原本没有 patch2 则创建并记录 `patch2.xp3.vn-created`；「校验并恢复原版」会回滚或移除。不会修改原 `patch.xp3`。旧版 v1.9.9 的直接写 UTF-16LE BOM 场景文件方案不能使该作正确读取，请使用 v1.9.10。实现位于 `ArchiveExternal.cs`（`GarbroCxRepackPath` / `RepackXp3Cx`）与 `Patch.cs`（`IsSakuCxPatch` / `BuildSakuCxPatch` / `InstallSakuCxPatch` / `RestoreSakuCxPatch`），依赖 `runtime\garbro-bridge\garbro_cx_repack.exe` 与 `runtime\GARbro`。

实测（2026-12-31，`G:\SakuSaku_Test_v199` 独立副本）：安装 → 启动 → Load → 存档 1，主对话中文正常（说话人「悠真」）；恢复后备份/哈希复原。v1.9.12 已修复读档二次确认框乱码（`patch2.xp3` 合并 `dialog.func` + `dialog.csv`，共 174 条目），未见异常；未做全程对白/选项/存读档完整验收。请先备份、只处理有权修改的副本；译文需保留 `[...]` 内控制符 / 注音 token 的数量与顺序。

### 全自动验收（v1.9.11）

「重打包与还原验证」新增「全自动验收（Saku）…」：选择原版目录、测试副本目录、`.vnpatch` 后，可按「创建/重建测试副本」从原版 robocopy 出隔离副本并生成 sha256 清单；「安装并全自动验收」会临时安装 Cx 加密 `patch2.xp3`、启动 Saku、自动识别 WARNING/标题/Load 界面并点选存档 1（读档确认需两次点击）、截取对话栏用 RapidOCR 校验中文，完成后自动关闭游戏并按结果还原。失败报告保留在 `%LOCALAPPDATA%\VNTranslate\auto-verify\reports\`，清单在 `auto-verify\manifests\`，设置保存于 `auto-verify\last.json`。测试副本默认 `G:\SakuSaku_AutoVerify_Test`，全程不改原版目录。实测 `G:\SakuSaku_AutoVerify_Test` 从新建到验收通过：OCR「话题的后续……啊，对了」，汉字 8/11（72.7%），success 后自动还原；`G:\SakuSaku_Test_v199` 亦可重跑通过。v1.9.12 起：确认框文案与自动验收截图已修正（`confirm2.png` 只显示中文提示「剧本标签位置发生变化。是否仍要继续读取？」），`dialogue.png` 取最终中文对话栏；新增「全流程自动任务（Saku）…」（`WorkflowOrchestrator.cs`）把副本、补丁、验收串成一步。

### 全流程自动任务（v1.9.12）

在「重打包与还原验证」点击「全流程自动任务（Saku）…」：填原版目录、测试副本、`.vnproj` 和输出 `.vnpatch` 路径，勾选「复用已有测试副本（断点续跑）」可跳过已建副本。流程逐项记录预检 →（复用/创建）隔离副本 → 构建并校验 `.vnpatch` → 自动装入 Cx `patch2.xp3` 并启动读档 OCR → 自动关闭/还原，退出时写 `%LOCALAPPDATA%\VNTranslate\workflow\<时间戳>\workflow-report.json` 与 `workflow-report.md`。原版目录只读；失败/取消不会抹掉旧报告。

## 兼容范围
- Ren’Py 支持 game 下常见单行明文 .rpy 发言、旁白和菜单项，跳过 tl、cache 和 saves。保留转义，复杂脚本需人工检查。支持差异补丁，含冲突引号或不匹配标签的行会被拒绝。编译或封装工程见上方接口说明。
- RPG Maker MV/MZ 支持 www/data 或 data 下的地图、公共事件和战斗事件，提取 401、405、102。补丁会重新序列化 JSON，请验证插件行为和排版。
- TyranoScript/KAG 支持常见目录的简单 .ks 纯文本行，跳过脚本块并去掉行内标签，仅供翻译。Unity 仅识别 UnityPlayer.dll，可手动导入明文本地化资源。
- 通用 TXT 逐行，CSV 逐非空单元格含表头，JSON 提取所有字符串值。建议 UTF-8，单文件最大 32 MB。通用导入不直接生成游戏补丁。

## 实时翻译
在“实时翻译”中选择可信的 UTF-8 对白文件，或选择已安装的 OCR 语言并拖动框选屏幕，Esc 取消。OCR 仅在本机识别，识别出的文字可能发送到已配置的模型。保持区域不被窗口覆盖，切换应用前停止监听。日语识别可使用独立组件或 Windows 日语 OCR 包。

“开始监听”约每 650 ms 读取一次文件末行或屏幕区域，处理请求期间不并发抓取。也可在游戏库选定游戏后使用“翻译启动”，直接进程结束时停止。先匹配当前工程的同文译文，再查本地缓存，最后请求 API。快速推进可能漏行，同文不同义需核对。F8 在主窗口切换双语，F9 进入纠错，双击悬浮窗也可切换。纠错写入本地记忆，工程锁定译文仍优先。OCR 模式请手动打开悬浮窗并移出识别区域。

对自有 Ren’Py 开发工程，可将“导出 Ren’Py 接口”保存到 game 目录，重新启动。需要引擎支持 config.say_menu_text_filters 并允许写入 game。它输出最新一句到同目录 vntranslate_dialogue.txt。移除时关闭游戏，移走该接口和对应编译缓存。实时显示使用独立窗口，原生对白替换使用离线补丁。

## 本地数据与开发
%LOCALAPPDATA%\VNTranslate 下 profile.xml 用 Windows 当前用户 DPAPI 保护密钥。其他配置、translations.db、术语、原文、译文、备份及工程历史是明文。不要把它们上传。安装包不携带用户配置。

源码位于 src，阶段计划在 docs/PLAN.md。使用系统 Framework64 编译器和 Windows Runtime 元数据。开发目录的归档运行时位于 `dist\runtime\`（GARbro / garbro-bridge / krkrxp3），安装版与便携包同样随附 `runtime\`。在仓库根目录依次运行以下 Windows PowerShell 命令。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/package.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestApi.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestExtraction.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestLauncher.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestOcrSuite.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestSakuSaku.ps1 -GameExe "F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe"
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestSakuSakuWindow.ps1 -GameExe "F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe"
```

注意：`TestSakuSaku.ps1` 验证引擎识别、物理像素裁剪与游戏字体样例；`TestSakuSakuWindow.ps1` 校验真实游戏窗口对白区抓图及 `OutlinedText` 英文 OCR 指标（不打印、不提交任何游戏对白文本或画面）。若通过 Microsoft Store / MSIX 包装应用（如 Codex）运行，Windows 会将 `%LOCALAPPDATA%\VNTranslate` 重定向至应用 `LocalCache`；直接双击本程序时会读取真实 `%LOCALAPPDATA%\VNTranslate`。

测试使用临时目录、模拟 API、样例资源与独立测试进程，OCR 测试需要 zh-Hans-CN（安装 `ocr-jpn` 后自动附加英文与日语 OCR 验证）。未在商业游戏及所有 Windows 版本上做兼容性认证。
