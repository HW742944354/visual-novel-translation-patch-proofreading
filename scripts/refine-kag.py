"""Reconcile local, online and reviewed candidates against a validated private patch."""
import argparse
import collections
import hashlib
import json
from pathlib import Path
import re

LABEL = re.compile(r'^【([^】\r\n]+)】')
CONTROL = re.compile(r'\\(?:[A-Za-z]+\[\d+\]|.)|\[[^\]\r\n]+\]|\{[^}\r\n]+\}|%\d*[$]?[sdif]')
SCOPE = re.compile(r'^scenario/scenario/(?:(?:chapter[1-4]|chapter5[mw]|prologue)/.+\.ks|side_chapter_winter\.ks):\d+\.\d+$',re.I)


def read(path):
    return json.loads(path.read_bytes())


def require(ok, message):
    if not ok:
        raise ValueError(message)


def valid(source, target):
    return (bool(target.strip()) and not re.search(r'[\x00\r\n\ufffd]|^\s*[;*@#]|<unk>',target)
            and not re.search(r'[\[\]]',CONTROL.sub('',target))
            and CONTROL.findall(source)==CONTROL.findall(target))


def standardize(raw, candidate, names, aliases):
    m=LABEL.match(raw)
    body=LABEL.sub('',raw)
    header='【'+names[m[1]]+'】' if m else ''
    result=LABEL.sub('',candidate)
    # Apply only explicitly mapped terms present in the source line.
    for original,variants in aliases.items():
        if original not in body:
            continue
        for variant in sorted(set(variants+[original]),key=len,reverse=True):
            token=re.escape(variant)
            if variant.isascii():
                token=r'(?<![A-Za-z])'+token+r'(?![A-Za-z])'
            result=re.sub(token,lambda _:names[original],result)
    return header+result


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for name in ('baseline','project','private','output'):
        parser.add_argument(name,type=Path)
    opt=parser.parse_args()
    root=opt.private
    patches=read(opt.baseline)
    files={p['Name']:p for p in patches}
    require(len(files)==len(patches),'duplicate patch files')
    original={r['Location']:r['Text'] for r in read(opt.project)['Rows']
              if SCOPE.fullmatch(r['Location'].replace('\\','/'))}
    prior={k:v for p in patches for k,v in p['Lines'].items()}
    require(sum(len(p['Lines']) for p in patches)==len(prior) and prior.keys()<=original.keys(),'scope mismatch')
    missing=read(root/'missing.json')
    require(missing=={k:v for k,v in original.items() if k not in prior},'mismatched retry scope')
    names=read(root/'names.json')
    aliases=read(root/'aliases.json')
    local=read(root/'local.json')
    align=read(root/'align.json')
    online={}
    for pair in read(root/'online-results.json'):
        require(pair['source'] in align,'unknown reply')
        for k in align[pair['source']]:
            require(k not in online and k not in local and LABEL.sub('',missing[k])==pair['source'],'alignment failure')
            online[k]=pair['target']
    require(local.keys()|online.keys()==missing.keys(),'incomplete recovery')
    corrections=read(root/'review.json') if (root/'review.json').exists() else {}
    require(corrections.keys()<=missing.keys(),'unexpected manual override')
    stats=collections.Counter()
    pending={}
    for k,s in original.items():
        mode='baseline' if k in prior else 'review' if k in corrections else 'local' if k in local else 'online'
        target=prior.get(k,corrections.get(k,local.get(k,online.get(k))))
        new=standardize(s,target,names,aliases)
        file=files[k.split(':')[0]]['Lines']
        if not valid(s,new):
            require(k not in prior,'invalid baseline edit')
            pending[k]='control'
            continue
        if new==s:
            if mode=='review' and corrections[k]==LABEL.sub('',s):
                stats['reviewedUnchanged']+=1
            elif re.search('[一-鿿]',LABEL.sub('',s)):
                pending[k]='unchanged'
            else:
                stats['punctuationOnly']+=1
            file.pop(k,None)
            continue
        if mode!='baseline' and re.findall('[「」『』]',s)!=re.findall('[「」『』]',new):
            pending[k]='quotes'
            continue
        if mode not in ('baseline','review') and re.search('[一-鿿]',LABEL.sub('',s)) and LABEL.sub('',s)==LABEL.sub('',new):
            pending[k]='bodyUnchanged'
            continue
        if mode=='baseline':
            stats['speakerEdits']+=bool(LABEL.match(s) and LABEL.match(target) and LABEL.match(new)[1]!=LABEL.match(target)[1])
            stats['bodyTermEdits']+=LABEL.sub('',new)!=LABEL.sub('',target)
        file[k]=new
        stats[mode]+=1
    stats['selected']=len(original)
    stats['written']=sum(len(p['Lines']) for p in patches)
    stats['pending']=len(pending)
    require(stats['selected']==stats['written']+stats['pending']+stats['punctuationOnly']+stats['reviewedUnchanged'],'unbalanced counts')
    print(json.dumps(stats))
    (root/'pending.json').write_text(json.dumps(pending),encoding='utf-8')
    if pending:
        raise SystemExit('Review unresolved rows before publishing')
    data=json.dumps(patches,ensure_ascii=False,separators=(',',':')).encode('utf-8')
    opt.output.mkdir()
    (opt.output/'mainline.vnpatch').write_bytes(data)
    report=dict(counts=dict(stats),patchSHA256=hashlib.sha256(data).hexdigest().upper(),runtimeTested=False)
    (opt.output/'counts.json').write_text(json.dumps(report,indent=2),encoding='utf-8')


if __name__=='__main__':
    main()
