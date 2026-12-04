# Типографика — передача 4 декабря 2026

Срез исходников и квитанций: 16:58 UTC. Документ фиксирует установленные источники; итоговую визуальную и standalone-приёмку root добавляет ниже после свежих проверок. Никакой commit или публикация этим документом не выполнялись.

## Последнее решение владельца

Сначала владелец поручил заменить типографику целиком по присланному образцу тяжёлого шрифта. Сравнение гарнитур привело к Bitter, без заявления, что это точное название шрифта на образце. Затем владелец уточнил: нужны разные гарнитуры для меню, игры и оформления мира. Последнее решение имеет приоритет: **Bitter — меню, Source Sans 3 — игровой текст, Podkova — мир**. Не возвращать весь интерфейс к одной гарнитуре по ранней промежуточной приёмке.

## Установленные файлы и роли

В `Assets/Fonts/` добавлены девять статических файлов с `.meta`:

| Роль | Файлы | Начертания |
|---|---|---|
| Меню RU/EN | Bitter-Black.ttf, Bitter-SemiBold.ttf, Bitter-Medium.ttf | 900 / 600 / 500 |
| Игровой текст RU/EN | SourceSans3-Semibold.ttf, SourceSans3-Regular.ttf | 600 / 400 |
| Таблички и оформление мира RU/EN | Podkova-SemiBold.ttf, Podkova-ExtraBold.ttf | 600 / 800 |
| Меню и мир ZH | NotoSerifCJKsc-Regular.otf, NotoSerifCJKsc-Bold.otf | 400 / 700 |

Точное Adobe-имя — **SourceSans3-Semibold**, с маленькой `b`. Имена и хеши всех файлов записаны в verification-файлах пакетов источников. Для игрового ZH текущий `LocalizationDB.GetGameplayFont()` использует уже существовавший NotoSansCJKsc-Bold; это не десятый новый шрифт. `GetWorldFont()` возвращает Podkova SemiBold / Noto Serif Regular; меню использует Bitter и Noto Serif Bold. Индикатор лифта использует Source Sans Semibold ради цифр и стрелки.

В текущем `GameUIManager` игровой текст определяется по родителям Screen_Playing/Screen_Soldering и явным игровым вызовам; меню сохраняет Black для крупного текста, SemiBold для небольшого и Medium для абзацев. HOW TO / VIBE / CODER — живой текст с явным Bitter Black во всех языках. Старые растровые HR на слот-машине перекрыты SlotBadgeFace и живыми SlotBadgeLetters; это ещё требует свежего кадра. Сцены F1–F4 в текущем diff меняют только две сериализованные ссылки шрифтов GameUIManager, не геометрию.

## Происхождение, лицензии и воспроизводимость

- `Development/FontSources/BitterNotoSerif20261204/`: официальный variable Bitter из Google Fonts, статические инстансы fontTools 4.62.1; неизменённые официальные Noto Serif CJK SC OTF из notofonts/noto-cjk. `sources.json`, рецепт и verification сохраняют URL, хеши и имена.
- `Development/FontSources/SourceSansPodkova20261204/`: неизменённые официальные Adobe Source Sans 3 TTF из ветки release; Podkova из Google Fonts, полностью инстансированная на 600/800. Source Sans не переименовывался и не модифицировался: лицензия резервирует имя Source. Рецепт ограничен двумя CPU и 120 секундами; не пишет Assets и не запускает Unity.
- Полные OFL-тексты Bitter, Noto Serif, Source Sans и Podkova находятся в пакетах источников, `Assets/Fonts/` и `Assets/StreamingAssets/ThirdPartyFonts/`. Копии проверены побайтно.

Офлайн проверены кириллица с Ё/ё, латиница, цифры и актуальные таблицы RU/EN/ZH. Source Sans покрывает RU/EN без пропусков. **Podkova не содержит ↑ / → / ↗**: стрелки должны иметь отдельно проверенную гарнитуру или пиктограмму. Bitter не содержит ★ / ♪ / ●; эти декоративные символы убраны из затронутых меток, а пять ключей таблиц синхронно заменены в RU/EN и ZH. Config и StreamingAssets/Config побайтно совпали, дубликатов ключей не найдено. CPU-образцы установленных шрифтов открыты через view_image; это не Unity-приёмка.

