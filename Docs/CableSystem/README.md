# Кабель в Platformer · запуск работ

Откройте отдельный чат в каждой папке и отправьте ему соответствующий текст из [Prompts](Prompts). Каждый чат работает в своём Git Worktree. Все пути внутри документов относительны к Docs/CableSystem, кроме явно указанных путей репозитория.

| Чат | Папка в D:/Unity-Projects | Ветка | Задание и промт |
|---|---|---|---|
| 01 | Platformer-Geometry | feature/cable-geometry | [Геометрия](Tasks/01-Geometry.md) · [Промт](Prompts/01-Geometry.md) |
| 02 | Platformer-Lifecycle | feature/cable-lifecycle | [Состояния и возврат](Tasks/02-Lifecycle.md) · [Промт](Prompts/02-Lifecycle.md) |
| 03 | Platformer-Interaction | feature/cable-interaction | [Ввод и инвентарь](Tasks/03-Interaction.md) · [Промт](Prompts/03-Interaction.md) |
| 04 | Platformer-PlayerPhysics | feature/cable-player | [Движение и раскачивание](Tasks/04-PlayerPhysics.md) · [Промт](Prompts/04-PlayerPhysics.md) |
| 05 | Platformer-Laser | feature/cable-laser | [Кнопки и лазеры](Tasks/05-Laser.md) · [Промт](Prompts/05-Laser.md) |
| 06 | Platformer-Visual | feature/cable-visual | [Линия и индикаторы](Tasks/06-Visual.md) · [Промт](Prompts/06-Visual.md) |

**Старт:** [Порядок работы](Workflow.md) → [Границы файлов](FileOwnership.md) → [Требования](Requirements.md) → [Архитектура](Architecture.md) → [Контракты](Contracts.md) → [Проверки](AcceptanceCriteria.md).
[Решения ADR](Decisions) · [Опыт для скиллов](Lessons/SkillCandidates.md) · [Отчёты](Reports) · [Независимая проверка после интеграции](Tasks/07-QA.md).

Основной каталог Platformer остаётся на feature/cable-system. База — локальный second 34bdab6, перенос и контракты 8009fd5, Pipeline b9c5291. Два отличающихся коммита из origin/second на момент подготовки не включены. Никаких pull, push или замены истории в рабочих ветках. Сцену FourthLevel подключает основной чат после слияния. Прототип на общей базе ещё не реализует целевые контракты.
