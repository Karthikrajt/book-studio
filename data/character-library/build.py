#!/usr/bin/env python3
"""Builds the character library from the short lines in source/part-NN.psv and the register in sources.psv.

Usage: python3 build.py [--final]
Batch N holds the IDs from 100(N-1)+1 to 100N. Add new lines at the end of the last part, so that IDs never move.
Checks every line (all fields, no repeated identity), then writes the master files.
--final also fails when the library is not complete: 2,000 characters and all 13 categories.
"""
import csv, json, re, sys, unicodedata
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).parent
YEAR = 2026
TARGETS = {
    "Fairy Tale Characters": 300, "Animal Story Characters": 250, "Indian Folklore Characters": 200,
    "Indian Mythology Characters": 200, "Greek and Roman Mythology": 200, "Asian Folklore": 150,
    "Arabian and Persian Stories": 100, "African Folklore": 100, "European Folklore": 150,
    "Classic Children's Literature": 150, "Adventure and Fantasy": 100,
    "American and Latin American Folklore": 100, "Other World Traditional Stories": 100,
}
KIND = {"H": "Human", "D": "Deity", "A": "Talking animal", "S": "Fairy or spirit", "M": "Legendary creature", "G": "Giant",
        "W": "Little folk (dwarf, elf or goblin)", "X": "Magical being", "O": "Living object", "U": "Demigod or semi-divine hero", "R": "Rakshasa or demon"}
SPECIES = {"H": "Human", "D": "Deity", "S": "Fairy or spirit", "G": "Giant", "U": "Semi-divine human", "R": "Rakshasa or demon"}
GENDER = {"m": "Male", "f": "Female", "n": "None or not stated", "u": "Not stated in the source", "g": "Group"}
AGE = {"u": "Not stated in the source", "c": "Child", "t": "Young person", "a": "Adult", "e": "Older person", "i": "Ageless"}
ROLE = {"P": "Protagonist", "A": "Antagonist", "H": "Helper", "S": "Supporting character", "T": "Trickster", "M": "Mentor or wise figure",
        "Q": "Ruler or quest giver", "C": "Cautionary character"}
POP = {"5": "World famous", "4": "Very well known", "3": "Well known in its region", "2": "Known to readers of the tradition", "1": "Rare"}
# How a verified.psv result starts when the character itself was not in the page.
STORY_ONLY = "Checked online: the story is confirmed"
COLUMNS = ["character_id", "character_name", "alternative_names", "original_story_title", "original_author", "publication_year",
           "country_of_origin", "cultural_origin", "category", "subcategory", "character_type", "species", "gender", "age_group",
           "personality", "physical_appearance", "clothing", "accessories", "abilities", "strengths", "weaknesses", "story_role",
           "famous_relationships", "associated_characters", "famous_story_summary", "educational_value", "suitable_age_range",
           "popularity_level", "source_reference", "copyright_status", "copyright_notes", "commercial_usage_eligibility",
           "verification_status", "illustration_prompt"]
# Not asked for in the brief, but the app needs them.
EXTRA = ["ready_to_use", "gentle_retelling", "real_person", "sacred_figure"]


def norm(text):
    text = unicodedata.normalize("NFKD", text).encode("ascii", "ignore").decode().lower()
    return re.sub(r"\s+", " ", re.sub(r"[^a-z0-9 ]", " ", re.sub(r"^(the|a|an) ", "", text))).strip()


def rows(path):
    with open(path, encoding="utf-8") as f:
        head = f.readline().rstrip("\n").split("|")
        return [dict(zip(head, line.rstrip("\n").split("|"), strict=True)) for line in f if line.strip()]


def split(text, sep):
    return [t.strip() for t in text.split(sep) if t.strip() and t.strip() != "-"]


def first_year(text):
    m = re.search(r"\b(1[4-9]\d\d|20\d\d)\b", text)
    return int(m.group(1)) if m else None


