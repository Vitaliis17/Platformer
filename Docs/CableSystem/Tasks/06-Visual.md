# 06-Visual · Линия и индикаторы

Работать в D:/Unity-Projects/Platformer-Visual, ветка feature/cable-visual. Прочесть ../Workflow.md и ../Contracts.md. Проверить исходные файлы. Правила владения в ../FileOwnership.md.

**Свои файлы:** C/Rendering/RopeRenderer.cs, UI/Cable/CableIndicator.cs, Assets/Game/Prefabs/Cable/CableIndicator.prefab. Тесты — P/CableIndicatorTests. Сокращения путей определены в FileOwnership.md. Не редактировать соседние реализации.

RopeRenderer и CableIndicator реализуют ICableView на объекте Rope. Renderer управляет существующим LineRenderer, плоскостью PlaneZ, толщиной 2 × Radius, скруглёнными стыками, без сглаживания через стены, провисания и колебаний. Не перемещать CableEnd. Добавить отключаемую визуализацию контактов и радиуса в Gizmos. Обработать нулевой маршрут.

Для кольца использовать дочерний визуальный префаб с World Space Canvas и Image Radial360, который создаётся один раз. Выключить перехват ввода. Над End.Position показать долю RemainingLength / MaxLength, clamp и защита от нуля. Более 50% зелёный, (20%,50%] жёлтый, (0%,20%] оранжевый, ноль — видимый красный контур. В Blocked дополнительно пульсирующее кольцо у Tip радиусом ReconnectDistance. Ориентиры смещения 0.5 и частоты 2. Скрывать согласно 50. Использовать существующие визуальные материалы без правок. Не привязывать префаб к объектам сцены. Проверить два индикатора, отключение, отсутствие создания объектов при каждом Refresh.

## Передача

Проверки V06–10, G01, G07, B01–05 из ../AcceptanceCriteria.md. Покрыть свою часть, интеграционные проверки с отсутствующими зависимостями перечислить отдельно. Отчёт Reports/06-Visual.md и журнал Lessons/06-Visual.md относительно Docs/CableSystem. Зафиксировать локально только свои изменения.
