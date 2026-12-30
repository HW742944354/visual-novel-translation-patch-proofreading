import sys, json, re, base64, binascii, pathlib

def emit(obj):
    print(json.dumps(obj, ensure_ascii=True), flush=True)

try:
    import ctranslate2 as ct
    import sentencepiece as sp
except Exception as exc:
    emit({"error": "MISSING_DEPS:" + type(exc).__name__})
    sys.exit(0)

OUTER_PAIRS = [('「', '」'), ('『', '』'), ('（', '）'), ('(', ')')]
ABBR_RX = re.compile(r'(?:\b(?:Mr|Mrs|Ms|Dr|St|Jr|Sr|vs|etc|e\.g|i\.e))\.$', re.I)
EN_SPLIT_RX = re.compile(r'(?<=[.!?…])\s+(?=[A-Z0-9"“‘\'「『（(])')
JA_SPLIT_RX = re.compile(r'(?<=[。！？])(?=\S)')
TERM_PUNCT = '。！？…，；.!?,;：:'

ROUTES = {
    'en-zh': [('translate-en_zh-1_9', 'en', 'zh')],
    'ja-en': [('ja_en', 'ja', 'en')],
    'ja-zh': [('ja_en', 'ja', 'en'), ('translate-en_zh-1_9', 'en', 'zh')],
    'zh-en': [('translate-zh_en-1_9', 'zh', 'en')],
    'en-ja': [('en_ja', 'en', 'ja')],
    'zh-ja': [('translate-zh_en-1_9', 'zh', 'en'), ('en_ja', 'en', 'ja')],
}

def split_outer_brackets(text):
    s = text.strip()
    for op, cl in OUTER_PAIRS:
        if len(s) >= 2 and s.startswith(op) and s.endswith(cl) and s.count(op) == 1 and s.count(cl) == 1:
            return op, s[1:-1].strip(), cl
    return '', s, ''

def split_en_sentences(text):
    s = text.strip()
    if not s:
        return []
    parts = EN_SPLIT_RX.split(s)
    merged = []
    for seg in parts:
        seg = seg.strip()
        if not seg:
            continue
        if merged and ABBR_RX.search(merged[-1]):
            merged[-1] = merged[-1] + ' ' + seg
        else:
            merged.append(seg)
    return merged if merged else [s]

def split_cjk_sentences(text):
    s = text.strip()
    if not s:
        return []
    return [seg.strip() for seg in JA_SPLIT_RX.split(s) if seg.strip()]

def join_segments(src_segs, dst_segs, dst_lang):
    if len(dst_segs) == 1:
        return dst_segs[0]
    if dst_lang == 'en':
        return ' '.join(d.strip() for d in dst_segs if d.strip())
    out = []
    for i, d in enumerate(dst_segs):
        d = d.strip()
        if not d:
            continue
        if i < len(dst_segs) - 1 and d[-1] not in TERM_PUNCT:
            src_tail = src_segs[i].strip()[-1:] if i < len(src_segs) else ''
            if src_tail == '!':
                d += '！'
            elif src_tail == '?':
                d += '？'
            elif src_tail == '…':
                d += '…'
            else:
                d += '。'
        out.append(d)
    return ''.join(out)

models = {}
def translate_unit(folder, text):
    if folder not in models:
        spm = pathlib.Path(folder, 'sentencepiece.model')
        mdir = pathlib.Path(folder, 'model')
        if not spm.is_file() or not mdir.is_dir():
            raise FileNotFoundError('MISSING_MODEL:' + folder)
        try:
            tokenizer = sp.SentencePieceProcessor(model_proto=spm.read_bytes())
            engine = ct.Translator(str(mdir), device='cpu', compute_type='int8', intra_threads=4)
            models[folder] = tokenizer, engine
        except Exception as exc:
            raise RuntimeError('CORRUPT_MODEL:' + folder) from exc
    tokenizer, engine = models[folder]
    tokens = tokenizer.encode(text, out_type=str)
    if len(tokens) > 400:
        raise ValueError('INPUT_TOO_LONG')
    result = engine.translate_batch([tokens], beam_size=3, max_decoding_length=512)[0].hypotheses[0]
    if '<unk>' in result or not result or len(result) >= 511:
        raise ValueError('INVALID_OUTPUT')
    out = ''.join(result).replace('▁', ' ').strip()
    if not out or any('\ue000' <= ch <= '\uf8ff' or ch == '\ufffd' for ch in out):
        raise ValueError('INVALID_OUTPUT')
    return out

def translate_aligned(route, text):
    steps = ROUTES.get(route)
    if not steps:
        raise ValueError('BAD_ROUTE:' + str(route))
    op, inner, cl = split_outer_brackets(text)
    if not inner:
        return op + cl
    cur = inner
    for folder, s_lang, d_lang in steps:
        segs = split_en_sentences(cur) if s_lang == 'en' else split_cjk_sentences(cur)
        dst_segs = [translate_unit(folder, s) for s in segs]
        cur = join_segments(segs, dst_segs, d_lang)
    return op + cur + cl

for line in sys.stdin:
    try:
        try:
            payload = json.loads(base64.b64decode(line))
        except (binascii.Error, ValueError, UnicodeDecodeError):
            emit({"error": "BAD_REQUEST"})
            continue
        if not isinstance(payload, list) or len(payload) != 2:
            emit({"error": "BAD_REQUEST"})
            continue
        mode, text = payload
        if isinstance(mode, int) and not isinstance(mode, bool):
            if mode == 3:
                route = 'en-zh'
            elif mode == 4:
                route = 'ja-zh'
            else:
                emit({"error": "BAD_REQUEST"})
                continue
        elif isinstance(mode, str):
            route = mode.strip().lower()
            if route not in ROUTES:
                emit({"error": "BAD_REQUEST"})
                continue
        else:
            emit({"error": "BAD_REQUEST"})
            continue
        if not isinstance(text, str):
            emit({"error": "BAD_REQUEST"})
            continue
        if not text.strip():
            emit({"error": "EMPTY_INPUT"})
            continue
        emit(translate_aligned(route, text))
    except Exception as error:
        msg = str(error)
        if msg.startswith('MISSING_MODEL') or msg.startswith('CORRUPT_MODEL') or msg.startswith('BAD_ROUTE') or msg in ('INPUT_TOO_LONG', 'INVALID_OUTPUT'):
            emit({"error": msg})
        else:
            print(type(error).__name__, file=sys.stderr, flush=True)
            emit({"error": "RUNTIME_ERROR:" + type(error).__name__})
