#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""KiriKiri 工坊 · 归档文件管理器

一个面向 KiriKiri XP3 与常见 GARbro 归档的 Tkinter 文件管理器：
  - 左侧浏览本地文件夹（进入目录、选择文件/文件夹、单击归档即在右侧读取）
  - 右侧以目录树查看 XP3 或 ZIP 等通用归档，支持筛选 / 预览 / 解包选中 / 解包全部
  - 左侧 Ctrl / Shift 多选 XP3，或点“批量解包 XP3…”多选文件，逐个解包到同名子文件夹
  - 把本地文件夹重新打包成 XP3（调用 krkrxp3.exe）
  - 导出当前清单为 CSV

界面只用 Python 标准库；XP3 索引读取和单个文件提取由 xp3_format.py 完成，
整包解包和重新打包调用同目录上一级的 krkrxp3.exe。
"""

from __future__ import annotations

import base64
import collections
import csv
import datetime as _dt
import math
import os
import queue
import shutil
import subprocess
import sys
import tempfile
import threading
import tkinter as tk
from dataclasses import dataclass
from pathlib import Path
from tkinter import filedialog, messagebox, ttk

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

import xp3_format as xp3
import bluekiri_gui

_FROZEN = bool(getattr(sys, "frozen", False))
TOOLS_ROOT = Path(getattr(sys, "_MEIPASS", HERE.parents[1])) if _FROZEN else HERE.parents[1]

KRKRXP3_EXE = Path(os.environ.get(
    "KRKRXP3_EXE", str(TOOLS_ROOT / "krkrxp3" / "krkrxp3.exe")
))
GARBRO_DIR = Path(os.environ.get("GARBRO_DIR", str(TOOLS_ROOT / "GARbro")))
GARBRO_BRIDGE = Path(os.environ.get(
    "GARBRO_BRIDGE", str(TOOLS_ROOT / "garbro-bridge" / "garbro_bridge.exe")
))
GUIDE_PATH = TOOLS_ROOT / "工具使用说明.md"
ICON_PATH = (Path(sys._MEIPASS) / "kirikiri.ico") if _FROZEN else (HERE / "kirikiri.ico")
if _FROZEN:
    DEFAULT_START = Path(sys.executable).resolve().parent
else:
    DEFAULT_START = HERE.parent if HERE.parent.is_dir() else Path.home()
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)

# File-dialog filter.  GARbro ships dozens of archive formats; the common
# extensions are listed for convenience, and “所有文件” lets GARbro sniff any
# other game archive by signature/name.
ARCHIVE_PATTERNS = (
    "*.xp3 *.zip *.7z *.rar *.tar *.gz *.tgz *.bz2 *.xz *.iso *.img "
    "*.exe *.arc *.pak *.dat *.bin *.ks *.scn *.pfs *.xp *.grp *.vpk "
    "*.rpa *.nsa *.nsc"
)
ARCHIVE_EXTS = {tok.lstrip("*.").lower() for tok in ARCHIVE_PATTERNS.split()}
# On a single click these are safe to try automatically.  Ambiguous extensions
# (.dat/.bin/.ks/.scn/.exe) stay on the old double-click path: they may be
# ordinary data, scripts or programs rather than archives.
QUICK_OPEN_ARCHIVE_EXTS = ARCHIVE_EXTS - {"exe", "dat", "bin", "ks", "scn"}
ARCHIVE_FILETYPES = [
    ("常见归档（XP3 / ZIP 等，也可选所有文件）", ARCHIVE_PATTERNS),
    ("所有文件（GARbro 自动识别）", "*.*"),
    ("XP3 归档", "*.xp3"),
    ("ZIP 归档", "*.zip"),
]

TEXT_PREVIEW_EXTS = {
    "txt", "csv", "tsv", "ks", "tjs", "asd", "ini", "cfg", "conf", "json",
    "xml", "html", "htm", "md", "log", "ini", "rpy", "yaml", "yml",
}


def human_size(n: int | None) -> str:
    if n is None:
        return ""
    try:
        n = int(n)
    except (TypeError, ValueError):
        return ""
    if n < 1024:
        return f"{n} B"
    units = ("KB", "MB", "GB", "TB")
    v = float(n)
    for unit in units:
        v /= 1024.0
        if v < 1024.0 or unit == units[-1]:
            return f"{v:.1f} {unit}"
    return f"{n} B"


def short_path(path: str, limit: int = 100) -> str:
    path = str(path)
    if len(path) <= limit:
        return path
    keep = max(8, (limit - 3) // 2)
    return path[:keep] + "..." + path[-keep:]


def friendly_time(ts: float | None) -> str:
    if not ts:
        return ""
    try:
        return _dt.datetime.fromtimestamp(ts).strftime("%Y-%m-%d %H:%M")
    except (OverflowError, OSError, ValueError):
        return ""


def safe_tree_text(text: str) -> str:
    # Tk text/values can contain newlines but look ugly; collapse control chars.
    return " ".join(str(text).replace("\r", " ").replace("\n", " ").split())


def type_label_for(path: Path, is_dir: bool = False) -> str:
    if is_dir:
        return "文件夹"
    suffix = path.suffix.lower().lstrip(".")
    if not suffix:
        return "文件"
    if suffix == "xp3":
        return "XP3 归档"
    return suffix.upper() + " 文件"


@dataclass(frozen=True)
class GarEntry:
    """A row returned by GARbro's generic archive lister.

    The field names mirror the parts of Xp3Entry that the shared archive tree
    and preview window use, so both backends can feed the same UI.
    """

    index: int
    path: str
    uncompressed_size: int
    compressed_size: int
    encrypted: bool = False
    timestamp_ms: int = 0
    adler32: int | None = None

    @property
    def extension(self) -> str:
        name = self.path.rsplit("/", 1)[-1]
        if "." not in name:
            return ""
        return name.rsplit(".", 1)[-1].lower()


class PreviewWindow(tk.Toplevel):
    """A small non-modal preview window for text and PNG/GIF files."""

    def __init__(self, master, entry, data: bytes):
        super().__init__(master)
        self.title("预览 - " + short_path(entry.path.rsplit("/", 1)[-1], 70))
        self.geometry("920x680")
        self.minsize(420, 260)
        self.transient(master)
        self.photo = None

        top = ttk.Frame(self, padding=(10, 8, 10, 4))
        top.pack(fill="x")
        ttk.Label(
            top,
            text=f"{entry.path}    ({human_size(entry.uncompressed_size)})",
            anchor="w",
        ).pack(fill="x")
        self.bind("<Escape>", lambda _e: self.destroy())

        ext = entry.extension
        body = ttk.Frame(self, padding=(10, 4, 10, 10))
        body.pack(fill="both", expand=True)

        if ext in ("png", "gif"):
            try:
                image = tk.PhotoImage(data=base64.b64encode(data).decode("ascii"))
                w, h = image.width(), image.height()
                scale = max(1, math.ceil(w / 1080), math.ceil(h / 720))
                if scale > 1:
                    image = image.subsample(scale)
                self.photo = image
                ttk.Label(
                    body,
                    text=f"{w} x {h} 像素" + (f"（显示缩放 1/{scale}）" if scale > 1 else ""),
                ).pack(anchor="w", pady=(0, 4))
                ttk.Label(body, image=image).pack(anchor="nw")
            except tk.TclError as exc:
                ttk.Label(body, text=f"Tk 无法显示这张图片：{exc}").pack(anchor="w")
            return

        if ext in TEXT_PREVIEW_EXTS or b"\x00" not in data[:4096]:
            text = None
            for enc in ("utf-8-sig", "utf-16", "gb18030", "shift_jis", "cp932", "latin-1"):
                try:
                    text = data.decode(enc)
                    break
                except UnicodeDecodeError:
                    continue
            if text is None:
                text = data.decode("utf-8", errors="replace")
            if len(text) > 400_000:
                text = text[:400_000] + "\n\n…（内容过长，仅显示前 400000 字符）"
            frame = ttk.Frame(body)
            frame.pack(fill="both", expand=True)
            scroll = ttk.Scrollbar(frame, orient="vertical")
            txt = tk.Text(
                frame, wrap="none", font=("Consolas", 10), undo=False,
                yscrollcommand=scroll.set,
            )
            scroll.config(command=txt.yview)
            scroll.pack(side="right", fill="y")
            txt.pack(side="left", fill="both", expand=True)
            txt.insert("1.0", text)
            txt.configure(state="disabled")
            return

        ttk.Label(
            body,
            text=(
                "该文件类型暂不支持内嵌预览。\n"
                "可以点“解包选中…”后用外部程序打开。\n\n"
                f"类型：{ext or '未知'}    大小：{human_size(len(data))}"
            ),
            justify="left",
        ).pack(anchor="nw", pady=10)


class RepackDialog(tk.Toplevel):
    """Ask for source/output folder and krkrxp3 repack options."""

    def __init__(self, app: "KrkrXP3Manager", source_default: Path):
        super().__init__(app.root)
        self.app = app
        self.title("重新打包为 XP3")
        self.resizable(False, False)
        self.transient(app.root)
        self.grab_set()

        self._src = tk.StringVar(value=str(source_default))
        default_out = source_default.parent / (source_default.name + ".xp3")
        self._out = tk.StringVar(value=str(default_out))
        self._enc = tk.StringVar(value=app.enc_var.get())
        self._flatten = tk.BooleanVar(value=False)
        self._timestamps = tk.BooleanVar(value=True)
        self._omit = tk.BooleanVar(value=False)

        outer = ttk.Frame(self, padding=14)
        outer.pack(fill="both", expand=True)
        outer.columnconfigure(1, weight=1)

        ttk.Label(outer, text="源文件夹：").grid(row=0, column=0, sticky="w", pady=4)
        ttk.Entry(outer, textvariable=self._src, width=64).grid(row=0, column=1, sticky="ew", padx=6)
        ttk.Button(outer, text="浏览…", command=self._browse_src).grid(row=0, column=2)

        ttk.Label(outer, text="输出文件：").grid(row=1, column=0, sticky="w", pady=4)
        ttk.Entry(outer, textvariable=self._out, width=64).grid(row=1, column=1, sticky="ew", padx=6)
        ttk.Button(outer, text="浏览…", command=self._browse_out).grid(row=1, column=2)

        ttk.Label(outer, text="加密方式：").grid(row=2, column=0, sticky="w", pady=4)
        ttk.Combobox(
            outer, textvariable=self._enc, values=xp3.ENCRYPTION_TYPES,
            state="readonly", width=22,
        ).grid(row=2, column=1, sticky="w", padx=6)

        opts = ttk.Frame(outer)
        opts.grid(row=3, column=0, columnspan=3, sticky="w", pady=(6, 2))
        ttk.Checkbutton(opts, text="扁平化（所有文件放到根，--flatten）", variable=self._flatten).pack(side="left", padx=(0, 12))
        ttk.Checkbutton(opts, text="保留时间戳（--save-timestamps）", variable=self._timestamps).pack(side="left", padx=(0, 12))
        ttk.Checkbutton(opts, text="省略路径终止符", variable=self._omit).pack(side="left")

        ttk.Label(
            outer,
            text="提示：解包时选对加密方式，重新打包时也要选同一方式。\n"
                 "若原游戏不接受，请把新包放回游戏副本测试。",
            foreground="#666666",
            justify="left",
        ).grid(row=4, column=0, columnspan=3, sticky="w", pady=(6, 4))

        bar = ttk.Frame(outer)
        bar.grid(row=5, column=0, columnspan=3, sticky="e", pady=(8, 0))
        ttk.Button(bar, text="取消", command=self.destroy).pack(side="right", padx=(6, 0))
        ttk.Button(bar, text="开始打包", command=self._go).pack(side="right")
        self.bind("<Escape>", lambda _e: self.destroy())
        self._out_entry = outer.grid_slaves(row=1, column=1)[0]

    def _browse_src(self):
        d = filedialog.askdirectory(parent=self, initialdir=self._src.get() or str(DEFAULT_START))
        if d:
            self._src.set(d)
            cur = Path(self._out.get())
            if not cur.name.lower().endswith(".xp3") or cur.parent == Path(self._src.get()).parent:
                self._out.set(str(Path(d).parent / (Path(d).name + ".xp3")))

    def _browse_out(self):
        f = filedialog.asksaveasfilename(
            parent=self,
            initialdir=str(Path(self._src.get()).parent) if self._src.get() else None,
            initialfile=Path(self._out.get()).name,
            defaultextension=".xp3",
            filetypes=[("XP3 归档", "*.xp3"), ("所有文件", "*.*")],
        )
        if f:
            self._out.set(f)

    def _go(self):
        if self.app._busy:
            messagebox.showinfo("请稍候", "当前有任务正在运行。", parent=self)
            return
        src = Path(self._src.get().strip().strip('"')).expanduser()
        out = Path(self._out.get().strip().strip('"')).expanduser()
        if not src.is_dir():
            messagebox.showerror("路径不对", f"找不到源文件夹：\n{src}", parent=self)
            return
        if not str(out).strip() or out == src:
            messagebox.showerror("路径不对", "请填写输出文件路径。", parent=self)
            return
        if out.suffix.lower() != ".xp3":
            out = out.with_suffix(".xp3")
            self._out.set(str(out))
        if out.exists() and not messagebox.askyesno(
            "文件已存在", f"输出文件已经存在，要覆盖吗？\n{out}", parent=self
        ):
            return
        enc = self._enc.get()
        flat = self._flatten.get()
        stamps = self._timestamps.get()
        omit = self._omit.get()
        self.destroy()
        self.app.start_repack(src, out, enc, flat, stamps, omit)


class GarSchemeDialog(tk.Toplevel):
    """Pick a GARbro XP3 scheme by algorithm type/title, or auto-probe a list."""

    def __init__(self, app: "KrkrXP3Manager", rows: list[tuple[str, str]]):
        super().__init__(app.root)
        self.app = app
        self.rows = sorted(rows, key=lambda r: (r[1].casefold(), r[0].casefold()))
        self.type_counts = collections.Counter(t for _, t in self.rows)
        self.enc_n = sum(1 for _, t in self.rows if "nocrypt" not in t.lower())
        self.result: str | None = None
        self.auto_candidates: list[str] | None = None
        self._visible: list[tuple[str, str]] = []
        self._sort_col = "type"
        self._sort_reverse = False
        C = app.colors
        self.title("GARbro 加密方案库")
        self.geometry("1040x700")
        self.minsize(820, 520)
        self.configure(bg=C["bg"])
        self.transient(app.root)
        self.grab_set()

        outer = tk.Frame(self, bg=C["bg"], padx=16, pady=14)
        outer.pack(fill="both", expand=True)
        outer.columnconfigure(0, weight=1)
        outer.rowconfigure(3, weight=1)

        tk.Label(outer, text="GARbro 方案库", bg=C["bg"], fg=C["text"],
                 font=("Microsoft YaHei UI", 16, "bold")).grid(row=0, column=0, sticky="w")
        intro = (f"共 {len(self.rows):,} 条 XP3 方案 · {len(self.type_counts)} 种算法 · "
                 f"{self.enc_n:,} 条带加密。已按加密类型排序。\n"
                 "可按游戏标题或加密类型检索；选中后解包，或让 GARbro 按当前列表自动试解。")
        tk.Label(outer, text=intro, bg=C["bg"], fg=C["muted"], justify="left",
                 font=("Microsoft YaHei UI", 9)).grid(row=1, column=0, sticky="w", pady=(2, 10))

        frow = tk.Frame(outer, bg=C["bg"])
        frow.grid(row=2, column=0, sticky="ew", pady=(0, 8))
        frow.columnconfigure(1, weight=1)
        tk.Label(frow, text="搜索", bg=C["bg"], fg=C["muted"]).grid(row=0, column=0, sticky="w", padx=(0, 6))
        self.filter_var = tk.StringVar()
        entry = ttk.Entry(frow, textvariable=self.filter_var)
        entry.grid(row=0, column=1, sticky="ew", padx=(0, 8))
        tk.Label(frow, text="类型", bg=C["bg"], fg=C["muted"]).grid(row=0, column=2, sticky="w", padx=(0, 4))
        type_values = ["全部类型", f"全部加密类型（{self.enc_n}）"] + [
            f"{t}  ({n})" for t, n in sorted(self.type_counts.items(), key=lambda kv: (-kv[1], kv[0].casefold()))
        ]
        self._type_map = {f"{t}  ({n})": t for t, n in self.type_counts.items()}
        self.type_var = tk.StringVar(value="全部类型")
        self.type_combo = ttk.Combobox(frow, textvariable=self.type_var, values=type_values,
                                       state="readonly", width=28)
        self.type_combo.grid(row=0, column=3, sticky="w", padx=(0, 8))
        self.count_var = tk.StringVar()
        tk.Label(frow, textvariable=self.count_var, bg=C["bg"], fg=C["accent"],
                 font=("Microsoft YaHei UI", 9, "bold")).grid(row=0, column=4, sticky="e")
        entry.bind("<Return>", lambda _e: self._choose())

        lf = tk.Frame(outer, bg=C["card"], highlightthickness=1, highlightbackground=C["border"])
        lf.grid(row=3, column=0, sticky="nsew")
        lf.rowconfigure(0, weight=1)
        lf.columnconfigure(0, weight=1)
        self.scheme_tree = ttk.Treeview(
            lf, columns=("type", "title"), show="headings", selectmode="browse", height=18,
        )
        self.scheme_tree.heading("type", text="加密类型", command=lambda: self._sort_by("type"))
        self.scheme_tree.heading("title", text="游戏 / 方案标题", command=lambda: self._sort_by("title"))
        self.scheme_tree.column("type", width=190, stretch=False, anchor="w")
        self.scheme_tree.column("title", width=760, stretch=True, anchor="w")
        sb = ttk.Scrollbar(lf, orient="vertical", command=self.scheme_tree.yview)
        self.scheme_tree.configure(yscrollcommand=sb.set)
        self.scheme_tree.grid(row=0, column=0, sticky="nsew", padx=(1, 0), pady=1)
        sb.grid(row=0, column=1, sticky="ns")
        self.scheme_tree.bind("<Double-Button-1>", lambda _e: self._choose())
        self.scheme_tree.bind("<Return>", lambda _e: self._choose())

        tk.Label(
            outer,
            text="自动尝试：对当前筛选出的候选逐个试解，用文件魔数和文本特征打分，命中后继续解包。原归档不会被修改。",
            bg=C["bg"], fg=C["muted"], justify="left",
            font=("Microsoft YaHei UI", 9),
        ).grid(row=4, column=0, sticky="w", pady=(8, 2))

        bar = tk.Frame(outer, bg=C["bg"])
        bar.grid(row=5, column=0, sticky="e", pady=(8, 0))
        ttk.Button(bar, text="取消", style="Tool.TButton", command=self.destroy).pack(side="right", padx=(6, 0))
        ttk.Button(bar, text="自动尝试当前列表", style="Tool.TButton",
                   command=self._auto).pack(side="right", padx=(6, 0))
        ttk.Button(bar, text="使用所选方案", style="Accent.TButton",
                   command=self._choose).pack(side="right")
        self.bind("<Escape>", lambda _e: self.destroy())

        try:
            self.filter_var.trace_add("write", lambda *_: self._populate())
        except AttributeError:
            self.filter_var.trace("w", lambda *_: self._populate())
        self.type_combo.bind("<<ComboboxSelected>>", lambda _e: self._populate())
        self._populate()
        entry.focus_set()

    def _sort_by(self, column: str):
        if self._sort_col == column:
            self._sort_reverse = not self._sort_reverse
        else:
            self._sort_col = column
            self._sort_reverse = False
        self._populate()

    def _populate(self):
        text = self.filter_var.get().strip().casefold()
        want = self.type_var.get()
        if want == "全部类型":
            want_type = None
        elif want.startswith("全部加密类型"):
            want_type = "__ENC__"
        else:
            want_type = self._type_map.get(want, want)
        shown = []
        for title, typ in self.rows:
            if want_type == "__ENC__" and "nocrypt" in typ.lower():
                continue
            if want_type and want_type != "__ENC__" and typ != want_type:
                continue
            if text and text not in title.casefold() and text not in typ.casefold():
                continue
            shown.append((title, typ))
        if self._sort_col == "title":
            shown.sort(key=lambda r: (r[0].casefold(), r[1].casefold()), reverse=self._sort_reverse)
        else:
            shown.sort(key=lambda r: (r[1].casefold(), r[0].casefold()), reverse=self._sort_reverse)
        self._visible = shown
        self.scheme_tree.delete(*self.scheme_tree.get_children(""))
        for i, (title, typ) in enumerate(shown):
            self.scheme_tree.insert("", "end", iid=f"S{i}", values=(typ, title))
        self.count_var.set(f"显示 {len(shown):,} / {len(self.rows):,}")

    def _ask_auto_confirm(self, shown: int) -> bool:
        if shown <= 1:
            return True
        n_try = min(shown, 240)
        return messagebox.askyesno(
            "自动尝试 GARbro 方案",
            f"将按当前列表逐条尝试 {n_try:,} 条方案。\n"
            "只用文件魔数和文本特征试探，命中后会自动继续解包；原归档不受影响。\n\n"
            "继续吗？",
            parent=self,
        )

    def _auto(self):
        if not self._visible:
            messagebox.showinfo("没有候选", "当前筛选条件下没有可尝试的方案。", parent=self)
            return
        if not self._ask_auto_confirm(len(self._visible)):
            return
        self.auto_candidates = [title for title, _typ in self._visible[:240]]
        self.result = None
        self.destroy()

    def _choose(self):
        sel = self.scheme_tree.selection()
        if not sel:
            messagebox.showinfo("还没选", "请先在列表里选中一个方案。", parent=self)
            return
        self.result = self._visible[self.scheme_tree.index(sel[0])][0]
        self.auto_candidates = None
        self.destroy()


class KrkrXP3Manager:
    def __init__(self, root: tk.Tk):
        self.root = root
        self.root.title("KiriKiri 工坊 · 归档文件管理器")
        self.root.geometry("1280x820+16+12")
        self.root.minsize(1100, 700)

        self.local_dir = DEFAULT_START
        self.local_map: dict[str, Path] = {}
        self.archive_mode: str | None = None
        self.archive_path: Path | None = None
        self.entries: list[xp3.Xp3Entry] = []
        self.safe_entries: list[xp3.Xp3Entry] = []
        self.hidden_entries: list[xp3.Xp3Entry] = []
        self.encrypted_count = 0
        self.entry_by_item: dict[str, xp3.Xp3Entry] = {}
        self._busy = False
        self._events: queue.Queue = queue.Queue()
        self._cli_files = 0
        self._action_buttons: list[ttk.Button] = []
        self._preview_windows: list[PreviewWindow] = []
        self._active_filter = ""
        self._gar_schemes: list[tuple[str, str]] | None = None
        self._gar_entries_file: Path | None = None
        self._bluekiri_window = None
        self._local_open_after: str | None = None
        self._local_open_pending: Path | None = None

        self.path_var = tk.StringVar(value=str(self.local_dir))
        self.local_title_var = tk.StringVar(value="")
        self.archive_title_var = tk.StringVar(value="尚未打开归档")
        self.archive_kind_var = tk.StringVar(value="归档内容")
        self.archive_meta_var = tk.StringVar(value="")
        self.filter_var = tk.StringVar(value="")
        self.enc_var = tk.StringVar(value="none")
        self.descramble_var = tk.BooleanVar(value=False)
        self.status_var = tk.StringVar(value="就绪")

        self._build_style()
        self._build_ui()
        self._bind_shortcuts()
        self.root.after(80, self._drain_events)
        self.navigate(DEFAULT_START)
        self._log(f"KrkrXP3 管理器已启动。krkrxp3 后端：{KRKRXP3_EXE}")
        if not KRKRXP3_EXE.is_file():
            self._log("警告：找不到 krkrxp3.exe，解包全部 / 重新打包将不可用（浏览、预览、解包选中仍可用）。")

    # ------------------------------------------------------------------ style
    def _build_style(self):
        # Playnite-inspired palette: deep ink, cyan accent, soft card borders.
        self.colors = {
            "bg": "#0b1019",
            "side": "#080c14",
            "panel": "#101827",
            "card": "#111c2d",
            "card2": "#16253a",
            "field": "#0a1422",
            "border": "#23364e",
            "text": "#e8f0fa",
            "muted": "#8195b0",
            "accent": "#45d7ff",
            "accent2": "#ffb454",
            "good": "#7be8ac",
            "sel": "#1c4664",
            "hover": "#17283d",
            "danger": "#ff6b7a",
        }
        C = self.colors
        self.style = ttk.Style(self.root)
        try:
            self.style.theme_use("clam")
        except tk.TclError:
            pass
        self.root.configure(bg=C["bg"])
        try:
            body_font = ("Microsoft YaHei UI", 9)
            self.style.configure(".", font=body_font, background=C["bg"], foreground=C["text"],
                                 bordercolor=C["border"], lightcolor=C["border"], darkcolor=C["border"])
            self.style.configure("TFrame", background=C["bg"])
            self.style.configure("TLabelframe", background=C["card"], bordercolor=C["border"])
            self.style.configure("TLabelframe.Label", background=C["card"], foreground=C["muted"])
            self.style.configure("Treeview", rowheight=28, font=body_font,
                                 background=C["card"], fieldbackground=C["card"],
                                 foreground=C["text"], borderwidth=0, relief="flat")
            self.style.map("Treeview",
                           background=[("selected", C["sel"])],
                           foreground=[("selected", C["text"])])
            self.style.configure("Treeview.Heading", font=("Microsoft YaHei UI", 9, "bold"),
                                 background=C["panel"], foreground=C["muted"], relief="flat", padding=(6, 7))
            self.style.map("Treeview.Heading", background=[("active", C["hover"])])
            self.style.configure("Title.TLabel", font=("Microsoft YaHei UI", 17, "bold"),
                                 foreground=C["text"], background=C["bg"])
            self.style.configure("Hint.TLabel", foreground=C["muted"], background=C["bg"])
            self.style.configure("Panel.TLabel", background=C["card"], foreground=C["text"])
            self.style.configure("PanelMuted.TLabel", background=C["card"], foreground=C["muted"])
            self.style.configure("PanelTitle.TLabel", background=C["card"], foreground=C["accent"],
                                 font=("Microsoft YaHei UI", 10, "bold"))
            self.style.configure("Tool.TButton", background=C["card2"], foreground=C["text"],
                                 borderwidth=0, focusthickness=0, padding=(11, 6), font=body_font)
            self.style.map("Tool.TButton",
                           background=[("active", "#27465f"), ("pressed", "#1c354b"), ("disabled", "#0e1724")],
                           foreground=[("disabled", "#44566d")])
            self.style.configure("Accent.TButton", background=C["accent"], foreground="#06131e",
                                 borderwidth=0, focusthickness=0, padding=(12, 6),
                                 font=("Microsoft YaHei UI", 9, "bold"))
            self.style.map("Accent.TButton",
                           background=[("active", "#7fe8ff"), ("pressed", "#2bb6dd"), ("disabled", "#22424c")],
                           foreground=[("disabled", "#4d6a74")])
            self.style.configure("TEntry", fieldbackground=C["field"], foreground=C["text"],
                                 insertcolor=C["text"], bordercolor=C["border"], padding=5)
            self.style.map("TEntry", bordercolor=[("focus", C["accent"])])
            self.style.configure("TCombobox", fieldbackground=C["field"], background=C["card2"],
                                 foreground=C["text"], arrowcolor=C["muted"], padding=4)
            self.style.map("TCombobox",
                           fieldbackground=[("readonly", C["field"])],
                           foreground=[("readonly", C["text"])],
                           selectbackground=[("readonly", C["field"])],
                           selectforeground=[("readonly", C["text"])])
            self.style.configure("TCheckbutton", background=C["card"], foreground=C["text"])
            self.style.map("TCheckbutton", background=[("active", C["card"])], foreground=[("active", C["text"])])
            self.style.configure("Horizontal.TProgressbar", troughcolor=C["panel"], background=C["accent"],
                                 bordercolor=C["border"], lightcolor=C["accent"], darkcolor=C["accent"])
            self.style.configure("Vertical.TScrollbar", background=C["card2"], troughcolor=C["panel"],
                                 bordercolor=C["panel"], arrowcolor=C["muted"])
            self.style.configure("Horizontal.TScrollbar", background=C["card2"], troughcolor=C["panel"],
                                 bordercolor=C["panel"], arrowcolor=C["muted"])
            self.style.configure("BK.TNotebook", background=C["bg"], borderwidth=0,
                                 tabmargins=(0, 0, 0, 0))
            self.style.configure("BK.TNotebook.Tab", background=C["panel"], foreground=C["muted"],
                                 padding=(14, 7), borderwidth=0, font=body_font)
            self.style.map("BK.TNotebook.Tab",
                           background=[("selected", C["card2"]), ("active", C["hover"])],
                           foreground=[("selected", C["accent"])])
            self.root.option_add("*TCombobox*Listbox.background", C["panel"])
            self.root.option_add("*TCombobox*Listbox.foreground", C["text"])
            self.root.option_add("*TCombobox*Listbox.selectBackground", C["sel"])
            self.root.option_add("*TCombobox*Listbox.selectForeground", C["text"])
        except tk.TclError:
            pass

    def _build_ui(self):
        C = self.colors
        self.root.columnconfigure(0, weight=1)
        self.root.rowconfigure(0, weight=1)

        content = tk.Frame(self.root, bg=C["bg"])
        content.grid(row=0, column=0, sticky="nsew")
        content.columnconfigure(0, weight=1)
        content.rowconfigure(2, weight=1)

        hero = tk.Frame(content, bg=C["bg"])
        hero.grid(row=0, column=0, sticky="ew", padx=18, pady=(10, 2))

        # Top command bar: the four menu groups (File / Tools / View / Help)
        # now live as visible buttons on the main window.
        nav = tk.Frame(hero, bg=C["bg"])
        nav.pack(fill="x", pady=(0, 10))
        tk.Label(nav, text="KIRIKIRI", font=("Segoe UI", 17, "bold"),
                 fg=C["accent"], bg=C["bg"]).pack(side="left", padx=(0, 8))
        tk.Label(nav, text="TOOLBOX", font=("Segoe UI", 7, "bold"),
                 fg=C["muted"], bg=C["bg"]).pack(side="left", padx=(0, 16))

        def navbtn(text, command, active=False):
            return tk.Button(
                nav, text=text, command=command, bg=C["card2"] if active else C["panel"],
                fg=C["accent"] if active else C["text"],
                activebackground=C["accent"] if active else C["hover"],
                activeforeground="#06131e" if active else C["accent"],
                bd=0, relief="flat", highlightthickness=0, padx=12, pady=7,
                font=("Microsoft YaHei UI", 9, "bold" if active else "normal"),
                cursor="hand2",
            )

        for text, cmd, active in (
            ("文件管理", lambda: None, True),
            ("GARbro 方案库", self.garbro_extract, False),
            ("BlueKiri 文本工具", self.open_bluekiri_tools, False),
            ("刷新本地目录", self.refresh_local, False),
        ):
            b = navbtn(text, cmd, active)
            b.pack(side="left", padx=(0, 5))
            if not active:
                b.bind("<Enter>", lambda _e, w=b: w.configure(bg=C["hover"]))
                b.bind("<Leave>", lambda _e, w=b: w.configure(bg=C["panel"]))
        tk.Button(nav, text="使用说明", command=self.open_guide, bg=C["panel"], fg=C["muted"],
                  activebackground=C["hover"], activeforeground=C["accent"], bd=0,
                  relief="flat", highlightthickness=0, padx=9, pady=7,
                  font=("Microsoft YaHei UI", 9), cursor="hand2").pack(side="right")
        tk.Button(nav, text="关于", command=self.show_about, bg=C["panel"], fg=C["muted"],
                  activebackground=C["hover"], activeforeground=C["accent"], bd=0,
                  relief="flat", highlightthickness=0, padx=9, pady=7,
                  font=("Microsoft YaHei UI", 9), cursor="hand2").pack(side="right", padx=(0, 5))

        titleline = tk.Frame(hero, bg=C["bg"])
        titleline.pack(fill="x")
        tk.Frame(titleline, bg=C["accent"], width=4, height=38).pack(side="left", padx=(0, 10))
        ttl = tk.Frame(titleline, bg=C["bg"])
        ttl.pack(side="left")
        tk.Label(ttl, text="归档文件管理", font=("Microsoft YaHei UI", 20, "bold"),
                 fg=C["text"], bg=C["bg"]).pack(anchor="w")
        tk.Label(ttl, text="本地浏览  ·  单击归档即读取  ·  Ctrl / Shift 可多选 XP3 批量解包  ·  GARbro 自动识别",
                 fg=C["muted"], bg=C["bg"], font=("Microsoft YaHei UI", 9)).pack(anchor="w")
        tk.Label(titleline, text="PLAYNITE-INSPIRED  /  OFFLINE", fg="#5c7a96", bg=C["bg"],
                 font=("Segoe UI", 7, "bold")).pack(side="right", anchor="n", pady=(4, 0))

        # address bar
        top = tk.Frame(content, bg=C["card"], highlightthickness=1, highlightbackground=C["border"])
        top.grid(row=1, column=0, sticky="ew", padx=18, pady=(6, 10))
        tk.Label(top, text="地址", bg=C["card"], fg=C["accent"],
                 font=("Microsoft YaHei UI", 9, "bold")).pack(side="left", padx=(12, 8), pady=8)
        self.path_entry = ttk.Entry(top, textvariable=self.path_var)
        self.path_entry.pack(side="left", fill="x", expand=True, padx=(0, 8), pady=8)
        self.path_entry.bind("<Return>", lambda _e: self._goto_path())
        ttk.Button(top, text="转到", style="Accent.TButton",
                   command=self._goto_path).pack(side="left", padx=(0, 5), pady=6)
        ttk.Button(top, text="↑ 上一级", style="Tool.TButton",
                   command=self.go_parent).pack(side="left", padx=(0, 5), pady=6)
        ttk.Button(top, text="主目录", style="Tool.TButton",
                   command=lambda: self.navigate(Path.home())).pack(side="left", padx=(0, 5), pady=6)
        self.btn_choose_file = ttk.Button(
            top, text="选择文件…", style="Accent.TButton",
            command=self.choose_archive,
        )
        self.btn_choose_file.pack(side="left", padx=(4, 5), pady=6)
        self.btn_choose_folder = ttk.Button(
            top, text="选择文件夹…", style="Tool.TButton",
            command=self.choose_folder,
        )
        self.btn_choose_folder.pack(side="left", padx=(0, 5), pady=6)
        self._action_buttons += [self.btn_choose_file, self.btn_choose_folder]

        # main split
        main = ttk.Panedwindow(content, orient=tk.HORIZONTAL)
        main.grid(row=2, column=0, sticky="nsew", padx=18, pady=(0, 10))
        self._main_pane = main

        # ------------------------------------------ left: local file card
        left = tk.Frame(main, bg=C["card"], highlightthickness=1, highlightbackground=C["border"])
        main.add(left, weight=1)
        lhead = tk.Frame(left, bg=C["card"])
        lhead.pack(fill="x", padx=12, pady=(10, 0))
        tk.Label(lhead, text="本地文件", bg=C["card"], fg=C["text"],
                 font=("Microsoft YaHei UI", 11, "bold")).pack(side="left")
        tk.Label(lhead, text="LOCAL", bg=C["card"], fg=C["accent"],
                 font=("Segoe UI", 7, "bold")).pack(side="left", padx=(8, 0))
        tk.Label(left, textvariable=self.local_title_var, bg=C["card"], fg=C["muted"],
                 anchor="w", font=("Consolas", 8)).pack(fill="x", padx=12, pady=(2, 4))
        # Keep this action row visible even when the window is at its minimum
        # height: pack it from the bottom before the expanding tree takes space.
        lbtns = tk.Frame(left, bg=C["card"])
        lbtns.pack(side="bottom", fill="x", padx=10, pady=(2, 10))
        b = ttk.Button(lbtns, text="打包当前文件夹为 XP3…", style="Tool.TButton",
                       command=lambda: self.open_repack_dialog(self.local_dir))
        b.pack(side="left")
        self._action_buttons.append(b)
        self.btn_pack_this = b
        ltf = tk.Frame(left, bg=C["card"])
        ltf.pack(fill="both", expand=True, padx=10, pady=(2, 4))
        ltf.rowconfigure(0, weight=1)
        ltf.columnconfigure(0, weight=1)
        self.local_tree = ttk.Treeview(
            ltf, columns=("size", "kind", "mtime"), show="tree headings",
            selectmode="extended", height=14,
        )
        self.local_tree.heading("#0", text="名称")
        self.local_tree.heading("size", text="大小")
        self.local_tree.heading("kind", text="类型")
        self.local_tree.heading("mtime", text="修改时间")
        self.local_tree.column("#0", width=150, stretch=True)
        self.local_tree.column("size", width=54, anchor="e", stretch=False)
        self.local_tree.column("kind", width=64, stretch=False)
        self.local_tree.column("mtime", width=110, stretch=False)
        lys = ttk.Scrollbar(ltf, orient="vertical", command=self.local_tree.yview)
        self.local_tree.configure(yscrollcommand=lys.set)
        self.local_tree.grid(row=0, column=0, sticky="nsew")
        lys.grid(row=0, column=1, sticky="ns")
        self.local_tree.bind("<ButtonRelease-1>", self._on_local_click)
        self.local_tree.bind("<Double-1>", self._on_local_double)
        self.local_tree.bind("<Return>", self._on_local_enter)

        # ------------------------------------------ right: archive card
        right = tk.Frame(main, bg=C["card"], highlightthickness=1, highlightbackground=C["border"])
        main.add(right, weight=2)
        rhead = tk.Frame(right, bg=C["card"])
        rhead.pack(fill="x", padx=12, pady=(10, 0))
        tk.Label(rhead, textvariable=self.archive_kind_var, bg=C["card"], fg=C["text"],
                 font=("Microsoft YaHei UI", 11, "bold")).pack(side="left")
        tk.Label(rhead, text="ARCHIVE", bg=C["card"], fg=C["accent"],
                 font=("Segoe UI", 7, "bold")).pack(side="left", padx=(8, 0))
        self.archive_meta_label = tk.Label(rhead, textvariable=self.archive_meta_var,
                                           bg=C["card"], fg=C["muted"],
                                           font=("Microsoft YaHei UI", 8))
        self.archive_meta_label.pack(side="right")
        for text, opened in (("折叠全部", False), ("展开全部", True)):
            link = tk.Label(rhead, text=text, bg=C["card"], fg=C["accent"], cursor="hand2",
                            font=("Microsoft YaHei UI", 8))
            link.pack(side="right", padx=(0, 10))
            link.bind("<Button-1>", lambda _e, o=opened: self._set_all_open(o))
        tk.Label(right, textvariable=self.archive_title_var, bg=C["card"], fg=C["muted"],
                 anchor="w", font=("Consolas", 8)).pack(fill="x", padx=12, pady=(2, 4))

        frow = tk.Frame(right, bg=C["card"])
        frow.pack(fill="x", padx=10, pady=(2, 2))
        tk.Label(frow, text="筛选文件名", bg=C["card"], fg=C["muted"]).pack(side="left", padx=(0, 6))
        fe = ttk.Entry(frow, textvariable=self.filter_var)
        fe.pack(side="left", fill="x", expand=True, padx=(0, 5))
        fe.bind("<Return>", lambda _e: self.apply_filter())
        ttk.Button(frow, text="筛选", style="Tool.TButton", command=self.apply_filter).pack(side="left")
        ttk.Button(frow, text="清除", style="Tool.TButton", command=self.clear_filter).pack(side="left", padx=(4, 0))

        rtf = tk.Frame(right, bg=C["card"])
        rtf.rowconfigure(0, weight=1)
        rtf.columnconfigure(0, weight=1)
        self.archive_tree = ttk.Treeview(
            rtf, columns=("size", "packed", "encrypted", "mtime"), show="tree headings",
            selectmode="extended", height=14,
        )
        self.archive_tree.heading("#0", text="归档内文件")
        self.archive_tree.heading("size", text="原始大小")
        self.archive_tree.heading("packed", text="压缩后")
        self.archive_tree.heading("encrypted", text="加密")
        self.archive_tree.heading("mtime", text="时间")
        self.archive_tree.column("#0", width=270, stretch=True)
        self.archive_tree.column("size", width=74, anchor="e", stretch=False)
        self.archive_tree.column("packed", width=74, anchor="e", stretch=False)
        self.archive_tree.column("encrypted", width=38, anchor="center", stretch=False)
        self.archive_tree.column("mtime", width=104, stretch=False)
        rys = ttk.Scrollbar(rtf, orient="vertical", command=self.archive_tree.yview)
        rxs = ttk.Scrollbar(rtf, orient="horizontal", command=self.archive_tree.xview)
        self.archive_tree.configure(yscrollcommand=rys.set, xscrollcommand=rxs.set)
        self.archive_tree.grid(row=0, column=0, sticky="nsew")
        rys.grid(row=0, column=1, sticky="ns")
        rxs.grid(row=1, column=0, sticky="ew")
        self.archive_tree.bind("<Double-1>", self._on_archive_double)
        self.archive_tree.bind("<Return>", self._on_archive_enter)

        opts = tk.Frame(right, bg=C["card"])
        tk.Label(opts, text="加密方式（解包 / 打包共用）", bg=C["card"], fg=C["muted"]).pack(side="left")
        self.enc_combo = ttk.Combobox(
            opts, textvariable=self.enc_var, values=xp3.ENCRYPTION_TYPES,
            state="readonly", width=19,
        )
        self.enc_combo.pack(side="left", padx=(6, 10))
        ttk.Checkbutton(opts, text="解包时 descramble 文本",
                        variable=self.descramble_var).pack(side="left")

        rbtns = tk.Frame(right, bg=C["card"])
        for text, cmd, st in (
            ("预览", self.preview_selected, "Tool.TButton"),
            ("解包选中…", self.extract_selected, "Tool.TButton"),
            ("解包全部…", self.extract_all, "Tool.TButton"),
            ("批量解包 XP3…", self.batch_extract_xp3, "Tool.TButton"),
            ("导出清单…", self.export_csv, "Tool.TButton"),
        ):
            b = ttk.Button(rbtns, text=text, command=cmd, style=st)
            b.pack(side="left", padx=(0, 5))
            self._action_buttons.append(b)
        # Reserve the bottom action rows before the expanding tree gets its
        # space.  Otherwise at the default 820px height the tree swallows the
        # whole right card and the encryption / 预览 / 解包 buttons vanish.
        rbtns.pack(side="bottom", fill="x", padx=10, pady=(2, 10))
        opts.pack(side="bottom", fill="x", padx=10, pady=(0, 2))
        rtf.pack(fill="both", expand=True, padx=10, pady=(2, 4))

        # bottom status + progress
        bottom = tk.Frame(content, bg=C["bg"])
        bottom.grid(row=3, column=0, sticky="ew", padx=18, pady=(0, 4))
        tk.Label(bottom, text="STATUS", bg=C["bg"], fg=C["accent"],
                 font=("Segoe UI", 7, "bold")).pack(side="left", padx=(0, 8))
        tk.Label(bottom, textvariable=self.status_var, anchor="w", bg=C["bg"],
                 fg=C["text"], font=("Microsoft YaHei UI", 9)).pack(side="left", fill="x", expand=True)
        self.progress = ttk.Progressbar(bottom, length=250, mode="determinate")
        self.progress.pack(side="right", padx=(8, 0))

        # log card
        logf = tk.Frame(content, bg=C["card"], highlightthickness=1, highlightbackground=C["border"])
        logf.grid(row=4, column=0, sticky="ew", padx=18, pady=(0, 14))
        lh = tk.Frame(logf, bg=C["card"])
        lh.pack(fill="x", padx=10, pady=(7, 3))
        tk.Label(lh, text="运行日志", bg=C["card"], fg=C["text"],
                 font=("Microsoft YaHei UI", 9, "bold")).pack(side="left")
        tk.Label(lh, text="LOG", bg=C["card"], fg=C["accent"],
                 font=("Segoe UI", 7, "bold")).pack(side="left", padx=(8, 0))
        lsf = tk.Frame(logf, bg=C["card"])
        lsf.pack(fill="x", padx=10, pady=(0, 8))
        self.log_text = tk.Text(
            lsf, height=5, wrap="none", font=("Consolas", 9),
            state="disabled", background="#0a1320", foreground="#c4d4e6",
            insertbackground=C["text"], selectbackground=C["sel"], relief="flat", bd=0,
        )
        lsb = ttk.Scrollbar(lsf, orient="vertical", command=self.log_text.yview)
        self.log_text.configure(yscrollcommand=lsb.set)
        lsb.pack(side="right", fill="y")
        self.log_text.pack(side="left", fill="both", expand=True)

        self.root.after(250, self._place_sash)

    def _place_sash(self, attempt: int = 0):
        # ttk.Panedwindow can silently ignore sashpos() before its first map.
        # Retry a few times until the pane has a real width.
        try:
            if self._main_pane.winfo_width() > 900:
                self._main_pane.sashpos(0, 418)
                return
        except tk.TclError:
            pass
        if attempt < 8:
            self.root.after(200, lambda: self._place_sash(attempt + 1))

    def _bind_shortcuts(self):
        self.root.bind("<Control-o>", lambda _e: self.choose_archive())
        self.root.bind("<F5>", lambda _e: self.refresh_local())
        self.root.protocol("WM_DELETE_WINDOW", self._on_close)

    # ------------------------------------------------------------- local files
    def refresh_local(self):
        self.navigate(self.local_dir)

    def _goto_path(self):
        """Address-bar action: a directory goes to the browser, a file opens."""
        try:
            p = Path(str(self.path_var.get()).strip().strip('"')).expanduser()
            if not p.is_absolute():
                p = self.local_dir / p
            p = p.resolve()
        except OSError as exc:
            messagebox.showerror("路径错误", str(exc))
            return
        if p.is_file():
            self.open_any_file(p)
            return
        self.navigate(p)

    def navigate(self, path, select: Path | None = None):
        if self._busy:
            self._set_status("当前有任务正在运行，请稍候再切换目录。")
            return
        self._cancel_local_open_timer()
        try:
            p = Path(str(path).strip().strip('"')).expanduser()
            if not p.is_absolute():
                p = (self.local_dir / p)
            p = p.resolve()
        except OSError as exc:
            messagebox.showerror("路径错误", str(exc))
            return
        if not p.is_dir():
            messagebox.showerror("路径错误", f"找不到文件夹：\n{p}")
            return
        self.local_dir = p
        self.path_var.set(str(p))
        self.local_title_var.set(short_path(str(p), 70))
        for iid in self.local_tree.get_children(""):
            self.local_tree.delete(iid)
        self.local_map = {}
        try:
            entries = list(os.scandir(p))
        except OSError as exc:
            self._set_status(f"无法读取目录：{exc}")
            return
        rows = []
        for de in entries:
            try:
                st = de.stat(follow_symlinks=False)
                isdir = de.is_dir(follow_symlinks=False)
            except OSError:
                continue
            rows.append((de, st, isdir))
        rows.sort(key=lambda x: (not x[2], x[0].name.casefold()))
        select_key = None
        if select is not None:
            try:
                select_key = os.path.normcase(str(Path(select).expanduser().resolve()))
            except OSError:
                select_key = None
        selected_iid = ""
        for i, (de, st, isdir) in enumerate(rows):
            iid = f"L{i}"
            path_obj = Path(de.path)
            self.local_map[iid] = path_obj
            name = de.name + ("/" if isdir else "")
            kind = type_label_for(path_obj, isdir)
            size = "" if isdir else human_size(st.st_size)
            self.local_tree.insert(
                "", "end", iid=iid, text=safe_tree_text(name),
                values=(size, kind, friendly_time(st.st_mtime)),
            )
            if select_key is not None and os.path.normcase(str(path_obj)) == select_key:
                selected_iid = iid
        if selected_iid:
            self.local_tree.selection_set(selected_iid)
            self.local_tree.focus(selected_iid)
            self.local_tree.see(selected_iid)
        if not rows:
            self._set_status(f"空文件夹：{p}")
        else:
            self._set_status(f"当前目录：{p}（{len(rows)} 项）")

    def go_parent(self):
        parent = self.local_dir.parent
        if parent != self.local_dir:
            self.navigate(parent)

    def _cancel_local_open_timer(self):
        if self._local_open_after is not None:
            try:
                self.root.after_cancel(self._local_open_after)
            except tk.TclError:
                pass
        self._local_open_after = None
        self._local_open_pending = None

    def _on_local_click(self, event):
        """Activate an archive in the right pane after a single click.

        Ctrl / Shift clicks are for selecting several XP3 files for batch
        extraction, so they must not replace the archive on the right.
        """
        if getattr(event, "state", 0) & 0x0005:
            self._cancel_local_open_timer()
            return
        region = self.local_tree.identify_region(event.x, event.y)
        iid = self.local_tree.identify_row(event.y)
        path = self.local_map.get(iid) if iid else None
        if region not in ("cell", "tree") or path is None:
            self._cancel_local_open_timer()
            return
        if not path.is_file() or path.suffix.lower().lstrip(".") not in QUICK_OPEN_ARCHIVE_EXTS:
            self._cancel_local_open_timer()
            return
        if self.archive_path == path:
            return
        if self._busy:
            self._set_status("当前有任务正在运行，请稍候再自动读取归档。")
            return
        self._cancel_local_open_timer()
        self._local_open_pending = path
        self._local_open_after = self.root.after(140, self._open_pending_local_archive)

    def _open_pending_local_archive(self):
        path = self._local_open_pending
        self._local_open_after = None
        self._local_open_pending = None
        if path is None or self._busy or self.archive_path == path:
            return
        self.open_any_file(path)

    def _on_local_double(self, event):
        if getattr(event, "state", 0) & 0x0005:
            return
        iid = self.local_tree.identify_row(event.y)
        if iid:
            self._open_local_path(self.local_map.get(iid))

    def _on_local_enter(self, _event=None):
        sel = self.local_tree.selection()
        if sel:
            self._open_local_path(self.local_map.get(sel[0]))

    def _open_local_path(self, path: Path | None):
        if path is None:
            return
        if path.is_dir():
            self.navigate(path)
        elif path.suffix.lower().lstrip(".") in ARCHIVE_EXTS:
            self._cancel_local_open_timer()
            if self.archive_path != path:
                self.open_any_file(path)
        else:
            try:
                os.startfile(str(path))  # type: ignore[attr-defined]
            except OSError as exc:
                messagebox.showerror("无法打开", str(exc))

    def choose_archive(self):
        if self._busy:
            self._set_status("当前有任务正在运行，请稍候。")
            return
        initial = self.local_dir if self.local_dir.is_dir() else HERE
        f = filedialog.askopenfilename(
            parent=self.root,
            title="选择文件（XP3 / ZIP 等归档，GARbro 自动识别格式）",
            initialdir=str(initial),
            filetypes=ARCHIVE_FILETYPES,
        )
        if f:
            self.open_any_file(Path(f))

    def choose_folder(self):
        if self._busy:
            self._set_status("当前有任务正在运行，请稍候。")
            return
        d = filedialog.askdirectory(
            parent=self.root, title="选择文件夹",
            initialdir=str(self.local_dir),
        )
        if d:
            self.navigate(Path(d))

    # ---------------------------------------------------------------- archive
    def open_any_file(self, path: Path | str) -> bool:
        """Open a path picked from disk, whatever archive format it is."""
        if self._busy:
            self._set_status("当前有任务正在运行，请稍候。")
            return False
        try:
            p = Path(path).expanduser().resolve()
        except OSError as exc:
            messagebox.showerror("打开失败", str(exc))
            return False
        if not p.is_file():
            messagebox.showerror("打开失败", f"找不到文件：\n{p}")
            return False
        # XP3 gets the fast built-in parser first; GARbro's generic reader is
        # a fallback for unusual XP3 headers and all other archive formats.
        if p.suffix.lower() == ".xp3":
            if self.open_archive(p, show_errors=False):
                return True
            self._log(f"XP3 快速解析失败，尝试 GARbro 通用方式：{p.name}")
        return self.open_generic_archive(p)

    def open_archive(self, path: Path | str, *, show_errors: bool = True) -> bool:
        if self._busy:
            self._set_status("当前有任务正在运行，请稍候。")
            return False
        try:
            p = Path(path).expanduser().resolve()
        except OSError as exc:
            messagebox.showerror("打开失败", str(exc))
            return False
        if not p.is_file():
            if show_errors:
                messagebox.showerror("打开失败", f"找不到文件：\n{p}")
            return False
        try:
            entries = xp3.parse_xp3_index(p)
            safe, hidden = xp3.safe_entries(entries)
        except Exception as exc:
            if show_errors:
                messagebox.showerror("打开失败", f"这个文件不是可识别的 XP3，或索引损坏：\n{exc}")
            self._log(f"XP3 快速解析失败 {p.name}: {exc}")
            return False
        self.archive_mode = "xp3"
        self.archive_kind_var.set("XP3 归档")
        self.archive_path = p
        self.entries = entries
        self.safe_entries = safe
        self.hidden_entries = hidden
        self.encrypted_count = sum(1 for e in safe if e.encrypted)
        self.filter_var.set("")
        self._active_filter = ""
        self._build_archive_tree(safe)
        self.archive_title_var.set("当前归档：" + short_path(str(p), 58))
        bits = [f"{len(safe):,} 条", f"解压 {human_size(sum(e.uncompressed_size for e in safe))}"]
        if hidden:
            bits.append(f"隐藏 {len(hidden)} 条")
        if self.encrypted_count:
            bits.append(f"加密 {self.encrypted_count}")
        self.archive_meta_var.set(" · ".join(bits))
        self._log(f"已打开 {p}：{len(entries)} 个索引条目（显示 {len(safe)} 个）。")
        # Keep both panes on the same place: point the local browser at the
        # archive's folder and select the archive file it came from.
        try:
            self.navigate(p.parent, select=p)
        except Exception:
            self._set_status("归档已打开，但左侧目录同步失败。")
        if self.encrypted_count:
            self._set_status(
                f"此归档含 {self.encrypted_count} 个加密条目：KrkrXP3 选“加密方式”，"
                "游戏专用方案用“GARbro 解包…”。"
            )
        else:
            self._set_status(f"已打开 {p.name}（{len(safe)} 个条目）。")
        return True

    def _run_garbro_list(self, path: Path) -> tuple[list[GarEntry], int]:
        """Ask the GARbro bridge to identify and list an archive generically."""
        args = [
            str(GARBRO_BRIDGE), "--engine", str(GARBRO_DIR),
            "list", str(path), "",
        ]
        cp = subprocess.run(
            args, capture_output=True, timeout=180, creationflags=NO_WINDOW,
        )
        text = cp.stdout.decode("utf-8-sig", "replace")
        errout = cp.stderr.decode("utf-8-sig", "replace")
        entries: list[GarEntry] = []
        info: list[str] | None = None
        error_line = ""
        for raw in text.splitlines():
            if not raw:
                continue
            parts = raw.split("\t")
            tag = parts[0]
            if tag == "INFO" and len(parts) >= 6:
                info = parts
            elif tag == "ENTRY" and len(parts) >= 6:
                try:
                    idx = int(parts[1])
                    usize = int(parts[2])
                    csize = int(parts[3])
                    enc = parts[4].strip().lower() not in ("", "0", "false", "no")
                    name = base64.b64decode(parts[5]).decode("utf-8", "replace")
                except Exception:
                    continue
                name = name.replace("\\", "/").lstrip("/")
                if name:
                    entries.append(GarEntry(
                        index=idx, path=name, uncompressed_size=usize,
                        compressed_size=csize, encrypted=enc,
                    ))
            elif tag == "ERROR":
                error_line = parts[1].strip() if len(parts) > 1 else raw.strip()
        if cp.returncode != 0:
            detail = error_line or errout.strip()
            if not detail:
                lines = [ln for ln in text.splitlines() if ln.strip()]
                detail = lines[-1] if lines else f"garbro_bridge 退出码 {cp.returncode}"
            raise RuntimeError(detail)
        n_enc = 0
        if info:
            try:
                n_enc = int(info[5])
            except (ValueError, IndexError):
                n_enc = 0
        if not n_enc:
            n_enc = sum(1 for e in entries if e.encrypted)
        return entries, n_enc

    def open_generic_archive(self, path: Path | str) -> bool:
        """Open any archive GARbro understands (ZIP, 7z, game packs, ...)."""
        if self._busy:
            self._set_status("当前有任务正在运行，请稍候。")
            return False
        try:
            p = Path(path).expanduser().resolve()
        except OSError as exc:
            messagebox.showerror("打开失败", str(exc))
            return False
        if not p.is_file():
            messagebox.showerror("打开失败", f"找不到文件：\n{p}")
            return False
        if not self._garbro_ready():
            return False
        self._set_status(f"正在用 GARbro 识别归档：{p.name}…")
        self._log(f"GARbro 通用识别：{p}")
        try:
            entries, n_enc = self._run_garbro_list(p)
        except Exception as exc:
            self._log(f"GARbro 通用打开失败 {p.name}: {exc}")
            msg = f"GARbro 无法把这个文件当作归档打开：\n{p}\n\n{exc}"
            if p.suffix.lower() == ".xp3":
                msg += "\n\n如果这是 XP3，可尝试“GARbro 方案库”里的游戏专用加密方案。"
            messagebox.showerror("无法打开归档", msg)
            self._set_status(f"无法识别归档：{p.name}")
            return False
        safe, hidden = xp3.safe_entries(entries)
        self.archive_mode = "garbro"
        self.archive_path = p
        self.entries = entries
        self.safe_entries = safe
        self.hidden_entries = hidden
        self.encrypted_count = max(n_enc, sum(1 for e in safe if e.encrypted))
        suffix = p.suffix[1:].upper() if p.suffix else ""
        self.archive_kind_var.set(f"{suffix} 归档 · GARbro" if suffix else "GARbro 通用归档")
        self.filter_var.set("")
        self._active_filter = ""
        self._build_archive_tree(safe)
        self.archive_title_var.set("当前归档：" + short_path(str(p), 58))
        bits = [f"{len(safe):,} 条", f"解压 {human_size(sum(e.uncompressed_size for e in safe))}"]
        if hidden:
            bits.append(f"隐藏 {len(hidden)} 条")
        if self.encrypted_count:
            bits.append(f"加密 {self.encrypted_count}")
        self.archive_meta_var.set(" · ".join(bits))
        self._log(
            f"已通过 GARbro 通用模式打开 {p}：{len(entries)} 个条目（显示 {len(safe)} 个）。"
        )
        try:
            self.navigate(p.parent, select=p)
        except Exception:
            self._set_status("归档已打开，但左侧目录同步失败。")
        self._set_status(
            f"已通过 GARbro 打开 {p.name}（{len(safe)} 个条目，通用模式）。"
        )
        return True

    def _build_archive_tree(self, entries):
        tree = self.archive_tree
        for iid in tree.get_children(""):
            tree.delete(iid)
        self.entry_by_item = {}
        if not entries:
            return
        # Build directory nodes from sorted paths, then populate totals.
        dirs: dict[str, str] = {}
        totals: dict[str, list[int]] = {}
        sorted_entries = sorted(entries, key=lambda e: e.path.casefold())
        for e in sorted_entries:
            parts = e.path.split("/")
            for depth in range(1, len(parts)):
                d = "/".join(parts[:depth])
                if d not in dirs:
                    parent_path = "/".join(parts[: depth - 1])
                    parent = dirs.get(parent_path, "")
                    iid = tree.insert(parent, "end", text=safe_tree_text(parts[depth - 1] + "/"),
                                      values=("", "", "", ""), open=False)
                    dirs[d] = iid
                    totals[d] = [0, 0]
                totals[d][0] += e.uncompressed_size
                totals[d][1] += 1
            parent = dirs.get("/".join(parts[:-1]), "")
            iid = tree.insert(
                parent, "end", text=safe_tree_text(parts[-1]),
                values=(
                    human_size(e.uncompressed_size),
                    human_size(e.compressed_size),
                    "是" if e.encrypted else "",
                    xp3.format_timestamp(e.timestamp_ms),
                ),
            )
            self.entry_by_item[iid] = e
        for d, iid in dirs.items():
            size, count = totals[d]
            tree.item(iid, values=(human_size(size), f"{count} 个文件", "", ""))

    def apply_filter(self):
        text = self.filter_var.get().strip().lower()
        if not self.safe_entries and self.archive_path is None:
            return
        self._active_filter = text
        if not text:
            self._build_archive_tree(self.safe_entries)
            return
        shown = [e for e in self.safe_entries if text in e.path.lower()]
        self._build_archive_tree(shown)
        self._set_status(f"筛选“{text}”：显示 {len(shown):,} / {len(self.safe_entries):,} 个条目")

    def clear_filter(self):
        self.filter_var.set("")
        self.apply_filter()

    def _set_all_open(self, opened: bool):
        def rec(iid):
            for child in self.archive_tree.get_children(iid):
                self.archive_tree.item(child, open=opened)
                rec(child)
        rec("")

    def _selected_entries(self) -> list[xp3.Xp3Entry]:
        result: list[xp3.Xp3Entry] = []
        seen: set[int] = set()

        def walk(iid):
            e = self.entry_by_item.get(iid)
            if e is not None:
                if e.index not in seen:
                    seen.add(e.index)
                    result.append(e)
                return
            for child in self.archive_tree.get_children(iid):
                walk(child)

        for iid in self.archive_tree.selection():
            walk(iid)
        return result

    def _on_archive_double(self, event):
        iid = self.archive_tree.identify_row(event.y)
        if not iid:
            return
        if iid in self.entry_by_item:
            self.preview_selected()
        else:
            self.archive_tree.item(iid, open=not bool(self.archive_tree.item(iid, "open")))

    def _on_archive_enter(self, _event=None):
        self.preview_selected()

    def _gar_extract_entry_bytes(self, entry: GarEntry) -> bytes:
        """Extract one generic entry to a temp directory and return its bytes."""
        if not self.archive_path:
            raise RuntimeError("没有打开的归档")
        outdir = Path(tempfile.mkdtemp(prefix="krkrxp3_gar_preview_"))
        fd, tmp = tempfile.mkstemp(prefix="krkrxp3_gar_preview_", suffix=".txt")
        os.close(fd)
        listfile = Path(tmp)
        try:
            listfile.write_text(entry.path, encoding="utf-8")
            args = [
                str(GARBRO_BRIDGE), "--engine", str(GARBRO_DIR),
                "extract", str(self.archive_path), str(outdir), "", str(listfile),
            ]
            cp = subprocess.run(
                args, capture_output=True, timeout=180, creationflags=NO_WINDOW,
            )
            text = cp.stdout.decode("utf-8-sig", "replace")
            errout = cp.stderr.decode("utf-8-sig", "replace")
            if cp.returncode != 0:
                errline = next(
                    (line.split("\t", 1)[1].strip() for line in text.splitlines()
                     if line.startswith("ERROR\t")), ""
                )
                raise RuntimeError(errline or errout.strip() or f"GARbro 退出码 {cp.returncode}")
            target = outdir.joinpath(*entry.path.split("/"))
            if target.is_file():
                return target.read_bytes()
            produced = [p for p in outdir.rglob("*") if p.is_file()]
            if len(produced) == 1:
                return produced[0].read_bytes()
            raise RuntimeError("GARbro 没有写出这条内容（可能使用了不支持的加密方式）。")
        finally:
            try:
                listfile.unlink()
            except OSError:
                pass
            shutil.rmtree(outdir, ignore_errors=True)

    def preview_selected(self):
        if not self.archive_path:
            messagebox.showinfo("预览", "请先打开一个归档。")
            return
        entries = self._selected_entries()
        if not entries:
            messagebox.showinfo("预览", "请先在右侧选中一个文件。")
            return
        entry = entries[0]
        if self.archive_mode == "garbro":
            try:
                data = self._gar_extract_entry_bytes(entry)
            except Exception as exc:
                messagebox.showerror("预览失败", str(exc))
                self._log(f"预览失败 {entry.path}: {exc}")
                return
        else:
            enc = self.enc_var.get()
            if entry.encrypted and enc == "none":
                messagebox.showwarning(
                    "这条是加密的",
                    "此条目已加密。请先在“加密方式”中选对方案再预览。\n"
                    "krkrxp3 只支持 neko_vol0 / neko_vol1 系列；"
                    "游戏专用方案（如 CxEncryption）请用“GARbro 解包…”导出后用外部程序查看。",
                )
                return
            try:
                data = xp3.read_entry_data(
                    self.archive_path, entry, encryption=enc,
                    descramble=self.descramble_var.get(),
                )
            except Exception as exc:
                messagebox.showerror("预览失败", str(exc))
                self._log(f"预览失败 {entry.path}: {exc}")
                return
        win = PreviewWindow(self.root, entry, data)
        self._preview_windows.append(win)
        self._preview_windows = [w for w in self._preview_windows if w.winfo_exists()]

    # ---------------------------------------------------------------- export
    def export_csv(self):
        if not self.archive_path:
            messagebox.showinfo("导出清单", "请先打开一个归档。")
            return
        f = filedialog.asksaveasfilename(
            parent=self.root,
            title="导出归档清单",
            initialdir=str(self.local_dir),
            initialfile=self.archive_path.stem + "_清单.csv",
            defaultextension=".csv",
            filetypes=[("CSV", "*.csv"), ("所有文件", "*.*")],
        )
        if not f:
            return
        try:
            with open(f, "w", encoding="utf-8-sig", newline="") as fh:
                w = csv.writer(fh)
                w.writerow(["index", "path", "uncompressed_size", "compressed_size",
                            "encrypted", "timestamp_ms", "adler32"])
                for e in self.safe_entries:
                    adler = getattr(e, "adler32", None)
                    w.writerow([e.index, e.path, e.uncompressed_size, e.compressed_size,
                                int(e.encrypted), e.timestamp_ms,
                                f"{adler:08x}" if adler is not None else ""])
        except OSError as exc:
            messagebox.showerror("导出失败", str(exc))
            return
        self._set_status(f"已导出 {len(self.safe_entries):,} 条记录：{f}")
        self._log(f"已导出清单：{f}")
        messagebox.showinfo("导出完成", f"已导出 {len(self.safe_entries):,} 条记录到：\n{f}")

    # -------------------------------------------------------------- extraction
    def _check_exe(self) -> bool:
        if not KRKRXP3_EXE.is_file():
            messagebox.showerror(
                "缺少 krkrxp3.exe",
                f"找不到 krkrxp3.exe：\n{KRKRXP3_EXE}\n\n"
                "可以把它放回这个位置，或设置环境变量 KRKRXP3_EXE。",
            )
            return False
        return True

    def _ask_output_dir(self) -> Path | None:
        d = filedialog.askdirectory(
            parent=self.root, title="选择解包输出文件夹",
            initialdir=str(self.local_dir),
        )
        if not d:
            return None
        p = Path(d).resolve()
        try:
            p.mkdir(parents=True, exist_ok=True)
            if any(p.iterdir()):
                if not messagebox.askyesno(
                    "目录非空",
                    "输出文件夹不是空的，继续会覆盖同名文件。\n要接着解包吗？",
                ):
                    return None
        except OSError as exc:
            messagebox.showerror("输出目录不可用", str(exc))
            return None
        return p

    def _write_gar_entries_file(self, entries) -> Path | None:
        try:
            fd, tmp = tempfile.mkstemp(prefix="krkrxp3_gar_", suffix=".txt")
            os.close(fd)
            p = Path(tmp)
            p.write_text("\n".join(e.path for e in entries), encoding="utf-8")
            return p
        except OSError as exc:
            messagebox.showerror("无法创建临时清单", str(exc))
            return None

    def extract_all(self):
        if self._busy:
            return
        if not self.archive_path:
            messagebox.showinfo("解包全部", "请先打开一个归档。")
            return
        if self.archive_mode == "garbro":
            out = self._ask_output_dir()
            if out is None:
                return
            self._gar_entries_file = None
            args = [
                str(GARBRO_BRIDGE), "--engine", str(GARBRO_DIR),
                "extract", str(self.archive_path), str(out), "",
            ]
            self._log("GARbro 通用模式解包全部条目。")
            self._start_cli(args, "GARbro 解包全部", "gar_generic_extract", out)
            return
        enc = self.enc_var.get()
        if self.encrypted_count and enc == "none":
            messagebox.showwarning(
                "归档是加密的",
                "此归档含 %d 个加密条目。\n请先在“加密方式”中选择正确的方案。\n"
                "若都不适用（例如游戏的 CxEncryption），请用“GARbro 解包…”。" % self.encrypted_count,
            )
            return
        if not self._check_exe():
            return
        out = self._ask_output_dir()
        if out is None:
            return
        args = [str(KRKRXP3_EXE), "-m", "extract", "-e", enc]
        if self.descramble_var.get():
            args.append("--descramble")
        args += [str(self.archive_path), str(out)]
        self._start_cli(args, "解包全部", "extract", out)

    def extract_selected(self):
        if self._busy:
            return
        if not self.archive_path:
            messagebox.showinfo("解包选中", "请先打开一个归档。")
            return
        entries = self._selected_entries()
        if not entries:
            messagebox.showinfo("解包选中", "请先在右侧选中要解包的文件或文件夹。")
            return
        if self.archive_mode == "garbro":
            out = self._ask_output_dir()
            if out is None:
                return
            entries_file = self._write_gar_entries_file(entries)
            if entries_file is None:
                return
            self._gar_entries_file = entries_file
            args = [
                str(GARBRO_BRIDGE), "--engine", str(GARBRO_DIR),
                "extract", str(self.archive_path), str(out), "", str(entries_file),
            ]
            self._log(f"GARbro 通用模式解包选中的 {len(entries):,} 个条目。")
            self._start_cli(args, "GARbro 解包选中", "gar_generic_extract", out)
            return
        enc = self.enc_var.get()
        enc_count = sum(1 for e in entries if e.encrypted)
        if enc_count and enc == "none":
            messagebox.showwarning(
                "选中的文件是加密的",
                "选中项中有 %d 个加密条目。\n请先在“加密方式”中选择正确方案。" % enc_count,
            )
            return
        out = self._ask_output_dir()
        if out is None:
            return
        self._set_busy(True)
        self.progress.configure(mode="determinate", maximum=len(entries), value=0)
        self._set_status(f"正在解包选中的 {len(entries):,} 个条目…")
        self._log(f"开始解包选中：{len(entries):,} 个条目 -> {out}")
        path = self.archive_path
        descramble = self.descramble_var.get()

        def progress(done, total):
            if done == total or done % 10 == 0:
                self._events.put(lambda d=done, t=total: self._on_py_progress(d, t))

        def worker():
            try:
                outcome = xp3.extract_entries(
                    path, entries, out, encryption=enc,
                    descramble=descramble,
                    progress=lambda d, t, _e: progress(d, t),
                )
            except Exception as exc:  # rare: whole-batch failure
                self._events.put(lambda exc=exc: self._finish_extract_error(exc))
                return
            self._events.put(lambda: self._finish_extract_selected(outcome, out))

        threading.Thread(target=worker, daemon=True).start()

    def _on_py_progress(self, done, total):
        self.progress.configure(maximum=max(total, 1), value=done)
        self._set_status(f"正在解包选中：{done:,} / {total:,}")

    def _finish_extract_error(self, exc):
        self._set_busy(False)
        self.progress.configure(value=0)
        self._log(f"解包选中失败：{exc}")
        messagebox.showerror("解包失败", str(exc))

    def _finish_extract_selected(self, outcome, out):
        self._set_busy(False)
        self.progress.configure(value=0)
        n_ok, n_err = len(outcome.written), len(outcome.errors)
        self._log(f"解包选中完成：成功 {n_ok}，失败 {n_err} -> {out}")
        for name, err in outcome.errors[:20]:
            self._log(f"  [失败] {name}: {err}")
        if n_err:
            msg = f"成功 {n_ok} 个，失败 {n_err} 个。\n\n失败项：\n"
            for name, err in outcome.errors[:8]:
                msg += f"• {short_path(name, 80)}：{short_path(err, 100)}\n"
            if n_err > 8:
                msg += f"…另有 {n_err - 8} 项，详见运行日志。"
            messagebox.showwarning("解包完成（有失败）", msg)
        else:
            self._set_status(f"解包完成：{n_ok:,} 个文件 -> {out}")
            if messagebox.askyesno("解包完成", f"已成功解包 {n_ok:,} 个文件到：\n{out}\n\n是否打开输出文件夹？"):
                try:
                    os.startfile(str(out))
                except OSError:
                    pass

    # ------------------------------------------------------ batch XP3 extract
    def batch_extract_xp3(self):
        """Extract several XP3 files, each into an identically named folder."""
        if self._busy:
            return
        if not self._check_exe():
            return

        selected: list[Path] = []
        seen: set[str] = set()
        for iid in self.local_tree.selection():
            p = self.local_map.get(iid)
            if p is None or not p.is_file() or p.suffix.lower() != ".xp3":
                continue
            p = p.resolve()
            key = os.path.normcase(str(p))
            if key not in seen:
                seen.add(key)
                selected.append(p)
        if len(selected) >= 2:
            archives = selected
        else:
            initial = self.local_dir if self.local_dir.is_dir() else HERE
            picked = filedialog.askopenfilenames(
                parent=self.root,
                title="选择要批量解包的 XP3 文件（可按住 Ctrl / Shift 多选）",
                initialdir=str(initial),
                filetypes=[("XP3 归档", "*.xp3"), ("所有文件", "*.*")],
            )
            if not picked:
                return
            archives = []
            for f in picked:
                p = Path(f).expanduser().resolve()
                if p.suffix.lower() != ".xp3":
                    messagebox.showwarning(
                        "只能批量解包 XP3",
                        f"批量解包只处理 .xp3 文件：\n{p.name}\n\n"
                        "请重新选择 .xp3；其他格式可用“选择文件…”在左侧/右侧打开。",
                        parent=self.root,
                    )
                    return
                key = os.path.normcase(str(p))
                if key not in seen:
                    seen.add(key)
                    archives.append(p)
        if not archives:
            return
        missing = [p.name for p in archives if not p.is_file()]
        if missing:
            messagebox.showerror(
                "文件不存在",
                "以下文件已不在原位置：\n" + "\n".join(missing),
                parent=self.root,
            )
            return

        out = filedialog.askdirectory(
            parent=self.root,
            title="选择批量解包的输出文件夹（每个 XP3 会生成一个同名子文件夹）",
            initialdir=str(self.local_dir),
        )
        if not out:
            self._set_status("已取消批量解包。")
            return
        out_root = Path(out).expanduser().resolve()

        jobs: list[tuple[Path, Path]] = []
        dest_owner: dict[str, Path] = {}
        for arc in archives:
            folder_name = arc.stem.rstrip(" .") or arc.stem
            dest = out_root / folder_name
            key = os.path.normcase(str(dest))
            if key in dest_owner:
                messagebox.showerror(
                    "同名子文件夹冲突",
                    f"这两个 XP3 会解包到同一个子文件夹：\n{arc.name}、{dest_owner[key].name}\n\n"
                    "请分批解包，或先重命名其中一个 XP3。",
                    parent=self.root,
                )
                return
            dest_owner[key] = arc
            if dest.exists() and not dest.is_dir():
                messagebox.showerror(
                    "输出路径冲突",
                    f"需要创建名为“{folder_name}”的子文件夹，但那里已有一个同名文件：\n{dest}\n\n"
                    "请先改名或换一个输出文件夹。",
                    parent=self.root,
                )
                return
            jobs.append((arc, dest))

        occupied = [dest for _arc, dest in jobs if dest.is_dir() and any(dest.iterdir())]
        if occupied:
            shown = "\n".join(f"• {d.name}" for d in occupied[:8])
            if len(occupied) > 8:
                shown += f"\n…另有 {len(occupied) - 8} 个"
            if not messagebox.askyesno(
                "同名子文件夹已存在",
                f"以下输出子文件夹已经存在且非空：\n{shown}\n\n"
                "继续解包会覆盖同名文件，其他旧文件会保留。要接着解包吗？",
                icon="warning",
                parent=self.root,
            ):
                self._set_status("已取消批量解包。")
                return

        enc = self.enc_var.get()
        prepared: list[tuple[Path, Path, str]] = []
        encrypted_jobs: list[tuple[Path, int]] = []
        for arc, dest in jobs:
            n_enc = 0
            try:
                parsed = xp3.parse_xp3_index(arc)
                safe, _hidden = xp3.safe_entries(parsed)
                n_enc = sum(1 for e in safe if e.encrypted)
            except Exception as exc:
                self._log(f"[批量] 预读 {arc.name} 索引失败：{exc}")
            if n_enc:
                encrypted_jobs.append((arc, n_enc))
                prepared.append((arc, dest, enc))
            else:
                prepared.append((arc, dest, "none"))
        if encrypted_jobs and enc == "none":
            shown = "\n".join(f"• {a.name}（{c} 个加密条目）" for a, c in encrypted_jobs[:8])
            if len(encrypted_jobs) > 8:
                shown += f"\n…另有 {len(encrypted_jobs) - 8} 个"
            messagebox.showwarning(
                "有加密的 XP3",
                "以下归档含加密条目：\n" + shown + "\n\n"
                "请先在右下角“加密方式”里选择正确方案（如 neko_vol0 / neko_vol1），再点“批量解包 XP3…”。\n"
                "若都不适用（如游戏的 CxEncryption），请逐个打开后用“GARbro 方案库”处理。",
                parent=self.root,
            )
            self._set_status("批量解包取消：请先选择加密方式。")
            return

        self._start_batch_xp3(prepared, out_root)

    def _start_batch_xp3(self, jobs: list[tuple[Path, Path, str]], out_root: Path):
        self._set_busy(True)
        self.progress.configure(mode="indeterminate")
        self.progress.start(12)
        self._set_status(f"正在批量解包 {len(jobs)} 个 XP3…")
        descramble = self.descramble_var.get()
        self._log(f"批量解包开始：{len(jobs)} 个 XP3 → {out_root}")
        self._log("输出规则：每个 XP3 写入与原文件同名的子文件夹（例如 data.xp3 → data\\）。")

        def worker():
            results: list[tuple[Path, Path, int, int]] = []
            for idx, (arc, dest, enc) in enumerate(jobs, 1):
                self._events.put(
                    lambda i=idx, n=len(jobs), p=arc, d=dest:
                    self._on_batch_job_start(i, n, p, d)
                )
                args = [str(KRKRXP3_EXE), "-m", "extract", "-e", enc]
                if descramble:
                    args.append("--descramble")
                args += [str(arc), str(dest)]
                files = 0
                rc = -1
                try:
                    dest.mkdir(parents=True, exist_ok=True)
                    proc = subprocess.Popen(
                        args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                        text=True, encoding="utf-8", errors="replace",
                        bufsize=1, creationflags=NO_WINDOW,
                    )
                    assert proc.stdout is not None
                    for raw in proc.stdout:
                        line = raw.rstrip("\r\n")
                        if not line:
                            continue
                        if "extracted file" in line:
                            files += 1
                            if files == 1 or files % 25 == 0:
                                self._events.put(
                                    lambda i=idx, n=len(jobs), a=arc, f=files:
                                    self._on_batch_file_progress(i, n, a, f)
                                )
                        else:
                            self._events.put(lambda line=line: self._append_log("  " + line))
                    rc = proc.wait()
                except Exception as exc:
                    self._events.put(
                        lambda a=arc, exc=exc: self._append_log(f"[批量] {a.name} 启动失败：{exc}")
                    )
                    rc = -1
                results.append((arc, dest, rc, files))
                self._events.put(
                    lambda i=idx, n=len(jobs), a=arc, r=rc, f=files:
                    self._on_batch_job_done(i, n, a, r, f)
                )
            self._events.put(lambda: self._finish_batch_xp3(results, out_root))

        threading.Thread(target=worker, daemon=True).start()

    def _on_batch_job_start(self, index, total, arc, dest):
        self._set_status(f"正在批量解包 {index}/{total}：{arc.name} → {dest.name}\\ …")
        self._log(f"[批量 {index}/{total}] 开始解包 {arc}（输出：{dest}）")

    def _on_batch_file_progress(self, index, total, arc, files):
        self._set_status(f"正在批量解包 {index}/{total}：{arc.name}（已写出 {files:,} 个文件）")

    def _on_batch_job_done(self, index, total, arc, rc, files):
        if rc == 0:
            self._log(f"[批量 {index}/{total}] {arc.name} 完成：写出 {files:,} 个文件。")
        else:
            self._log(f"[批量 {index}/{total}] {arc.name} 失败（退出码 {rc}）：写出 {files:,} 个文件。")

    def _finish_batch_xp3(self, results, out_root: Path):
        self.progress.stop()
        self.progress.configure(mode="determinate", value=0)
        self._set_busy(False)
        ok = [r for r in results if r[2] == 0]
        failed = [r for r in results if r[2] != 0]
        total_files = sum(r[3] for r in results)
        self._log(
            f"批量解包结束：成功 {len(ok)}/{len(results)} 个归档，"
            f"共写出 {total_files:,} 个文件 → {out_root}"
        )
        for arc, dest, rc, files in failed:
            self._log(f"  [失败] {arc}（退出码 {rc}，写出 {files:,} 个）→ {dest}")
        lines = []
        for arc, dest, rc, files in results:
            if rc == 0:
                lines.append(f"✓ {arc.name} → {dest.name}\\（{files:,} 个文件）")
            else:
                lines.append(f"✗ {arc.name}（退出码 {rc}，已写出 {files:,} 个）")
        shown = lines[:14]
        if len(lines) > 14:
            shown.append(f"…另有 {len(lines) - 14} 个，详见运行日志。")
        if failed:
            self._set_status(f"批量解包完成：成功 {len(ok)} 个，失败 {len(failed)} 个")
        else:
            self._set_status(f"批量解包完成：{len(ok)} 个归档 → {out_root}")
        message = (
            f"共处理 {len(results)} 个 XP3：成功 {len(ok)} 个，失败 {len(failed)} 个，"
            f"累计写出 {total_files:,} 个文件。\n输出位置：\n{out_root}\n\n"
            + "\n".join(shown)
            + "\n\n是否打开输出文件夹？"
        )
        if messagebox.askyesno(
            "批量解包完成" if not failed else "批量解包完成（有失败）",
            message,
            icon="warning" if failed else "info",
            parent=self.root,
        ):
            try:
                os.startfile(str(out_root))
            except OSError:
                pass

    # ------------------------------------------------------------- GARbro
    def _garbro_ready(self) -> bool:
        if not GARBRO_BRIDGE.is_file():
            messagebox.showerror(
                "GARbro 引擎组件缺失",
                f"找不到内置组件 garbro_bridge.exe：\n{GARBRO_BRIDGE}\n\n"
                "工具一般无需手动配置；如果移动过目录，请重新解压完整工具包。",
            )
            return False
        for name in ("GameRes.dll", "ArcFormats.dll"):
            if not (GARBRO_DIR / name).is_file():
                messagebox.showerror(
                    "缺少 GARbro 引擎",
                    f"找不到 {GARBRO_DIR / name}\n\n"
                    "请确认 GARbro 子目录完整；如移动过目录，请重新解压完整工具包。",
                )
                return False
        if not (GARBRO_DIR / "GameData" / "Formats.dat").is_file():
            messagebox.showerror(
                "缺少 GARbro 方案库",
                f"找不到 {GARBRO_DIR / 'GameData' / 'Formats.dat'}",
            )
            return False
        return True

    def _load_garbro_schemes(self) -> list[tuple[str, str]] | None:
        """Return (game title, algorithm type) rows from GARbro's Formats.dat."""
        if self._gar_schemes is not None:
            return self._gar_schemes
        try:
            cp = subprocess.run(
                [str(GARBRO_BRIDGE), "--engine", str(GARBRO_DIR), "schemes"],
                capture_output=True, timeout=120, creationflags=NO_WINDOW,
            )
            text = cp.stdout.decode("utf-8-sig", "replace")
            rows: list[tuple[str, str]] = []
            for line in text.splitlines():
                parts = line.split("\t")
                if len(parts) >= 3 and parts[0] == "SCHEME" and parts[1].strip():
                    rows.append((parts[1], parts[2]))
            if cp.returncode != 0 or not rows:
                err = next((l for l in text.splitlines() if l.startswith("ERROR")), "")
                if not err:
                    err = cp.stderr.decode("utf-8", "replace").strip()
                raise RuntimeError(err or f"garbro_bridge 退出码 {cp.returncode}")
            self._gar_schemes = rows
            return rows
        except Exception as exc:
            messagebox.showerror("GARbro 方案读取失败", f"无法读取 GARbro 加密方案：\n{exc}")
            self._log(f"GARbro 方案读取失败：{exc}")
            return None

    def _auto_probe_scheme(self, candidates: list[str]) -> str | None:
        """Let the GARbro bridge try several schemes and score their output.

        It reads a handful of small entries per candidate and looks for known
        image/audio/font magics and text-like payloads.  The original archive
        is never written to.
        """
        if not self.archive_path or not candidates:
            return None
        if not self._garbro_ready():
            return None
        fd, tmp = tempfile.mkstemp(prefix="krkrxp3_cand_", suffix=".txt")
        os.close(fd)
        cand_file = Path(tmp)
        try:
            cand_file.write_text("\n".join(candidates), encoding="utf-8")
        except OSError as exc:
            messagebox.showerror("无法创建候选清单", str(exc))
            return None

        total = len(candidates)
        best_score = 0
        best_scheme: str | None = None
        self._set_busy(True)
        self.progress.configure(mode="determinate", maximum=max(1, total), value=0)
        self._set_status(f"正在自动尝试 GARbro 方案… 0 / {total}")
        self._log(f"GARbro 自动尝试：{total} 条候选（只读探测，不修改原归档）。")
        try:
            args = [
                str(GARBRO_BRIDGE), "--engine", str(GARBRO_DIR),
                "attempt", str(self.archive_path), str(cand_file),
            ]
            proc = subprocess.Popen(
                args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                text=True, encoding="utf-8", errors="replace",
                bufsize=1, creationflags=NO_WINDOW,
            )
            assert proc.stdout is not None
            for raw in proc.stdout:
                line = raw.rstrip("\r\n")
                if not line:
                    continue
                parts = line.split("\t")
                tag = parts[0]
                if tag == "ATTEMPT_START":
                    continue
                if tag == "PROBE" and len(parts) >= 5:
                    try:
                        idx = int(parts[1])
                        score = int(parts[2])
                    except ValueError:
                        self._append_log(line)
                        continue
                    try:
                        name = base64.b64decode(parts[4]).decode("utf-8", "replace")
                    except Exception:
                        name = parts[4]
                    self.progress.configure(value=min(idx + 1, total))
                    if score > 0 or (idx + 1) % 10 == 0:
                        self._set_status(
                            f"GARbro 自动尝试… {idx + 1}/{total} · {name} · 评分 {score:+d}"
                        )
                    if score > 0 or idx < 8 or (idx + 1) % 20 == 0:
                        detail = f" · {parts[5]}" if len(parts) > 5 else ""
                        self._append_log(f"  [{idx + 1}/{total}] 评分 {score:+d} · {name}{detail}")
                    try:
                        self.root.update_idletasks()
                    except tk.TclError:
                        pass
                elif tag == "STOPPED":
                    self._log(
                        f"自动尝试提前停止：第 {parts[1] if len(parts) > 1 else '?'} / {total} 条命中。"
                    )
                elif tag == "BEST" and len(parts) >= 2:
                    try:
                        best_score = int(parts[1])
                    except ValueError:
                        best_score = 0
                    if best_score > 0 and len(parts) >= 3:
                        try:
                            best_scheme = base64.b64decode(parts[2]).decode("utf-8", "replace")
                        except Exception:
                            best_scheme = parts[2] or None
                elif tag == "DONE":
                    self._log("自动尝试完成：" + (" / ".join(parts[1:]) if len(parts) > 1 else line))
                elif tag == "ERROR":
                    self._append_log("  GARbro: " + (parts[2] if len(parts) > 2 else line))
                else:
                    self._append_log(line)
            rc = proc.wait()
            if best_score > 0 and best_scheme:
                self._log(f"自动探测命中方案：{best_scheme}（评分 {best_score}）。")
                self._set_status(f"自动探测命中：{best_scheme}")
                return best_scheme
            self._log(f"自动尝试未找到可读方案（退出码 {rc}）。")
            messagebox.showwarning(
                "自动尝试未命中",
                f"试了 {total} 条候选，没有找到一个能解出可读内容的方案。\n\n"
                "可以在方案库里改选其他加密类型后重试。",
            )
            self._set_status("GARbro 自动尝试未命中")
            return None
        except Exception as exc:
            self._log(f"GARbro 自动尝试失败：{exc}")
            messagebox.showerror("GARbro 自动尝试失败", str(exc))
            return None
        finally:
            try:
                cand_file.unlink()
            except OSError:
                pass
            self._set_busy(False)
            try:
                self.progress.configure(mode="determinate", value=0)
            except tk.TclError:
                pass

    def garbro_extract(self):
        """List/decrypt/extract an XP3 with one of GARbro's many XP3 schemes."""
        if self._busy:
            return
        if not self.archive_path:
            messagebox.showinfo("GARbro 解包", "请先打开一个归档。")
            return
        if self.archive_mode == "garbro":
            messagebox.showinfo(
                "GARbro 通用归档",
                "当前打开的是 GARbro 通用归档（非 XP3 专用加密流程）。\n\n"
                "直接使用“解包选中…”或“解包全部…”即可，GARbro 会自动识别格式；"
                "“GARbro 方案库”只用于 XP3 的游戏专用加密方案。",
            )
            return
        if not self._garbro_ready():
            return
        rows = self._load_garbro_schemes()
        if rows is None:
            return
        dlg = GarSchemeDialog(self, rows)
        self.root.wait_window(dlg)
        auto_candidates = dlg.auto_candidates
        scheme = dlg.result
        if auto_candidates is not None:
            if not auto_candidates:
                return
            scheme = self._auto_probe_scheme(auto_candidates)
            if not scheme:
                return
        if not scheme:
            return
        if not self.archive_path:
            return

        entries = self._selected_entries()
        wanted: list[xp3.Xp3Entry] | None = None
        if entries:
            ans = messagebox.askyesnocancel(
                "GARbro 解包范围",
                f"当前选中 {len(entries):,} 个条目。\n\n"
                f"“是”：只解包选中的条目\n"
                f"“否”：解包归档中的全部条目\n"
                "“取消”：不操作",
            )
            if ans is None:
                return
            if ans:
                wanted = entries
        out = self._ask_output_dir()
        if out is None:
            return

        entries_file: Path | None = None
        if wanted is not None:
            try:
                fd, tmp = tempfile.mkstemp(prefix="krkrxp3_gar_", suffix=".txt")
                os.close(fd)
                entries_file = Path(tmp)
                entries_file.write_text(
                    "\n".join(e.path for e in wanted), encoding="utf-8",
                )
            except OSError as exc:
                messagebox.showerror("无法创建临时清单", str(exc))
                return
        self._gar_entries_file = entries_file
        args = [
            str(GARBRO_BRIDGE), "--engine", str(GARBRO_DIR),
            "extract", str(self.archive_path), str(out), scheme,
        ]
        if entries_file is not None:
            args.append(str(entries_file))
        scope = f"选中的 {len(wanted):,} 个条目" if wanted is not None else "全部条目"
        self._log(f"GARbro 解包：方案「{scheme}」，{scope}。")
        self._start_cli(args, "GARbro 解包", "gar_extract", out)

    # ------------------------------------------------------------- CLI backend
    def _start_cli(self, args: list[str], title: str, kind: str, target: Path):
        self._set_busy(True)
        self._cli_files = 0
        self._cli_errors = 0
        self.progress.configure(mode="indeterminate")
        self.progress.start(12)
        self._set_status(f"正在{title}…")
        self._log("$ " + subprocess.list2cmdline(args))

        def worker():
            rc = -1
            try:
                proc = subprocess.Popen(
                    args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                    text=True, encoding="utf-8", errors="replace",
                    bufsize=1, creationflags=NO_WINDOW,
                )
                assert proc.stdout is not None
                for raw in proc.stdout:
                    line = raw.rstrip("\r\n")
                    if line:
                        self._events.put(lambda line=line: self._on_cli_line(line))
                rc = proc.wait()
            except Exception as exc:
                self._events.put(lambda exc=exc: self._append_log(f"启动后台程序失败：{exc}"))
            self._events.put(lambda: self._finish_cli(kind, rc, target, title))

        threading.Thread(target=worker, daemon=True).start()

    def _on_cli_line(self, line: str):
        # GARbro helper speaks TSV with Base64-encoded names.
        if line.startswith(("EXTRACT\t", "ERROR\t", "SKIP\t", "MISSING\t", "RESULT\t", "INFO\t")):
            parts = line.split("\t")
            tag = parts[0]
            if tag == "EXTRACT" and len(parts) >= 3:
                try:
                    name = base64.b64decode(parts[2]).decode("utf-8", "replace")
                except Exception:
                    name = parts[2][:60]
                self._cli_files += 1
                self._append_log(f"已解包 [{self._cli_files}] {name}")
                self._set_status(f"正在 GARbro 解包… 已写出 {self._cli_files:,} 个文件")
                return
            if tag == "ERROR" and len(parts) >= 4:
                self._cli_errors += 1
                try:
                    name = base64.b64decode(parts[2]).decode("utf-8", "replace")
                except Exception:
                    name = parts[2][:60]
                self._append_log(f"  [错误] {name}: {parts[3]}")
                return
            if tag == "SKIP" and len(parts) >= 3:
                try:
                    name = base64.b64decode(parts[2]).decode("utf-8", "replace")
                except Exception:
                    name = parts[2][:60]
                self._append_log(f"  [跳过] {name}: {parts[3] if len(parts) > 3 else ''}")
                return
            self._append_log(line)
            return
        self._append_log(line)
        if "extracted file" in line or 'msg="extracted file"' in line:
            self._cli_files += 1
            self._set_status(f"正在解包全部… 已写出 {self._cli_files:,} 个文件")

    def _finish_cli(self, kind: str, rc: int, target: Path, title: str):
        self.progress.stop()
        self.progress.configure(mode="determinate", value=0)
        self._set_busy(False)
        if self._gar_entries_file is not None:
            try:
                self._gar_entries_file.unlink()
            except OSError:
                pass
            self._gar_entries_file = None
        if rc == 0:
            self._log(f"{title}完成（退出码 0）。")
            if kind in ("extract", "gar_extract", "gar_generic_extract"):
                self._set_status(f"解包完成：{target}")
                if messagebox.askyesno(
                    "解包完成",
                    f"{title}完成（退出码 0）。\n日志中写出 {self._cli_files:,} 个文件。\n\n输出文件夹：\n{target}\n\n是否打开？",
                ):
                    try:
                        os.startfile(str(target))
                    except OSError:
                        pass
            elif kind == "repack":
                self._log(f"已生成归档：{target}")
                if target.is_file():
                    self._set_status(f"重新打包完成：{target}（{human_size(target.stat().st_size)}）")
                    messagebox.showinfo("打包完成", f"已生成 XP3：\n{target}\n大小：{human_size(target.stat().st_size)}")
                    self.open_archive(target)
                else:
                    messagebox.showwarning("打包结果异常", "krkrxp3 退出码为 0，但没有找到输出文件。")
        else:
            if kind in ("gar_extract", "gar_generic_extract") and self._cli_files > 0:
                self._log(f"{title}部分完成：成功 {self._cli_files:,}，失败 {self._cli_errors:,}。")
                self._set_status(
                    f"GARbro 解包部分完成：{self._cli_files:,} 个成功，{self._cli_errors:,} 个失败"
                )
                if messagebox.askyesno(
                    "解包完成（有失败项）",
                    f"{title}写出 {self._cli_files:,} 个文件，另有 {self._cli_errors:,} 项失败。\n"
                    "详见运行日志。\n\n是否打开输出文件夹？",
                ):
                    try:
                        os.startfile(str(target))
                    except OSError:
                        pass
                return
            self._log(f"{title}失败（退出码 {rc}）。")
            self._set_status(f"{title}失败（退出码 {rc}）")
            msg = f"{title}失败，退出码 {rc}。\n\n详见运行日志。"
            if kind == "extract":
                msg += "\n常见原因：加密方式不匹配，或使用了 krkrxp3 不支持的游戏专用加密（可换 GARbro）。"
            elif kind == "gar_extract":
                msg += "\n常见原因：加密方案与这个游戏不匹配，或归档不是 GARbro 能识别的 XP3。"
            elif kind == "gar_generic_extract":
                msg += "\n常见原因：该归档使用了 GARbro 无法自动处理的加密/压缩方式，或归档已损坏。"
            messagebox.showerror(title + "失败", msg)

    def start_repack(self, src: Path, out: Path, enc: str,
                     flatten: bool, timestamps: bool, omit: bool):
        if self._busy:
            return
        if not self._check_exe():
            return
        args = [str(KRKRXP3_EXE), "-m", "repack", "-e", enc]
        if flatten:
            args.append("--flatten")
        if timestamps:
            args.append("--save-timestamps")
        if omit:
            args.append("--omit-path-terminators")
        args += [str(src), str(out)]
        self._start_cli(args, "重新打包", "repack", out)

    def open_repack_dialog(self, source: Path | None = None):
        if self._busy:
            return
        src = Path(source) if source else self.local_dir
        RepackDialog(self, src)

    # -------------------------------------------------------------- misc/status
    def _set_status(self, text: str):
        self.status_var.set(text)

    def _append_log(self, text: str):
        try:
            self.log_text.configure(state="normal")
            self.log_text.insert("end", text + "\n")
            # keep Tk Text light for big archives
            try:
                lines = int(self.log_text.index("end-1c").split(".")[0])
                if lines > 3000:
                    self.log_text.delete("1.0", "1001.0")
            except tk.TclError:
                pass
            self.log_text.see("end")
            self.log_text.configure(state="disabled")
        except tk.TclError:
            pass

    def _log(self, text: str):
        self._append_log(text)

    def _set_busy(self, busy: bool):
        self._busy = busy
        for b in self._action_buttons:
            try:
                b.state(["disabled"] if busy else ["!disabled"])
            except tk.TclError:
                pass
        try:
            self.enc_combo.configure(state="disabled" if busy else "readonly")
        except tk.TclError:
            pass
        try:
            self.root.config(cursor="watch" if busy else "")
        except tk.TclError:
            pass

    def _drain_events(self):
        try:
            while True:
                callback = self._events.get_nowait()
                callback()
        except queue.Empty:
            pass
        except tk.TclError:
            return
        try:
            self.root.after(80, self._drain_events)
        except tk.TclError:
            pass

    def open_guide(self):
        guide = GUIDE_PATH
        if guide.exists():
            try:
                os.startfile(str(guide))
                return
            except OSError:
                pass
        messagebox.showinfo("使用说明", f"没有找到说明文件：\n{guide}")

    def open_bluekiri_tools(self):
        """Open the interactive BlueKiri text-tool window (non-modal)."""
        win = getattr(self, "_bluekiri_window", None)
        if win is not None:
            try:
                if win.winfo_exists():
                    win.deiconify()
                    win.lift()
                    return
            except tk.TclError:
                pass
        try:
            self._bluekiri_window = bluekiri_gui.BlueKiriWindow(self.root, self)
        except Exception as exc:
            messagebox.showerror("BlueKiri 文本工具", f"无法打开文本工具窗口：\n{exc}")

    def show_about(self):
        messagebox.showinfo(
            "关于 KiriKiri 工坊",
            "KiriKiri 工坊 2.3\n\n"
            "一体式本地 KiriKiri 工具箱：\n"
            "• 归档浏览：左侧单击 XP3 / ZIP 等归档即在右侧读取目录；也支持直接选文件 / 文件夹\n"
            "• 归档管理：浏览、预览、解包、重打包；支持一次多选并批量解包多个 XP3，\n"
            "  每个归档写入与其原文件同名的子文件夹\n"
            "• GARbro 方案库：951 条 XP3 方案、53 种算法，可按类型筛选并自动探测\n"
            "• BlueKiri 文本工具：文本拆分 / 读取 / 回填（独立交互窗口）\n\n"
            "界面：主功能按钮已全部整合到主窗口顶栏；无需命令行操作。\n"
            "XP3 索引解析：xp3_format.py（按 krkrxp3 的 Go 实现移植）\n"
            "后端：DarlingGoose/krkrxp3 · GARbro-Mod 1.0.2.3 · BlueKiri 0.6\n\n"
            "本工具不会自动修改游戏目录；解包和打包都写入你选择的路径。",
        )

    def _on_close(self):
        if self._busy and not messagebox.askyesno(
            "任务仍在运行", "后台还在运行任务，确定要关闭窗口吗？\n（后台进程可能会继续写文件）"
        ):
            return
        self.root.destroy()


def main():
    try:
        import ctypes
        ctypes.windll.shell32.SetCurrentProcessExplicitAppUserModelID("KiriKiri.Toolbox.XP3")
    except Exception:
        pass
    root = tk.Tk()
    if ICON_PATH.exists():
        try:
            root.iconbitmap(default=str(ICON_PATH))
        except tk.TclError:
            pass
    try:
        root.tk.call("tk", "scaling", 1.25)
    except tk.TclError:
        pass
    app = KrkrXP3Manager(root)
    # Optional: allow "python krkrxp3_manager.py some.xp3" (or a file association).
    if len(sys.argv) > 1 and Path(sys.argv[1]).is_file():
        arg = Path(sys.argv[1]).resolve()
        root.after(200, lambda: app.open_any_file(arg))
    root.mainloop()


if __name__ == "__main__":
    main()
