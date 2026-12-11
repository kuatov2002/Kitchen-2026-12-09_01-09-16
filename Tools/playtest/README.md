# Плейтест боя агентами — как сыграть раунд

Устройство стенда — вики, `production/tech-decisions` → «Плейтест агентами: стенд».

Раунд играет сессия Claude Code, открытая в этом проекте **после** появления `.mcp.json` и `.claude/agents/playtest-*.md`:
только при старте сессия подхватывает сервер `playtest` и субагентов. Если Claude Code спросит разрешение на
проектный MCP-сервер `playtest`, его нужно одобрить.

1. Билд: `Builds/Playtest/KitchenCombat.exe` (собирает `AgentScripts/BuildPlaytest.cs`: `unity command script run --file AgentScripts/BuildPlaytest.cs --entry BuildPlaytest.Run`).
2. Копии и сессии: `python Tools/playtest/launch.py start --round round-N --seed <сид>` — возвращается сразу, копии живут отдельно.
3. Субагенты параллельно, одним сообщением: `playtest-novice`, `playtest-master`, `playtest-cautious`,
   `playtest-masher`, `playtest-breaker`, `playtest-career`, `playtest-explorer`, `playtest-host`, `playtest-theorist`; каждому только промпт `Твоя игровая сессия: round-N-<персона>. Начинай.`
4. Когда все закончат: `python Tools/playtest/launch.py close --round round-N` (закрывает недоигранное, сводит `session.mp4`).
   Токены и длительность каждого игрока из результата субагента — в `Recordings/playtest/round-N/usage.json`.
5. Разбор: `python Tools/playtest/analyze.py --round round-N` (дайджест по журналам), `python Tools/playtest/review.py --round round-N`
   (видео-ревью Gemini 4 Carbon через LiteLLM; нужны `LITELLM_BASE_URL` и `LITELLM_API_KEY`),
   `python Tools/playtest/replay.py Recordings/playtest/round-N/<персона>` (переигровка сессии по журналу ввода с позициями).

Claude Code показывает субагентам темы последних пяти коммитов. Перед раундом темы должны быть нейтральными
(«Playtest round N fixes»), подробности — в теле коммита: иначе игроки узнают о механиках не из игры.

Если игрок не делает ходов больше 5–6 минут, он завис на стороне Claude Code: останови субагента и попроси его продолжить
ту же сессию. Игра всё это время стоит, ничего не теряется.

Тесты стенда: `python Tools/playtest/test_stand.py`.
