# VNTranslate 0.1.0

Windows x64 桌面原型。双击 VNTranslate.exe，运行环境为 .NET Framework 4.8.1。路线图见 [PLAN.md](PLAN.md)。

1. 游戏库可登记本地 EXE 路径，移出列表不会删除文件。尚不启动游戏。
2. 打开《雨后的车站》试用三条示例对白。选中一行，修改译文，保存并下一条。锁定后需解锁才能修改。换行选择或退出时保存。示例不读取或修改游戏。
3. 翻译设置保存服务地址、模型名和翻译偏好。当前不联网，不要输入密钥。配置和示例保存在 %LOCALAPPDATA%\VNTranslate\profile.xml，.bak 是上一次保存的副本。请单实例使用。

## 构建和验证
关闭程序后在工程目录运行 PowerShell 命令。构建脚本调用系统 Framework64 编译器，无第三方包。测试使用临时目录。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
(Start-Process .\VNTranslate.exe -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru).ExitCode
```

退出码 0 表示测试通过。版本标签保留源码和对应可执行文件。下一版计划接入真实翻译请求与 SQLite，后续按需加入 Python 工作进程。
