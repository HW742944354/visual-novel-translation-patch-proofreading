import base64
import io
import json
import os
import sys
import time

_PROTO_OUT = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", newline="\n")
_STDIN = io.TextIOWrapper(sys.stdin.buffer, encoding="utf-8")
sys.stdout = sys.stderr

import cv2
import numpy as np
from rapidocr_onnxruntime import RapidOCR

_MODELS_DIR = os.environ.get("VNT_RAPID_MODELS", "")
_JP_REC_PATH = os.path.join(_MODELS_DIR, "ch_PP-OCRv5_rec_mobile.onnx")
_ENGINES = {}
_ICON_CHARS = set("•●◦○·∙▪■◆◇")


def _emit(obj):
    _PROTO_OUT.write(json.dumps(obj, ensure_ascii=False) + "\n")
    _PROTO_OUT.flush()


def _get_engine(mode, speaker=False):
    key = mode + ("_spk" if speaker else "")
    if key in _ENGINES:
        return _ENGINES[key]
    kwargs = dict(
        det_use_cuda=False,
        cls_use_cuda=False,
        rec_use_cuda=False,
        det_limit_side_len=736,
        det_limit_type="max",
        det_unclip_ratio=2.5 if speaker else 2.2,
        det_box_thresh=0.28 if speaker else 0.45,
        text_score=0.45 if speaker else 0.5,
        intra_op_num_threads=4,
    )
    if mode == "ja":
        if not os.path.isfile(_JP_REC_PATH):
            raise FileNotFoundError("Missing Japanese rec model: " + _JP_REC_PATH)
        kwargs["rec_model_path"] = _JP_REC_PATH
    elif mode != "en":
        raise ValueError("Unsupported mode: " + str(mode))
    eng = RapidOCR(**kwargs)
    _ENGINES[key] = eng
    return eng


def _recognize(png_b64, mode, speaker=False):
    t0 = time.perf_counter()
    raw = base64.b64decode(png_b64)
    arr = np.frombuffer(raw, dtype=np.uint8)
    img = cv2.imdecode(arr, cv2.IMREAD_COLOR)
    if img is None or img.size == 0:
        raise ValueError("Failed to decode PNG image")
    # Upscale small speaker nameplates so short 3-5 letter names (e.g. Yuma/Yuri) never drop leading capitals
    if speaker and img.shape[0] < 96:
        img = cv2.resize(img, None, fx=2.0, fy=2.0, interpolation=cv2.INTER_CUBIC)
    pad = 18 if speaker else 12
    padded = cv2.copyMakeBorder(img, pad, pad, pad, pad, cv2.BORDER_REPLICATE)
    eng = _get_engine(mode, speaker=speaker)
    res, _ = eng(padded, use_cls=False)
    items = []
    for entry in (res or []):
        box, txt, score = entry[0], (entry[1] or "").strip(), float(entry[2])
        if not txt:
            continue
        if len(txt) == 1 and txt in _ICON_CHARS:
            continue
        ys = [p[1] for p in box]
        xs = [p[0] for p in box]
        items.append({
            "x": min(xs),
            "yc": (min(ys) + max(ys)) * 0.5,
            "h": max(1.0, max(ys) - min(ys)),
            "text": txt,
            "score": score,
        })
    if not items:
        return "", 0, int((time.perf_counter() - t0) * 1000)

    heights = sorted(it["h"] for it in items)
    med_h = heights[len(heights) // 2]
    row_tol = max(14.0, med_h * 0.6)
    items.sort(key=lambda it: (it["yc"], it["x"]))
    rows = []
    for it in items:
        if rows and abs(it["yc"] - rows[-1]["yc"]) <= row_tol:
            rows[-1]["items"].append(it)
            rows[-1]["yc"] = sum(x["yc"] for x in rows[-1]["items"]) / len(rows[-1]["items"])
        else:
            rows.append({"yc": it["yc"], "items": [it]})
    for row in rows:
        row["items"].sort(key=lambda it: it["x"])

    sep_same = "" if mode == "ja" else " "
    sep_row = "" if mode == "ja" else " "
    row_texts = [sep_same.join(x["text"] for x in row["items"]) for row in rows]
    joined = sep_row.join(row_texts).strip()
    weight_sum = sum(max(1, len(it["text"])) for it in items)
    weighted_conf = sum(it["score"] * max(1, len(it["text"])) for it in items) / weight_sum
    ms = int((time.perf_counter() - t0) * 1000)
    return joined, int(round(weighted_conf * 100.0)), ms


def main():
    modes = ["en"]
    if os.path.isfile(_JP_REC_PATH):
        modes.append("ja")
    _emit({"ready": True, "modes": modes})
    for line in _STDIN:
        line = line.strip()
        if not line:
            continue
        req_id = None
        try:
            req = json.loads(line)
            if req.get("cmd") == "quit":
                _emit({"ok": True, "bye": True})
                break
            req_id = req.get("id")
            if req.get("cmd") == "ping":
                _emit({"id": req_id, "ok": True, "modes": modes})
                continue
            mode = req.get("mode", "en")
            speaker = bool(req.get("speaker", False))
            img_b64 = req.get("png", "")
            text, conf, ms = _recognize(img_b64, mode, speaker=speaker)
            _emit({"id": req_id, "ok": True, "text": text, "confidence": conf, "ms": ms})
        except Exception as exc:
            _emit({"id": req_id, "ok": False, "error": str(exc)})


if __name__ == "__main__":
    main()