## Что действительно проверено нативно

Квитанции находятся во внешнем staging `work/review_repair/typography_review_20261204/`.

- `import01`: FAIL — Editor не стал готов в бюджет, импорт не отправлен; штатный exit0 и exactrestore подтверждены, изменений нет.
- `import02`: IMPORT_REGISTRY_NATIVE_EXIT_RESTORE_PASS, exit0 и exactrestore. Импортированы первые пять Bitter/Noto файлов; добавлены пять registry keys. Общий TMP office plate переведён на Bitter SemiBold с сохранением GUID и ID font/material/atlas; сцены не сохранялись. **Это проверка ДО решения о разных гарнитурах. Она не доказывает актуальную Podkova/Source Sans конфигурацию.**
- `preview-ru1080-01`: FAIL — readiness timeout, кадров нет; exit0 и exactrestore.
- `preview-ru1080-02`: FAIL — потерян owned Editor descriptor во время reload, views пуст. Launcher зафиксировал nativeExit15; настройки и сохранения восстановлены точно. Этот запуск не принят и не переименован в PASS.
- `import03` на этом срезе содержит подготовленный план. Его будущий результат и итоговые кадры в этот документ не предполагаются.

Предыдущие QA07 campaign/shipping/installed receipts относятся к предыдущей типографике. Для последних правок ещё нужны актуальный import/registry/TMP readback, RU/EN/ZH 1080p и 720p с открытием свежих кадров, проверка HUD/меню/мировых табличек, новый точный standalone и соответствующая shipping/installed проверка. Synthetic input не равен отложенному владельцем OS-input тесту.

## Аудит растров и чистота исходников

Проверены 53 активных UI-растра с разрешением registry GUID: комиксы, панели, keycard и оружейные иконки без читаемых встроенных подписей. Найденный HR закрыт текущей live-надписью root. Маленькое сегментное 02 на ending poster — деталь иллюстрации; сохранено. menu_banner не используется, не менялся; mixer_console не имеет текущего runtime-вызова. Полный аудит и хеши остаются в staging `typography_20261204/ui_raster_audit/`.

На срезе git status содержит 74 изменённых/новых пути, все относятся к шрифтам, их runtime/editor привязкам, четырём сценовым ссылкам, локализации и provenance-пакетам. Логи, скриншоты, QA snapshots, временные DLL/PDB и staging-скрипты в status не обнаружены. Большой diff Onest-Plate.asset — импортированный TMP-ассет с сохранённой идентичностью, не удаление уровня; финальную актуальную Podkova-версию проверяет root. Незатребованные игровые/модельные изменения этим worker не выполнялись.

## Этапы новой QA-сборки после среза

Это журнал сборочного процесса, не визуальная приёмка. Квитанции находятся во внешнем staging `work/review_repair/`; исходные FAIL сохранены отдельно от последующей сверки.

- **QA01 / `typography-qa-build01`: отклонён.** Unity завершила сборку за 123.167 секунды, но ограниченная фаза не прошла, а Editor завершён watchdog на 180 секундах с nativeExit15. Launcher подтвердил точное восстановление пользовательских настроек и сохранений. Успешный внутренний BuildReport не делает этот запуск принятым.
- **`typography-qa-setup02`: FAIL.** Editor не подтвердил готовность в прежнем startup-бюджете; setup не отправлен. Затем штатный nativeExit0 и exactrestore подтверждены в orchestrator. Это безопасное завершение не меняет результат setup.
- **`typography-qa-setup03`: PASS.** `PHASE_EXIT_RESTORE_PASS`, childExit0, nativeExit0 и exactrestore. Подготовка QA02 завершена отдельно от сборки.
- **QA02 / `typography-qa02-build-incremental01`: исходный phase90 FAIL сохранён.** Новый output собран с использованием Library cache без `CleanBuildCache`; повторного submit сборки нет. Исходная квитанция сообщает `Phase deadline; no duplicate mutation/build`. Первоначальная команда выхода явно не начала исполнение: `script eval ... did not start ...; it did not run`. После подтверждения завершения той же сборки root отдельно отправил штатный Exit0; orchestrator и launcher подтверждают nativeExit0/exactrestore при неизменном watchdog180. Это не переименование исходного FAIL в PASS.
- **QA02: отдельная финализация сверки PASS.** `windows_qa_run_typography02/root-terminal-readback.json` и `build-reconciled-status.json` фиксируют ту же сборку `build_7dbb1f0398a7`: Succeeded, 105.738 секунды, 0 ошибок и 0 предупреждений. Уже созданный `build-finalize-reconciled.json` имеет статус `RECONCILED_QA_BUILD_PASS`: исходный phase FAIL и его хеш сохранены, native0/exactrestore сверены, обязательные packed assets проверены, допустимость изменений исходников проверена, fingerprint payload записан. Финализация не запускала Unity и не отправляла build заново.

