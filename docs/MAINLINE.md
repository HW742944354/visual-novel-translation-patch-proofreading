# v1.8.6 分章构建与文件验收

使用 Windows PowerShell 5.1、Python 3.12、已安装的中英与英日离线模型。先在普通用户可写的独立副本中运行 scripts/package.ps1。游戏输入只读，输出必须是独立目录。指定与序章相同版本的 data.xp3 和 append_animate.xp3 所在目录。

```powershell
$base = Join-Path $env:LOCALAPPDATA VNTranslate
$settings = @{
 GameDir = 'F:\SteamLibrary\steamapps\common\Tricolour Lovestory'
 PrologueDir = "$base\sanse-ja-prologue-185"
 OutputDir = "$base\sanse-ja-186"
 Workers = 4
 Threads = 4
}
.\scripts\build-mainline.ps1 @settings
```

可先加 -VerifyPrologueOnly 校验序章。输出目录保留原文与检查点，不得上传。已完成分片会在合并时校验哈希。未完成分片可从 project.vnproj 续跑，遇到未清理的安装或半成品时先移走该分片目录再重做。已发布 release 不覆盖。不同工具或模型版本请使用新目录。

| 范围 | 选中 | 改译 | 保留 |
| --- | ---: | ---: | ---: |
| 序章 | 1268 | 1241 | 27 |
| 第一章 | 6322 | 6170 | 152 |
| 第二章 | 5875 | 5745 | 130 |
| 第三章 | 6188 | 6047 | 141 |
| 第四章 | 8190 | 7969 | 221 |
| 第五章 M | 10284 | 10082 | 202 |
| 第五章 W | 7623 | 7481 | 142 |
| 冬季支线 | 653 | 629 | 24 |
| 总计 | 46403 | 45364 | 1039 |

按位置独立统计，英文目录排除。未改译包括 1014 条无效输出、14 条输入过长、10 条候选未通过校验及 1 条无错误码的未变化行。候选被拒后保留原文。未做全量人工校对。

合并逐项检查输入版本、分章位置、目标内容和输出 SHA256。在独立副本安装 mainline.vnpatch 后封装 patch5.xp3，重解包核对 81 个文件及 45364 个位置。卸载后 204 文件清单一致。另复制一份游戏文件，排除存档和序章覆盖包，添加新包、比对哈希并移除，371 文件清单一致。两种补丁是替代安装路径，不要叠加。

runtimeTested=false。下一步仅在独立副本中放置覆盖包，先核对启动目录和实际加载，再检查日文字形、断行、对白、选择分支及存读档。不要写入原游戏或用真实存档做试验。
