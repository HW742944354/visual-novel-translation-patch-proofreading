"""Offline second pass for unchanged KAG rows. Never writes to the input."""
import argparse
import json
from pathlib import Path
import re
import subprocess
import base64

# Keep punctuation and outer quotes verbatim. Keep inline KAG controls out of MT.
prefix = re.compile(r'^【[^】\r\n]+】')
markers = re.compile(r'(\[[^\[\]]*\]|\\(?:[A-Za-z]+\[\d+\]|.)|\{[^}]+\}|%\d*[$]?[sdif]|[。！？…—，；：、～「」『』“”【】（）☆!?]+|\s+)')
han = re.compile(r'[\u3400-\u9fff]')
kana = re.compile('[ぁ-んァ-ヿ]')


def retry_parts(text):
    if re.search(r'[\r\n\x00]',text) or text.lstrip().startswith(('#',';','@','*')):
        return []
    parts = markers.split(prefix.sub('',text))
    return parts if ''.join(parts)==prefix.sub('',text) else []


def run(rows, worker, runtime):
    parts = {k:retry_parts(t) for k,t in rows.items()}
    unique = list(dict.fromkeys(x for pp in parts.values() for x in pp[::2] if han.search(x)))
    translated = {}
    cmd = [runtime/'runtime/Scripts/python.exe','-I','-X','utf8','-u',worker.resolve()]
    with subprocess.Popen(cmd,cwd=runtime,stdin=subprocess.PIPE,stdout=subprocess.PIPE) as proc:
        try:
            for i in range(0,len(unique),128):
                batch = unique[i:i+128]
                payload = json.dumps(['batch','zh-ja',batch]).encode()
                proc.stdin.write(base64.b64encode(payload)+b'\n')
                proc.stdin.flush()
                result=json.loads(proc.stdout.readline())
                if not isinstance(result,list) or len(result)!=len(batch):
                    raise ValueError('worker batch mismatch')
                for s,t in zip(batch,result):
                    if (isinstance(t,str) and t and t!=s and len(t)<=max(12,4*len(s))
                            and not re.search(r'[\r\n\x00\[\]【】♪]|<unk>',t)):
                        translated[s]=t.rstrip('。！？!?')
        finally:
            proc.stdin.close()
    out={}
    for k,pp in parts.items():
        required=[x for x in pp[::2] if han.search(x)]
        if not required or not all(translated.get(x) for x in required):
            continue
        body=''.join(translated.get(x,x) if i%2==0 else x for i,x in enumerate(pp))
        if kana.search(body) and not re.search(r'(.{2,8})\1{4}',body):
            out[k]=body
    return out


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('source',type=Path)
    parser.add_argument('target',type=Path)
    parser.add_argument('runtime',type=Path)
    args=parser.parse_args()
    rows=json.loads(args.source.read_bytes())
    recovered=run(rows,Path(__file__).resolve().parents[1]/'src/mt_worker.py',args.runtime.resolve())
    with args.target.open('x',encoding='utf8') as f:
        json.dump(recovered,f,ensure_ascii=False)
    print('attempted',len(rows),'candidates',len(recovered))
