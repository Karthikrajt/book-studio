#!/usr/bin/env python3
"""Builds things.json, the library of things to draw and to put in stories, from source/*.psv.

    python3 build.py

An entry keeps its number for ever: books remember the numbers. New lines can go anywhere."""
import json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "things.json")
MAX_FACT = 160


def lines(name):
    group = kind = ""
    with open(os.path.join(HERE, "source", name), encoding="utf-8") as f:
        for number, line in enumerate(f.read().splitlines(), 1):
            if line.startswith("@"):
                group, kind = [part.strip() for part in line[1:].split(";")]
            elif line.strip():
                yield f"{name}:{number}", group, kind, line.split("|")


def join(words):
    return words[0] if len(words) == 1 else ", ".join(words[:-1]) + " and " + words[-1]


checked = {}
with open(os.path.join(HERE, "source", "checked.psv"), encoding="utf-8") as f:
    for line in f.read().splitlines()[1:]:
        title, languages = line.split("|")
        checked[title] = int(languages)

things, problems = [], []
FLAG_TITLES = {"Flag of Georgia": "Flag of Georgia (country)", "Flag of Cabo Verde": "Flag of Cape Verde", "Flag of Denmark": "Dannebrog",
               "Flag of the Seychelles": "Flag of Seychelles", "Flag of the Solomon Islands": "Flag of Solomon Islands",
               "Flag of the United Kingdom": "Union Jack"}


def add(where, name, group, kind, look, fact, title, others=(), **more):
    if title not in checked:
        problems.append(f"{where}: no Wikipedia article '{title}' in checked.psv")
    if not name or not look or not fact.endswith(".") or len(fact) > MAX_FACT:
        problems.append(f"{where}: {name}: needs a name, a look and one short fact that ends with a full stop")
    things.append({"name": name, "other_names": list(others), "group": group, "kind": kind, "look": look, "fact": fact,
                   "source": "https://en.wikipedia.org/wiki/" + title.replace(" ", "_"), "languages": checked.get(title, 0), **more})


for name in ("1-animals.psv", "2-plants-and-food.psv", "3-made-by-people.psv", "4-places-and-festivals.psv"):
    for where, group, kind, (thing, others, look, fact, title) in lines(name):
        add(where, thing, group, kind, look, fact, title, [o.strip() for o in others.split(",") if o.strip()])
for where, group, kind, (country, capital, look, fact, title) in lines("5-countries.psv"):
    add(where, country, group, kind, look, fact, title, capital=capital)
for where, group, kind, (person, others, born, died, look, fact, title) in lines("6-leaders.psv"):
    add(where, person, group, kind, look, fact, title, [o.strip() for o in others.split(",") if o.strip()], born=int(born), died=int(died))
for where, _, _, (flag, code, colours) in lines("7-flags.psv"):
    if not os.path.exists(os.path.join(HERE, "flags", code.lower() + ".png")):
        problems.append(f"{where}: no picture flags/{code.lower()}.png")
    colours = colours.split(", ")
    add(where, flag, "Flags", "Flags of countries", f"a flag in {join(colours)} on a pole", f"The colours of this flag are {join(colours)}.",
        FLAG_TITLES.get(flag, flag), flag=code.lower())

names = [t["name"].lower() for t in things]
problems += [f"two things are called '{n}'" for n in sorted({n for n in names if names.count(n) > 1})]
if problems:
    print("\n".join(problems))
    sys.exit(1)

known = {t["name"]: t["id"] for t in json.load(open(OUT, encoding="utf-8"))} if os.path.exists(OUT) else {}
last = max([int(i[5:]) for i in known.values()], default=0)
for thing in things:
    if thing["name"] not in known:
        last += 1
        known[thing["name"]] = f"ITEM-{last:04d}"
things = [{"id": known[t["name"]], **t} for t in things]
with open(OUT, "w", encoding="utf-8") as f:
    f.write("[\n" + ",\n".join(json.dumps(t, ensure_ascii=False) for t in things) + "\n]\n")
print(f"{len(things)} things")
groups = {}
for t in things:
    groups[t["group"]] = groups.get(t["group"], 0) + 1
print("\n".join(f"  {n} {g}" for g, n in groups.items()))
