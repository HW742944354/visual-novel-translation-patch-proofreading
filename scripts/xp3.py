"""Standard unprotected XP3 only. Extract scripts to a NEW directory or pack an override."""
import argparse
import io
import json
import re
import struct
import zlib
from pathlib import Path, PurePosixPath

MAGIC = b"XP3\r\n \n\x1a\x8bg\x01"
LIMIT = 32 << 20
META_LIMIT = 4 << 20
ENCODING_META = "scenario-encodings.json"
UTF16_BOMS = {
    "utf-16-le-bom": (b"\xff\xfe", "utf-16-le"),
    "utf-16-be-bom": (b"\xfe\xff", "utf-16-be"),
}

LEGACY = {"cp932", "gbk"}

def decode_script(raw, legacy=None):
    if raw.startswith((b"\xff\xfe\x00\x00", b"\x00\x00\xfe\xff")):
        raise ValueError("unsupported UTF-32 script")
    for label, (bom, codec) in UTF16_BOMS.items():
        if raw.startswith(bom):
            return raw[len(bom):].decode(codec).encode("utf-8"), label
    try:
        raw.decode("utf-8-sig")
    except UnicodeDecodeError:
        if legacy not in LEGACY:
            raise ValueError("ambiguous encoding: specify --legacy cp932 or gbk")
        text = raw.decode(legacy)
        if text.encode(legacy) != raw:
            raise ValueError("legacy encoding does not round trip")
        return text.encode("utf-8"), legacy
    return raw, "utf-8"

def encode_script(data, encoding=None):
    if encoding is None:
        data.decode("utf-8-sig")
        return data
    if encoding in LEGACY:
        text = data.decode("utf-8-sig")
        raw = text.encode(encoding)
        if raw.decode(encoding) != text:
            raise ValueError("unrepresentable character")
        return raw
    if encoding not in UTF16_BOMS:
        raise ValueError("unsupported encoding")
    if len(data) > LIMIT * 2:
        raise ValueError("too large")
    bom, codec = UTF16_BOMS[encoding]
    # Use utf-8-sig so an editor-added UTF-8 BOM cannot produce a double BOM.
    return bom + data.decode("utf-8-sig").encode(codec)

def save_encodings(target, encodings):
    if not encodings:
        return
    meta = {"version": 1, "encodings": dict(sorted(encodings.items()))}
    payload = json.dumps(meta, ensure_ascii=False, indent=2) + "\n"
    with (target / ENCODING_META).open("x", encoding="utf-8", newline="\n") as out:
        out.write(payload)

def load_encodings(root):
    meta_path = root / ENCODING_META
    if meta_path.is_symlink():
        raise ValueError("external link")
    if not meta_path.exists():
        return {}
    if not meta_path.is_file() or not meta_path.resolve().is_relative_to(root.resolve()):
        raise ValueError("invalid encoding metadata path")
    with meta_path.open("rb") as f:
        raw = f.read(META_LIMIT + 1)
    if len(raw) > META_LIMIT:
        raise ValueError("encoding metadata too large")
    meta = json.loads(raw.decode("utf-8"))
    if not isinstance(meta, dict) or set(meta) != {"version", "encodings"}:
        raise ValueError("invalid encoding metadata")
    if type(meta["version"]) is not int or meta["version"] != 1:
        raise ValueError("unsupported encoding metadata version")
    items = meta["encodings"]
    if not isinstance(items, dict) or len(items) > 10000:
        raise ValueError("invalid encoding metadata entries")
    result = {}
    for name, label in items.items():
        if not isinstance(name, str) or not isinstance(label, str) or label not in UTF16_BOMS and label not in LEGACY:
            raise ValueError("invalid encoding metadata entry")
        key = safe(name).casefold()
        if key in result:
            raise ValueError("duplicate encoding metadata entry")
        result[key] = label
    return result

def read(f, n):
    if not 0 <= n <= LIMIT:
        raise ValueError("invalid or oversized block")
    data = f.read(n)
    if len(data) != n:
        raise ValueError("truncated")
    return data

def number(f):
    return struct.unpack("<Q", read(f, 8))[0]

