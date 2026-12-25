#!/usr/bin/env python3
"""Claw Command - regenerates Resources/Prototypes/_ClawCommand/Intimacy/genitals.yml (IntimacyGenitalPrototype) from
the genital marking prototypes. Run from the repository root after adding or changing genital markings:

    python Tools/generate_intimacy_genitals.py .

Sizes come from the marking sprites (the opaque pixels of the south frame): penis length 3/4/6/7/8 px, breasts by cup
letter A-F, balls by tier. New marking families need a line in the tables below; the script stops and lists any
marking it doesn't know.
"""
import re, sys, os
root = sys.argv[1]
src = os.path.join(root, 'Resources/Prototypes/_ClawCommand/Entities/Mobs/Customization/Markings/genitals.yml')
out = os.path.join(root, 'Resources/Prototypes/_ClawCommand/Intimacy/genitals.yml')
ids = re.findall(r"^  id: (\S+)", open(src, encoding='utf-8').read(), re.M)
groups = {}   # proto id -> dict(part, size, tags, markings, note)
def add(pid, part, size, tags, marking, note):
    g = groups.setdefault(pid, dict(part=part, size=size, tags=tags, markings=[], note=note))
    g['markings'].append(marking)
def size_tags(size, small, big, huge):
    t = []
    if size in small: t.append('small')
    if size in big: t.append('big')
    if size in huge: t.append('huge')
    return t
# Penis: length in sprite pixels per family and number (hard state; soft hangs the same length).
penis_len = {'Human': {1: 3, 2: 4, 3: 6}, 'Nondescript': {1: 6, 2: 7, 3: 8}, 'Knotted': {1: 6, 2: 7, 3: 8},
             'Barbknot': {1: 6, 2: 7, 3: 8}, 'Tipknotted': {1: 6, 2: 7, 3: 8}}
len_size = {3: 1, 4: 2, 6: 3, 7: 4, 8: 5}
family_tags = {'Human': [], 'Nondescript': [], 'Knotted': ['knot'], 'Barbknot': ['knot', 'barbs'], 'Tipknotted': ['knot']}
unhandled = []
for mid in ids:
    m = re.match(r"Genital-Penis-(\w+?)-(\d)(-S)?-(\d)$", mid)
    if m:
        fam, n, _, state = m.group(1), int(m.group(2)), m.group(3), m.group(4)
        length = penis_len[fam][n]
        size = len_size[length]
        hard = state == '1'
        tags = family_tags[fam] + size_tags(size, {1}, {3, 4}, {5}) + (['hard'] if hard else ['soft'])
        if fam == 'Tipknotted' and n == 1 and not hard:
            tags = [t for t in tags if t != 'soft'] + ['sheathed']   # 1 px: tucked away in its sheath
        add(f"Penis{fam}{n}{'Hard' if hard else 'Soft'}", 'Penis', size, tags, mid,
            f"{length} px long")
        continue
    m = re.match(r"GenitalBreasts(Round|Pair)([A-F])$", mid)
    if m:
        letter = m.group(2); size = 'ABCDEF'.index(letter) + 1
        # Breasts get words of their own, so lines mixing them with a penis (titfuck) stay unambiguous.
        btags = ['petite'] if size == 1 else ['full'] if size in (4, 5) else ['heavy'] if size == 6 else []
        add(f"Breasts{letter}", 'Breasts', size, btags, mid, f"cup {letter}")
        continue
    m = re.match(r"Genital-Balls-(Single|Small|Sheath)(\d)(Alt)?$", mid)
    if m:
        kind, n = m.group(1), int(m.group(2))
        size = n if not (kind == 'Small' and n == 3) else 2   # small-3 measures between single 2 and 3
        tags = (['sheath'] if kind == 'Sheath' else []) + size_tags(size, {1}, {3}, set())
        name = {'Single': 'Balls', 'Small': 'Balls', 'Sheath': 'BallsSheath'}[kind]
        add(f"{name}{size}", 'Balls', size, tags, mid, f"size {size}")
        continue
    m = re.match(r"GenitalVagina(\w+?)(Alt)?$", mid)
    if m:
        kind = m.group(1)
        spec = {'Human': (2, []), 'HumanSmall': (1, ['tight']), 'Dentata': (2, []), 'Hairy': (2, ['hairy']),
                'Furred': (2, ['furred']), 'Spade': (2, ['spade'])}[kind]
        add(f"Vagina{kind}", 'Vagina', spec[0], spec[1], mid, kind.lower())
        continue
    unhandled.append(mid)
if unhandled:
    sys.exit("unhandled markings: " + ", ".join(unhandled))
lines = ["# Claw Command - what each genital marking is, for the intimacy panel (IntimacyGenitalPrototype).",
         "# GENERATED from the marking prototypes in _ClawCommand/Entities/Mobs/Customization/Markings/genitals.yml;",
         "# sizes were measured on the marking sprites (the opaque pixels of the south frame): penis length 3/4/6/7/8 px,",
         "# breasts by cup letter A-F (20 to 54 px), balls by tier. Size words: small, big, huge (breasts: petite, full,\n# heavy). Features: knot, barbs,",
         "# sheath, sheathed, hard/soft (the -1/-0 markings stand up or hang down), tight, hairy, furred, spade.",
         ""]
order = {'Breasts': 0, 'Penis': 1, 'Balls': 2, 'Vagina': 3}
for pid, g in sorted(groups.items(), key=lambda kv: (order[kv[1]['part']], kv[1]['size'], kv[0])):
    lines += ["- type: intimacyGenital", f"  id: {pid}", f"  part: {g['part']}", f"  size: {g['size']} # {g['note']}"]
    if g['tags']:
        lines.append(f"  tags: [ {', '.join(g['tags'])} ]")
    lines.append("  markings:")
    lines += [f"  - {mk}" for mk in g['markings']]
    lines.append("")
open(out, 'w', encoding='utf-8', newline='\n').write("\n".join(lines))
print(f"{len(groups)} genital entries covering {sum(len(g['markings']) for g in groups.values())} of {len(ids)} markings")
