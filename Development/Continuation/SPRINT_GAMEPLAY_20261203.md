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

## Продолжение новым root, 3 декабря 2026

Передача возобновлена прямой командой владельца. Проверены чистое исходное дерево, совпадение development HEAD с origin и отсутствие Unity/Player перед работой. Главное меню и модели персонажей не меняются.

- Установлено исправление QueueTravelToFloor: новый floor-local ContractSaveState сохраняет TotalEarned/EarnedAtAcceptance. Portable regression в Development/Tests/TravelIncome: исторический null-reset воспроизводит ошибку F2, текущий production проходит 48 проверок.
- sprint-finish-travel-01: реальные три CampaignLiftTransition, доход 8000/cash1000, трата до0, ранг B/80 на F2/F3/F4 и после native SaveNow/LoadNow F4. 38 assertions PASS, три arrival HUD видны на просмотренных root кадрах, runtime errors0. Начальные доход и eligibility заданы fixture: это НЕ earned campaign и НЕ standalone. Editor nativeExit0, prefs/saves exact restore.
- sprint-finish-locale-f2-01/f3-01/f4-01: после строгого F1 matcher подтверждено отсутствие review_f1_lift_marquee/dial на верхних этажах; RU→ZH→EN→RU, соответственно3194/2313/2001map/bindingchecks PASS. Root просмотрел свежие зоны F2/F3/F4; каждый Editor nativeExit0/exactrestore. Это scoped Editor проверка, не standalone.
- Перед freeze найден единственный Config mirror drift: modelSha256 в StreamingAssets/hero_shotgun_grip_v16.json. Сверен SHA установленного Hero90s_Unity.glb; зеркало синхронизировано с Assets/Config. Поза/модель не изменены.
- Windows QA build ещё не принят: setup успешно включил development-only Pipeline, но disk snapshot сделан до сериализации PlayerSettings при выходе. Следующая фаза остановлена guard до submission. Исправляется только внешний helper и guarded receipt; никаких повторных сборок по таймауту.

### Windows QA: сборка и native settings

- windows_qa_run_sprint_finish02: исходный pre-flush guard восстановлен только после byte-exact сравнения с двумя разрешёнными DEV defines. Настройки впредь фиксируются внешним helper после native exit.
- Единственная отправленная QA сборка завершилась Succeeded за93.383s, BuildReport0errors/0warnings. Окно опроса90s закончилось раньше; тот же root получил полный terminal report у того же ещё живого Editor и завершил его штатно до watchdog. Отдельный build-finalize-reconciled.json сохраняет RECONCILED_QA_BUILD_PASS; исходный phaseFAIL оставлен. Packed soundtrack/registry/локализованные изображения проверены, payload зафиксирован; nativeExit0, prefs/saves exactrestore. QA ProjectSettings затем восстановлены byte-for-byte. Это devQA, не shipping.
- Native settings: 20261203_232540_f0a775e0 PASS. Первый настоящий Player: два Slider callbacks→3.7→Save→exit0. Второй новый Player до setters прочитал3.7 в controller; NaN/±Inf и finite−999/0/+999 проходят34assertions, первый5. Оба nativeExit0, полные логи без failure markers, owner prefs/saves/character exactrestore. Это live API invalid-value checks после старта, не отдельные corrupt-pref cold-start сценарии.
- Два внешних инструментарных дефекта диагностированы на standalone: CLI runtime возвращает success/data/result envelope; curated runtime Roslyn reference list исключает System и Unity.InputSystem. Исправление envelope/PIDreflection относится только к внешнему QA. Кампания ещё не началась успешно; первый loader был отклонён компилятором и не породил checkpoint. Все сохранения этого запуска восстановлены, отдельный restore-reconciled.json сохранён.

### Дополнение Windows QA и новый запрос по звуку, 4 декабря 2026

