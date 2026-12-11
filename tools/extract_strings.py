"""Collects the mod's English strings (Loc.L first arguments and the Loc table's English values) into Lang/strings.json,
the list translators work from. Interpolated strings ($"...") are reported, not collected.
Usage: python tools/extract_strings.py"""
import json, os, re

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'src', 'UndisputedAccess')
LIT = r'"(?:[^"\\]|\\.)*"'
CONCAT = LIT + r'(?:\s*\+\s*' + LIT + r')*'
ESC = {'n': '\n', 't': '\t', '"': '"', '\\': '\\', 'r': '\r', '0': '\0'}


def unescape(s):
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == '\\' and i + 1 < len(s):
            out.append(ESC.get(s[i + 1], s[i + 1]))
            i += 2
        else:
            out.append(c)
            i += 1
    return ''.join(out)


def unq(expr):
    return ''.join(unescape(m.group(0)[1:-1]) for m in re.finditer(LIT, expr))


found, interp = [], []
for d, _, fs in os.walk(ROOT):
    for f in sorted(fs):
        if not f.endswith('.cs'):
            continue
        src = open(os.path.join(d, f), encoding='utf-8').read()
        for m in re.finditer(r'Loc\.[LF]\(\s*(\$?)(' + CONCAT + r')\s*,', src):
            if m.group(1):
                interp.append((f, m.group(2)[:70]))
                continue
            found.append(unq(m.group(2)))
        for m in re.finditer(r'Loc\.G\(\s*[^,"]+,\s*(' + CONCAT + r')\s*,', src):
            k = unq(m.group(1))
            found.append(k)
            found.append('female|' + k)
        for m in re.finditer(r'\bEn\s*=\s*(' + CONCAT + r')', src):
            found.append(unq(m.group(1)))
        for m in re.finditer(r'Loc\.C\(\s*"(\w+)"\s*,\s*(' + CONCAT + r')\s*,', src):
            found.append(m.group(1) + '|' + unq(m.group(2)))
        if f == 'Loc.cs':
            for m in re.finditer(r'\["(\w+)"\]\s*=\s*\(\s*(' + CONCAT + r')\s*,', src):
                found.append(unq(m.group(2)))
seen, uniq = set(), []
for s in found:
    if s not in seen:
        seen.add(s)
        uniq.append(s)
out = os.path.join(ROOT, 'Lang', 'strings.json')
with open(out, 'w', encoding='utf-8') as fo:
    json.dump(uniq, fo, ensure_ascii=False, indent=1)
print(len(uniq), 'strings ->', out)
for f, s in interp:
    print('interpolated (not collected):', f, s)

# Each translation must cover every string (context keys like "hand|left" are extra and allowed).
for f in sorted(os.listdir(os.path.dirname(out))):
    if not f.endswith('.json') or f == 'strings.json':
        continue
    table = json.load(open(os.path.join(os.path.dirname(out), f), encoding='utf-8'))
    missing = [s for s in uniq if not table.get(s)]
    print(f, len(table), 'entries,', len(missing), 'missing' + (': ' + ' | '.join(missing[:8]) if missing else ''))
