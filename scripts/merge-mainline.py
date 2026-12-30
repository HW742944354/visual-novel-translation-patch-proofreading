"""Verify independent chapter manifests and publish only after byte-exact rollback."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest().upper()


def read(path):
    return json.loads(path.read_bytes())


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def snapshot(root):
    return {f.relative_to(root).as_posix(): digest(f) for f in root.rglob("*") if f.is_file()}


def identifier(files):
    return hashlib.sha256(json.dumps(files, sort_keys=True).encode()).hexdigest().upper()


def chapter(location):
    path = location.split(":", 1)[0].replace("\\", "/").split("/")
    if len(path)<3 or path[:2]!=["scenario","scenario"] or any(x.endswith("_en") for x in path):
        return None
    if path[2]=="side_chapter_winter.ks" and len(path)==3:
        return "winter"
    return path[2]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("previous", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("exe", type=Path)
    parser.add_argument("--prologue-only", action="store_true")
    args = parser.parse_args()
    previous = args.previous
    destination = args.output / ("prologue-check" if args.prologue_only else "release")
    check(not destination.exists(), "Use a fresh release destination")
    names = ["prologue"]
    if not args.prologue_only:
        names += ["chapter1","chapter2","chapter3","chapter4","chapter5m","chapter5w","winter"]
    project = read(previous/"work/project.vnproj")
    expected = {name:set() for name in names}
    for row in project["Rows"]:
        key = chapter(row["Location"])
        if key in expected:
            check(row["Location"] not in expected[key], "Duplicate source location")
            expected[key].add(row["Location"])
    base = read(previous/"report.json")
    patches, stats, files = [], {}, set()
    for name in names:
        folder = previous if name=="prologue" else args.output/name
        patch = folder/("tricolour-prologue-ja.vnpatch" if name=="prologue" else "chapter.vnpatch")
        archive = folder/("patch5.xp3" if name=="prologue" else "chapter.xp3")
        report = read(folder/"report.json")
        check(report["route"]=="zh-ja" and report["inputSha256"]==base["inputSha256"], "Inconsistent source")
        check(report["selected"]==len(expected[name])>0, "Incorrect scope: "+name)
        check(digest(patch)==report["outputSha256"]["patch"] and digest(archive)==report["outputSha256"]["xp3"], "Artifact mismatch")
        written = set()
        for item in read(patch):
            key = item["Name"].casefold()
            check(key not in files, "Duplicate file")
            files.add(key)
            for loc in item["Lines"]:
                check(loc in expected[name] and loc not in written and loc.startswith(item["Name"]+":"), "Location mismatch")
                written.add(loc)
            patches.append(item)
        check(len(written)==report["translated"] and report["skipped"]==report["selected"]-len(written), "Count mismatch")
        # Validation failures are source fallbacks, not installed changes.
        # Reject any mismatch between the actual delta and the saved project.
        saved = read(folder/"work/project.vnproj")
        changed = {row["Location"]:row["Target"] for row in saved["Rows"]
                   if row["Location"] in expected[name] and row["Target"] and row["Target"]!=row["Text"]}
        check(changed=={loc:v for item in read(patch) for loc,v in item["Lines"].items()},
              "Checkpoint does not match installed delta: "+name)
        check(sum(report["errors"].values())<=report["skipped"], "Unaccounted fallback: "+name)
        del saved, changed
        check(written, "No translated lines: "+name)
        stats[name]={k:report[k] for k in ("selected","translated","skipped","sanitized","errors","elapsedSec")}
    totals={k:sum(v[k] for v in stats.values()) for k in ("selected","translated","skipped","sanitized")}
    totals["coveragePct"]=round(100*totals["translated"]/totals["selected"],2)
    with tempfile.TemporaryDirectory(dir=args.output) as tmp:
        stage=Path(tmp)
        tree=stage/"combined"
        shutil.copytree(previous/"work/combined",tree)
        before=snapshot(tree)
        check(not any(k.endswith((".vn-original",".vn-undo")) for k in before), "Dirty starting tree")
        patch=stage/"mainline.vnpatch"
        patch.write_text(json.dumps(patches,ensure_ascii=False,separators=(",",":")),encoding="utf-8")
        verify=Path(__file__).with_name("verify-mainline.ps1")
        subprocess.run(["powershell.exe","-NoProfile","-ExecutionPolicy","Bypass","-File",str(verify),str(args.exe),str(stage)],check=True)
        after=snapshot(tree)
        check(before==after, "Rollback SHA256 mismatch")
        info=dict(route="zh-ja", rejectedValidation=sum(s["errors"].get("VALIDATION",0) for s in stats.values()),
                  installedControlOrReadbackFailures=0, readbackVerified=totals["translated"], requiresReview=bool(totals["skipped"]), chapters=stats, totals=totals, files=len(files), inputSha256=base["inputSha256"],
                  rollback=dict(verified=True, files=len(before), before=identifier(before), after=identifier(after)),
                  outputSha256=dict(patch=digest(patch),xp3=digest(stage/"patch5.xp3")))
        ready=stage/"ready"
        ready.mkdir()
        (ready/"report.json").write_text(json.dumps(info,indent=2),encoding="utf-8")
        for path in (patch,stage/"patch5.xp3"):
            path.rename(ready/path.name)
        ready.rename(destination)
        print(json.dumps(totals),"rollback=PASS")


if __name__=="__main__":
    main()
