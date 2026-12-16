# 03-Interaction · Ввод и инвентарь

Работать в D:/Unity-Projects/Platformer-Interaction, ветка feature/cable-interaction. Прочесть ../Workflow.md и ../Contracts.md. Проверить исходные файлы. Правила владения в ../FileOwnership.md.

**Свои файлы:** C/RopePickup.cs, Interacter/Raycaster/{RaycastPresenter,RaycasterInstaller}.cs, Interacter/Transferator/Transferator.cs, Installer/InteractableObjectsInstaller.cs. Тесты — P/CableInteractionTests, P/CableInventoryTests. Сокращения путей определены в FileOwnership.md. Не редактировать соседние реализации.

Оставить текущие R3 и Zenject. Реализовать получение в один жест через RopePickup и RaycastPresenter, исключить автоматический захват OnTriggerEnter. Учитывать PressChanged каждый Update и обновление Hold в FixedUpdate. Исключить двойное получение, повторный отзыв от удержания и пропуск отпускания при смене состояний. Применять ZoneChecker. Использовать отдельные маски/лучи для ICableSource и ICableSocket. Учитывать слои и возможность перекрытия цели переносимым предметом. Не менять глобальные слои. В отчёте дать настройку коллайдеров и масок.

Сохранить Container для рук и InventoryContainer для игрока. Извлечь кабель одним нажатием, при извлечении не вызывать Get дважды. Разрешить одну верёвку в инвентаре и вторую в руках. Поддержать отзыв Carried/Connected. Учитывать блокировку крепления. Для предметов с IMovementConstraint ограничивать цель перед MovePosition, для остальных прежнее поведение. Устранить зависимость от единственного CableEnd в установщике, сохранив IRigidbodyData для каждого предмета и запуск сцен без кабеля. Не полагаться на наличие активного CableEnd при старте.

Проверить обычные Box, Key, занятый слот и работу с тестовыми реализациями ICableSource, ICableSocket, ICableHandle.

## Передача

Проверки I01–12, B06–07, L08–10, V04 из ../AcceptanceCriteria.md. Покрыть свою часть, интеграционные проверки с отсутствующими зависимостями перечислить отдельно. Отчёт Reports/03-Interaction.md и журнал Lessons/03-Interaction.md относительно Docs/CableSystem. Зафиксировать локально только свои изменения.
