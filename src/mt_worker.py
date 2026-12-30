import os, sys, json, re, base64, binascii, pathlib

def emit(obj):
    print(json.dumps(obj, ensure_ascii=True), flush=True)

try:
    import ctranslate2 as ct
    import sentencepiece as sp
except Exception as exc:
    emit({"error": "MISSING_DEPS:" + type(exc).__name__})
    sys.exit(0)

OUTER_PAIRS = [('「', '」'), ('『', '』'), ('（', '）'), ('(', ')'), ('【', '】'), ('“', '”')]
try:
    THREADS = max(1, min(16, int(os.getenv('VN_MT_THREADS', '4'))))
except ValueError:
    THREADS = 4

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
def load_model(folder):
    if folder not in models:
        spm = pathlib.Path(folder, 'sentencepiece.model')
        mdir = pathlib.Path(folder, 'model')
        if not spm.is_file() or not mdir.is_dir():
            raise FileNotFoundError('MISSING_MODEL:' + folder)
        try:
            tokenizer = sp.SentencePieceProcessor(model_proto=spm.read_bytes())
            engine = ct.Translator(str(mdir), device='cpu', compute_type='int8', intra_threads=THREADS)
            models[folder] = tokenizer, engine
        except Exception as exc:
            raise RuntimeError('CORRUPT_MODEL:' + folder) from exc
    return models[folder]

def split_speaker_prefix(text):
    match = re.match(r'^(【[^】\r\n]+】)(.*)$', text)
    if match and match[2].strip():
        return match.groups()
    return '', text

def decode_result(result):
    if '<unk>' in result or not result or len(result) >= 511:
        raise ValueError('INVALID_OUTPUT')
    out = ''.join(result).replace('▁', ' ').strip()
    if not out or any('\ue000' <= ch <= '\uf8ff' or ch == '\ufffd'
                      or '\U000f0000' <= ch <= '\U000ffffd'
                      or '\U00100000' <= ch <= '\U0010fffd' for ch in out):
        raise ValueError('INVALID_OUTPUT')
    return out

def translate_aligned(route, text):
    steps = ROUTES.get(route)
    if not steps:
        raise ValueError('BAD_ROUTE:' + str(route))
    value = translate_batch(route, [text], beam_size=3)[0]
    if isinstance(value, dict):
        raise ValueError(value['error'])
    return value

def translate_batch(route, texts, beam_size=2, stats=False):
    sources, starts = [], []
    for text in texts:
        prefix, body = split_speaker_prefix(text.strip())
        starts.append(len(sources))
        if prefix:
            sources.append(prefix)
        sources.append(body)
    starts.append(len(sources))
    changed = set()
    parts = [split_outer_brackets(t) for t in sources]
    values = [inner for _, inner, _ in parts]
    for folder, src, dst in ROUTES[route]:
        split = split_en_sentences if src == 'en' else split_cjk_sentences
        rows = {i: split(v) for i, v in enumerate(values) if isinstance(v, str) and v}
        if not rows:
            break
        tokenizer, engine = load_model(folder)
        encoded = {}
        for segments in rows.values():
            for s in segments:
                if s not in encoded:
                    encoded[s] = tokenizer.encode(s, out_type=str)
        unique = {}
        for i, segments in rows.items():
            if any(len(encoded[s]) > 400 for s in segments):
                values[i] = {'error': 'INPUT_TOO_LONG'}
            else:
                for s in segments:
                    unique[s] = encoded[s]
        decoded = {}
        if unique:
            results = engine.translate_batch(list(unique.values()), beam_size=beam_size,
                                             max_batch_size=64, max_decoding_length=512)
            for s, result in zip(unique, results):
                try:
                    decoded[s] = decode_result(result.hypotheses[0])
                except (ValueError, IndexError):
                    decoded[s] = None
        for i, segments in rows.items():
            if isinstance(values[i], dict):
                continue
            outputs = [decoded.get(s) for s in segments]
            if not all(outputs):
                values[i] = {'error': 'INVALID_OUTPUT'}
                continue
            if '[' not in sources[i] and ']' not in sources[i]:
                safe = [out.replace('[', '「').replace(']', '」') for out in outputs]
                if safe != outputs:
                    changed.add(i)
                outputs = safe
            values[i] = join_segments(segments, outputs, dst)
    wrapped = [op + v + cl if isinstance(v, str) else v
               for (op, _, cl), v in zip(parts, values)]
    result = []
    for start, end in zip(starts, starts[1:]):
        row = wrapped[start:end]
        error = next((v for v in row if isinstance(v, dict)), None)
        if error:
            result.append(error)
        else:
            value = ''.join(row)
            result.append({'text': value, 'sanitized': any(i in changed for i in range(start, end))}
                          if stats else value)
    return result

for line in sys.stdin:
    try:
        try:
            payload = json.loads(base64.b64decode(line))
        except (binascii.Error, ValueError, UnicodeDecodeError):
            emit({"error": "BAD_REQUEST"})
            continue
        if isinstance(payload, list) and len(payload) == 3 and payload[0] in ('batch', 'batch_stats'):
            _, route, texts = payload
            if (isinstance(route, str) and route in ROUTES and isinstance(texts, list)
                    and 1 <= len(texts) <= 256 and all(isinstance(t, str) for t in texts)):
                emit(translate_batch(route, texts, stats=payload[0] == 'batch_stats'))
            else:
                emit({'error': 'BAD_REQUEST'})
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
