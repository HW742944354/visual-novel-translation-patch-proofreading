# 龙龙工作交接 · Saku Saku / v1.5.0（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.5.0`），逐步迭代与修复用第三位次版本（`v1.5.x`）。

## 已完成
- v1.2.0 `d4556e8`（XP3 + 英文 OCR）、v1.3.0 `20ed128`（渲染窗口定位 + 裁剪记忆 + 预览/稳定帧）、v1.4.1 `1f584d0`（混合路径描边 OCR + 双预览）、v1.4.2 `9cabab0`（独立 `.NET 4.x` 强制 TLS 1.2/1.3）、v1.4.3 `41b5003`（抗高饱和/重阴影 + 模糊去重 + 语境/大模型纠错）。
- **`v1.5.0`（RapidOCR 离线深度学习 OCR，方案 3）**：
  - 安装独立 Python 3.12 虚拟环境于 `%LOCALAPPDATA%\VNTranslate\ocr-rapid\venv`（`rapidocr_onnxruntime==1.4.4`，`onnxruntime 1.32.0`）与 SHA256 校验的 `PP-OCRv5` 日文识别模型 `ch_PP-OCRv5_rec_mobile.onnx`。
  - 新增 `src/ocr_worker.py`（内置为 `.exe` 嵌入资源）与 `src/RapidOcr.cs`（UTF-8 JSON 行常驻通信、崩溃重启、退出清理）。
  - 混合模型：`RapidOCR · 离线中英`（`PP-OCRv4 det + rec`，含 `「」é…—`，直读彩色原图，实机置信度从 Tesseract `73` 跃升至 **`97.9%` / `51–130 ms`**）+ `RapidOCR · 离线日文`（`PP-OCRv4 det + PP-OCRv5 rec`，18,383 字库，合成描边日文带图标 `100%` / `99.5%`）。
  - 接入 `Ocr.cs`、`GameCapture.cs`、`Live.cs`、`App.cs`、`Shell.xaml`、`Setup.cs`、`scripts/build.ps1`、`scripts/package.ps1` 与 `scripts/install-rapidocr.ps1`；已将本机 `profile.xml` 中《Saku Saku》的默认 OCR 切换为 `RapidOCR · 离线中英`（留存备份）。
  - 扩展 `TestOcrSuite.ps1`、`TestSakuSakuWindow.ps1`（`-Engine Auto|Rapid|Tesseract`）与 `Features.cs`（40/41 号断言）。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 继续在《Saku Saku》多场景（动态背景、重阴影、彩字、选项、`「」`、长句换行）实机检验 `v1.5.0` 的 `RapidOCR · 离线中英` 准确度、耗时与模糊去重效果；如有细节误识按 `v1.5.1` 迭代。
2. 长期路线见 `CHANGELOG.md`：`v1.6.0` 无边框穿透悬浮窗/全局热键/多帧像素投票 → `v1.7.0` 完整汉化补丁实战闭环 → `v1.8.0` 日语游戏实机与稳定性 → 两条主线完成后晋级 **`v2.0.0`**。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