Источники этапов: `sprint_root_20261203/typography-qa-build01-orchestrator.json` и launcher log; `typography-qa-setup02-orchestrator.json`; `typography-qa-setup03-orchestrator.json`; `typography-qa02-build-incremental01-orchestrator.json` и launcher log; `windows_qa_run_typography02/build-receipt.json` и три файла отдельной сверки выше. На этом этапе подтверждена новая QA-сборка; кадры, её игровой прогон, shipping и installed приёмка этим разделом не подтверждаются.

## Визуальная проверка RU и EN в QA02

Root открыл через `view_image` все четыре контактных листа каждого из четырёх наборов — 19 presentation-fixture кадров на набор. Дополнительно открыты исходные полноразмерные RU1080 HUD и слот-машина, а также RU720 comic-1. Это визуальная проверка типографики в точном QA02 standalone, не прохождение кампании и не проверка OS-input.

| Язык и размер | Каталог в `%TEMP%/teamon-codex-artifacts/htvc-typography-review/` | Визуальный результат root |
|---|---|---|
| RU 1920×1080 | `20261204_205400_9d4b1dfb` | PASS |
| RU 1280×720 | `20261204_205526_6871f44b` | PASS |
| EN 1920×1080 | `20261204_205622_18fe5112` | PASS |
| EN 1280×720 | `20261204_205716_925d0fcf` | PASS |

Root не обнаружил пропущенных глифов, непреднамеренных наложений или обрезания текста. Единственный видимый clipping candidate каждого набора — частично скрытая карточка слот-машины под штатной маской барабана; это ожидаемая маскировка. В каждом каталоге добавлен отдельный `root-visual-review.json` с наблюдениями root, списком открытых листов и дополнительных полноразмерных кадров, хешами исходных квитанций и всех 19 native PNG. Worker перепроверил хеши и неизменность всех исходных файлов, но не заявляет собственную независимую визуальную приёмку. Исходные `receipt.json` остаются `CAPTURED_REVIEW_REQUIRED` / `visualReview: PENDING`; новая квитанция хранит последующее решение отдельно.

На момент этой проверки ZH и оформление мира ожидали отдельной визуальной проверки; последующая проверка ZH записана ниже. Этот раздел не подтверждает shipping или installed сборку.

## Визуальная проверка ZH в QA02

Root открыл через `view_image` все четыре контактных листа в каждом из наборов `20261204_205812_bc145451` (ZH 1920×1080) и `20261204_205922_ff680f64` (ZH 1280×720), а также полноразмерный ZH720 `02-settings-language-controls`. **Оба набора: typography visual PASS.** Квадраты вместо глифов и переполнение не обнаружены; различимый рисунок Serif сохранён. Каждый набор содержит 19 presentation-fixture кадров того же QA02 standalone.

В каждом TEMP-каталоге записан отдельный `root-visual-review.json` с наблюдениями root, хешами всех 19 native PNG, контактных листов и исходных квитанций. Worker сверил эти хеши и неизменность всех исходных файлов; исходные capture receipts не переписаны.

Ограничение локализации: авторская фраза боевой реплики в HUD при ZH использует английский fallback существующего `LocalizationDB.T`; шрифт реплики соответствует игровому ZH. Приёмка типографики **не подтверждает полную переведённость боевых реплик**.

На момент этой проверки оформление мира ещё не было принято: первый World F1 остановлен на FAIL сериализации строк проверочного helper. Этот FAIL сохранён; последующие исправленные запуски описаны отдельно ниже. Shipping, installed и earned-campaign приёмка этим разделом не подтверждаются.

## Визуальная проверка типографики мира F1–F4 в QA02

