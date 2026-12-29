import sys, json, pathlib
import ctranslate2 as ct
import sentencepiece as sp

models = {}
def translate(folder, text):
    if folder not in models:
        tokenizer = sp.SentencePieceProcessor(model_proto=pathlib.Path(folder, 'sentencepiece.model').read_bytes())
        engine = ct.Translator(folder+'/model', device='cpu', compute_type='int8', intra_threads=4)
        models[folder] = tokenizer, engine
    tokenizer, engine = models[folder]
    tokens = tokenizer.encode(text, out_type=str)
    if len(tokens) > 400:
        raise ValueError('split input')
    result = engine.translate_batch([tokens], beam_size=3, max_decoding_length=512)[0].hypotheses[0]
    if '<unk>' in result or not result or len(result)>=511:
        raise ValueError('invalid result')
    return ''.join(result).replace('▁',' ').strip()

for line in sys.stdin:
    try:
        lang, text = json.loads(__import__('base64').b64decode(line))
        if lang == 4:
            text = translate('ja_en', text)
        print(json.dumps(translate('translate-en_zh-1_9', text)), flush=True)
    except Exception as error:
        print(type(error).__name__, file=sys.stderr)
        print('null', flush=True)
