# 龙龙工作交接 · Saku Saku / v1.4.3（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.4.0`），逐步迭代与修复用第三位次版本（`v1.4.1`–`v1.4.3`）。

## 已完成
- v1.2.0 `d4556e8`（XP3 + 英文 OCR）、v1.3.0 `20ed128`（渲染窗口定位 + 裁剪记忆 + 预览/稳定帧）、v1.4.1 `1f584d0`（混合路径描边 OCR + 双预览 + 版本规范）、v1.4.2 `9cabab0`（独立运行 `.NET 4.x` 强制 TLS 1.2/1.3，实机已连续翻译 15 句）。
- **`v1.4.3`（抗高饱和/重阴影、模糊稳定帧去重与语境/大模型 OCR 纠错，已同步 GitHub）**：
  - 实机诊断发现 15 行对白中 8 行含异常符号（`(/ |)` 破损角括号致第 3/4 行重复计费、`€`/`%` 等背景噪点、重阴影与高饱和背景干扰、动态画面闪烁卡死）。
  - `src/OutlinedText.cs`：深底切换阈值 `>72%`、彩字路径限制为高亮度粉彩文字（`lv>=155, max>=200, ch<=135`）过滤霓虹背景色块、增强 `Normalize`（`/(|` 破损角括号与背景符号清理，保留 `é`、`[tag]`、`(...)`）、新增 `EditDistance`/`Similarity`/`OddPenalty`。
  - `src/GameCapture.cs` / `src/Japanese.cs`：低置信度（`<78`）自动重阴影参数二次回退择优。
  - `src/Live.cs`：模糊稳定帧（`dist<=2` & `sim>=0.88` 择优）、相似行去重复用（`dist<=2` & `sim>=0.90`）、抓图瞬态重试增至 5 次、实时请求附带**前 2 句语境 + 匹配术语 + 大模型 OCR 静默纠错提示**（不改 SQLite 缓存键）。
  - 验证：`scripts/package.ps1`、`TestOcrSuite.ps1` **11/11 全过**（霓虹高饱和 `95`、重阴影 `95`、`「」` `77`、`crop.png` `94`）、`TestApi`、`TestExtraction`、`TestLauncher`（含 33–39 断言与中/英/日 OCR，热缓存 `0.024 ms`）全部通过。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 启动 `sakusaku.exe` 与最新版 `dist/VNTranslate.exe`（`1.4.3`），测试动态画面过渡、高饱和/重阴影背景、破损引号与连续剧情下的翻译准确度与相似去重效果；如有新样本问题按 `v1.4.4` 小步修复。
2. 长期路线见 `CHANGELOG.md`：`v1.5.0` 无边框穿透悬浮窗与全局热键 + 像素级多帧投票 → `v1.6.0` 完整实时语境/术语管理 → `v1.7.0` 完整汉化补丁实战闭环 → `v1.8.0` 日语游戏实机与稳定性 → 两条主线完成后晋级 **`v2.0.0`**（`v3.0.0` 再考虑接入可选 Python 工作进程 + PaddleOCR/MangaOCR 离线模型）。
3. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
