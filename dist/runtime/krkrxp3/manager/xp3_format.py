"""KiriKiri XP3 索引读取 / 单文件解包辅助。

这个模块是 KrkrXP3 文件管理器的“只读引擎”：
- 直接读取 .xp3 的索引，供界面显示目录树（不需要先解包整个包）；
- 支持按文件提取（用于“解包选中”和预览）；
- 加密处理与 krkrxp3 一致：none / neko_vol0 / neko_vol0_steam /
  neko_vol1 / neko_vol1_steam。

XP3 索引解析逻辑移植自 DarlingGoose/krkrxp3（pkg/xp3/models.go），
原始 Python 实现来自 awaken1ng/krkr-xp3。

注意：常见的游戏专属加密（例如 GARbro 的 CxEncryption）无法由本模块或
krkrxp3 解密。遇到这类索引时仍可以浏览目录，但提取会给出提示。
"""

from __future__ import annotations

import struct
import zlib
from dataclasses import dataclass
from pathlib import Path
from typing import Callable, Iterable, Sequence

SIGNATURE = b"XP3\r\n \n\x1a\x8b\x67\x01"
INDEX_CONTINUE = 0x80
INDEX_COMPRESSED = 0x01
INDEX_UNCOMPRESSED = 0x00
FILE_IS_ENCRYPTED = 1 << 31
MAX_INDEX_BYTES = 512 * 1024 * 1024

ENCRYPTION_TYPES = ("none", "neko_vol0", "neko_vol0_steam", "neko_vol1", "neko_vol1_steam")

# krkrxp3 refuses to write these long "protected archive" marker names.
# They occasionally appear in real archives (for example Saku Saku's data.xp3).
_PROTECTED_ARCHIVE_MARKERS = (
    "This is a protected archive",
    "Warning! Extracting this archive",
    "著作者はこのアーカイブ",
    "正規の利用方法以外",
    "著作者の権利を侵害",
)

# krkrxp3's writer.go uses these conservative limits (UTF-8 bytes for each
# component, and a full-path character cap) to stay inside common FS limits.
MAX_COMPONENT_BYTES = 240
MAX_ARCHIVE_PATH_CHARS = 1024

# type -> (masterKey, secondaryKey, xorFirstByte)
_ENCRYPTION = {
    "none": (0x00000000, 0x00, False),
    "neko_vol1": (0x1548E29C, 0xD7, False),
    "neko_vol1_steam": (0x44528B87, 0x23, False),
    "neko_vol0": (0x1548E29C, 0xD7, True),
    "neko_vol0_steam": (0x44528B87, 0x23, True),
}


class Xp3Error(Exception):
    """Base error for XP3 parsing and extraction."""


class Xp3InvalidArchive(Xp3Error):
    """The file is not a supported/sane XP3 archive."""


class Xp3EncryptedFile(Xp3Error):
    """An encrypted entry was requested without a matching encryption type."""


class Xp3ChecksumError(Xp3Error):
    """Extracted bytes did not match the Adler-32 recorded in the archive."""


@dataclass(frozen=True)
class Segment:
    is_compressed: bool
    offset: int
    uncompressed_size: int
    compressed_size: int


@dataclass(frozen=True)
class Xp3Entry:
    index: int
    path: str
    encrypted: bool
    encryption_chunk: bytes | None
    timestamp_ms: int
    adler32: int
    segments: tuple[Segment, ...]
    uncompressed_size: int
    compressed_size: int
    info_uncompressed_size: int = 0
    info_compressed_size: int = 0

    @property
    def extension(self) -> str:
        name = self.path.rsplit("/", 1)[-1]
        if "." not in name:
            return ""
        return name.rsplit(".", 1)[-1].lower()

    @property
    def is_encrypted(self) -> bool:
        return self.encrypted


@dataclass(frozen=True)
class ExtractOutcome:
    written: list[str]
    skipped_encrypted: list[str]
    errors: list[tuple[str, str]]

    @property
    def ok(self) -> bool:
        return not self.errors


class _Cursor:
    __slots__ = ("data", "pos")

    def __init__(self, data: bytes):
        self.data = data
        self.pos = 0

    def __len__(self) -> int:
        return len(self.data)

    def remaining(self) -> int:
        return len(self.data) - self.pos

    def read(self, n: int) -> bytes:
        if n < 0 or self.pos + n > len(self.data):
            raise Xp3InvalidArchive("索引数据被截断")
        out = self.data[self.pos : self.pos + n]
        self.pos += n
        return out

    def skip(self, n: int) -> None:
        self.read(n)

    def u8(self) -> int:
        return self.read(1)[0]

    def u16(self) -> int:
        return struct.unpack("<H", self.read(2))[0]

    def u32(self) -> int:
        return struct.unpack("<I", self.read(4))[0]

    def u64(self) -> int:
        return struct.unpack("<Q", self.read(8))[0]

    def name4(self) -> bytes:
        return self.read(4)


