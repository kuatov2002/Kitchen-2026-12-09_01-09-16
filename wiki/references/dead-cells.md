---
title: >-
  Dead Cells
category: references
tags: [reference, game, generation]
aliases: [Dead Cells]
summary: >-
  Главный референс по устройству мира: уровни сбоку, генерация биомов из ручных комнат, развилки, а также правило управления «игрок не винит управление».
provenance:
  extracted: 0.95
  inferred: 0.05
  ambiguous: 0.0
base_confidence: 0.62
lifecycle: draft
tier: supporting
---

# Dead Cells

Экшен-рогалик с видом сбоку. В GDD это главный референс по уровням, генерации и развилкам, а также один из ориентиров по аудитории: игра адресована игрокам Hades, Dead Cells и Skul.

## Что берём

- **Формат.** 2D, вид сбоку, уровни как в Dead Cells: анимация в двух направлениях, наработки по сайд-скроллерам переиспользуются.
- **Гибридная генерация.** Порядок ярусов фиксирован, а каждый биом собирается заново из ручных комнат по «графу концепции» — это даёт и свежесть, и цельный левел-дизайн ([гибридный подход Dead Cells, deepnight](https://deepnight.net/tutorial/the-level-design-of-dead-cells-a-hybrid-approach/)). Подробно — [[design/level-generation|генерация уровней и маршруты]].
- **Генератор.** Комнаты подставляет [[references/edgar-for-unity|Edgar for Unity]], у которого есть пример под Dead Cells.
- **Развилки и тайные пути** между биомами.
- **Правило управления:** игрок никогда не должен винить управление (см. [[design/controls|управление и движение]]).

## Что берём не из Dead Cells

Обзор GDD делит референсы так: уровни — как в Dead Cells, хаб и сюжет через смерти — как в [[references/hades|Hades]], а бой построен на уклонении и открыт новичкам (перекат вместо парирования, телеграфы от 0,5 с).

## Риск масштаба

Уровни масштаба Dead Cells и шесть биомов — самая дорогая часть для соло-разработчика и главный риск проекта (см. [[production/risks|риски]]).

## Связанные страницы

- [[design/level-generation|Генерация уровней и маршруты]]
- [[design/controls|Управление и движение]]
- [[design/overview|Обзор игры и столпы дизайна]]
- [[references/edgar-for-unity|Edgar for Unity]]
- [[production/market-and-competitors|Рынок и конкуренты]]
