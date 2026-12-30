import sys, json, base64, binascii, pathlib

def emit(obj):
    print(json.dumps(obj, ensure_ascii=True), flush=True)

try:
    import ctranslate2 as ct
    import sentencepiece as sp
except Exception as exc:
    emit({"error": "MISSING_DEPS:" + type(exc).__name__})
    sys.exit(0)

models = {}
def translate(folder, text):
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
        lang, text = payload
        if lang not in (3, 4) or not isinstance(text, str):
            emit({"error": "BAD_REQUEST"})
            continue
        if not text.strip():
            emit({"error": "EMPTY_INPUT"})
            continue
        if lang == 4:
            text = translate('ja_en', text)
        emit(translate('translate-en_zh-1_9', text))
    except Exception as error:
        msg = str(error)
        if msg.startswith('MISSING_MODEL') or msg.startswith('CORRUPT_MODEL') or msg in ('INPUT_TOO_LONG', 'INVALID_OUTPUT'):
            emit({"error": msg})
        else:
            print(type(error).__name__, file=sys.stderr, flush=True)
            emit({"error": "RUNTIME_ERROR:" + type(error).__name__})
