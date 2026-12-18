"""Check rooms in a text file the way check.py checks a biome: python Tools/rooms/try.py <file>"""
import sys, os
sys.path.insert(0, os.path.dirname(__file__))
import check
txt = open(sys.argv[1], encoding='utf-8').read()
for block in txt.split('== ')[1:]:
    lines = [l for l in block.strip('\n').split('\n') if l]
    print(lines[0].split()[0], check.check(lines[0].split()[0], lines[1:]) or 'ok')