Root просмотрел через `view_image` все контактные листы четырёх успешных наборов, дополнительно — полноразмерный F1 `ru-sign_vending.png`. **Типографика мира: visual PASS на четырёх этажах.** Root не обнаружил пропущенных глифов или непреднамеренного обрезания текста в проверенных ракурсах. Проверка относится к presentation fixtures, не к прохождению кампании.

| Этаж | Каталог в `%TEMP%/teamon-codex-artifacts/htvc-world-typography/` | Native кадры | Открытые контактные листы |
|---|---|---:|---:|
| F1 | `20261204_210745_a8b2aeea` | 23 | 6 |
| F2 | `20261204_210906_10aefaa8` | 16 | 4 |
| F3 | `20261204_211044_059f2335` | 16 | 4 |
| F4 | `20261204_211236_40b791d9` | 16 | 4 |

Все четыре исходные native-квитанции имеют `PASS_REVIEW_REQUIRED`, nativeExit0, точное восстановление пользовательских настроек/сохранений и отсутствие failure/render-warning маркеров. Worker повторно сверил standalone `probe.json` с вложенным probe, текущие проверки матрицы RU/EN/ZH и соответствия этажей, PNG-размеры, хеши всех 71 native кадра и 18 контактных листов. Для F1 проверка ролей прошла; для F2–F4 подтверждены отрицательные проверки F1 matcher и сохранение текстур/эмиссии верхних индикаторов лифта.

В каждом каталоге добавлена отдельная `root-visual-review.json` с наблюдениями root, исходными хешами и точным списком открытых листов/полноразмерных кадров. Все исходные файлы остались побайтно неизменны; capture receipts не заменены визуальным PASS. Worker не заявляет собственную независимую визуальную приёмку.

Ограничение F2: **`zh-f2_layout` смотрит в стену и не принят как подтверждение планировки.** По наблюдениям root типографика F2 покрыта другими кадрами; название неудачного ракурса не означает проверенную планировку. Приёмка всей планировки этажей, OS-input, earned campaign, shipping и installed не следует из этого раздела.

## Отклонённая shipping01 и подготовка shipping02

`windows_shipping_run_typography01` **отклонён, shipping-приёмки нет**. Внутренний `native-build-report.json` завершился Succeeded примерно за 91 секунду с 0 ошибками/предупреждениями, но ограниченная build-фаза завершилась FAIL, а watchdog180 остановил Editor с nativeExit15. Успешный BuildReport не отменяет отклонение всего запуска; исходные FAIL не переписаны.

Launcher подтвердил точное восстановление пользовательских настроек и сохранений. Отдельный `rejected-recovery.json` фиксирует `accepted:false`, `REJECTED_BUILD_OWNER_AND_SETTINGS_EXACT` и `settingsWriteNeeded:false`: на момент восстановления текущие ProjectSettings совпали с исходными и pending-снимком, дополнительная запись настроек не потребовалась. `output-rollback.json` имеет `PREVIOUS_OUTPUT_RESTORED`; отклонённый output сохранён отдельно, прежний output восстановлен. Это восстановление не является приёмкой нового shipping.

Для `windows_shipping_run_typography02` создан новый plan/init; helper supervisor подготавливается. Результат новой сборки и её shipping/installed проверки на этом этапе не заявляются.

После компакции root повторно открыл полноразмерные RU1080 `01-main-menu.png` и `04-hud.png` из ранее принятого набора `20261204_205400_9d4b1dfb`, подтвердив предыдущие наблюдения по типографике. Эта повторная проверка относится к QA02, не к отклонённой shipping01.

## Shipping02: сборка и состав payload подтверждены

Отдельная финализация `windows_shipping_run_typography02` прошла: `shipping-receipt.json` — `SHIPPING_BUILD_AND_PAYLOAD_PASS`, `shipping-reconciliation.json` — `RECONCILED_SAME_SHIPPING_BUILD_PASS`. Native BuildReport той же единственной submission завершён Succeeded с 0 ошибками и 0 предупреждениями. Исходный `editor-receipt.json` и orchestrator сохраняют **FAIL таймаута 90-секундной фазы**; финализация сверяет последующее завершение той же сборки, не переписывает этот FAIL и не отправляет build повторно.

