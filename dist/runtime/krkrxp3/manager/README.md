# KiriKiri 工坊 · 归档文件管理器（v2.3）

KiriKiri 的桌面工具箱：像文件管理器一样浏览磁盘、打开 XP3 或 ZIP 等 GARbro 支持的归档、看目录树、预览、选择解包、重新打包；同一窗口里还能按类型查 GARbro 的 951 条 XP3 解密方案并自动试探，或打开 BlueKiri 文本工具做 `.ks` 拆分/回填。

## 启动

- **推荐**：双击 `..\..\release\KiriKiri工坊.exe`（单文件，免 Python；首次启动解压需要几秒）。也可把 `.xp3` / `.zip` 等归档拖到 exe 上。
- 源码：双击本目录的 `启动 KrkrXP3 文件管理器.bat`，或 `pythonw.exe krkrxp3_manager.py [可选归档路径]`。
- 源码方式需要 Python 3.12（自带 Tk 8.6）；单文件 exe 自带运行时。

## 界面（v2.3）

- 顶栏按钮：`文件管理` / `GARbro 方案库` / `BlueKiri 文本工具` / `刷新本地目录`；右侧 `使用说明` / `关于`。旧“文件/工具/查看/帮助”菜单栏与左侧大侧栏已移除，相关功能不再有第二套入口。
- 选文件：顶栏 `选择文件…` 打开系统文件选择器（默认筛选 `*.xp3;*.zip;*.7z;*.rar;*.dat;*.bin;*.img;*.pak;*.arc;*.xp;*.ks;*.scn;*.exe` 及常见归档扩展名，另有 `所有文件`）；`选择文件夹…` 用系统目录选择器直接跳转。窗口启动参数也接受任意归档。
- 左栏：本地文件浏览（地址栏、上一级、主目录）。双击文件夹进入；**单击 `.xp3` 等归档（按 `QUICK_OPEN_ARCHIVE_EXTS`，排除 exe/dat/bin/ks/scn 等）会自动在右栏打开读取目录**；`Ctrl` / `Shift` 单击表示多选（只加选、不切换归档）；双击仍可打开。双击其它文件用系统默认程序打开。选中的文件夹可用左下角 `打包当前文件夹为 XP3…` 直接打包（按钮固定在底部，始终可见）。**打开归档时左栏会自动跳到归档所在目录并选中该文件**。
- 右栏：归档目录树（原始大小 / 压缩后 / 是否加密 / 时间），标题显示 `XP3 归档` 或 `ZIP 归档 · GARbro` 等；支持筛选、表头排序、`展开全部`/`折叠全部`。
- 预览：文本（UTF-8/UTF-16/GB18030/Shift-JIS 等）与 PNG/GIF；通用归档的预览内容由 GARbro bridge 解到临时目录后读取。
- 解包选中：选文件或文件夹（可多选）→ 选输出目录。XP3 由 `xp3_format.py` 解出并支持所选加密方式；通用归档由 GARbro bridge 用空 scheme 的默认选项解出。解包全部对 XP3 走 `krkrxp3.exe -m extract`，对通用归档走 GARbro bridge。
- **批量解包多个 XP3（v2.3）**：在左栏 `Ctrl` / `Shift` 多选 `.xp3` 后点右侧 `批量解包 XP3…`（没有多选就弹出可多选的文件选择器）→ 选输出根目录。每个归档解到与其原文件名一致的子目录（`data.xp3` → `输出\data\`），不会混在一起。会预先检查各归档加密条目：无加密强制 `none`，有加密但当前选 `none` 时拦截提示；已有非空同名目录会确认；进度/日志实时更新，完成后统计成功与失败数量并可打开输出目录。仅 XP3 支持批量，通用归档请用当前归档的“解包全部”。
- 通用归档（v2.2）：非 `.xp3` 归档自动由 GARbro 识别（是否支持取决于 GARbro 格式库；实测 ZIP 成功）。通用模式支持目录树、筛选、预览、选中解包、全解、导出 CSV；不支持重新打包，也不弹 XP3 方案窗。
- GARbro 方案库：调用 `..\..\garbro-bridge\garbro_bridge.exe`，951 条方案（53 种算法类，497 条带加密）；可按类型下拉、关键词、表头排序；可解选中项或全部。`自动尝试当前列表` 按魔数/文本特征最多尝试 240 条，命中后自动继续解包；Saku Saku 的 140 个 CxEncryption 候选约 4.3 秒命中。
- **BlueKiri 文本工具**（独立 Toplevel，4 个交互式标签页）：
  1. 拆分 `.ks` → `_text.txt` + `_script.txt`（文本行换成 `$$` 占位）
  2. 回填 `.ks` → 按 `$$` 用译文填回，生成 `krkr_output.ks`
  3. TL 读取 → 中文/英文逐行配成对照文件
  4. TL 回填 → 从 TL 对照的回填 script 生成译文 `.ks`
  第 7 个占位项没放入界面；旧的内嵌命令行控制台已删除。
- 重新打包：`..\..\krkrxp3\krkrxp3.exe -m repack`，可选加密方式、flatten、save-timestamps、omit-path-terminators。
- 导出清单：当前归档所有安全条目导出 CSV。
- 安全保护：拒绝 `..`、绝对路径、超长路径（组件 >240 字节 / 总路径 >1024 字节）；Saku Saku 的版权提示长文件名会被列为“隐藏 1 条”，不会解出。

## 后端与限制

- `krkrxp3.exe` 负责“解包全部”、多 XP3 批量解包和“打包”；原生支持 `none` / `neko_vol0` / `neko_vol0_steam` / `neko_vol1` / `neko_vol1_steam`。
- GARbro 后端由 `garbro_bridge.exe` 提供（.NET Framework 4.8 + `GARbro\GameRes.dll` + `ArcFormats.dll` + `GameData\Formats.dat`）；提供 951 条 XP3 加密方案和通用归档识别/解包，只读，不修改原归档。
- 加密归档打开后若下方加密方式还是 `none`，解包前会阻止；请先选对。
- XP3 选择性解包用内置 `xp3_format.py`，全量解包与打包用 krkrxp3；GARbro 用于 XP3 方案库和通用归档（非 XP3）的只读浏览/解包。
- 通用归档只走 GARbro 的默认解包选项（bridge `list <path> ""` / `extract <path> <out> ""`）；需要指定特定加密方案时通常说明该格式应按 XP3 路径处理或使用 GARbro 独立 GUI。
- 路径可用环境变量 `KRKRXP3_EXE` / `GARBRO_DIR` / `GARBRO_BRIDGE` 覆盖；单文件 exe 下默认使用 `sys._MEIPASS` 内打包的副本。

## 已验证

- `test.xp3`（3 条）打开、筛选、预览、CSV 导出、选中解包、全量解包、重新打包：通过。
- Saku Saku `data.xp3`：8088 条 = 8087 条安全加密条目 + 1 条隐藏版权提示长文件名。
- GARbro 桥接：951 条方案（53 种/497 加密）可筛选；Saku Saku 用 `Koi ga Saku Koro Sakura Doki`（CxEncryption）经桥接解出 3/3 个测试条目；`attempt` 对 140 条 Cx 候选约 4.2 秒命中。
- v2.1 源码：`py_compile` 通过；新版 BlueKiri 四个纯函数已做 roundtrip/对照测试；顶栏按钮与 4 个标签页界面（PrintWindow）检查通过。
- v2.1 单文件 exe：从 `release\KiriKiri工坊.exe` 启动约 3.3 秒（Saku 参数），成功打开 8087 条目录树；点击顶栏打开 `GARbro 加密方案库`（951 条）和 `BlueKiri 文本工具` 窗口，均已截图确认。
- v2.2 通用归档：`C:\Windows\TEMP\gtest.zip`（2 条）经 `open_any_file` 打开为 `ZIP 归档 · GARbro`；列表、筛选、`预览`、`解包选中`（hello.txt）、`解包全部`（hello.txt + sub\x.txt）、`导出清单` 全部通过；`garbro_extract` 在通用模式不弹 XP3 方案窗；Saku 仍 8087 safe / 1 hidden。真实文件选择器（`#32770`，标题“选择文件（XP3 / ZIP 等归档，GARbro 自动识别格式）”）和选择文件夹都能打开；打包按钮 `mapped=1` 可见。
- v2.3：`km_v23_functional.py` 全通过——单击 alpha.xp3 后 140ms 自动读取（hello.txt / sub/inner.txt）；Ctrl 单击 beta.xp3 不切换；双击仍打开；多选 alpha.xp3 + beta.xp3 批量解出 `alpha/hello.txt`、`alpha/sub/inner.txt`、`beta/world.txt`；同名目录覆盖确认生效；未多选时走多文件选择器；加密归档（gamma.xp3，neko_vol0）在 `none` 下被拦截、切换到 neko_vol0 后成功解出；v2.2 全量回归通过。布局修复后默认 1280×820 窗口中的 `预览 / 解包选中 / 解包全部 / 批量解包 XP3 / 导出清单` 与加密下拉均 `mapped=1`。
- 2026-12-31 v2.3。

