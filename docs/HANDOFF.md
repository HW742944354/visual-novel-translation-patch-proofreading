# 龙龙工作交接 · Saku Saku / v1.6.0（v2.0 里程碑推进中）

用户要求以 F:\SteamLibrary\steamapps\common\Saku Saku\sakusaku.exe 实机测试并迭代，之前已授权 GitHub 私有仓库同步，低于 10% 先交接。**版本规则**：未同时完整跑通「实时翻译一部完整游戏」与「制作并验证一款真实游戏的完整汉化补丁」前，不上 `v2.0.0`；阶段改进用第二位小版本（`v1.6.0`），逐步迭代与修复用第三位次版本（`v1.6.x`）。

## 已完成
- v1.2.0 – v1.5.9（RapidOCR PP-OCRv4/v5、智能像素判停、无边框穿透/8向缩放/独立 `×` 关闭键、全局热键、SSE 流式、固定译名、自动字号、快译窗、三色徽标、角括号与纯符号情绪句直通）。
- **`v1.6.0`（HOOK 双通道引擎 + OCR 防截断前缀合并）**：
  - 已从 GitHub 官方源下载并安装 `Artikash/Textractor v5.2.0` 至 `%LOCALAPPDATA%\VNTranslate\hook\textractor\`（SHA256 `3EFDCF390261FCFB6A44220113C68B06EBA22A3EF441AC618208238B52EE7974`），实机确认 `sakusaku.exe` 为 **`x86` 32 位**且 `TextractorCLI.exe` 成功附加。
  - 新增 `src/HookEngine.cs`（自动 PE 位宽识别、无 BOM UTF-16LE 管道、过滤 `Console`/`Clipboard`、`120 ms` 防抖、「选择 HOOK 线程」弹窗 + `HookCode` 手动注入、按游戏记忆 `HookTextKey`/`HookSpeakerKey`）与 `scripts/install-hook.ps1`（已加入便携 ZIP）。
  - OCR 防截断加固：《Saku Saku》默认与本机 `profile.xml` 对白范围放宽为 `16,80,92,99`（留存备份 `profile.xml.before-v160`），`movingTicks` 兜底提高至 `12` 周期，`Transcript.cs` 新增 `IsPrefixContinuation` 6 秒内原地替换半句残行。
  - `Features.cs` 新增 61–63 号断言。
- 原始存档备份在 Codex `LocalCache\Local\VNTranslate\testing\SakuSaku-120\before` 与 `G:\游戏相关\Playnite\Backups\F_steam_orphan_saves_20261229\F_sakusaku\savedata`。

## 下次按顺序进行
1. 打开《Saku Saku》实测 `v1.6.0` 的 **HOOK 模式**：点「HOOK 模式（Textractor）」→ 推进一句对白 → 点「选择 HOOK 线程」→ 分别绑定正文线程与姓名线程 → 开始监听（对比零截断/零错字/精准姓名效果！），如遇杀软拦截需加信任目录 `%LOCALAPPDATA%\VNTranslate\hook\`。
2. 如 OCR 模式仍用，验证 `16,80,92,99` 宽边距与前缀合并效果。
3. 下一步按 `CHANGELOG.md` 推进 **`v1.7.0` 完整汉化补丁实战闭环** → **`v1.8.0` 日语游戏实机** → **`v2.0.0`**。
4. 安全提示：此前对话中出现过明文 DeepSeek API Key 与 UUID，建议后台轮换，切勿提交到 Git。
