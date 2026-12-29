"""Standard unprotected XP3 only. Extract scripts to a NEW directory or pack an override."""
import argparse
import io
import re
import struct
import zlib
from pathlib import Path

MAGIC = b"XP3\r\n \n\x1a\x8bg\x01"
LIMIT = 32 << 20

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

def scripts(path):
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
            buf.decode("utf-8-sig")
            yield name, bytes(buf)

def chunk(tag, data):
    return tag+struct.pack("<Q",len(data))+data

def pack(files, target):
    index = bytearray()
    body = bytearray()
    for name, data in files:
        encoded = safe(name).encode("utf-16le")
        data.decode("utf-8-sig")
        n = len(data)
        if n>LIMIT or len(body)+n>128<<20:
            raise ValueError("too large")
        info = struct.pack("<IQQH",0,n,n,len(encoded)//2)+encoded
        seg = struct.pack("<IQQQ",0,19+len(body),n,n)
        index.extend(chunk(b"File",chunk(b"info",info)+chunk(b"segm",seg)+chunk(b"adlr",struct.pack("<I",zlib.adler32(data)))))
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
    args=parser.parse_args()
    if args.action=="inspect":
        import json
        print(json.dumps(inventory(args.source)))
        raise SystemExit
    if args.target is None:
        parser.error("target required")
    if args.action=="extract":
        files=list(scripts(args.source))
        if not files:
            raise ValueError("no plain KS")
        args.target.mkdir()
        for name, data in files:
            path=args.target/"scenario"/name
            path.parent.mkdir(parents=True,exist_ok=True)
            with path.open("xb") as out:
                out.write(data)
    else:
        folder=args.source/"scenario"
        files=[]
        for path in folder.rglob("*.ks"):
            if not path.resolve().is_relative_to(folder.resolve()):
                raise ValueError("external link")
            backup=path.with_name(path.name+".vn-original")
            if backup.exists():
                files.append((path.relative_to(folder).as_posix(),path.read_bytes()))
        pack(files,args.target)
    print("Scripts:",len(files))