- Standalone viewmodel: 20261203_233633_c8e5407a (1920x1080) и 20261203_233756_fbbd105d (1920x1200), по30 кадров: пять оружий, FOV60/74/95, clear/wall. Root просмотрел contact sheets и полный shotgun95wall. Overlay74, препятствие0.38m/weight~.745; nativeExit0, exactrestore, logs0markers. Это presentation fixture; исходная неудачная попытка233022 не принята.
- Standalone signs: 234746_45050197 F1/17views, 234823_86126260 F2/10views, 234900_8ba0cce1 F3/10views, 234948_61a8438f F4/10views. RU/ZH/EN/RU bindings и upper-floor negative PASS; root просмотрел все contact sheets. F2 layout над потолком отвергнут как ракурс; отдельный000110_f5579866 снят изнутри и просмотрен. Геометрия не изменялась. NativeExit0/exactrestore/logs0markers.
- Standalone arena isolation: 235343_5c3137ef F2, 235430_dd0304e9 F3, 235522_5d9a454c F4. На каждом четыре створки физически блокируют FPScontroller, внешний кофе недоступен, после defeated fixture проход открыт и W выводит игрока наружу. Root просмотрел12кадров; nativeExit0/exactrestore/logs0markers. Seeded prerequisites/pose/defeat: это НЕ earned combat.
- Standalone telemetry: 235023_cf1081fd F1, 000144_dc4f8b92 F2, 000338_88ef536b F3, 000456_aa2ed001 F4. По20s stable Playing после5s warmup; errors/warnings/shadowWarnings0, root просмотрел4freshPNG. Runtime light totals464/33/65/58, active realtime shadow lights4/5/5/5; Rectangle исключены из shadow count. Private desktop,2CPU, pacing не доказывает60FPS headroom. Первоначальный F2 startup235122 FAIL, exactrestore; descriptor-read race исправлен только в external runner.
- Earned campaign имеет пять принятых native segments, свежий старт233441_7b2219b1, затем233854_8c6feb8e/234030_4cf9cbd9/234239_d1615492/235601_df83c564. Каждый exact parent checkpoint/nativeContinue, nativeExit0/exactrestore. Последний checkpoint — бой F1; полной кампании ещё нет. Knockout234436 и navigation-failure235228 сохранены как FAIL, их checkpoint не использованы. External driver исправил стояние под огнём и прыжок во время планирования пути; продуктовый баланс не менялся.
- Владелец услышал тестовую стрельбу и прямо отверг синтетические звуки. Разрешена переделка; старый QA payload не является приёмкой нового аудио. Установлены три разных записанных 9mm shot и три shotgun shot из CC0 Free Firearm Sound Library; hitmarker заменён коротким Kenney wood contact, boss_impact отдельным metal impact (CC0). Source masters/license/cut manifests/portable edit scripts сохранены Development/AudioSources/Weapons20261204. Ни генерации волн, ни изменения музыки/моделей/меню.
- StudioAudioSystem выбирает gun takes без соседнего повтора, hitmarker scale.20, pitch variation.985–1.015; удары/ракеты/пролом/укрытия босса используют пространственный boss_impact вместо shotgun. Runtime compile0 и329 focused CPU checks. Offline full-slider stress mix peak−3.77dBFS,0overrange; это dry estimate без music/VO, не live audio acceptance. Новые8WAV требуют import/registry/newQA/native capture, затем продолжения кампании и shipping/installer.

## 2026-12-04 — owner correction: contact soldering iron (in progress)

Owner requested tip smoke and held-LMB contact burning with gradual health loss instead of strike animation. QA audio_finish04 setup passed and exact settings restore completed; no build was submitted. That freeze is superseded before build. Native audio_finish03 remains technical audio evidence only and predates the three cutscene cue corrections; subjective listening acceptance is not claimed.

Contact implementation and native/visual checks are in progress. Do not treat this section as completed gameplay acceptance or use QA03/04 as final shipping input. Root owns VibeCoderNPC thermal hit response, OfficePropChaos impulse exclusion and remote Tesla effect removal; dedicated worker owns WeaponSystem/contact VFX. Menu and character model sources remain outside this correction.

### Contact soldering iron — native QA07 acceptance

Final current QA build: `windows_qa_run_solder_finish07`, build `build_592d503e688e`, 73.542s, phase PASS, normal native Editor exit and exact owner-state restore. QA settings restored before Player runs. Rejected QA05: native build succeeded but cleanup hit180s watchdog/native15; rejected QA06: late recovery modal, no setup submitted and original settings unchanged. Their artifacts are not acceptance. Helpers now wait10s for the exact recovery modal with backup copies and bound child lifecycle wait to native age165 without changing phase90/native180/exit-submit140.

