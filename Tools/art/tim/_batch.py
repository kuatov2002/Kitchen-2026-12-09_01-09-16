import sys, json
from concurrent.futures import ThreadPoolExecutor
import gen
jobs = json.load(open(sys.argv[1]))
def go(j):
    name, key, n, fix = j
    gen.make(name, gen.kid(name, key), n, fix or None)
with ThreadPoolExecutor(len(jobs)) as ex: list(ex.map(go, jobs))
