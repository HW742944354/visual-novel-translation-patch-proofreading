#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""BlueKiri 文本工具的 Tkinter 图形界面。

把 BlueKiri 0.6 里的四个文本处理流程做成可视化表单，不再需要命令行交互：
  1. 拆分 .ks：把正文行和 %% 占位符分开（*_text.txt / *_script.txt）
  2. 回填 .ks：把翻译后的文本逐条填回脚本
  3. TL 读取：把原文文本与译文文本拼成逐行对照文件
  4. TL 回填：把对照文件回填到脚本

核心规则沿用 BlueM1ST 的 BlueKiri 0.6，只额外加了 UTF-8 自动识别、
友好的错误提示和文件选择框。
"""

from __future__ import annotations

import codecs
import os
from pathlib import Path
import tkinter as tk
from tkinter import filedialog, messagebox, ttk


# --------------------------------------------------------------------------- core


def decode_text(raw: bytes) -> str:
    """Decode a Kirikiri text file (UTF-16-LE preferred, UTF-8 fallback)."""
    if raw.startswith(codecs.BOM_UTF8):
        return raw.decode("utf-8-sig")
    if raw.startswith(codecs.BOM_UTF16_LE) or raw.startswith(codecs.BOM_UTF16_BE):
        return raw.decode("utf-16")
    # UTF-16-LE without BOM normally has NUL bytes in the ASCII/newline parts.
    if b"\x00" in raw[:4096]:
        return raw.decode("utf-16-le")
    try:
        return raw.decode("utf-8-sig")
    except UnicodeDecodeError:
        return raw.decode("utf-16-le")


def read_text(path: Path) -> str:
    text = decode_text(Path(path).read_bytes())
    return text.replace("\r\n", "\n").replace("\r", "\n")


def write_text(path: Path, text: str) -> None:
    """Write UTF-16-LE without a BOM, CRLF newlines (Kirikiri convention)."""
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    normalized = text.replace("\r\n", "\n").replace("\r", "\n").replace("\n", "\r\n")
    path.write_bytes(normalized.encode("utf-16-le"))


def is_script_line(line: str) -> bool:
    """BlueKiri 0.6 的脚本行判断（保持原文行为）。"""
    if line == "\n":
        return True
    return (
        (line.startswith("[") and "namebox" not in line)
        or line.startswith(";")
        or line.startswith("var ")
        or line.startswith("]")
        or "];" in line
        or line.startswith("ShowSelection(")
        or (line.startswith("\t") and "%" not in line)
        or line.startswith("{")
        or line.startswith("kag.")
        or line.startswith("//")
        or line.startswith("}")
        or line.startswith("for (")
        or line.startswith("global.")
        or line.startswith("*|")
    )


def split_ks(src: Path, out_dir: Path | None = None) -> dict:
    """Split a .ks script into text lines and a script template with $$ placeholders."""
    src = Path(src)
    text = read_text(src)
    out_dir = Path(out_dir) if out_dir else src.parent
    base = src.with_suffix("")
    text_path = out_dir / (base.name + "_text.txt")
    script_path = out_dir / (base.name + "_script.txt")

    text_out: list[str] = []
    script_out: list[str] = []
    orig_lines = text.splitlines(keepends=True)
    for line in orig_lines:
        if line == "\n":
            script_out.append("\n")
        elif is_script_line(line):
            script_out.append(line)
        else:
            # BlueKiri 0.6 writes the text line plus an extra newline.  Its
            # reinsert step skips blank lines, which keeps line order intact.
            text_out.append(line + "\n")
            script_out.append("$$\n")

    write_text(text_path, "".join(text_out))
    write_text(script_path, "".join(script_out))
    return {
        "text_path": text_path,
        "script_path": script_path,
        "text_lines": len(text_out),
        "placeholders": len(script_out) - sum(1 for l in script_out if l == "\n"),
        "total_lines": len(orig_lines),
    }


def reinsert_text(script: Path, text: Path, output: Path) -> dict:
    """Fill every $$ placeholder with the next non-blank line from the text file."""
    script_text = read_text(script)
    text_text = read_text(text)
    text_mem = [l for l in text_text.splitlines(keepends=True) if l != "\n"]
    script_mem = script_text.splitlines(keepends=True)

    out: list[str] = []
    count = 0
    for lineno, line in enumerate(script_mem, 1):
        if line == "$$\n":
            if count >= len(text_mem):
                raise ValueError(
                    f"占位符比文本多：脚本第 {lineno} 行的 $$ 没有对应的文本行。\n"
                    "请检查 _text.txt 是否删除了空行以外的内容，或是否选错了文件。"
                )
            out.append(text_mem[count])
            count += 1
        else:
            out.append(line)

    write_text(output, "".join(out))
    return {"filled": count, "leftover": len(text_mem) - count,
            "lines": len(script_mem)}


def tl_read(chinese: Path, english: Path, output: Path) -> dict:
    """Make an alternated original/translation text file (BlueKiri 'TL read')."""
    ch_lines = [l for l in read_text(chinese).splitlines(keepends=True) if l != "\n"]
    en_lines = [l for l in read_text(english).splitlines(keepends=True) if l != "\n"]
    out: list[str] = []
    for i, value in enumerate(ch_lines):
        if i < len(en_lines):
            out.append(value + en_lines[i] + "\n")
        else:
            out.append(value + "\n")
    write_text(output, "".join(out))
    return {"ch_lines": len(ch_lines), "en_lines": len(en_lines),
            "missing": max(0, len(ch_lines) - len(en_lines)),
            "extra": max(0, len(en_lines) - len(ch_lines))}


def tl_reinsert(mixed: Path, script: Path, output: Path) -> dict:
    """Fill $$ placeholders from a 'TL read' mixed file (every second line)."""
    mixed_lines = [l for l in read_text(mixed).splitlines(keepends=True) if l != "\n"]
    script_mem = read_text(script).splitlines(keepends=True)
    out: list[str] = []
    count = 1
    used = 0
    for lineno, line in enumerate(script_mem, 1):
        if line == "$$\n":
            if count >= len(mixed_lines):
                raise ValueError(
                    f"对照文本不足：脚本第 {lineno} 行的 $$ 找不到对应译文。\n"
                    "请确认选的是 TL 读取生成的对照文件，并且没有改动行数。"
                )
            out.append(mixed_lines[count])
            count += 2
            used += 1
        else:
            out.append(line)
    write_text(output, "".join(out))
    return {"filled": used, "mixed_lines": len(mixed_lines)}


# ---------------------------------------------------------------------------- UI


class BlueKiriWindow(tk.Toplevel):
    """Non-modal, all-form BlueKiri text toolkit."""

    TITLE = "BlueKiri 文本工具 — KiriKiri 工坊"

    def __init__(self, master, app):
        super().__init__(master)
        self.app = app
        self.C = app.colors
        self.title(self.TITLE)
        self.geometry("1060x760")
        self.minsize(900, 640)
        self.configure(bg=self.C["bg"])
        try:
            self.transient(master)
        except tk.TclError:
            pass
        self.protocol("WM_DELETE_WINDOW", self._on_close)

        self._vars: dict[str, tk.StringVar] = {}
        self._status: dict[str, tk.StringVar] = {}
        self._outdir: dict[str, Path] = {}
        self._build_ui()

    # ------------------------------------------------------------------ layout
    def _var(self, key: str, value: str = "") -> tk.StringVar:
        if key not in self._vars:
            self._vars[key] = tk.StringVar(value=value)
        return self._vars[key]

    def _status_var(self, key: str) -> tk.StringVar:
        if key not in self._status:
            self._status[key] = tk.StringVar(value="就绪")
        return self._status[key]

    def _build_ui(self):
        C = self.C
        body = tk.Frame(self, bg=C["bg"])
        body.pack(fill="both", expand=True, padx=18, pady=14)

        head = tk.Frame(body, bg=C["bg"])
        head.pack(fill="x")
        tk.Frame(head, bg=C["accent"], width=4, height=34).pack(side="left", padx=(0, 10))
        tk.Label(head, text="BlueKiri 文本工具", bg=C["bg"], fg=C["text"],
                 font=("Microsoft YaHei UI", 18, "bold")).pack(side="left")
        tk.Label(head, text="  拆分 · 回填 · TL 对照", bg=C["bg"], fg=C["muted"],
                 font=("Microsoft YaHei UI", 9)).pack(side="left", pady=(8, 0))
        tk.Label(head, text="本地文本处理  ·  UTF-16-LE", bg=C["bg"], fg=C["muted"],
                 font=("Segoe UI", 8)).pack(side="right", pady=(8, 0))

        tk.Label(body, text="原版 BlueKiri 0.6 的文本功能已全部做成表单；文件内容只在本机读写。", bg=C["bg"],
                 fg=C["muted"], font=("Microsoft YaHei UI", 9)).pack(anchor="w", pady=(4, 8))

        nb = ttk.Notebook(body, style="BK.TNotebook")
        nb.pack(fill="both", expand=True)
        self.notebook = nb

        self._tab_split(nb)
        self._tab_reinsert(nb)
        self._tab_tl_read(nb)
        self._tab_tl_reinsert(nb)
        self._tab_help(nb)

        foot = tk.Frame(body, bg=C["bg"])
        foot.pack(fill="x", pady=(8, 0))
        tk.Label(foot, text="提示：文本文件会以 UTF-16-LE / CRLF 写回（与原版一致）；输出位置可在每个标签页里修改。",
                 bg=C["bg"], fg=C["muted"], font=("Microsoft YaHei UI", 8)).pack(side="left")

    def _page(self, nb):
        C = self.C
        f = tk.Frame(nb, bg=C["card"], padx=18, pady=14)
        return f

    def _file_row(self, parent, row, label, key, mode="open", default="",
                  filetypes=None, button_text="浏览…"):
        C = self.C
        v = self._var(key, default)
        tk.Label(parent, text=label, bg=C["card"], fg=C["text"],
                 font=("Microsoft YaHei UI", 9)).grid(row=row, column=0, sticky="w", pady=5)
        e = ttk.Entry(parent, textvariable=v)
        e.grid(row=row, column=1, sticky="ew", padx=(10, 6), pady=5)
        if mode in ("open", "save", "dir"):
            if mode == "open":
                cmd = lambda k=key: self._browse_open(k, filetypes)
            elif mode == "save":
                cmd = lambda k=key: self._browse_save(k, filetypes)
            else:
                cmd = lambda k=key: self._browse_dir(k)
            ttk.Button(parent, text=button_text, style="Tool.TButton",
                       command=cmd).grid(row=row, column=2, sticky="e", pady=5)
        parent.columnconfigure(1, weight=1)
        return v

    def _browse_open(self, key: str, filetypes=None):
        initial = self._vars[key].get() or str(Path.home())
        p = filedialog.askopenfilename(parent=self, title="选择文件", initialdir=str(Path(initial).parent),
                                       initialfile=Path(initial).name,
                                       filetypes=filetypes or [("文本 / 脚本", "*.ks *.txt"), ("所有文件", "*.*")])
        if p:
            self._vars[key].set(p)

    def _browse_save(self, key: str, filetypes=None):
        cur = self._vars[key].get()
        initial = str(Path(cur).parent) if cur else str(Path.home())
        initialfile = Path(cur).name if cur else ""
        p = filedialog.asksaveasfilename(parent=self, title="保存为", initialdir=initial,
                                         initialfile=initialfile, defaultextension=".ks",
                                         filetypes=filetypes or [("KiriKiri 脚本", "*.ks"), ("文本文件", "*.txt"), ("所有文件", "*.*")])
        if p:
            self._vars[key].set(p)

    def _browse_dir(self, key: str):
        cur = self._vars[key].get()
        initial = str(Path(cur).parent) if cur else str(Path.home())
        p = filedialog.askdirectory(parent=self, title="选择输出目录", initialdir=initial)
        if p:
            self._vars[key].set(p)

    def _action_row(self, parent, row, btn_text, command, status_key):
        C = self.C
        bar = tk.Frame(parent, bg=C["card"])
        bar.grid(row=row, column=0, columnspan=3, sticky="ew", pady=(14, 0))
        ttk.Button(bar, text=btn_text, style="Accent.TButton", command=command).pack(side="left")
        ttk.Button(bar, text="打开输出文件夹", style="Tool.TButton",
                   command=lambda k=status_key: self._open_output(k)).pack(side="left", padx=(8, 0))
        tk.Label(bar, textvariable=self._status_var(status_key), bg=C["card"],
                 fg=C["accent"], anchor="w", font=("Microsoft YaHei UI", 9)).pack(side="left", padx=(12, 0), fill="x", expand=True)
        return bar

    @staticmethod
    def _headline(parent, row, text, hint=""):
        C = parent.cget("bg")
        h = tk.Frame(parent, bg=C)
        h.grid(row=row, column=0, columnspan=3, sticky="ew", pady=(0, 8))
        tk.Label(h, text=text, bg=C, fg="#e8f0fa",
                 font=("Microsoft YaHei UI", 12, "bold")).pack(anchor="w")
        if hint:
            tk.Label(h, text=hint, bg=C, fg="#8195b0", justify="left",
                     font=("Microsoft YaHei UI", 9)).pack(anchor="w", pady=(3, 0))

    # ------------------------------------------------------------------ tabs
    def _tab_split(self, nb):
        C = self.C
        f = self._page(nb)
        nb.add(f, text="  1 · 拆分 .ks  ")
        self._headline(f, 0, "拆分 .ks 为 文本 + 脚本模板",
                       "读入 .ks，把可翻译的正文行放到 *_text.txt，其余脚本行原样留在 *_script.txt；\n"
                       "脚本里每个正文位置变成 $$ 占位符。翻译 _text.txt 后，用「回填 .ks」还原。")
        self._file_row(f, 1, "源 .ks 文件", "split_src")
        self._file_row(f, 2, "输出目录（留空 = 与源文件同目录）", "split_outdir", mode="dir")
        self._action_row(f, 3, "开始拆分", self._do_split, "split")
        f.columnconfigure(1, weight=1)

    def _tab_reinsert(self, nb):
        f = self._page(nb)
        nb.add(f, text="  2 · 回填 .ks  ")
        self._headline(f, 0, "把译文填回脚本模板",
                       "选择拆分时得到的 *_script.txt 和翻译完成后的 *_text.txt。\n"
                       "每个 $$ 会按顺序替换为下一条非空文本，输出新的 .ks。")
        self._file_row(f, 1, "脚本模板 *_script.txt", "reinsert_script")
        self._file_row(f, 2, "译文文本 *_text.txt", "reinsert_text")
        self._file_row(f, 3, "输出 .ks", "reinsert_out", mode="save")
        self._action_row(f, 4, "开始回填", self._do_reinsert, "reinsert")
        f.columnconfigure(1, weight=1)

    def _tab_tl_read(self, nb):
        f = self._page(nb)
        nb.add(f, text="  3 · TL 读取  ")
        self._headline(f, 0, "生成逐行对照文本",
                       "把拆分得到的原文文本和翻译文本逐段拼成对照文件（每段原文后紧跟对应译文）。\n"
                       "再用「TL 回填」填回脚本模板。")
        self._file_row(f, 1, "原文文本（拆分产出 *_text.txt）", "tl_ch")
        self._file_row(f, 2, "译文文本（纯文本）", "tl_en")
        self._file_row(f, 3, "输出对照文本", "tl_out", mode="save")
        self._action_row(f, 4, "生成对照文件", self._do_tl_read, "tl_read")
        f.columnconfigure(1, weight=1)

    def _tab_tl_reinsert(self, nb):
        f = self._page(nb)
        nb.add(f, text="  4 · TL 回填  ")
        self._headline(f, 0, "从对照文本回填脚本",
                       "选择「TL 读取」生成的对照文件和 *_script.txt；\n"
                       "脚本里的每个 $$ 会按对照顺序取对应译文，输出新的 .ks。")
        self._file_row(f, 1, "对照文本", "tlr_mixed")
        self._file_row(f, 2, "脚本模板 *_script.txt", "tlr_script")
        self._file_row(f, 3, "输出 .ks", "tlr_out", mode="save")
        self._action_row(f, 4, "开始回填", self._do_tl_reinsert, "tl_reinsert")
        f.columnconfigure(1, weight=1)

    def _tab_help(self, nb):
        C = self.C
        f = self._page(nb)
        nb.add(f, text="  使用说明  ")
        txt = (
            "BlueKiri 文本工具（从 BlueKiri 0.6 移植的图形界面）\n\n"
            "典型流程：\n"
            "1) 拆分 .ks → 得到 foo_text.txt（可翻译的正文）与 foo_script.txt（脚本模板）。\n"
            "2) 翻译 foo_text.txt。只改文字，不要增删行数或空行之外的内容。\n"
            "3) 回填 .ks → 选脚本模板 + 译文本 + 输出文件，即可得到新的 .ks。\n\n"
            "TL 对照流程：\n"
            "1) TL 读取：原文文本 + 译文文本 → 对照文本。\n"
            "2) TL 回填：对照文本 + 脚本模板 → 输出 .ks。\n\n"
            "说明：\n"
            "· 原版第 7 项「行尾断行」只是占位、从未实现，因此这里没有放入未完成的按钮。\n"
            "· XP3 解包 / 打包请用主界面的「XP3 文件管理」；此处不再重复做一遍。\n"
            "· 编码：默认读 UTF-16-LE（带 BOM 也可），读不了时回退 UTF-8；所有写出都是 UTF-16-LE、CRLF。\n"
            "· 所有文件只在本机读写，不上传网络。"
        )
        t = tk.Text(f, bg=C["field"], fg=C["text"], relief="flat", bd=0, wrap="word",
                    font=("Microsoft YaHei UI", 10), padx=14, pady=12,
                    insertbackground=C["text"])
        t.pack(fill="both", expand=True)
        t.insert("1.0", txt)
        t.configure(state="disabled")

    # ------------------------------------------------------------- operations
    def _get_path(self, key: str) -> Path | None:
        v = self._vars[key].get().strip().strip('"')
        return Path(v).expanduser() if v else None

    def _out_path(self, key: str, fallback: str) -> Path:
        v = self._vars[key].get().strip().strip('"')
        return Path(v).expanduser() if v else Path(fallback)

    def _open_output(self, status_key: str):
        p = self._outdir.get(status_key)
        if p and p.exists():
            try:
                os.startfile(str(p))
            except OSError:
                pass

    def _fail(self, title: str, exc: Exception):
        messagebox.showerror(title, f"处理失败：\n{exc}", parent=self)

    def _do_split(self):
        src = self._get_path("split_src")
        if not src or not src.is_file():
            messagebox.showwarning("拆分 .ks", "请先选择要拆分的 .ks 文件。", parent=self)
            return
        try:
            outdir = self._get_path("split_outdir")
            r = split_ks(src, outdir)
            self._outdir["split"] = r["text_path"].parent
            self._status_var("split").set(f"完成：{r['text_lines']} 段文本 / {r['placeholders']} 个占位符")
            messagebox.showinfo("拆分完成",
                                f"文本文件：\n{r['text_path']}\n\n脚本模板：\n{r['script_path']}\n\n"
                                f"共 {r['text_lines']} 段文本，{r['placeholders']} 个 $$ 占位符。",
                                parent=self)
        except Exception as exc:
            self._fail("拆分 .ks", exc)

    def _do_reinsert(self):
        script = self._get_path("reinsert_script")
        text = self._get_path("reinsert_text")
        if not script or not script.is_file():
            messagebox.showwarning("回填 .ks", "请选择 *_script.txt 脚本模板。", parent=self)
            return
        if not text or not text.is_file():
            messagebox.showwarning("回填 .ks", "请选择翻译后的 *_text.txt。", parent=self)
            return
        out = self._out_path("reinsert_out", str(script.with_name("krkr_output.ks")))
        if not self._vars["reinsert_out"].get().strip():
            self._vars["reinsert_out"].set(str(out))
        try:
            r = reinsert_text(script, text, out)
            self._outdir["reinsert"] = out.parent
            self._status_var("reinsert").set(f"完成：填入 {r['filled']} 段，输出 {out.name}")
            msg = f"已生成：\n{out}\n\n填入 {r['filled']} 段文本。"
            if r["leftover"]:
                msg += f"\n注意：文本文件还有 {r['leftover']} 段没有用到（可能占位符较少）。"
            messagebox.showinfo("回填完成", msg, parent=self)
        except Exception as exc:
            self._fail("回填 .ks", exc)

    def _do_tl_read(self):
        ch = self._get_path("tl_ch")
        en = self._get_path("tl_en")
        if not ch or not ch.is_file():
            messagebox.showwarning("TL 读取", "请选择原文文本。", parent=self)
            return
        if not en or not en.is_file():
            messagebox.showwarning("TL 读取", "请选择译文文本。", parent=self)
            return
        out = self._out_path("tl_out", str(ch.with_name("krkr_text_mix_output.txt")))
        if not self._vars["tl_out"].get().strip():
            self._vars["tl_out"].set(str(out))
        try:
            r = tl_read(ch, en, out)
            self._outdir["tl_read"] = out.parent
            self._status_var("tl_read").set(f"完成：{r['ch_lines']} 段，缺口 {r['missing']} 段")
            msg = f"对照文件已生成：\n{out}\n\n原文 {r['ch_lines']} 段，译文 {r['en_lines']} 段。"
            if r["missing"]:
                msg += f"\n注意：有 {r['missing']} 段原文没有译文（会留空）。"
            if r["extra"]:
                msg += f"\n注意：译文多出 {r['extra']} 段。"
            messagebox.showinfo("TL 读取完成", msg, parent=self)
        except Exception as exc:
            self._fail("TL 读取", exc)

    def _do_tl_reinsert(self):
        mixed = self._get_path("tlr_mixed")
        script = self._get_path("tlr_script")
        if not mixed or not mixed.is_file():
            messagebox.showwarning("TL 回填", "请选择 TL 读取生成的对照文本。", parent=self)
            return
        if not script or not script.is_file():
            messagebox.showwarning("TL 回填", "请选择 *_script.txt 脚本模板。", parent=self)
            return
        out = self._out_path("tlr_out", str(script.with_name("krkr_output.ks")))
        if not self._vars["tlr_out"].get().strip():
            self._vars["tlr_out"].set(str(out))
        try:
            r = tl_reinsert(mixed, script, out)
            self._outdir["tl_reinsert"] = out.parent
            self._status_var("tl_reinsert").set(f"完成：填入 {r['filled']} 段，输出 {out.name}")
            messagebox.showinfo("TL 回填完成", f"已生成：\n{out}\n\n填入 {r['filled']} 段译文。", parent=self)
        except Exception as exc:
            self._fail("TL 回填", exc)

    def _on_close(self):
        try:
            self.destroy()
        except tk.TclError:
            pass
