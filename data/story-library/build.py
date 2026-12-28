"""Builds stories.json, the story library that is packed into the app, from the source lines.

Correct mistakes in source/*.psv, then run: python3 build.py
It stops when a field is missing or wrong, a story is entered twice, or a character isn't ready to use.
"""
import glob
import json
import os
import re
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCE = os.path.join(HERE, 'source')
AGES, KINDS = ('3-5', '6-8', '9-12', 'adults'), ('picture story', 'comic', 'colouring book')
NOT_FOUND = 'CHECK: an old folk tale, but a printed source from before 1931 for this exact tale is not found yet'
# Nobody has yet found a printed source before 1931 for these, or a right is unclear.
CHECK = {
    'The little squirrel who helped Rama': NOT_FOUND,
    'Avvaiyar and the boy in the fruit tree': NOT_FOUND,
    'Punyakoti, the cow who kept her word': NOT_FOUND,
    "Nasreddin Hodja's hungry coat": NOT_FOUND,
    'Peter Pan': 'CHECK: the 1911 book is free in India and the USA, but a UK hospital keeps a lasting right in the UK, so the Character library holds him back too',
}
CHECK_GROUPS = ('Tenali Raman', 'Akbar and Birbal')


# The numbers of these books' tales were compared with published lists of the book.
NUMBERED = re.compile(r'\(Perry \d+|Jataka No\. \d+|\(tale (?:\d\d?|1[0-7]\d|18[0-5])\)')


def checked(name, source, cast, looked_up, in_library):
    """How far the facts of a story were looked up."""
    if name in looked_up:
        return 'Looked up online'
    if NUMBERED.search(source):
        return 'Number in the old book checked online, story from memory'
    return 'Characters checked online, story from memory' if cast or name in in_library else 'From memory, not looked up yet'


def lines(name):
    with open(os.path.join(SOURCE, name), encoding='utf-8') as file:
        return set(file.read().splitlines())


def rights(name, group, source, basis):
    """Why the story is free, or CHECK with the reason. The basis is T (traditional), A:author:year died, a true person's dates,
    or ? with a reason (none means that no printed source is found yet)."""
    if name in CHECK:
        return CHECK[name]
    if group in CHECK_GROUPS:
        return NOT_FOUND
    if basis[0] == '?':
        return f'CHECK: {basis[1:]}' if basis[1:] else NOT_FOUND
    if basis == 'T':
        return 'Free: an old traditional tale that nobody owns'
    if basis[0] == 'A':
        author, died = basis[2:].rsplit(':', 1)
        assert int(died) < 1966 and any(int(y) < 1931 for y in re.findall(r'\b1\d{3}\b', source)), name
        about = 'about ' if '(about)' in author else ''
        return f"Free: {author.replace(' (about)', '')} died in {about}{died}, and it was published before 1931"
    last = max(int(y) for y in re.findall(r'\d+', basis)) if 'BCE' not in basis else 0
    assert last < 1966, name
    return f'Free: true facts belong to nobody. Main person died: {basis[2:]}'


def main():
    with open(os.path.join(HERE, '..', 'character-library', 'master_characters.json'), encoding='utf-8') as file:
        characters = {c['character_id']: c for c in json.load(file)}
    looked_up, in_library = lines('looked-up.txt'), lines('in-character-library.txt')
    rows, group, part = [], None, None
    for path in sorted(glob.glob(os.path.join(SOURCE, '*.psv'))):
        with open(path, encoding='utf-8') as file:
            for line in file.read().splitlines():
                if line.startswith('@'):
                    group, part = line[1:].split('|')
                    continue
                id_, pop, name, origin, source, basis, age, who, story, lesson, kind, care, size, cast = line.split('|')
                assert re.fullmatch(r'STORY-\d{3,4}', id_) and age in AGES and kind in KINDS and size in ('B', 'S'), name
                assert all(ord(ch) < 0x2000 for ch in line) and all((name, origin, source, who, story, lesson, care)), name
                assert len(re.findall(r"[.!?]'?(?=\s|$)", story)) == 3, ('three sentences', name)
                cast = [f'CHAR-{int(c):04}' for c in cast.split()]
                assert all(characters[c]['ready_to_use'] for c in cast), ('a character is not ready to use', name)
                assert not (cast and part == 'True'), ('real people are not library characters', name)
                free = rights(name, group, source, basis)
                rows.append(dict(
                    pop=int(pop), id=id_, name=name, part=part, group=group, origin=origin, source=source, rights=free,
                    ready=not free.startswith('CHECK'), age=age, who=who, story=story, lesson=lesson, kind=kind,
                    care='' if care == 'None' else care, big=size == 'B', characters=cast,
                    checked=checked(name, source, cast if int(id_[6:]) > 200 else (), looked_up, in_library)))
    assert len({r['id'] for r in rows}) == len({r['name'].lower() for r in rows}) == len(rows)
    assert looked_up | in_library <= {r['name'] for r in rows}
    # The best known first.
    rows.sort(key=lambda r: -r['pop'])
    out = [{k: v for k, v in r.items() if k != 'pop'} for r in rows]
    with open(os.path.join(HERE, 'stories.json'), 'w', encoding='utf-8') as file:
        json.dump(out, file, ensure_ascii=False, indent=1)
        file.write('\n')
    for key in ('part', 'big', 'age', 'kind', 'ready', 'checked'):
        print(key, dict(Counter(r[key] for r in out)))


if __name__ == '__main__':
    main()