def _decode_path(data: bytes) -> str:
    text = data.decode("utf-16-le", errors="replace")
    return text.rstrip("\x00")


def _read_encryption(c: _Cursor, chunk_name: bytes) -> tuple[str, bool, bytes, int]:
    size = c.u64()
    checksum = c.u32()
    path_len = c.u16()
    fixed = 4 + 2  # checksum (4) + pathLength (2) 之后是路径
    path_bytes_len, terminated = _sized_path_len(size, fixed, path_len)
    path = _decode_path(c.read(path_bytes_len))
    if terminated:
        c.skip(2)
    return path, terminated, chunk_name, checksum


def _sized_path_len(chunk_size: int, fixed_size: int, path_length: int) -> tuple[int, bool]:
    """Refer to sizedUTF16PathBytes() in krkrxp3/pkg/xp3/models.go."""
    expected = path_length * 2
    if chunk_size == fixed_size + expected:
        return expected, False
    if chunk_size == fixed_size + expected + 2:
        return expected, True
    raise Xp3InvalidArchive(
        f"路径块大小不合法 (chunk={chunk_size}, path_length={path_length})"
    )


def _read_segments(c: _Cursor) -> tuple[Segment, ...]:
    size = c.u64()
    if size % 28 != 0:
        raise Xp3InvalidArchive("segm 块大小不合法")
    result: list[Segment] = []
    for _ in range(size // 28):
        compressed = c.u8() != 0
        c.skip(3)
        offset = c.u64()
        uncompressed_size = c.u64()
        compressed_size = c.u64()
        result.append(Segment(compressed, offset, uncompressed_size, compressed_size))
    return tuple(result)


def _read_info(c: _Cursor) -> tuple[bool, int, int, str, bool]:
    size = c.u64()
    flags = c.u32()
    uncompressed_size = c.u64()
    compressed_size = c.u64()
    path_len = c.u16()
    fixed = 4 + 8 + 8 + 2  # flags + sizes + pathLength
    path_bytes_len, terminated = _sized_path_len(size, fixed, path_len)
    path_bytes = c.read(path_bytes_len)
    if terminated:
        c.skip(2)
    return (
        bool(flags & FILE_IS_ENCRYPTED),
        uncompressed_size,
        compressed_size,
        _decode_path(path_bytes),
        terminated,
    )


def _read_entry(c: _Cursor, index: int) -> Xp3Entry:
    first_name = c.name4()
    encryption_path: str | None = None
    encryption_name: bytes | None = None
    adler_from_encryption: int | None = None
    if first_name != b"File":
        encryption_path, _terminated, encryption_name, adler_from_encryption = _read_encryption(
            c, first_name
        )
        file_name = c.name4()
        if file_name != b"File":
            raise Xp3InvalidArchive("File 块缺失（加密块之后）")
    file_size = c.u64()
    if file_size > c.remaining():
        raise Xp3InvalidArchive("File 块超过索引长度")
    chunk_end = c.pos + file_size

    timestamp = 0
    adler = 0
    segments: tuple[Segment, ...] = ()
    info: tuple[bool, int, int, str, bool] | None = None

    while c.pos < chunk_end:
        chunk_name = c.name4()
        if chunk_name == b"time":
            size = c.u64()
            timestamp = c.u64()
            if size != 8:
                raise Xp3InvalidArchive("time 块大小不合法")
        elif chunk_name == b"adlr":
            size = c.u64()
            adler = c.u32()
            if size != 4:
                raise Xp3InvalidArchive("adlr 块大小不合法")
        elif chunk_name == b"segm":
            segments = _read_segments(c)
        elif chunk_name == b"info":
            info = _read_info(c)
        else:
            skip = c.u64()
            c.skip(skip)
        if c.pos > chunk_end:
            raise Xp3InvalidArchive("File 子块越界")

    if c.pos != chunk_end:
        raise Xp3InvalidArchive("File 块结束位置不一致")
    if info is None or not segments:
        raise Xp3InvalidArchive("File 块缺少 info 或 segm")

    info_encrypted, info_uncompressed, info_compressed, info_path, _info_terminated = info
    path = encryption_path if encryption_path else info_path
    if not path:
        raise Xp3InvalidArchive(f"第 {index} 项没有文件名")
    if encryption_name is not None and adler_from_encryption != adler:
        raise Xp3InvalidArchive("加密校验值与 adlr 不一致")

    return Xp3Entry(
        index=index,
        path=path.replace("\\", "/"),
        encrypted=(encryption_name is not None) or info_encrypted,
        encryption_chunk=encryption_name,
        timestamp_ms=timestamp,
        adler32=adler,
        segments=segments,
        uncompressed_size=sum(s.uncompressed_size for s in segments),
        compressed_size=sum(s.compressed_size for s in segments),
        info_uncompressed_size=info_uncompressed,
        info_compressed_size=info_compressed,
    )


def parse_index_bytes(index: bytes) -> list[Xp3Entry]:
    c = _Cursor(index)
    entries: list[Xp3Entry] = []
    while c.remaining() > 0:
        entries.append(_read_entry(c, len(entries)))
    return entries


def parse_xp3_index(archive_path: str | Path) -> list[Xp3Entry]:
    """Read the archive index without extracting any payload."""
    path = Path(archive_path)
    try:
        file_size = path.stat().st_size
    except OSError as exc:
        raise Xp3InvalidArchive(f"无法打开文件: {exc}") from exc

    with path.open("rb") as fh:
        header = fh.read(len(SIGNATURE))
        if header != SIGNATURE:
            raise Xp3InvalidArchive("不是 XP3 归档（文件头不匹配）")
        raw = fh.read(8)
        if len(raw) != 8:
            raise Xp3InvalidArchive("文件头不完整")
        offset = struct.unpack("<Q", raw)[0]
        if offset == 0:
            raise Xp3InvalidArchive("缺少索引偏移")
        if offset >= file_size:
            raise Xp3InvalidArchive("索引偏移超过文件大小")

        fh.seek(offset)
        flag = fh.read(1)
        if not flag:
            raise Xp3InvalidArchive("无法读取索引标志")
        while flag[0] == INDEX_CONTINUE:
            fh.read(8)  # padding
            raw_offset = fh.read(8)
            if len(raw_offset) != 8:
                raise Xp3InvalidArchive("续索引偏移不完整")
            offset = struct.unpack("<Q", raw_offset)[0]
            if offset >= file_size:
                raise Xp3InvalidArchive("续索引偏移超过文件大小")
            fh.seek(offset)
            flag = fh.read(1)
            if not flag:
                raise Xp3InvalidArchive("无法读取续索引标志")

        if flag[0] == INDEX_COMPRESSED:
            sizes = fh.read(16)
            if len(sizes) != 16:
                raise Xp3InvalidArchive("压缩索引头部不完整")
            compressed_size, uncompressed_size = struct.unpack("<QQ", sizes)
            if compressed_size > MAX_INDEX_BYTES or uncompressed_size > MAX_INDEX_BYTES:
                raise Xp3InvalidArchive("索引过大，拒绝加载")
            compressed = fh.read(compressed_size)
            if len(compressed) != compressed_size:
                raise Xp3InvalidArchive("压缩索引数据不完整")
            try:
                index = zlib.decompress(compressed)
            except zlib.error as exc:
                raise Xp3InvalidArchive(f"无法解压索引: {exc}") from exc
            if len(index) != uncompressed_size:
                raise Xp3InvalidArchive("解压后的索引大小不一致")
        elif flag[0] == INDEX_UNCOMPRESSED:
            raw_size = fh.read(8)
            if len(raw_size) != 8:
                raise Xp3InvalidArchive("未压缩索引大小缺失")
            size = struct.unpack("<Q", raw_size)[0]
            if size > MAX_INDEX_BYTES:
                raise Xp3InvalidArchive("索引过大，拒绝加载")
            index = fh.read(size)
            if len(index) != size:
                raise Xp3InvalidArchive("未压缩索引数据不完整")
        else:
            raise Xp3InvalidArchive(f"未知的索引标志 0x{flag[0]:02x}")

    return parse_index_bytes(index)


def _xor_segment(data: bytes, adler: int, encryption: str) -> bytes:
    master_key, secondary_key, xor_first = _ENCRYPTION[encryption]
    out = bytearray(data)
    if not out:
        return bytes(out)
    adler_key = (adler ^ master_key) & 0xFFFFFFFF
    xor_key = ((adler_key >> 24) ^ (adler_key >> 16) ^ (adler_key >> 8) ^ adler_key) & 0xFF
    if xor_key == 0:
        xor_key = secondary_key
    if xor_first:
        first_key = adler_key & 0xFF
        if first_key == 0:
            first_key = master_key & 0xFF
        out[0] ^= first_key
    for i in range(len(out)):
        out[i] ^= xor_key
    return bytes(out)


def descramble_kirikiri_text(data: bytes) -> bytes | None:
    """Port of krkrxp3/pkg/xp3/descrambler.go.

    Returns UTF-8 bytes when the payload has a recognized scrambled header,
    otherwise None. Raises Xp3InvalidArchive on malformed scrambled payload.
    """
    if len(data) < 5 or data[:2] != b"\xfe\xfe" or data[3:5] != b"\xff\xfe":
        return None
    mode = data[2]
    body = data[5:]
    if mode == 0:
        if len(body) % 2:
            raise Xp3InvalidArchive("scrambled UTF-16 payload has odd length")
        out = bytearray(body)
        for i in range(0, len(out), 2):
            if out[i + 1] == 0 and out[i] < 0x20:
                continue
            out[i + 1] ^= out[i] & 0xFE
            out[i] ^= 1
        utf16 = bytes(out)
    elif mode == 1:
        if len(body) % 2:
            raise Xp3InvalidArchive("scrambled UTF-16 payload has odd length")
        out = bytearray(body)
        for i in range(0, len(out), 2):
            c = struct.unpack_from("<H", out, i)[0]
            c = ((c & 0xAAAA) >> 1) | ((c & 0x5555) << 1)
            struct.pack_into("<H", out, i, c)
        utf16 = bytes(out)
    elif mode == 2:
        if len(body) < 16:
            raise Xp3InvalidArchive("compressed scrambled text header is truncated")
        compressed_length, uncompressed_length = struct.unpack_from("<QQ", body, 0)
        compressed = body[16:]
        if compressed_length > len(compressed):
            raise Xp3InvalidArchive("compressed scrambled text payload is truncated")
        try:
            utf16 = zlib.decompress(compressed[:compressed_length])
        except zlib.error as exc:
            raise Xp3InvalidArchive(f"无法解压 scrambled text: {exc}") from exc
        if len(utf16) != uncompressed_length:
            raise Xp3InvalidArchive("scrambled text 解压大小不一致")
    else:
        raise Xp3InvalidArchive(f"不支持的 scrambling mode {mode}")
    return utf16.decode("utf-16-le", errors="replace").encode("utf-8")


def read_entry_data(
    archive_path: str | Path,
    entry: Xp3Entry,
    encryption: str = "none",
    descramble: bool = False,
) -> bytes:
    """Read and decrypt/decompress one entry (without writing to disk)."""
    if encryption not in _ENCRYPTION:
        raise Xp3EncryptedFile(f"未知的加密方式: {encryption}")
    if entry.encrypted and encryption == "none":
        raise Xp3EncryptedFile(
            f"“{entry.path}” 是加密条目，请选择正确的加密方式"
        )
    with Path(archive_path).open("rb") as fh:
        data = _read_entry_data_from_file(fh, entry, encryption, descramble)
    return data


def _read_entry_data_from_file(fh, entry: Xp3Entry, encryption: str, descramble: bool) -> bytes:
    chunks: list[bytes] = []
    for seg in entry.segments:
        fh.seek(seg.offset)
        raw = fh.read(seg.compressed_size)
        if len(raw) != seg.compressed_size:
            raise Xp3InvalidArchive(f"“{entry.path}” 的分段被截断")
        if seg.is_compressed:
            try:
                raw = zlib.decompress(raw)
            except zlib.error as exc:
                raise Xp3InvalidArchive(f"“{entry.path}” 解压失败: {exc}") from exc
        if len(raw) != seg.uncompressed_size:
            raise Xp3InvalidArchive(f"“{entry.path}” 分段大小不一致")
        if entry.encrypted:
            raw = _xor_segment(raw, entry.adler32, encryption)
        chunks.append(raw)
    data = b"".join(chunks)
    if (zlib.adler32(data) & 0xFFFFFFFF) != entry.adler32:
        raise Xp3ChecksumError(f"“{entry.path}” 的 Adler-32 校验失败")
    if descramble:
        changed = descramble_kirikiri_text(data)
        if changed is not None:
            data = changed
    return data


def safe_member_parts(name: str) -> list[str]:
    """Validate an archive member path and return path components.

    Mirrors normalizeArchivePath() in krkrxp3/pkg/xp3/writer.go: reject
    absolute paths, drive/colon paths, traversal, over-long components and
    the long "protected archive" marker names used by some publishers.
    """
    raw = name.replace("\\", "/")
    if raw.startswith("/"):
        raise Xp3InvalidArchive("危险路径（绝对路径）")
    if len(raw) > 2 and raw[1] == ":":
        raise Xp3InvalidArchive("危险路径（包含驱动器）")
    if "\x00" in raw:
        raise Xp3InvalidArchive("危险路径（包含 NUL）")
    parts = []
    for part in raw.split("/"):
        if part in ("", "."):
            continue
        if part == "..":
            raise Xp3InvalidArchive("危险路径（包含 ..）")
        if ":" in part:
            raise Xp3InvalidArchive("危险路径（包含驱动器/冒号）")
        if len(part.encode("utf-8", errors="replace")) > MAX_COMPONENT_BYTES:
            raise Xp3InvalidArchive("路径组件过长，已跳过")
        parts.append(part)
    if not parts:
        raise Xp3InvalidArchive("空路径")
    normalized = "/".join(parts)
    if len(normalized) > MAX_ARCHIVE_PATH_CHARS:
        raise Xp3InvalidArchive("归档路径过长，已跳过")
    if is_protected_archive_marker(normalized):
        raise Xp3InvalidArchive("版权保护提示条目，不提取")
    return parts


def is_protected_archive_marker(name: str) -> bool:
    """Whether a path is one of the publisher 'protected archive' notices."""
    base = name.replace("\\", "/").rsplit("/", 1)[-1]
    return any(marker in base for marker in _PROTECTED_ARCHIVE_MARKERS)


def is_safe_member_path(name: str) -> bool:
    """Return True when safe_member_parts() accepts this archive path."""
    try:
        safe_member_parts(name)
    except Xp3InvalidArchive:
        return False
    return True


def safe_entries(entries: Sequence[Xp3Entry]) -> tuple[list[Xp3Entry], list[Xp3Entry]]:
    """Split entries into (safe, unsafe_or_marker) without raising."""
    good: list[Xp3Entry] = []
    bad: list[Xp3Entry] = []
    for entry in entries:
        (good if is_safe_member_path(entry.path) else bad).append(entry)
    return good, bad


def extract_entries(
    archive_path: str | Path,
    entries: Sequence[Xp3Entry],
    output_dir: str | Path,
    encryption: str = "none",
    descramble: bool = False,
    skip_encrypted: bool = False,
    progress: Callable[[int, int, Xp3Entry], None] | None = None,
) -> ExtractOutcome:
    """Extract selected entries using the same algorithm as krkrxp3.

    `progress(done, total, entry)` is called after each attempted entry.
    Per-file failures are collected in `errors` instead of aborting the batch.
    """
    base = Path(output_dir)
    base.mkdir(parents=True, exist_ok=True)
    written: list[str] = []
    skipped: list[str] = []
    errors: list[tuple[str, str]] = []
    total = len(entries)
    with Path(archive_path).open("rb") as fh:
        for i, entry in enumerate(entries):
            if entry.encrypted and encryption == "none":
                if skip_encrypted:
                    skipped.append(entry.path)
                    if progress:
                        progress(i + 1, total, entry)
                    continue
                errors.append((entry.path, "加密条目未选择加密方式"))
                if progress:
                    progress(i + 1, total, entry)
                continue
            try:
                parts = safe_member_parts(entry.path)
                target = base.joinpath(*parts)
                target.parent.mkdir(parents=True, exist_ok=True)
                data = _read_entry_data_from_file(fh, entry, encryption, descramble)
                target.write_bytes(data)
                written.append(entry.path)
            except Exception as exc:  # one bad entry should not kill the whole selection
                shown = entry.path if len(entry.path) <= 160 else entry.path[:157] + "…"
                errors.append((shown, str(exc)))
            if progress:
                progress(i + 1, total, entry)
    return ExtractOutcome(written=written, skipped_encrypted=skipped, errors=errors)


def format_timestamp(timestamp_ms: int) -> str:
    if not timestamp_ms:
        return ""
    import datetime as _dt

    try:
        return _dt.datetime.fromtimestamp(timestamp_ms / 1000).strftime("%Y-%m-%d %H:%M")
    except (OverflowError, OSError, ValueError):
        return ""
