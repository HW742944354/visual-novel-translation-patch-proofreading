# 视觉小说翻译,补丁及校对整合软件开发

VNTranslate v0.4.0 · Windows 10/11 x64，使用系统 SQLite 和 .NET Framework 4.8.1。路线图见 [PLAN.md](docs/PLAN.md)。

## 目录和入口
- dist/VNTranslate.exe 为可运行版本。源码和界面在 src，构建脚本在 scripts，独立测试在 tests，计划在 docs。
- 游戏资源、提取结果和个人配置请放在工程之外。

## 提取对白
在游戏库添加并选中游戏主程序，点击「识别并提取」。无需启动游戏。也可在「文本提取」多选文件导入。选中行查看全文，点击「送至文本翻译」后再手动翻译。扫描本身不联网，不修改游戏文件。再次导入会替换当前列表。关闭前可导出 JSON 到新文件，包含来源、角色、原文及错误详情，手动导入会带绝对路径。

- Ren'Py 扫描 game 下明文 .rpy，跳过 tl、cache 和 saves。按行识别常见角色发言、旁白和菜单项。保留脚本转义，复杂语句可能漏提或误提，不解析 .rpa 和 .rpyc。
- RPG Maker MV/MZ 识别 www/data 或 data 下的地图、公共事件和战斗事件，提取 401 对白、405 滚动文字和 102 选项，保留控制符。无核心脚本时依据 System.json 推断系列。
- 手动导入 TXT 按行、CSV 按非空单元格（含表头）、JSON 按字符串值读取。通用 JSON 会包含非剧情字段。建议使用 UTF-8，单文件最大 32 MB。

## 翻译一段文字
1. 双击 dist\VNTranslate.exe，打开「翻译设置」。填写服务商提供的 OpenAI 兼容 API 根地址（含版本路径，例如 https://api.openai.com/v1）、模型名称、密钥和翻译偏好。程序自动追加 /chat/completions。支持返回非流式 choices[0].message.content 的接口。本机 HTTP 服务可以不填密钥，远程服务须使用 HTTPS。
2. 点击「保存并测试连接」。程序发送短消息 ping，收到非空文本即通过。测试及翻译可能计费。请确认服务地址可信，避免在地址或提示词中填写密钥。
3. 在「文本翻译」输入日语或英语，点击「翻译」。缓存未命中时向指定服务发送原文和翻译偏好。可编辑译文后点击「保存校对结果」。相同地址、模型、偏好及原文直接复用本地结果。修改原文或保存不同模型设置前，请先保存校对结果。
4. 游戏库支持批量添加本地 EXE，双击游戏或点击启动按钮。校对工作台提供三行独立示例，支持锁定和自动保存。游戏内取词和补丁生成尚未接入。

## 游戏计时
选择可信的游戏主程序。助手使用 EXE 所在目录启动游戏，按路径保存启动次数、上次启动时间和累计时长。运行时每秒更新，每 30 秒和进程结束时保存。移出列表后添加相同路径可恢复记录。

仅跟踪直接启动的进程，启动器退出后另开的子进程不会计时。退出助手后停止记录，游戏继续运行。可最小化助手保持计时。请勿同时运行多个助手实例。

DeepSeek 兼容接口可填写 https://api.deepseek.com 和 deepseek-flash。

## 数据与安全
使用单实例。%LOCALAPPDATA%\VNTranslate 下的 profile.xml 保存设置、游戏和示例，.bak 是上一次保存的副本。密钥用 Windows 当前用户 DPAPI 保护，切换地址时不沿用旧密钥。清除密钥后备份中可能仍有旧密文。translations.db 以明文保存原文、译文、地址、模型和提示词。请勿上传这些文件。

## 编译与离线测试
关闭程序后在工程目录运行 PowerShell。使用系统 Framework64 编译器，无第三方包。测试在临时目录使用独立配置和数据库，模拟本机服务，不访问外部模型。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\TestApi.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\TestLauncher.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\TestExtraction.ps1
```

测试覆盖设置持久化、示例锁定、人工修订、SQLite 缓存、请求路径与鉴权、中文响应及 HTTP 401。