def rights(src, year, flags, evidence):
    """evidence: "named" when the online check found the character, "story" when it found only the story, else "none".

    The copyright class, notes, eligibility and whether a story may use the character now."""
    died = int(src["died"]) if src["died"] else None
    old = src["basis"] == "myth" or (died is not None and died < 1900) or not re.search(r"1[89]\d\d|20\d\d", year)
    first = first_year(year)
    us = old or (first is not None and first < 1931)
    india = old or (died is not None and died + 60 < YEAR)
    uk = old or (died is not None and died + 70 < YEAR)
    facts = f"First published or recorded: {year}." + (f" Author or collector died {died}." if died else " No single known author.")
    adapt = f" Avoid the look of modern adaptations ({flags['d']})." if "d" in flags else " Do not copy the look of any film, television or studio version."
    adapt += " Modern translations, retellings and illustrations have their own copyright: write new words and draw new pictures."
    where = f" India: {'free' if india else 'protected'}; UK: {'free' if uk else 'protected until the end of ' + str(died + 70) if died else 'free' if uk else 'not known'}; US: {'free' if us else 'protected or not known'}."
    if "own" in flags:
        return "Trademark or Design Risk", facts + where + f" {flags['own']}." + adapt, "No: needs legal advice first", False
    if evidence == "none" and (src["basis"] != "lit" or (india and uk and us)):
        return "Copyright Status Requires Verification", facts + " No page that confirms this character or its story has been found yet." + adapt, "Not yet: a source must be confirmed", False
    if src["basis"] in ("trad", "myth"):
        if "u" in flags:
            return "Copyright Status Requires Verification", facts + " The old source of this character is not confirmed." + adapt, "Not yet: the old source must be confirmed", False
        if src["year"].startswith("oral tradition") and evidence != "named":
            return "Copyright Status Requires Verification", facts + " Traditional character, but no dated source has been checked yet." + adapt, "Not yet: a source must be confirmed", False
        words = "" if (india and uk and us) or not died else f" The tale is traditional, but the collector's own wording may be protected ({where.strip()}) so never copy it."
        return "Traditional Folklore", facts + " A traditional character with no owner." + words + adapt, "Yes: with new words and new pictures", True
    if india and uk and us:
        return "Verified Public Domain", facts + where + adapt, "Yes: the original book's version only, with new words and new pictures", True
    return "Copyright Protected", facts + where + adapt, "No: still protected in at least one of India, the UK and the US", False


def evidence_of(check):
    return "none" if not check else "story" if check["result"].startswith(STORY_ONLY) else "named"


