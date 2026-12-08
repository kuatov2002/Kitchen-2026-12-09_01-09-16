---
title: >-
  Game-ready анимации
category: art
tags: [art, animation]
aliases: [Game-ready, Готовые анимации, Спрайтшиты]
summary: >-
  Одобренные анимации, которые идут в игру: лист, JSON и GIF каждой. У Тима папка на каждое оружие. Готовы бег Тима, жаба, слизень, удар Краба и искры удара.
---
# Game-ready анимации

Здесь только одобренные анимации, которые идут в игру. Файлы лежат в `_attachments/game-ready/`, у каждой анимации три файла: лист кадров в одну строку (Unity: Grid by Cell Size), JSON с таймингом и точкой опоры и GIF-превью. Под каждое оружие у Тима своя локомоция, поэтому у Тима своя папка на каждое оружие: `tim/pan/`, `tim/cleaver/`, `tim/soda-siphon/`, `tim/pepper-shaker/`, `tim/rolling-pin/`, `tim/pizza-peel/`. У врагов папка на вид, у боссов — на босса, эффекты — в `vfx/`. Статус всех анимаций и что в них осталось вычистить — на странице [[art/animation|анимация]], концепт-референсы — в [[art/reference-gallery|галерее]].

## Тим

### Сковорода — `tim/pan/`

![[_attachments/game-ready/tim/pan/tim_run__approved.gif]]
*Бег: 8 кадров, 12 fps, луп, сковорода на плече. Сковорода на 5–14% меньше канона. → [[entities/tim|Тим]]*

## Враги

### Споровая жаба — `enemies/spore-toad/`

![[_attachments/game-ready/enemies/spore-toad/spore-toad_idle__approved.gif]]
*Стойка: 6 кадров, 8 fps, луп. Вычистить «дрожалки» у грибов в 3-м кадре. → [[entities/spore-toad|Споровая жаба]]*

![[_attachments/game-ready/enemies/spore-toad/spore-toad_inflate__approved.gif]]
*Раздувание — телеграф атаки: 6 кадров, 10 fps. В кадрах 5–6 лапы ниже базы на 19 px — поправить.*

![[_attachments/game-ready/enemies/spore-toad/spore-toad_release__approved.gif]]
*Выброс спор: 4 кадра, 12 fps.*

### Трюфельный слизень — `enemies/truffle-slime/`

![[_attachments/game-ready/enemies/truffle-slime/truffle-slime_hop__approved.gif]]
*Прыжок: 6 кадров, 10 fps, луп. → [[entities/truffle-slime|Трюфельный слизень]]*

![[_attachments/game-ready/enemies/truffle-slime/truffle-slime_death__approved.gif]]
*Смерть — «поп» в облачко: 6 кадров, 12 fps. Вычистить штрихи-акценты в облаке.*

## Боссы

### Краб-Бригадир — `bosses/crab-foreman/`

![[_attachments/game-ready/bosses/crab-foreman/crab-foreman_claw-slam__approved.gif]]
*Удар клешнёй: 10 кадров, 12 fps, кадр удара — 5-й (`hit_frame` 4), world_scale 2.0, упрощённый дизайн. Чистка около 30 мин. → [[entities/crab-foreman|Краб-Бригадир]]*

## Эффекты — `vfx/`

![[_attachments/game-ready/vfx/vfx_impact__approved.gif]]
*Искры удара: 5 кадров, 15 fps.*

## Связанные страницы

- [[art/animation|Анимация]]
- [[production/art-generation-pipeline|Пайплайн генерации арта]]
- [[art/reference-gallery|Галерея одобренных референсов]]
