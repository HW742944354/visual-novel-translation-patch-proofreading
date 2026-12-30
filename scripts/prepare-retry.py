"""Select only untranslated or structurally unreliable offline candidates."""
import json
import re
import sys
from pathlib import Path


def select(source, offline, names):
    keep, online = {}, {}
    for location, raw in source.items():
        text = re.sub(r'^【[^】]+】', '', raw)
        if not re.search(r'[一-鿿]',text):
            keep[location]=text
            continue
        candidate = offline.get(location,'')
        content = len(re.findall(r'[一-鿿]',text))
        suspect = (not candidate or content < 5
                   or re.search(r'[a-zA-Z]{2}|♪|ユーグ|ほんご|シット|([ァ-ヿ]{2,6})\1',candidate)
                   or any(n in text and t not in candidate for n,t in names.items() if len(n)>=2)
                   or re.findall('[『』「」]',text)!=re.findall('[『』「」]',candidate)
                   or re.search(r'[\\{}%]',text)
                   or len(candidate)>2.3*len(text)+5 or len(candidate)<0.55*len(text))
        if suspect:
            online.setdefault(text,[]).append(location)
        else:
            keep[location]=candidate
    return keep, online


if __name__=='__main__':
    root=Path(sys.argv[1])
    read=lambda name:json.loads((root/name).read_bytes())
    kept,pending=select(read('missing.json'),read('retry.json'),read('names.json'))
    for filename,obj in [('local.json',kept),('online-input.json',list(pending)),('align.json',pending)]:
        with (root/filename).open('x',encoding='utf-8') as f:
            json.dump(obj,f,ensure_ascii=False)
    print('Local',len(kept),'Unresolved',sum(map(len,pending.values())),'Unique',len(pending))
