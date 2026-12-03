# Спринт геймплея и окружения — 3 декабря 2026

Прямое поручение владельца: геймплей, финал, катсцены и физические арены F2–F4, окружение, таблички, UI/локализация, руки/FOV и производительность. Модели персонажей и каноничное главное меню не менять. Общая готовность игры НЕ достигнута.

## Свежие проверки этого спринта

- F4 finale из подлинного pre-verdict checkpoint: Play Mode, обычные InputSystem взаимодействия; один E у выхода, физический проход, Victory, меню, Continue снова Victory. `20261203_203230`: CAMPAIGN_FINAL_REACHED; все четыре finale flags true, root просмотрел final-victory/final-continue-victory/door-open. Это targeted Editor маршрут, не новое полное прохождение и не standalone. Editor nativeExit0, prefs/saves exact restore.
- F1 viewmodel: живые кадры shotgun FOV60/95, overlay74 в обоих; препятствие0.38м даёт weight0.745 и отвод. Root просмотрел три кадра. Это presentation fixtures; модели рук не редактировались. Все оружия/стены/standalone ещё не приняты.
- F1 aggregate458lights/103shadow включает99 baked Area, поэтому НЕ означает103 realtime shadow. Source scene:3realtimeSpot+1mixedDirectional. Никаких дополнительных отключений света пока не сделано. Свежий Player.log/нагрузка ещё нужны.
- F3 baseline-f3-02: fresh PlayMode кадры; разные screens, keyboards/mice есть. Root подтвердил тёмное плоское пространство и пересечение верха лифта потолком. Первый baselineprobe имел устаревший LightType.Area и не прошёл; исправленныйprobe используетRectangle. Оба Editor вышли0сexactrestore.
- Settings старые NaN/Infinity/sensitivity исправления присутствуют; current ZH static533keys/0missing, обе копии одинаковые. Это не fresh native restart/glyph acceptance.

## Установлено и проверено отдельно

- Victory rank установлен: постоянные totals, без сбрасываемого seated count. Живой load подлинного завершённого save: RU/EN/ZH в 1080p/720p, шесть кадров просмотрены, ранг B/79 совпадает после загрузки. Receipt: Work/sprint_gameplay_20261203/victory_rank_visual.json. Это не новый полный проход и не standalone.
- FloorArrivalNarrative установлен в успешный переход лифта; живой переход после правки ещё не проверен.
- Арены/интро: исходники и сцены F2/F3/F4 сохранены, native collision + save/reload PASS. F3 повторно проверен из установленной сцены с fresh кадрами; F4 installed-проверка выполняется. Полные заработанные бои и standalone остаются отдельными проверками.
- F4 cassette walls установлены: reimport/reopen, 60 instances, transforms/colliders сохранены; root просмотрел entry/polygraph/archive. Единственный изменённый model-файл — f4_wall.glb, персонажи не изменены. Весь этаж пока не принят.
- EnvironmentReviewValidator установлен: signs-f2-01, шесть живых positive/negative проверок креплений PASS; кадры title/retro_sign просмотрены. NativeExit0, prefs/saves exact restore. Это точечная проверка, не закрытие всех 11 табличек.

## В работе

- F3 spatial depth v3 установлен: f3-depth-installed-01, Save/unload/import/reopen exact; root просмотрел installed trading/title, nativeExit0/exactrestore. Потолочный конус больше не светит вверх. F4 spatial depth и zoning v3 установлены и проверены scoped кадрами (см. дополнение ниже). Первая F4 preview остановлена guard: runtime static batching изменяет индексирование submesh. Геометрия diffuser проверена в исходном GLB; исправляется чтение source mesh. Следующая проверка — Edit preview перед Play с discard/reopen, без сохранения сцены.
- Установлены 14 переводных PNG и три правила WorldSignLocalizer; переключения прошли live-проверку материалов RU→ZH→EN→RU на четырёх этажах. Растровые надписи внутри моделей проверяются отдельно от JSON: отсутствие missing JSON keys не доказывает перевод встроенных картинок.
- Свежие Windows QA/release, полная кампания и лог Player ещё не выполнены.

## Приёмка

После последней правки свежие кадры через view_image. Затем новая Windows сборка, логи0runtimeerrors/0shadowatlaswarnings и полная кампания. Не считать callbacks прямым nativeOSinput; прежний foreground тест отложен владельцем. Не выдавать staged или Editor результат за установленный EXE. Только developmentpush, никаких релизов.

## Дополнение живой приёмки 22:07

- F3 механизм люка: arena-f3-mechanisms-01 PASS в Play Mode, root просмотрел выход из шахты. Створки сначала опускаются, затем уходят в карманы. Проверены блокировка арен, пауза, skip и восстановление управления; это fixture, не пройденный бой.
- F3 арена сохранена и повторно открыта: arena-f3-saved-01 PASS_SAVED_RELOADED, native geometry clear, сериализованные ссылки/материалы/позы совпали. Scene SHA256 c7fb5df7e3922680fc428e75c66c75d37f6f2fff2482670062d10bd99e23bc06. Оба Editor nativeExit0, exact prefs/saves restore.
- F2 механизм: arena-f2-mechanisms-01 checks PASS, закрытый технический объём и возвращение крышки подтверждены. Кадр выхода босса перекрыт рамой двери в тестовом положении камеры; этот кадр НЕ принят, готовится дополнительная проверка.
- F4 spatial depth и zoning v3 установлены: f4-zoning-installed-01 PASS save/reload; root просмотрел polygraph и КПП со стороны оператора. Панели 2.2/2.3м с физическими рамами, клавиатура/мышь/телефон на столе. Scene SHA256 a13d1acce66d8a1ab5bb2a30e2f053bd28ba53af68dad0bbdf16dcec32fc3796 до установки арены. NativeExit0/exactrestore.
- WorldSignLocalizer: исправлена ранняя инициализация существующего Instance. Свежие locale-f2-02/f3-01/f4-01/f1-01 PASS языковых переключений и привязок материалов, root просмотрел кадры; это не подтверждает перевод всех встроенных растров. Найдены ещё русские F1 poster/whiteboard/stickynotes на ZH, дорабатываются отдельно. Источники четырнадцати уже установленных PNG перенесены в Development/ArtSources/WorldRasterLocalization20261203 с проверкой байтов.

