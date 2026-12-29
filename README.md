# 视觉小说翻译,补丁及校对整合软件开发

VNTranslate 1.1.0 · Windows 10/11 x64，.NET Framework 4.8.1，Windows SQLite 和系统 OCR。

## 启动
直接运行 dist/VNTranslate.exe，或解压 VNTranslate-Portable.zip。安装版运行 VNTranslate-Setup.exe，选择“是”安装至当前用户的 Programs 目录并创建开始菜单快捷方式。再次运行同版本安装包选择“否”可卸载，保留用户数据。发布文件未签名，SHA256SUMS.txt 可用于核对下载完整性。关闭旧版本后再更新。

## 1.1 游戏库与新功能
游戏库支持拖放 EXE、搜索、收藏、按名称/时长/最近启动排序、网格与列表切换。封面使用本地图片路径，重命名只改显示名称。示例图片见仓库 docs/library.png。

### 日语 OCR
安装了可选日语组件的电脑可在实时翻译页选择“日本語 · 本地”，横排对白建议留足边距。其他电脑可在仓库中运行 powershell -NoProfile -ExecutionPolicy Bypass -File scripts/install-ja.ps1，便携包中使用同目录的 install-ja.ps1。脚本从 NuGet Tesseract 5.2.0 和 github.com/tesseract-ocr/tessdata_fast 下载并校验 x64 组件与日语数据，保存到当前用户的 VNTranslate/ocr-jpn，需 VC++ 运行库。识别在本机完成，调用在线翻译时发送识别文本。退出软件后可单独移除该组件目录。

### Ren'Py 8 编译与封装工程
使用可信、有权修改且支持外部 .rpy 的工程副本。关闭游戏，在游戏库选择主 EXE，进入文本提取页点击“启用 Ren’Py 接口”。启动一次游戏再关闭，点击“识别并提取”。确认来源为“Ren’Py 接口”，保存工程、翻译并校对，点击“应用游戏内译文”，再启动游戏。映射按原文匹配，同文不同译将提示冲突。未覆盖的句子保留原文。源资源和封装包不改写。停用时会把接口脚本及相关文件移到游戏根目录下的独立备份目录。此路径使用映射按钮，无需生成 .vnpatch。接口使用引擎加载完成后的对白表和 say_menu_text_filters，无需反编译。已通过官方 SDK 8.6.2 自建脚本、编译文件、归档及发言函数验证，不保证其他版本、字体和自定义脚本效果。
可选测试命令为 powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestRenpy.ps1 -Sdk "SDK目录"。

### 模型与资源规则
翻译设置可选择 OpenAI 兼容、Claude Messages（https://api.anthropic.com/v1）和 Gemini（https://generativelanguage.googleapis.com/v1beta）。切换服务地址前请保留自己的密钥。备用模型可留空，填写后主模型返回 HTTP 429 或 5xx 时向同一地址重试一次，可能额外计费，受请求上限约束。连接测试只测试主模型。Claude 和 Gemini 使用本地模拟接口验证。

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

源码位于 src，阶段计划在 docs/PLAN.md。使用系统 Framework64 编译器和 Windows Runtime 元数据。在仓库根目录依次运行以下 Windows PowerShell 命令。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/package.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestApi.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestExtraction.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tests/TestLauncher.ps1
```

测试使用临时目录、模拟 API、样例资源与独立测试进程，OCR 测试需要 zh-Hans-CN。未在商业游戏及所有 Windows 版本上做兼容性认证。
