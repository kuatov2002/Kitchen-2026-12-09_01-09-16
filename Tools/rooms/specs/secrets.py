# Hidden rooms entered from the side (behind a cracked wall), not only the box under the floor. Mirrors give the other side.
ROOMS = [
    dict(name='secret_ledge', type='Secret', w=18, h=12, doors=[('L', 2)],
         plats=[(8, 14, 3, '-'), (11, 16, 5, '-')], marks=[(14, 6, 'T'), (5, 2, 'p'), (9, 4, 'p')]),
    dict(name='secret_hall', type='Secret', w=24, h=9, doors=[('L', 2)],
         stone=[(8, 6, 15, 7)], plats=[(16, 21, 3, '-')], marks=[(20, 2, 'T'), (6, 2, 'p'), (12, 2, 'p'), (18, 4, 'j')]),
]