## Дополнение 22:30

- F2 повторный fixture arena-f2-mechanisms-02 содержит frame-fenced внутренние кадры: open/emergence root просмотрел, неба за люком нет, спуск босса виден. Предыдущий наружный кадр был ошибкой timing тестовой съёмки, продуктовый ракурс не исправляли под тест.
- F2 scene save/reload PASS, SHA599c48abd275f63456e13227eac9f02082c5661d1bba22627ec3c9af1c2618a1. F4 scene save/reload PASS, SHA7e559f9f197516bcb262d22cabde3cb3817efbb62dc81edbe7df2ae239206636. F4 frame-fenced intro/recovery просмотрены. Все bounded Editor вышли0, точное восстановление пользовательских настроек/сохранений.
- F3 installed-mode arena-f3-installed-01 PASS без transient rebuild; root просмотрел выход из шахты и возврат управления. Это по-прежнему fixture prerequisites/defeat, не полная кампания.
- F1 poster/whiteboard/stickynotes: шесть переводных PNG и portable sources установлены. locale-f1-print-01 PASS12240bindings, 17materials, root EN/ZH northgate pixels просмотрены. Stair arrow missing exact key → исправлен одной записью; signs-f1-zh-final-01 actual plate+RU/EN/ZH PASS, root ZH closeup просмотрен.
- F1 wing signs установлены, save/unload/import/reopen exact. Четыре физических лица, восемь скрытых опор,36line-of-sight samples,1255 исходных colliders сохранены. Root/worker просмотрели все четыре лица в wing-signs-installed-01; западный tech gate просмотрен в signs-f1-zh-final-01.
- F1 сервер: свежие фронтальный и профильный кадры показывают настоящий корпус LCD с ушами крепления и винтами; плоский quad заменён ещё ранее, текущие pixels подтверждают installed geometry.
- F3 все три valve labels и F4 polygraph header/supply stands проверены крупными кадрами. Archive sign не виден: пластина погружена в CAD стену, targeted исправление в работе. Не считать все11 автоматически закрытыми.
- Сводка11 последних bounded Editor с native exit/restore: Work/sprint_gameplay_20261203/live_sessions_2222.json. Ни один результат не выдан за standalone или новый полный проход.

## Пауза по прямой команде владельца, 3 декабря 2026

Работа остановлена. Последний owned Editor PID196028 завершился nativeExitCode0; настройки и сохранения восстановлены точно. Новых Unity/Player/build jobs не запускать без новой команды владельца. Состояние цели paused; спринт НЕ завершён.

Последние установленные результаты:
- archive-installed-01: сохранение/повторное открытие и свежий кадр root PASS. Табличка целиком перед самым выступающим стыком кассеты,4 физических дистанционных опоры. Архивная правка завершена; старые archive-preview-01/02 не являются приёмкой.
- locale-lift-f1-01:19материалов,12264map/bindingchecks RU→ZH→EN→RU PASS. Root просмотрел ZH marquee и EN dial из реальной сцены. Переведены только текстовые области существующего дизайна; исходные номера/подсветка сохранены. После последнего изменения matcher проверка исключения F2–F4 вживую ещё НЕ выполнена.
- Все11 исходных групп табличек и отдельно корпус NOC имеют scoped Editor visual evidence. Portable ledger: ENV01_EDITOR_ACCEPTANCE.txt.

Незакрытые обязательные пункты:
1. Накопленный доход теряется при поездке: QueueTravelToFloor очищает Contracts, RestoreContracts затем подменяет TotalEarned текущим Cash. Это искажает новый итоговый ранг. Кандидат fix и regression48checks лежат во внешнем staging sprint_gameplay_20261203/travel_income; НЕ установлен, GameSaveSystem.cs не изменён. При продолжении начать с него и живого лифта.
2. Новая Windows QA/release сборка этого спринта НЕ создана. Полный свежий проход F1→F4→Victory, Player.log0errors/0shadowatlaswarnings, native settings restart и итоговый installer НЕ выполнены. Старый EXE не содержит этих изменений.
3. Arrival dialogue установлен, но реальный переход лифта после этой правки ещё не принят. Viewmodel проверялся только scoped shotgunFOV60/95/wall; остальныеоружия/standalone ещё не приняты.
4. F1 фактически4 realtime/mixed shadow lights,99Area baked; число103 не является103 realtime. Новый Player.log необходим до заявления о закрытии shadow-atlas/performance.
5. Обычный OS-focus input test отложен владельцем; synthetic InputSystem не выдавать за него. Главное меню и модели персонажей не менялись.

Root-only готовые инструменты (внешний staging, не запускались): windows_qa_execution_20261203, windows_shipping_execution_20261203; README содержит setup/build/restore, campaignsegments, settingsrestart, shipping+installer+smoke. Current campaigndriver: sprint_gameplay_20261203/arena_intro/campaign/BoundedCampaignInputDriver.cs. Runtime Pipeline только devQA, не shipping. Все180sEditor/110sPlayer/2CPU ограничения сохраняются.
