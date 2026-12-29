# 本地视觉小说抽查与实机验收

本次从同一 Steam 库按格式有目的选取 20 款，未随机抽样。tests/TestLibrarySurvey.ps1 -Library <common目录> 调用应用扫描器并统计 XP3 索引。结果不能推断整个市场比例。

- 8 款 XP3 中，Saku、MaitetsuLastRun、monohe、tsukikage 有保护标记。ATRI、CrossConcerto、PureStation 无法解析，不归为受保护。《三色绘恋》无标记。
- 另外 12 款按目录与文件特征分为 Unity 4、Ren’Py 2、PCK 4、ARC 与 NPK 各 1。目录扫描直接返回对白均为 0。无法判定是否加密，打包或编译不等于加密。未修改安装目录。
- 《三色绘恋》data.xp3 和 append_animate.xp3 在隔离副本实测提取 202 + 1 个 KS，201 个带 BOM 的 UTF-16LE，2 个旧编码文件显式选择 cp932，后者也能按 GBK 解码，语义须人工校验。仅在 CLI extract 追加 --legacy cp932 或 --legacy gbk。保留 scenario-encodings.json。未改译的 203 份脚本回封再读编码及 Adler32 一致，不能等同于真实汉化运行通过。共扫描 98111 个候选片段，包含非对白。
- Saku 历史工程副本取前三条，TestAlignedPatch.ps1 -Project <副本> -GameExe <路径> -Online 各返回 3 条离线、3 条 DeepSeek，助手审校后单独导出了 3 条锁定字幕并回读。没有覆盖原工程，未安装。JSON 是助手映射，非游戏原生补丁。不提交用户原文、截图、模型配置和工作副本。
- 新采集用 tests/TestRealHook.ps1 -GameExe <已运行游戏> -OutputDirectory <不存在的私有目录>，等待 120 秒，需要正常推进对白。只在有真实文字时生成 capture.vnproj。进程启动不证明正文命中。
