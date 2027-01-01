# 第三方组件与许可说明

本仓库包含以下第三方组件。各组件的版权与许可归其原作者所有；本仓库的整合代码不改变这些许可。

> **非盈利声明**：VNTranslate 及本仓库是个人非盈利、学习交流性质的开源项目，不销售软件、不收取授权费用。以下项目同样由作者与社区以非盈利方式维护，谨向其作者和贡献者致谢；本项目与它们之间不存在商业合作或授权关系。若上游作者对引用方式有异议，请通过 GitHub Issues 联系，我们会及时调整或移除。

## GARbro / GARbro-Mod

- 原始项目：<https://github.com/morkt/GARbro>（作者 morkt）
- 使用的维护版：<https://github.com/crskycode/GARbro>（GARbro-Mod 1.0.2.3，Windows 发布包）
- 许可：MIT
- 本仓库中的位置：`GARbro/`（发布包文件）、`garbro-bridge/`（本次新增的桥接源码/二进制，调用 `GARbro/GameRes.dll` 与 `GARbro/ArcFormats.dll`）。

```
The MIT License (MIT)

Copyright (c) 2014-2020 morkt

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## krkrxp3

- 项目：<https://github.com/DarlingGoose/krkrxp3>
- 许可：上游仓库的 `LICENSE` 文件为 0 字节，未声明明确许可证（GitHub API 报告 `NOASSERTION`）。本仓库按原样收录 `krkrxp3.exe` 与上游 `README.md`，未重新许可；版权归原作者所有。
- 相关文件：`krkrxp3/krkrxp3.exe`、`krkrxp3/README.md`、`krkrxp3/LICENSE`。

## BlueKiri

- 作者：BlueM1ST，版本 0.6（源码头部标注）。
- 上游仓库：<https://github.com/BlueM2ST/BlueKiri>
- 许可：未发现明确的许可证文件/声明；按原样收录并修改集成逻辑，版权归原作者所有。
- 本次修改：`BlueKiri/blueKiri.py` 菜单 1/2 改为调用 `krkrxp3.exe`，新增设置 `KRKRXP3_EXE` 的查找；其余翻译辅助功能沿用原脚本。

## LunaTranslator（设计参考）

- 项目：<https://github.com/HIllya51/LunaTranslator>（作者 HIllya51 与贡献者）
- 许可：GPL-3.0
- 参考内容：本软件的实时翻译模块在「输入采集与翻译引擎分离」、OCR / HOOK 文本采集与翻译工作流等交互设计上参考了该项目的公开实现与文档。
- 本仓库未包含 LunaTranslator 的源代码或二进制文件，仅作设计与交互参考。

## 其他运行环境（未随仓库打包）

- Python 3.x 及 Tkinter（PSF License）——本机使用 Python 3.12 运行管理器。
- .NET Framework 4.8（Microsoft）——GARbro 与 `garbro_bridge.exe` 的运行环境。
- `GameRes.dll`、`ArcFormats.dll` 及 GARbro 目录内其他库随 GARbro 发布包分发，均受各自上游许可约束。

## 本次新增代码的许可

由本项目作者原创的整合代码、桥接代码与文档按 **MIT + NO CLAUDE License（MITNC-1.0，`LicenseRef-MITNC-1.0`，Source-Available 非 OSI 开源协议，完整条款见根目录 [`LICENSE`](../LICENSE)）** 发布，显式排除 Anthropic / Claude 及其关联方与爬虫/训练评估管线使用。该许可不适用于上列第三方组件：GARbro 依其 MIT 许可，LunaTranslator 仅为设计参考（GPL-3.0）且未包含其源码，krkrxp3 与 BlueKiri 的上游未附明确许可证，按原样引用且版权归原作者所有。