def block(f, compressed, length, size):
    data = read(f, length)
    if size > LIMIT:
        raise ValueError("too large")
    if compressed:
        d = zlib.decompressobj()
        data = d.decompress(data, size + 1)
        if not d.eof or d.unused_data:
            raise ValueError("invalid zlib stream")
    if len(data) != size:
        raise ValueError("size mismatch")
    return data

def chunks(data):
    f = io.BytesIO(data)
    while f.tell() < len(data):
        tag = read(f, 4)
        yield tag, read(f, number(f))

def safe(name):
    if not name.lower().endswith(".ks") or any(
        not re.fullmatch(r"[\w .-]+", p) or p.endswith((" ", "."))
        or re.match(r"(?i)^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", p)
        for p in name.split("/")
    ):
        raise ValueError("unsafe script name")
    return name

def read_index(f):
    if read(f, 11) != MAGIC:
        raise ValueError("not standard XP3")
    f.seek(number(f))
    flag = read(f, 1)[0]
    # A v2 stub points to the real index; never follow arbitrary chains.
    if flag == 128 and number(f) == 0:
        f.seek(number(f))
        flag = read(f, 1)[0]
    if flag not in (0, 1):
        raise ValueError("unsupported index")
    length = number(f)
    index = block(f, flag, length, number(f) if flag else length)
    return index

def inventory(root):
    # Directory metadata only. Never read or unpack any resource payload.
    totals = dict(archives=0, failed=0, markers=0, protected=0, plain=0, ks=0)
    for path in root.glob("*.xp3"):
        totals["archives"] += 1
        counts = dict(markers=0, protected=0, plain=0, ks=0)
        try:
            if path.is_symlink() or not path.is_file():
                raise ValueError("not a regular archive")
            with path.open("rb") as f:
                index = read_index(f)
            restricted = False
            for tag, data in chunks(index):
                if tag != b"File":
                    raise ValueError("nonstandard index")
                fields = dict(chunks(data))
                info = fields[b"info"]
                flags, _, _, count = struct.unpack("<IQQH", info[:22])
                name = info[22:].decode("utf-16le").rstrip(chr(0)).lower()
                if len(name.encode("utf-16le")) != count*2:
                    raise ValueError("name length mismatch")
                if name.endswith(".sig") or name.startswith("$$$ this is a protected archive."):
                    restricted = True
                if name.startswith("$$$ this is a protected archive."):
                    counts["markers"] += 1
                elif name.endswith((".ks", ".txt", ".csv", ".json", ".tsv", ".xml")):
                    counts["protected" if flags else "plain"] += 1
                    if name.endswith(".ks") and (flags or not fields.get(b"segm") or
                            any(m not in (0, 1) for m, *_ in struct.iter_unpack("<IQQQ", fields[b"segm"]))):
                        restricted = True
                    if not flags and name.endswith(".ks"):
                        counts["ks"] += 1
            if restricted:
                counts["ks"] = 0
            for key, value in counts.items():
                totals[key] += value
        except (ValueError, KeyError, OSError, struct.error, zlib.error, OverflowError):
            totals["failed"] += 1
    return totals

def extract_scripts(path, legacy=None):
    with path.open("rb") as f:
        index = read_index(f)
        entries = []
        seen = set()
        total = 0
        for tag, data in chunks(index):
            if tag != b"File":
                raise ValueError("nonstandard archive")
            fields = dict(chunks(data))
            info = fields[b"info"]
            flags, size, packed, count = struct.unpack("<IQQH", info[:22])
            name = info[22:].decode("utf-16le").rstrip("\0")
            if name.lower().endswith(".sig") or name.lower().startswith("$$$ this is a protected archive."):
                raise ValueError("signed archive: skipped")
            if not name.lower().endswith(".ks"):
                continue
            if flags or len(name.encode("utf-16le")) != count*2:
                raise ValueError("protected or invalid script: skipped")
            total += size
            if total > 128 << 20 or safe(name).casefold() in seen or len(entries)>=10000:
                raise ValueError("duplicate or oversized")
            seen.add(name.casefold())
            entries.append((name, size, packed, fields))
        for name, size, packed, fields in entries:
            buf = bytearray()
            for method, pos, raw, length in struct.iter_unpack("<IQQQ", fields[b"segm"]):
                if method not in (0,1) or len(buf)+raw > size:
                    raise ValueError("unsupported segment")
                f.seek(pos)
                buf.extend(block(f, method, length, raw))
                packed -= length
            if packed or len(buf)!=size or struct.pack("<I",zlib.adler32(buf))!=fields[b"adlr"]:
                raise ValueError("checksum mismatch")
            data, encoding = decode_script(bytes(buf), legacy)
            yield name, data, encoding

