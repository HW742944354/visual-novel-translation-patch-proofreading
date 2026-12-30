import sys, json, base64, binascii

def emit(obj):
    print(json.dumps(obj, ensure_ascii=True), flush=True)

try:
    from deep_translator import GoogleTranslator, MyMemoryTranslator, PonsTranslator, LingueeTranslator, LibreTranslator
except Exception as exc:
    emit({"error": "MISSING_DEPS:" + type(exc).__name__})
    sys.exit(0)

def map_pair_for_engine(engine, src, dst):
    if engine == 'google':
        return ('auto' if src == 'auto' else src), dst
    if engine == 'mymemory':
        # MyMemory rejects 'auto'
        s = src if src != 'auto' else 'en-GB'
        if s == 'zh-CN':
            s = 'zh-CN'
        elif s == 'ja':
            s = 'ja-JP'
        elif s == 'en':
            s = 'en-US'
        elif s == 'zh-TW':
            s = 'zh-TW'
        d = 'zh-CN' if dst == 'zh-CN' else ('zh-TW' if dst == 'zh-TW' else ('ja-JP' if dst == 'ja' else 'en-US'))
        return s, d
    if engine in ('pons', 'linguee'):
        names = {'en': 'english', 'ja': 'japanese', 'zh-CN': 'chinese', 'zh-TW': 'chinese'}
        if src == 'auto':
            raise ValueError('LANG_UNSUPPORTED')
        if src not in names or dst not in names:
            raise ValueError('LANG_UNSUPPORTED')
        return names[src], names[dst]
    return src, dst

def translate(engine, src, dst, text, endpoint, api_key):
    s, d = map_pair_for_engine(engine, src, dst)
    if engine == 'google':
        out = GoogleTranslator(source=s, target=d).translate(text)
    elif engine == 'mymemory':
        out = MyMemoryTranslator(source=s, target=d).translate(text)
    elif engine == 'pons':
        out = PonsTranslator(source=s, target=d).translate(text)
    elif engine == 'linguee':
        out = LingueeTranslator(source=s, target=d).translate(text)
    elif engine == 'libre':
        kw = {'source': s, 'target': d, 'use_free_api': not bool(endpoint)}
        if endpoint:
            kw['custom_url'] = endpoint
        if api_key:
            kw['api_key'] = api_key
        out = LibreTranslator(**kw).translate(text)
    else:
        raise ValueError('BAD_ENGINE')
    if out is None or not str(out).strip():
        raise ValueError('EMPTY_OUTPUT')
    return str(out).strip()

for line in sys.stdin:
    try:
        try:
            payload = json.loads(base64.b64decode(line))
        except (binascii.Error, ValueError, UnicodeDecodeError):
            emit({"error": "BAD_REQUEST"})
            continue
        if not isinstance(payload, dict):
            emit({"error": "BAD_REQUEST"})
            continue
        engine = str(payload.get('engine') or 'google').strip().lower()
        src = str(payload.get('src') or 'auto').strip()
        dst = str(payload.get('dst') or 'zh-CN').strip()
        text = payload.get('text')
        endpoint = str(payload.get('url') or '').strip()
        api_key = str(payload.get('key') or '').strip()
        if not isinstance(text, str) or not text.strip():
            emit({"error": "EMPTY_INPUT"})
            continue
        emit(translate(engine, src, dst, text, endpoint, api_key))
    except Exception as exc:
        msg = str(exc)
        if msg in ('LANG_UNSUPPORTED', 'BAD_ENGINE', 'EMPTY_OUTPUT'):
            emit({"error": msg})
        else:
            print(type(exc).__name__, file=sys.stderr, flush=True)
            emit({"error": "RUNTIME_ERROR:" + type(exc).__name__})
