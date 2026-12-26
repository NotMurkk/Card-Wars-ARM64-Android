from pathlib import Path
import json, sys, csv, xml.etree.ElementTree as ET
from collections import Counter
root = Path(__file__).resolve().parents[2]
dest = Path(sys.argv[1])
names = {}
for lang in ['Names', 'Descriptions']:
    entries = ET.parse(root / f'Assets/Resources/languages/EN_{lang}.bytes').getroot()
    names.update({t.get('name'):t.text for t in entries})
rows = []
for kind in ['Creature','Spell','Building','Leader']:
    cards = json.loads((root/f'Assets/StreamingAssets/Blueprints/db_{kind}s.json').read_text(encoding='utf-8-sig'))
    for card in cards:
        script = card['ScriptName']
        assert (root/f'Assets/Scripts/Assembly-CSharp/{script}.cs').exists(), script
        rows.append([names.get(card['Name']) or card['Name'],kind,card.get('Quality',''),card.get('Faction',''),
          card.get('Cost',''),card.get('ATK',''),card.get('DEF',''),card.get('FloopCost',''),card.get('BaseHP',''),
          card.get('Cooldown',''),script,card.get('val1',card.get('Val1','')),card.get('val2',card.get('Val2','')),card['ID']])
print('Total',len(rows),'Unlocalized',sum(r[0].startswith('!!') for r in rows),Counter(r[1] for r in rows))
print('Distinct',len(set(r[10] for r in rows if r[1]!='Leader')),len(set(r[10] for r in rows if r[1]=='Leader')))
# Enumerate every integer in the default normal chest's cumulative distribution.
from bisect import bisect_left
from itertools import accumulate
weights = json.loads((root/'Assets/StreamingAssets/Blueprints/db_GachaWeights.json').read_text(encoding='utf-8-sig'))
original = {r['CardID']:int(r['NormalChestWeight'] or 0) for r in weights}
ids = [r[-1] for r in rows if r[1]!='Leader']
pool = {k:v for k,v in original.items() if v>0}
assert not set(pool)-set(ids), 'Review new non-card rewards in the coin chest'
for k in ids:
    pool.setdefault(k,1)
bounds = list(accumulate(pool.values()))
keys = list(pool)
rolls = Counter(keys[bisect_left(bounds,r)] for r in range(1,bounds[-1]+1))
assert rolls==pool and set(rolls)==set(ids)
print('Coin chest:',len(rolls),'cards over',bounds[-1],'rolls;',sum(not original.get(k) for k in ids),'newly obtainable')
for row in rows:
    key=row[-1]
    row.extend([original.get(key,0),rolls[key],round(100*rolls[key]/bounds[-1],6)] if key in pool else ['','',''])
with dest.open('w',encoding='utf-8-sig',newline='') as out:
    writer=csv.writer(out)
    writer.writerow(['Name','Type','Quality','Faction','Cost','Attack','Defense','Floop cost','Leader HP','Cooldown','C# script','Value 1','Value 2','Record ID','Old coin weight','Thor coin weight','Thor coin chance (%)'])
    writer.writerows(sorted(rows,key=lambda r:(r[1],r[2],r[0])))
