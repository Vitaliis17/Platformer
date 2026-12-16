# Архитектура и точки интеграции

Unity 6000.2.15f1, Physics2D, Zenject, R3, DOTween. Rope, RopeNode и RopePickup перенесены с GUID в GameLogic. Ветка сборки содержит старую логику как отправную точку. Файл InteractiveButton совпадает с именем класса. Существующие EditMode и PlayMode ссылаются на GameLogic.

| Поток | Владелец и данные |
|---|---|
| Ручное управление | 03. GameplayAction → RaycastPresenter → ZoneChecker → Transferator → ICableHandle.GetAllowedPosition → один MovePosition |
| Маршрут | 01. Один экземпляр ICablePath на Rope. Сохраняет контакты и вычисляет безопасный конец |
| Состояния | 02. Rope реализует ICable. CableEnd остаётся Item и реализует ICableHandle. Хранит ссылку на свой Rope |
| Переноска | 04. Player и CableMovementController ограничивают Rigidbody2D игрока по точке инвентаря. 02 фиксирует маршрут по фактическому положению |
| Подключение | 05. InteractiveButton → ICableButton → CableSocket → LaserMachine или InverseLaserMachine. 03 обрабатывает указатель |
| Отображение | 06. RopeRenderer и CableIndicator реализуют ICableView, читают маршрут. 02 вызывает Refresh или Hide после обновления позиций |

Неподвижное основание с отдельным StartAnchor, по умолчанию transform. Дочерняя анимируемая деталь кнопки не служит якорем. Один неактивный CableEnd на источник. На лазере отдельная ConnectionPoint. В FourthLevel проверить оба InverseLaserInteraction и прототип CableSocket, не путать его старое имя с ролью нового разъёма. Сохранить существующие элементы уровня, проверить независимые пары и обычный лазер. ThirdLevel служит регрессией.

Начальные параметры — MaxLength 30, Radius 0.05, SurfaceOffset 0.01, ReelSpeed 16, ReconnectDistance 0.3, Ground (маска 512). У текущего CableEnd радиус 0.37. Не подменять радиус линии радиусом предмета. Для теста движения — 12, 18, 8 для MaxSwingSpeed, SwingAcceleration, AirControlAcceleration. Подобрать после проверки масштаба. Значения настраиваемые.

Главные риски — подмена состояния при preview, потеря витков, две записи скорости за шаг, забытые подписки и конфликт со старой проводной связью. Не сканировать всю сцену каждый кадр. Профилировать в покое, при нескольких витках, резком вводе и повторных подключениях. Кешировать статические контуры и буферы, не создавать GameObject на контакт.
