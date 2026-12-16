# Границы изменений

Пути C# от Assets/Game/Scripts/GameLogic. C = Interacter/Cable. Тесты с расширением .cs в E = Assets/Game/Tests/EditMode/Cable, P = Assets/Game/Tests/PlayMode/Scripts/Cable. Фигурные скобки перечисляют имена файлов. Для новых ресурсов добавить парные .meta и .meta созданных папок, GUID старых не менять.

## 01 · Геометрия

- Реализация — C/Geometry/ (RopePathSolver, RopeCollisionDetector, RopePathFactory, внутренний RopeContact и математика).
- Тесты — E/RopePathSolverTests, E/RopeLengthTests, P/RopeCollisionTests.
- Отчёт и журнал — Reports/01-Geometry.md и Lessons/01-Geometry.md.

## 02 · Состояния и возврат

- Реализация — C/Rope.cs, Interacter/Items/CableEnd.cs, при необходимости C/CableLifecycle.cs.
- Тесты — E/CableLifecycleTests.
- Отчёт и журнал — Reports/02-Lifecycle.md и Lessons/02-Lifecycle.md.

## 03 · Ввод и инвентарь

- Реализация — C/RopePickup.cs, Interacter/Raycaster/{RaycastPresenter,RaycasterInstaller}.cs, Interacter/Transferator/Transferator.cs, Installer/InteractableObjectsInstaller.cs.
- Тесты — P/CableInteractionTests, P/CableInventoryTests.
- Отчёт и журнал — Reports/03-Interaction.md и Lessons/03-Interaction.md.

## 04 · Движение и раскачивание

- Реализация — Entities/Player/{Player,PlayerMovementController}.cs, Installer/PlayerInstaller.cs, Entities/Player/Cable/ (CableMovementController, CableMovementData).
- Тесты — E/CableMovementTests, P/CableSwingTests.
- Отчёт и журнал — Reports/04-PlayerPhysics.md и Lessons/04-PlayerPhysics.md.

## 05 · Кнопки и лазеры

- Реализация — Builders/InteractiveButton/InteractiveButton.cs, Builders/LaserMacnine/{LaserMachine,InverseLaserMachine}.cs, C/CableSocket.cs.
- Тесты — P/CableLaserTests.
- Отчёт и журнал — Reports/05-Laser.md и Lessons/05-Laser.md.

## 06 · Линия и индикаторы

- Реализация — C/Rendering/RopeRenderer.cs, UI/Cable/CableIndicator.cs, Assets/Game/Prefabs/Cable/CableIndicator.prefab.
- Тесты — P/CableIndicatorTests.
- Отчёт и журнал — Reports/06-Visual.md и Lessons/06-Visual.md.

## Только интегратор
- Контракты C/Contracts, общие документы, ADR, итоговые интеграционные тесты, Scenes/FourthLevel.unity, новые CableEnd.prefab и CableMovementData.asset. Общую папку Prefabs/Cable и её .meta создаёт 06, интегратор использует уже созданную после слияния.
- При интеграции связать фабрику пути, представления, источники, кнопки, якоря и сокеты. Перепроверить ссылки после перемещения скриптов. Удалить только временные адаптеры совместимости после замены их вызовов.
- Для 07 разрешены QA/Results.md, QA/Issues.md, Lessons/07-QA.md, Reports/07-QA.md и новые тесты в E/Independent и P/Independent.

## Общие ограничения
Не менять чужой код, существующие префабы, другие сцены, RopeNode, Item, Box, Key, Container, InventoryContainer, Mover, Jumper, ZoneChecker, GameplayAction, Raycaster, ButtonActivitySwitcher, LaserInstaller, ActivatedLaserMachine, ScaleSwitcher, Input System, asmdef, Packages, ProjectSettings, сторонние ресурсы, .vscode. Не реорганизовывать общие системы. Необходимый выход за границу сначала объяснить владельцу в отчёте. Не исправлять посторонние ошибки.
