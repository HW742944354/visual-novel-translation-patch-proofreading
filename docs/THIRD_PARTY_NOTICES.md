# 第三方组件与许可说明

本仓库包含以下第三方组件。各组件的版权与许可归其原作者所有；本仓库的整合代码不改变这些许可。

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
- 许可：未发现明确的许可证文件/声明；按原样收录并修改集成逻辑，版权归原作者所有。
- 本次修改：`BlueKiri/blueKiri.py` 菜单 1/2 改为调用 `krkrxp3.exe`，新增设置 `KRKRXP3_EXE` 的查找；其余翻译辅助功能沿用原脚本。

## 其他运行环境（未随仓库打包）

- Python 3.x 及 Tkinter（PSF License）——本机使用 Python 3.12 运行管理器。
- .NET Framework 4.8（Microsoft）——GARbro 与 `garbro_bridge.exe` 的运行环境。
- `GameRes.dll`、`ArcFormats.dll` 及 GARbro 目录内其他库随 GARbro 发布包分发，均受各自上游许可约束。

## 本次新增代码

`krkrxp3/manager/`（管理器、`xp3_format.py`、启动脚本）、`garbro-bridge/` 与相关文档为本次整合新增；未另行指定开源许可证。如要公开或再分发，请先确认上游许可并自行补充许可声明。
