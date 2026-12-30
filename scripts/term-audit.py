#!/usr/bin/env python3
"""Audit leading speaker-name renderings in a mainline patch.

The detailed mapping (source speaker -> translated speaker -> count) is written
only to the requested JSON file. Standard output contains numeric aggregates.
Input files are read-only; variant entries are ordered by descending frequency.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from collections import Counter
from pathlib import Path

SPEAKER = re.compile(r"^【([^】\r\n]+)】")


def load_json(path: Path):
    try:
        raw = path.read_bytes()
    except OSError:
        raise ValueError(f"无法读取输入文件：{path.name}") from None
    try:
        return json.loads(raw)
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        detail = f"第 {exc.lineno} 行" if isinstance(exc, json.JSONDecodeError) else "编码无效"
        raise ValueError(f"无法解析 JSON：{path.name}（{detail}）") from None


def read_patch(path: Path):
    data = load_json(path)
    if not isinstance(data, list):
        raise ValueError("补丁格式无效：顶层应为 PatchFile[]")
    lines = {}
    duplicates = 0
    for index, item in enumerate(data, 1):
        if not isinstance(item, dict) or not isinstance(item.get("Lines"), dict):
            raise ValueError(f"补丁格式无效：第 {index} 项缺少 Lines")
        for location, target in item["Lines"].items():
            if not isinstance(location, str) or not isinstance(target, str):
                raise ValueError(f"补丁格式无效：第 {index} 项 Lines 不是字符串映射")
            if location in lines:
                if lines[location] != target:
                    raise ValueError("补丁中同一位置对应了不同译文")
                duplicates += 1
                continue
            lines[location] = target
    return len(data), lines, duplicates


def read_projects(paths):
    sources = {}
    duplicates = 0
    ignored_rows = 0
    for path in paths:
        data = load_json(path)
        rows = data.get("Rows") if isinstance(data, dict) else None
        if not isinstance(rows, list):
            raise ValueError(f"工程格式无效：{path.name} 缺少 Rows")
        for row in rows:
            if not isinstance(row, dict):
                ignored_rows += 1
                continue
            location = row.get("Location")
            text = row.get("Text")
            if not isinstance(location, str) or not isinstance(text, str):
                ignored_rows += 1
                continue
            if location in sources:
                if sources[location] != text:
                    raise ValueError("多个工程中同一位置的原文不一致")
                duplicates += 1
                continue
            sources[location] = text
    return sources, duplicates, ignored_rows


def leading_name(text: str):
    match = SPEAKER.match(text)
    return match.group(1) if match else None


def main(argv=None):
    parser = argparse.ArgumentParser(
        description="按原文行首【姓名】统计补丁译文行首【译名】的频数与分歧。"
    )
    parser.add_argument("--patch", required=True, type=Path, help="mainline.vnpatch")
    parser.add_argument("--output", required=True, type=Path, help="私有 JSON 输出路径")
    parser.add_argument("projects", nargs="+", type=Path, help="一个或多个 project.vnproj")
    args = parser.parse_args(argv)

    try:
        output_path = args.output.resolve()
        for input_path in (args.patch, *args.projects):
            if input_path.resolve() == output_path:
                raise ValueError("输出路径不能与输入文件相同")

        patch_files, patch_lines, duplicate_patch = read_patch(args.patch)
        sources, duplicate_rows, ignored_rows = read_projects(args.projects)

        counts = {}
        matched = 0
        missing_source = 0
        missing_target_prefix = 0
        for location, target in patch_lines.items():
            source = sources.get(location)
            if source is None:
                missing_source += 1
                continue
            matched += 1
            source_name = leading_name(source)
            if source_name is None:
                continue
            target_name = leading_name(target)
            if target_name is None:
                missing_target_prefix += 1
                continue
            counts.setdefault(source_name, Counter())[target_name] += 1

        report = {}
        for source_name in sorted(counts):
            variants = sorted(counts[source_name].items(), key=lambda item: (-item[1], item[0]))
            report[source_name] = dict(variants)

        summary = {
            "projects": len(args.projects),
            "sourceLocations": len(sources),
            "duplicateSourceRows": duplicate_rows,
            "ignoredSourceRows": ignored_rows,
            "patchFiles": patch_files,
            "patchLocations": len(patch_lines),
            "duplicatePatchEntries": duplicate_patch,
            "matchedLocations": matched,
            "missingSourceLocations": missing_source,
            "targetWithoutSpeaker": missing_target_prefix,
            "namedLocations": sum(sum(counter.values()) for counter in counts.values()),
            "sourceNames": len(report),
            "variantPairs": sum(len(counter) for counter in counts.values()),
            "divergentNames": sum(1 for counter in counts.values() if len(counter) > 1),
        }

        try:
            args.output.parent.mkdir(parents=True, exist_ok=True)
            with args.output.open("w", encoding="utf-8", newline="\n") as stream:
                json.dump(report, stream, ensure_ascii=False, indent=2)
                stream.write("\n")
        except OSError:
            raise ValueError("无法写入输出文件：" + args.output.name) from None
    except ValueError as exc:
        print(f"错误：{exc}", file=sys.stderr)
        return 1

    print(json.dumps(summary, ensure_ascii=False, sort_keys=True, separators=(",", ":")))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