В отличие от shipping01, сама phase cleanup на этот раз отправила штатный выход и дождалась завершения Editor: `exit.requested:true`, exit command returncode0, `editor_exited:true`. Launcher и orchestrator подтверждают nativeExit0 и exactrestore при неизменном watchdog180. `supervisory-exit.json` имеет `NOT_REQUESTED`, `exitAttempts:0`: rescue-выход не запускался. `settings-restored.json` — `EXACT_RESTORED`.

Квитанция финализации содержит fingerprint 209 файлов shipping payload, отсутствие Pipeline payload и `playerNotLaunched:true`. `typography-packed-assets.json` — `TYPOGRAPHY_SHIPPING_PACKED_ASSETS_PASS`: **174 требуемых ассета, из них 9 файлов шрифтов и 165 растров**, совпадают shipping identity и хеш assembly. Worker сверил эти связки и хеши исходной phase-квитанции, native BuildReport и launcher transcript с финальной квитанцией.

Этим этапом подтверждены shipping-сборка и её состав; её нативный Player smoke и installed-проверка ещё не следуют из этих квитанций. Упаковка fast01 запущена root отдельно; результат упаковки и установщика будет записан после завершения.

## Итоговая квитанция root

Типографика проверена в точном QA02: RU/EN/ZH в 1920×1080 и 1280×720, по 19 UI presentation-fixture кадров; мир F1–F4 — 71 кадр с RU/EN/ZH. Root открыл контактные листы и указанные выше полноразмерные кадры. Это не новое прохождение earned campaign; исключения по английскому fallback боевой реплики ZH и неудачному ракурсу F2 сохранены.

Shipping02 упакован в `fast01`. `installer-final-receipt.json` — `ISOLATED_UNITY_INSTALLER_PASS`; `installer-verify-receipt.json` — `INSTALL_PAYLOAD_AND_OWNER_SHORTCUTS_PASS`. Нативный установщик завершился с exit0, проверены 208 установленных файлов, совпадение payload подтверждено, ярлыки и uninstall registry восстановлены точно. Упаковка содержит shipping payload без Pipeline; installer SHA256 — `6e1614fce2481b420e10a9257c3f0880bad32c72fe411cd033af7a975450bcdb`, размер 840225754 байта. Публикация не выполнялась.

После установки выполнены четыре отдельных smoke-запуска точных shipping/installed EXE. Все имеют `MENU_PIXELS_AND_CALLBACK_PASS_VISUAL_REVIEW_REQUIRED`, nativeExit0, exactrestore, неизменный payload, чистые log checks и успешный `Btn_Play.onClick`. Root открыл каждый исходный `main-menu.png`: типографика читается, обрезания текста не обнаружено.

| Target | Размер | TEMP-каталог в `htvc-shipping-smoke/` | Визуальный результат root |
|---|---|---|---|
| shipping | 1920×1080 | `shipping-1920x1080-20261204_213246-1284e7d7` | Главное меню PASS |
| shipping | 1280×720 | `shipping-1280x720-20261204_213317-9f2c7118` | Главное меню PASS |
| installed | 1920×1080 | `installed-1920x1080-20261204_213348-8cca2acd` | Главное меню PASS |
| installed | 1280×720 | `installed-1280x720-20261204_213424-0341c1fd` | Главное меню PASS |

Для каждого smoke добавлена отдельная `root-visual-review.json`; исходные receipts, Player.log и PNG не изменены. Worker сверил native exit/restore, размеры и хеши PNG, хеши логов, callback markers и соответствие assembly принятой shipping02. **Эта shipping/installed приёмка ограничена настоящим главным меню и callback кнопки запуска игры; OS-input и campaign в этих smoke не проверялись.**

Переносимая сводка — `Development/Continuation/TYPOGRAPHY_20261204_RECEIPT.json`: статусы и хеши шести QA UI-наборов, четырёх world-наборов, shipping02, установщика и четырёх smoke; сверены хеши 189 native PNG и соответствующих контактных листов. Сводка содержит только разрешённые поля, без пользовательских snapshots, секретов и абсолютных локальных путей. Первоначальные FAIL остаются FAIL; последующая сверка завершённых QA02/shipping02 хранится отдельно. Commit/push и передача финального установщика выполняются root отдельно от этой квитанции.