def scripts(path):
    for name, data, _ in extract_scripts(path):
        yield name, data

def chunk(tag, data):
    return tag+struct.pack("<Q",len(data))+data

def pack(files, target, encodings=None, flat=False, save_timestamps=False, include_path_terminators=False):
    index = bytearray()
    body = bytearray()
    enc_map = {}
    flat_seen = set()
    for key, label in (encodings or {}).items():
        norm = safe(key).casefold()
        if norm in enc_map or label not in UTF16_BOMS and label not in LEGACY:
            raise ValueError("invalid encoding map")
        enc_map[norm] = label
    for item in files:
        if len(item) == 3:
            name, data, mtime_ms = item
        else:
            name, data = item
            mtime_ms = None
        safe_name = safe(name)
        entry_name = PurePosixPath(safe_name).name if flat else safe_name
        if flat:
            flat_key = entry_name.casefold()
            if flat_key in flat_seen:
                raise ValueError("duplicate flat script name: " + entry_name)
            flat_seen.add(flat_key)
        encoded = entry_name.encode("utf-16le")
        data = encode_script(data, enc_map.get(safe_name.casefold()))
        n = len(data)
        if n>LIMIT or len(body)+n>128<<20:
            raise ValueError("too large")
        info = struct.pack("<IQQH",0,n,n,len(encoded)//2)+encoded+(b"\x00\x00" if include_path_terminators else b"")
        seg = struct.pack("<IQQQ",0,19+len(body),n,n)
        entry_chunks = b""
        if save_timestamps and mtime_ms is not None:
            entry_chunks += chunk(b"time", struct.pack("<Q", max(0, int(mtime_ms))))
        entry_chunks += chunk(b"info",info)+chunk(b"segm",seg)+chunk(b"adlr",struct.pack("<I",zlib.adler32(data)))
        index.extend(chunk(b"File",entry_chunks))
        body.extend(data)
    if not index:
        raise ValueError("no scripts")
    with target.open("xb") as f:
        f.write(MAGIC+struct.pack("<Q",19+len(body)))
        f.write(body)
        f.write(b"\0"+struct.pack("<Q",len(index))+index)

if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action",choices=["extract","pack","inspect"])
    parser.add_argument("source",type=Path)
    parser.add_argument("target",type=Path,nargs="?")
    parser.add_argument("--legacy", choices=sorted(LEGACY))
    parser.add_argument("--flat", action="store_true", help="pack scripts flat at archive root (for Kirikiri patchN.xp3)")
    parser.add_argument("--save-timestamps", action="store_true", help="write XP3 time chunks when packing")
    parser.add_argument("--include-path-terminators", action="store_true", help="append UTF-16 null terminator to info paths")
    args=parser.parse_args()
    if args.action=="inspect":
        print(json.dumps(inventory(args.source)))
        raise SystemExit
    if args.target is None:
        parser.error("target required")
    if args.action=="extract":
        files=list(extract_scripts(args.source,args.legacy))
        if not files:
            raise ValueError("no plain KS")
        args.target.mkdir()
        encodings={}
        for name, data, encoding in files:
            path=args.target/"scenario"/name
            path.parent.mkdir(parents=True,exist_ok=True)
            with path.open("xb") as out:
                out.write(data)
            if encoding!="utf-8":
                encodings[name]=encoding
        save_encodings(args.target,encodings)
    else:
        folder=args.source/"scenario"
        encodings=load_encodings(args.source)
        files=[]
        for path in folder.rglob("*.ks"):
            if not path.resolve().is_relative_to(folder.resolve()):
                raise ValueError("external link")
            backup=path.with_name(path.name+".vn-original")
            if backup.exists():
                files.append((path.relative_to(folder).as_posix(),path.read_bytes(),int(path.stat().st_mtime*1000)))
        pack(files,args.target,encodings,flat=args.flat,save_timestamps=args.save_timestamps,include_path_terminators=args.include_path_terminators)
    print("Scripts:",len(files))
