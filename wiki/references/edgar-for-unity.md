---
title: >-
  Edgar for Unity
category: references
tags: [reference, tech, generation]
aliases: [Edgar for Unity, Edgar]
summary: >-
  Готовый генератор уровней по графу комнат для Unity с примером под Dead Cells. Основа генерации биомов и ответ на главный риск объёма.
provenance:
  extracted: 1.0
  inferred: 0.0
  ambiguous: 0.0
base_confidence: 0.62
lifecycle: draft
tier: supporting
---

# Edgar for Unity

Генератор уровней для Unity, который строит уровень по графу комнат. У него есть пример под Dead Cells ([Edgar for Unity: пример под Dead Cells](https://ondrejnepozitek.github.io/Edgar-Unity/docs/examples/dead-cells/)).

## Как используем

- **Генерация биомов.** Генератор подставляет подходящие ручные комнаты под граф концепции биома: длина основного пути, число особых комнат, лабиринтность, расстояние от входа до выхода (см. [[design/level-generation|генерация уровней и маршруты]]).
- **Техническая связка.** Edgar плюс свои графы концепции биомов; комнаты — префабы на Tilemap с метаданными: биом, тип, выходы, точки появления, сложность (см. [[production/tech-decisions|технические решения]]).
- **Ответ на риск.** Объём уровней — главный риск проекта; готовый генератор Edgar — первая мера против него, вместе с 4 биомами к раннему доступу и комнатами по шаблонам (см. [[production/risks|риски]]).

## Связанные страницы

- [[design/level-generation|Генерация уровней и маршруты]]
- [[production/tech-decisions|Технические решения]]
- [[production/risks|Риски]]
- [[references/dead-cells|Dead Cells]]
