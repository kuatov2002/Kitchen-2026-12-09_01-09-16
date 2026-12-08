---
title: >-
  Стиль-библия
category: art
tags: [art, reference]
aliases: [Стиль-библия, Style bible, Арт-дирекшн]
summary: >-
  Арт-дирекшн игры: текст стиль-библии для промптов (под покадровую анимацию) и правила — контур, разрешение, язык форм, еда, VFX, чего избегаем, капсула Steam.
provenance:
  extracted: 0.97
  inferred: 0.03
  ambiguous: 0.0
base_confidence: 0.95
lifecycle: draft
tier: core
---

# Стиль-библия

Стиль игры — рисованный: толстый тёмный контур, плоская заливка с 1–2 тонами тени, покадровая анимация с нарисованными смазами и сквош-стретчем. Почти все тематические конкуренты ([[references/pizza-tower|Pizza Tower]], [[references/dungeon-munchies|Dungeon Munchies 1–2]], [[references/monster-cuisine|Monster Cuisine]]) пиксельные, поэтому стиль отделяет игру с первого кадра. Исключение — рисованный [[references/monster-chef|Monster Chef]]: отличия от него сверяем по демо (задача до прототипа боя). Эта страница — хаб арт-дирекшна: текст стиль-библии для генерации и правила из GDD.

## Текст стиль-библии

Префикс каждого промпта генерации (см. [[production/art-generation-pipeline|пайплайн генерации арта]]).

```
2D hand-drawn cartoon game art for frame-by-frame animation. Bold, slightly uneven ink outlines drawn in a dark shade of each object's own color, never pure black. Inner lines are about half as thick as the outline. Flat color fills with one or two cel-shadow tones. No gradients except soft glows, no texture noise, no airbrushed or painterly gloss. Characters are brighter and more saturated than backgrounds. Backgrounds are flatter and darker, with no outlines or only thin colored ones. Silhouettes must read at thumbnail size. Poses are exaggerated and expressive with strong anticipation, and the comedy comes from poses and reactions. VFX are flat, outlined cartoon shapes: puff clouds, stars, grease droplets, with minimal particles. Food looks appetizing: warm saturated colors, glossy highlights, rising steam, jiggly soft shapes. Avoid long flowing cloth and tangled details. NOT pixel art, NOT 3D render, NOT anime, NOT photorealistic. No text, letters, numbers, watermarks, logos or real-world brands.
```

## Контур и разрешение

- Внешний контур толстый, тёмный оттенок цвета объекта, а не чёрный; внутренние линии вдвое тоньше. Линия живая и неровная.
- Фоны без контура или с тонким цветным контуром: персонажи отделены от фона самой техникой.
- Отрисовка под 1920×1080, исходники в двойном размере для 4K. Контур не тоньше 4–5 px при 1080p, чтобы на Steam Deck оставалось не меньше 3 px.

## Язык форм

- **Тим** ([[entities/tim|Тим]]): вытянутый вертикальный силуэт — противоположность круглому паникующему Пеппино. Никаких белого колпака, усов и «итальянщины». Оружие меняет силуэт целиком и узнаётся по тени. В игре — около 3,7 головы, лицо без щетины, сковорода 30% роста (лист-фиксация).
- **Враги** ([[entities/enemies|дичь]]): круглые мягкие формы = съедобно; острое — только в атакующих частях; крупные глаза, утрированные реакции.
- **Боссы** ([[entities/bosses|боссы]]): гипербола одной идеи; силуэт читается целиком на экране Steam Deck.
- **Гости** ([[entities/guests|гости таверны]]): самые выразительные лица в игре и бюст-портреты для диалогов. Гость одет и ходит прямо; у дичи нет одежды и инструментов.

## Цвет

Фоны темнее и менее насыщенные, чем персонажи; персонаж всегда светлее среднего тона фона. Один цвет опасности — маджента. Подробно — [[art/palette|палитра и правило мадженты]].

## VFX

Плоские, с контуром, мультяшные: облачка, звёздочки, капли жира, минимум частиц. Эффекты игрока прозрачнее и короче эффектов врагов; полноэкранных вспышек в бою нет.

## Еда должна выглядеть вкусно

- Тёплые насыщенные цвета, сильные блики, анимированный пар.
- Мягкая физика: желе дрожит, сыр тянется; мелкие несовершенства — крошки, капли масла.
- Еда крупнее и детальнее, чем требует масштаб, всегда на контрастном фоне.
- Провизия выпадает аккуратными порциями — свёрток, банка, корзинка; деликатесы узнаются по дичи (трюфель, икра). В готовом блюде — только аппетит. См. [[design/cuisines|кухни и блюда]], [[design/provisions|провизия]].

## Чего избегаем

- Белого колпака, усов и паники — это Пеппино.
- Некро-гротеска и мутаций тела — это Dungeon Munchies.
- Реалистичной аниме-еды и анатомических схем монстров — это [[references/delicious-in-dungeon|«Подземелье вкусностей»]].
- Дрейфа дизайна между анимациями: сковорода, пропорции и детали обязаны совпадать с листом-фиксацией Тима.
- «Ожившей еды» среди дичи: враги — звери и растения, а не тыквы и перцы с лапками.
- Текстовых шуток как основного юмора.

## Капсула Steam

Тим в центре в момент замаха сковородой, лицо невозмутимое. Из кадра вылетает ошарашенная споровая жаба и на лету лопается облачком, из которого появляется дымящееся блюдо; на заднем плане в тени — гости таверны. Тёплый пар и золото на тёмно-фиолетовом фоне погреба, логотип читается при ширине 231 px. Ближайший одобренный образ — ключевой арт в [[art/reference-gallery|галерее референсов]].

## Связанные страницы

- [[art/palette|Палитра и правило мадженты]]
- [[art/game-frame-and-camera|Игровой кадр и камера]]
- [[art/animation|Анимация]]
- [[art/hud|HUD]]
- [[art/reference-gallery|Галерея одобренных референсов]]
- [[production/art-generation-pipeline|Пайплайн генерации арта]]
- [[design/overview|Обзор игры и столпы дизайна]]
