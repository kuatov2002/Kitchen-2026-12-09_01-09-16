# Treasure rooms of each biome's own shape (end of a branch): a climb to the chest, a gallery with portions on the way.
ROOMS = [
    dict(name='treasure_climb', type='Treasure', w=20, h=16, doors=[('L', 2)],
         plats=[(6, 12, 3, '-'), (10, 16, 5, '-'), (4, 10, 7, '-'), (9, 15, 9, '-'), (13, 18, 11, '-')],
         marks=[(16, 12, 'T'), (8, 8, 'p'), (12, 6, 'p'), (5, 2, 'j')]),
    dict(name='treasure_gallery', type='Treasure', w=30, h=10, doors=[('L', 2)],
         stone=[(10, 2, 13, 3), (20, 2, 22, 4)],
         plats=[(14, 19, 5, '-'), (23, 28, 5, '-')],
         marks=[(26, 6, 'T'), (6, 2, 'p'), (12, 4, 'p'), (17, 6, 'p'), (25, 2, 'j')]),
]
