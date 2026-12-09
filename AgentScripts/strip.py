import sys, os
sys.path.insert(0, 'Tools/combat-review')
import review
clip, t, out = sys.argv[1], float(sys.argv[2]), sys.argv[3]
offs = [int(x) for x in sys.argv[4].split(',')] if len(sys.argv) > 4 else list(range(-3, 9))
print(review.strip(clip, t, 'contact', out, offs))