Solder contact: held LMB drives dt-integrated113.0435 damage/s, no start burst or attack swing, short tip-based reach, nearest surface and tip obstruction guards. Release/away/pause/switch/downed clear contact. Thermal NPC hits have no impulse/flinch/Tesla arc and voice cadence is limited to0.8s. Nearby props receive no thermal blast. Contact IElectrifiable interactions remain once after0.1s, reset per contact. No character/menu asset changes.

Native synthetic-input fixtures on an actual manager-spawned ordinary NPC (AI frozen, HP1000/Ego10000 explicitly seeded) passed: `20261204_011829_5b698ef7`1080p129checks, `20261204_011926_b0331602`720p130checks under TEMP htvc-windows-qa. Both nativeExit0, exact prefs/editorprefs/saves restore, empty log findings. Eight views each were opened by root with view_image: idle/released/contact/away/pause/recovered/worldFOV60/worldFOV95, overlay74. Tip smoke is visible and aligned, no opaque particles or electrical beams. This is scoped fixture and pixel acceptance, not OS-input or earned campaign. Earlier `011552_a32d1645` was a rejected fixture startup race (wait1s before manager's2s spawn), repaired through normal StartNewShift and bounded manager wait.

Fresh earned campaign QA07 chain: `sprint_root_20261203/earned_chain_solder_finish07.json`. First real new-game segment `20261204_011653_6dee58d0` accepted. Second attempt `20261204_012106_f8f61bcb` saved a checkpoint but was rejected for Pipeline ResponseStream error during immediate quit; it must not advance the chain. External graceful-quit repair is pending; full campaign, shipping and installer remain open.

QA07 continuation: deferred native exit in the external campaign runner now waits at least2frames and0.25s realtime before Quit, with its own receipt; this removed the observed Pipeline ResponseStream shutdown race without changing the product or suppressing logs. Accepted fresh chain now7segments, genuine F1 boss fight and F2 travel completed. Attempt `20261204_013733_64c3dc3b` is rejected: resume observer checked F2 default state before delayed ApplyPendingLoad, external ordering repair pending; chain remains at accepted7.

Fresh three-cue audio technical gate on exact QA07: `20261204_014140_ea8db5e3` PASS_TECHNICAL_ONLY, nativeExit0, exactrestore, logfindings[]. Actual TriggerAudioCues produced glass_break/boss_impact/boss_impact on one spatial source each, expected gain/pitch/position, advancing playback, no shotgun clip and no repeated source at the same cue mask. Full cutscene and subjective listening are not inferred from this fixture.

### QA07 earned continuation through F4

The F2 resume observer was corrected externally to wait for the new scene/controller and completed pending load before exact save comparison. Accepted segment8 matched the genuine parent. Rejected F3 attempt `20261204_014715_2e013d39` exposed an external route-planner trap: its valve approach stood inside the future mist area which its own planner forbids. The repaired driver chooses a physical interaction stance outside that future region; no level collision, hazard or prerequisite was changed.

Accepted segments9–12 completed real F2/F3 fights and lift travel into F4. Segment13 completed F4 prerequisites and entered its real boss arena. Segments14/15 continued the actual fight, with all receipts nativeExit0, exact owner-state restore and empty error/shadow-warning findings. At accepted15: TotalEarned7790, Cash6405, EarnedAtAcceptance7040. Every checkpoint income delta equals logged earned cash awards; spending does not reduce TotalEarned. This is native QA07 synthetic InputSystem/physical controller evidence, not OS input or shipping acceptance.

The F4 external driver repeatedly selected a distant occluded drone and moved away from its firing position. Segment15 remained a valid checkpoint but made little combat progress. The external-only targeting correction selects the nearest visible surviving drone, navigates normally if occluded, holds a verified firing position and fires only when the actual camera ray hits that target. Exact QA07 external compilation passed; product combat rules and frozen payload remain unchanged. Final victory and shipping gates are still pending at this entry.

### Fresh earned campaign and finale accepted

QA07 accepted17 segments now reach CAMPAIGN_FINAL_REACHED from a fresh New Game, with ordinary economy, fights, tasks and physical lifts. Final TotalEarned9590, Cash8205, rankB/score95. Accepted16 defeated the real F4 boss, selected the verdict, opened the exit and physically walked inside at58.099s. Its60s checkpoint interrupted the final thanks delay. First attempt17 (`20261204_021053_2a12865c`) naturally reached Victory but the external observer incorrectly tried E again; that FAIL is retained and excluded from the chain. Strict observer repair requires the exact parent hash, saved defeated boss/verdict/open-door bit and actual inside-portal position, then observes native completion without E. Accepted17 (`20261204_021609_2e920320`) passed normal exit, exact restore and clean full log. No second physical passage is claimed for that process. Portable chain and physical-entry evidence: `Development/Tests/Campaign/`.

Exact earned final checkpoint passed native finale/Continue/New Game at1080p (`20261204_021645_8e3f26cb`) and720p (`20261204_021736_6970d2af`), TEMP htvc-standalone-sprint. All10 fresh PNGs were opened with view_image: RU/EN/ZH final rank, continued Victory, F1 reset. Both runs nativeExit0, empty log findings, exact preferences/saves restore. Continue preserves earned totals/inventory/rank; New Game resets economy/inventory/progress. This is native QA synthetic UI input, not owner-deferred OS focus-input acceptance.

Final source review restored exactly one corrupted Russian friendly-fire banner and two comments in WeaponSystem from HEAD. The current source was compiled offline using preserved exact QA07 Player options/references. Comparison against actual QA07 Assembly-CSharp covers2142methods/168824IL instructions: the sole semantic delta is that one Russian ldstr. Product gameplay, scenes, models and main menu remain unchanged. Sanitized comparison and text-check evidence are in `Development/Tests/SolderContact/`. Fresh shipping must include this text correction; QA07 is not the shipping artifact.

### Shipping assembly exclusion correction

First shipping attempt `windows_shipping_run_solder_finish01` built successfully in79.965s with0errors/0warnings and nativeExit0/exact owner restore. Its90s observation phase timed out around build overhead; the original failure is retained, no duplicate build was queued. Reconciliation correctly refused its payload because the installed Pipeline package includes unconstrained autoReferenced `Unity.Pipeline.Attributes.dll` even with runtime Pipeline disabled. Settings were explicitly restored exactly; this first payload is rejected for shipping/installer.

Cecil read-only dependency inspection of144 actual shipping managed assemblies found zero incoming references to this sole leftover Pipeline assembly. New Editor-only `ShippingPipelineAttributeFilter` uses Unity's supported IFilterBuildAssemblies callback: Development inputs unchanged; release excludes only that exact assembly after identity and complete incoming-reference checks, failing closed otherwise. No package cache edits, no post-build DLL deletion and no weakened payload guard. Offline compile and10 positive/negative checks passed. Fresh shipping02 is required and preserves shipping01 output by guarded rename.

### Shipping and installed acceptance, 2026-12-04

`windows_shipping_run_solder_finish02` built in55.910s with0errors/0warnings, normal nativeExit0, exact owner-state and project-settings restore. Strict finalization passed: no Pipeline/Attributes/interpreter/Roslyn payload; all9 required weapon/contact audio clips found in the actual native packed-assets report. This is the ordinary WindowsBuildPipeline output, separate from QA07.

Initial installer packaging at lzma2/max exceeded the unchanged180s/2CPU bound and is retained as FAIL with its partial artifact. Explicit fresh fast02 changes only compression to lzma2/fast; source payload, AppId, privileges, files, languages, shortcuts and launch behavior are unchanged. Packaging passed in68.781s, nativeExit0/tree exited; installer797124250bytes. Isolated installation passed exact204-file comparison and restored both uninstall registry locations and all8 shortcut paths. No permanent owner install was replaced; game launch was separately verified.

Exact shipping and exact isolated-installed EXEs each passed1080p and720p native menu/Play-callback smoke. All4fresh PNGs were opened with view_image. Each process exited0 with clean full Player.log, unchanged payload and exact preferences/saves restore. Those four runs prove real menu pixels and Btn_Play callback, not OS-device input or a second full campaign. The fresh earned17-segment campaign and targeted solder fixtures remain their separately documented QA07 evidence.

Verified installer was copied byte-for-byte to the owner's requested outputs folder as HowToVibeCoder_Setup.exe. No Steam/GitHub release was published. OS-focus/input remains explicitly deferred by the owner; subjective audio listening and unrestricted60FPS performance are not inferred from automated receipts.

After all four smoke captures were viewed, cleanup backed up and removed only the two generated untracked Pipeline folder metadata files and their empty directories. Resolved paths, pinned hashes, absence of external GUID references, process absence and unchanged shipping/installed payloads passed. Assets/Settings.meta was preserved. No recursive deletion was used.