def write_report(out, counts, report):
    """REPORT.md: the final check of the whole library."""
    status = Counter(c["copyright_status"] for c in out)
    checked = Counter("character" if e == "named" else e for e in (c["_evidence"] for c in out))
    missing = [("Accessories", lambda c: not c["accessories"]), ("Abilities", lambda c: c["abilities"] == ["None recorded"]),
               ("Weaknesses", lambda c: c["weaknesses"] == ["None recorded"]), ("Other names", lambda c: not c["alternative_names"]),
               ("Known relationships", lambda c: not c["famous_relationships"]), ("Gender (not stated in the source)", lambda c: c["gender"] == GENDER["u"]),
               ("Age (not stated in the source)", lambda c: c["age_group"] == AGE["u"])]
    top = sorted((c for c in out if c["_pop"] == 5), key=lambda c: (-c["_languages"], c["character_id"]))[:100]
    lines = ["# Final check of the character library", "", "Written by `build.py`. Don't edit it by hand.", "",
             f"- **{len(out):,} different characters** in {(len(out) + 99) // 100} batches of 100 and {len(counts)} categories.",
             f"- **{len(report)} names shared by two characters.** Characters known by several names are one entry with other names.",
             f"- **{sum(c['ready_to_use'] for c in out):,} ready to use** in stories.",
             f"- Online check with Wikipedia: the character was found for {checked['character']:,}, only its story for {checked['story']:,}, and nothing for {checked['none']:,}.",
             f"- {sum(c['gentle_retelling'] for c in out)} need a gentle retelling, {sum(c['sacred_figure'] for c in out)} are gods or sacred figures, and {sum(c['real_person'] for c in out)} are based on real people of long ago.",
             "", "## Categories", "", "| Category | Target | Characters | Ready to use |", "| --- | --- | --- | --- |"]
    lines += [f"| {cat} | {t} | {counts[cat]} | {sum(c['ready_to_use'] for c in out if c['category'] == cat)} |" for cat, t in TARGETS.items()]
    lines += ["", "## Copyright positions", "", "| Position | Characters |", "| --- | --- |"] + [f"| {k} | {v:,} |" for k, v in status.most_common()]
    for name in ("Copyright Protected", "Trademark or Design Risk"):
        lines += ["", f"### {name}", "", ", ".join(c["character_name"] for c in out if c["copyright_status"] == name) + "."]
    lines += ["", "## Missing information", "", "Nothing was invented to fill a gap. These characters have no entry for:", "", "| Field | Characters |", "| --- | --- |"]
    lines += [f"| {name} | {sum(map(test, out)):,} |" for name, test in missing]
    lines += ["", "## The 100 best-known characters", "",
              "From the characters marked world famous, ordered by how many languages of Wikipedia have an article on the character or its story.", ""]
    lines += [f"{i}. {c['character_name']} ({c['original_story_title']})" for i, c in enumerate(top, 1)]
    (HERE / "REPORT.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


def main():
    final = "--final" in sys.argv
    sources = {r["key"]: r for r in rows(HERE / "sources.psv")}
    checked = {r["id"]: r for r in rows(HERE / "verified.psv")} if (HERE / "verified.psv").exists() else {}
    distinct = rows(HERE / "distinct.psv") if (HERE / "distinct.psv").exists() else []
    allowed = {frozenset((r["a"], r["b"])): r["reason"] for r in distinct}
    out, errors = [], []
    batches = sorted((HERE / "source").glob("part-*.psv"))
    for path in batches:
        head = {}
        for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            if not line.strip():
                continue
            if line.startswith("@"):
                head.update(x.strip().split("=", 1) for x in line[1:].split(";"))
                continue
            f = [x.strip() for x in line.split("|")]
            at = f"{path.name}:{n}"
            if len(f) != 17:
                errors.append(f"{at}: {len(f)} fields: {line[:60]}")
                continue
            name, alts, story, kind, ga, role, pop, traits, weak, look, wear, props, ability, links, summary, lesson, flag = f
            flags = {}
            for x in split(flag, ";"):
                k, _, v = x.partition("=")
                flags[k] = v or True
            code, _, species = kind.partition(":")
            src = sources.get(flags.get("src", head.get("src")))
            category = flags.get("cat", head.get("cat"))
            bad = [w for w, ok in (("source", src), ("category", category in TARGETS), ("kind", code in KIND), ("gender/age", ga[:1] in GENDER and ga[1:] in AGE),
                                   ("role", role in ROLE), ("popularity", pop in POP), ("story", len(story) > 2), ("traits", len(split(traits, ",")) >= 2),
                                   ("look", len(look) > 9), ("summary", len(summary) > 24), ("lesson", len(lesson) > 3)) if not ok]
            if not species and code not in SPECIES:
                bad.append("species")
            if bad:
                errors.append(f"{at}: {name}: bad {', '.join(bad)}")
                continue
            cid = f"CHAR-{len(out) + 1:04d}"
            year = flags.get("y", src["year"])
            check = checked.get(cid)
            if check and check["name"] != name:
                errors.append(f"{at}: verified.psv has {check['name']} for {cid}, not {name}")
            status, notes, eligible, ready = rights(src, year, flags, evidence_of(check))
            country = flags.get("c", head.get("country", src["country"]))
            culture = flags.get("cul", head.get("culture", src["culture"]))
            tr = split(traits, ",")
            scary, real, sacred = "s" in flags, "r" in flags, "g" in flags
            if real:
                notes += " Based on a real historical person known through folk tales: tell it as a folk tale, not as history."
            rel = [x.split("=", 1) for x in split(links, ";")]
            wears = wear not in ("", "-")
            prompt = (f"Full-body children's storybook illustration of {name}{'' if code in ('H', 'U') or not (species or SPECIES.get(code)) else ', ' + (species or SPECIES[code]).lower()}: {look}. "
                      + (f"Wearing {wear}. " if wears else "Wears no clothes. " if code == "A" else "")
                      + (f"With {props}. " if props not in ("", "-") else "")
                      + f"Clear, friendly expression that looks {tr[0]} and {tr[1]}. Standing in a natural pose, whole figure visible from head to feet, plain light background. "
                      + ("Drawn gently, with nothing frightening. " if scary or role == "A" else "")
                      + ("Shown with dignity and respect. " if sacred else "")
                      + "Warm, soft, painterly picture-book style with clean shapes and cheerful colours. Same face, colours and clothes in every picture. "
                      "Original design: do not imitate any film, television, game or studio version. No text or logos.")
            out.append({
                "character_id": cid, "character_name": name, "alternative_names": split(alts, ";"), "original_story_title": story,
                "original_author": flags.get("a", src["author"]), "publication_year": year, "country_of_origin": country, "cultural_origin": culture,
                "category": category, "subcategory": flags.get("sub", head.get("sub", "")), "character_type": KIND[code], "species": species.capitalize() if species else SPECIES[code],
                "gender": GENDER[ga[0]], "age_group": AGE[ga[1]], "personality": tr, "physical_appearance": look[0].upper() + look[1:],
                "clothing": wear if wears else "None", "accessories": split(props, ","), "abilities": split(ability, ",") or ["None recorded"],
                "strengths": tr[:2], "weaknesses": split(weak, ",") or ["None recorded"], "story_role": ROLE[role],
                "famous_relationships": [f"{a.strip()} ({b.strip()})" for a, b in (r if len(r) == 2 else (r[0], "same story") for r in rel)],
                "associated_characters": [r[0].strip() for r in rel], "famous_story_summary": summary, "educational_value": lesson,
                "suitable_age_range": flags.get("age", "7-12" if scary else "3-8"), "popularity_level": POP[pop],
                "source_reference": f"{src['title']}. {src['author']}. {src['year']}." + (f" Checked: {check['url']}" if check else ""),
                "copyright_status": status, "copyright_notes": notes, "commercial_usage_eligibility": eligible,
                "verification_status": check["result"] if check else "Looked up online, but no page was found: written from the researcher's knowledge of the source",
                "illustration_prompt": prompt,
                "ready_to_use": ready, "gentle_retelling": scary, "real_person": real, "sacred_figure": sacred, "_at": at, "_pop": int(pop),
                "_evidence": evidence_of(check), "_languages": int(check["languages"] or 0) if check else 0,
            })

    names = defaultdict(list)
    for i, c in enumerate(out):
        for label, kind in [(c["character_name"], "name")] + [(a, "other name") for a in c["alternative_names"]]:
            names[norm(label)].append((i, kind))
    report, seen = [], set()
    for key, hits in names.items():
        ids = sorted({i for i, _ in hits})
        for x in range(len(ids)):
            for y in range(x + 1, len(ids)):
                a, b = out[ids[x]], out[ids[y]]
                pair = (a["character_id"], b["character_id"])
                if pair in seen:
                    continue
                seen.add(pair)
                reason = allowed.get(frozenset((a["character_name"], b["character_name"])))
                if not reason or norm(a["character_name"]) == norm(b["character_name"]):
                    errors.append(f"possible duplicate on '{key}': {a['character_name']} ({a['_at']}) / {b['character_name']} ({b['_at']})")
                report.append([key, pair[0], a["character_name"], a["original_story_title"], pair[1], b["character_name"], b["original_story_title"],
                               "Separate characters" if reason else "UNRESOLVED", reason or ""])
    counts = Counter(c["category"] for c in out)
    if final:
        if len(out) < 2000:
            errors.append(f"only {len(out)} characters")
        errors += [f"{cat}: {counts[cat]} of {t}" for cat, t in TARGETS.items() if counts[cat] < t]
    print(f"{(len(out) + 99) // 100} batches, {len(out)} characters, {len(report)} name overlaps, {len(errors)} problems")
    for cat, t in TARGETS.items():
        print(f"  {cat}: {counts[cat]}/{t}")
    if errors:
        print("\n".join(errors[:60]))
        sys.exit(1)

    clean = [{k: c[k] for k in COLUMNS + EXTRA} for c in out]

    def table(name, header, lines):
        with open(HERE / name, "w", encoding="utf-8", newline="") as f:
            w = csv.writer(f, lineterminator="\n")
            w.writerow(header)
            w.writerows(lines)

    (HERE / "master_characters.json").write_text("[\n" + ",\n".join(json.dumps(c, ensure_ascii=False) for c in clean) + "\n]\n", encoding="utf-8")
    flat = lambda v: "; ".join(v) if isinstance(v, list) else ("Yes" if v else "No") if isinstance(v, bool) else v
    table("master_characters.csv", COLUMNS + EXTRA, [[flat(c[k]) for k in COLUMNS + EXTRA] for c in clean])
    table("copyright_verification.csv", ["character_id", "character_name", "original_story_title", "original_author", "publication_year", "copyright_status",
          "commercial_usage_eligibility", "verification_status", "source_reference", "copyright_notes"],
          [[c[k] for k in ("character_id", "character_name", "original_story_title", "original_author", "publication_year", "copyright_status",
            "commercial_usage_eligibility", "verification_status", "source_reference", "copyright_notes")] for c in clean])
    table("duplicate_report.csv", ["shared_name", "id_1", "name_1", "story_1", "id_2", "name_2", "story_2", "decision", "reason"], report)
    cats = [{"category": cat, "target": t, "count": counts[cat], "ready_to_use": sum(c["ready_to_use"] for c in out if c["category"] == cat),
             "subcategories": dict(Counter(c["subcategory"] for c in out if c["category"] == cat))} for cat, t in TARGETS.items()]
    (HERE / "character_categories.json").write_text(json.dumps(cats, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    write_report(out, counts, report)
    print(Counter(c["copyright_status"] for c in out), "ready:", sum(c["ready_to_use"] for c in out), "world famous:", sum(c["_pop"] == 5 for c in out))


if __name__ == "__main__":
    main()