## 文件

- `krkrxp3_manager.py`：Tkinter 主程序（约 2440 行）。
- `bluekiri_gui.py`：BlueKiri 文本工具的 4 个表单标签页与纯函数实现。
- `xp3_format.py`：按 krkrxp3 的 Go 实现移植的 XP3 索引解析/解包/加密模块。
- `kirikiri.ico` / `kirikiri.png`：应用图标。
- `..\..\garbro-bridge\garbro_bridge.cs` / `garbro_bridge.exe`：GARbro C# 桥接（`schemes` / `suggest` / `list` / `extract` / `attempt`）。
- `启动 KrkrXP3 文件管理器.bat`、`launch_krkrxp3_manager.vbs`：源码版备用启动。
- `..\..\release\KiriKiri工坊.exe`：单文件发布版本（PyInstaller 6.22.3，`--onefile --windowed`）。
- 仓库根 `README.md` 有重新打包命令；`工具使用说明.md` 有完整用法。

## 给后续维护者

- 所有长任务都在后台线程，通过 `self._events` 队列回到 Tk 主线程；不要直接从后台线程更新控件。
- 不要在 `extract_entries` 的解压路径外自行拼接条目路径；只使用 `xp3.safe_entries()` 过滤后的条目。
- 修改 `xp3_format.py` 后，至少跑一遍 `test.xp3` 的解包/打包对比和 Saku 索引计数。
- 修改 GARbro 的 GameRes.dll/ArcFormats.dll 或 GARbro 目录后，用 GARbro 方案窗筛 `Koi ga Saku` → 选 CxEncryption → 解一个文件确认桥接仍可用。
- 单文件构建：在 `tools\` 运行根 README 里的 PyInstaller 命令，`--add-data` 源路径用绝对路径；输出到 `release\KiriKiri工坊.exe`。
