# Передача How to Vibe Coder — 2026-12-03

## Полномочия и один писатель

Владелец попросил сохранить наработки в навыки/правила, написать промпт и создать новый чат для продолжения. Старый root оставляет свою цель paused и больше не меняет игру. Новый чат получает продолжение через CONTINUE_PROMPT.md; это новая команда передачи, а не автоматическое возобновление из старой памяти. Перед началом перепроверь процессы и Git. На момент подготовки Unity/Blender процессов не обнаружено; cloud worker завершил передачу и новых jobs не запускает.

## Проверенное расположение

- Unity repo: `C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity`.
- Staging: `D:/Codex/2026-11-30/x20`, НЕ Git repo.
- Ветка: `development/four-floor-polish-20261203`.
- Origin: `https://github.com/natural0101/HowToVibeCoder.git`.
- Исходный HEAD перед записью этой передачи: `4089b5424a2166e429362088a7eaa8fe18efec19`; были только новые `.agents/` и `AGENTS.md`.
- Полная независимая ревизия: `D:/Codex/2026-11-30/x20/outputs/independent_review/review_20261201_0215/` — 28 findings, 34 модели. Сверять IDs с текущими исходниками и receipts, не считать прежние P0/P1 автоматически закрытыми.

## Цель и критерий

Четыре художественно цельных этажа, исправленные персонажи и хваты, офисные предметы/таблички/свет/UI, игровые регрессии, проверенные Windows EXE и установщик. Сохранить каноничное меню, арт-деко F1, CAD-мониторы и титанового меха. Работающий код не равен готовой игре. Каждый визуальный результат проверять свежими кадрами после последнего изменения, затем в точной standalone-сборке. Не публиковать Steam/GitHub release. Push исходников в текущую development-ветку разрешён.

## Уже сохранено в проекте

### F2 ресепшен и растения

Стойка, малиновая арка, столик, шкафы, торшер и CAD-кресла сохранены. 4 старых фикуса, 4 калатеи, 4 пахиры, 2 хавортии; 10 новых plant LODGroups используют общие материалы внутри вида. Fill посадочной зоны neutral/intensity1.2/range8/no shadows. Арка исправлена широким пологим рельефом (60/18/1.6 мм), без normal map: отключение теней и отодвигание от стены ранее не помогли. Центральный проход проверен в probe. Это локальное улучшение, не приёмка всего этажа.

Источники: `Assets/Models/Floor2_Taxelle/`, `Assets/Models/OfficePlants/`, editor builders `Floor2TaxelleReceptionPreview`, `Floor2PlantDiversityBuilder`, `Floor2ArrivalFitoutBuilder`. CC0 атрибуция сохранена в Development. Внешние receipts: `work/review_repair/f2_reception_reference/root_live_review.json`.

### Облачное кресло — не установлено

Raw 46MB/229775tris сохранён в `work/colab/office_props_20261203/office_boucle_chair_candidate.glb`, источники также в `Development/OfficePropsSources/`. Первые LOD дали чёрные пятна из-за разрушения плотного UV atlas при decimation; варианты отвергнуты, вынесены из Assets в `Development/OfficePropsSources/RejectedUvLods/`. `Floor2CloudChairBuilder.cs` сохранён как установщик-preview, но ожидаемых GLB в Assets сейчас нет. В сцене CAD-кресла.

Полная передача облака: [COLAB_TRANSFER.md](COLAB_TRANSFER.md). Оригинал: `D:/Codex/2026-11-30/x20/work/colab/office_props_20261203/TRANSFER.md`.
Последний worker подтвердил PID16837 terminal Z, clean export завершился CUDA OOM на CuMesh simplify после remesh до37.36M faces. Clean GLB не создан. Decoded checkpoint665020472bytes сохранён в runtime и Drive. Не SIGCONT старый PID и не повторять inference. Сначала проверить актуальный runtime, затем исправить export из checkpoint: отдельный процесс без resident модели, уменьшить пик remesh; предложенные решения ещё не проверены. У каждого independently baked LOD свой atlas. Реальная карта была L4/23034MiB, НЕ96GB.

### Панель оружия

`GameUIManager.cs` + `HotbarDockVisuals.cs`: dock392x80, slots68/pitch76/icons54, прозрачная тёмная подложка, мягкие углы, тонкое выделение, amber выбранного номера. Cached48x96 nine-slice около18KiB; обычный uGUI, без fullscreen blur/refraction. Это не полноценный Liquid Glass.

Root просмотрел1080p/720p, проверил owned1/2, empty5, carryBare, pause/reentry, один dock/пять скрытых prices. Runtime+Editor compilePASS, console0errors. Документ `Development/WeaponDockReview.md`. Главное меню не менялось. **Новой standalone-сборки с этим UI ещё нет.** Скриншоты: `%TEMP%/teamon-codex-artifacts/vibecoder-review-environment/hotbar-glass-1920/Floor2_HR/f2_entry.png` и вариант `hotbar-glass-1280`.

### NPC и сценарий

`Floor2Employee.cs` + `Floor2OfficeRoutine.cs`: устранён конфликт arrival0.12m с combat Move deadzone0.20m через bounded route step. CPU94checks; live достиг reception(-14.0953,0,11.1563), Intake paperwork, начал возврат к кофе. Конечный arrival обратно НЕ наблюдался. glassLOS=false, doorway=true, pausefreeze=true, console0. Receipt `work/review_repair/f2_employee_life/root_waypoint_acceptance.json`.

`Development/StoryIdeas.md`: вайбкод-вирус и зомби-вайбкодеры — только записанная идея по просьбе владельца. Не внедрять автоматически. Более ранняя просьба о китайском драконе-помощнике требует сверки существующего сценария, не изобретать статус реализации.

## Незавершённые кандидаты и дефекты

- Герой/shotgun v5: `work/review_repair/hero_modular/grip_candidate/review_shotgun_v5/`. CPU/roundtrip есть, root render и установка отсутствуют. Cameras Grip_LeftFront/Grip_RightFront, frame1. Исправлен transfer ошибочных MPFB selection groups. Полная статическая review pose — не runtime IK. Uzi отдельно.
- Виктория v4: `work/review_repair/models/candidates/viktoria_modular_cpu_v4_20261203/`, 208 hair-edge vertices исправлены. CPU only; нужны front/profile. v2helmet/v3sharp ear-edge отвергнуты.
- F4 cassette walls: `work/review_repair/env03_security/safe_wall_package/`, single-instance A/B принят; 60 стен не установлены/не профилированы. +178560tris/+60material sections — не доказанная стоимость кадров. Guards/rollback/reimport подготовлены.
- F2 black triangle: воспроизводился без теней, причина окончательно не локализована. isolate window/ceiling snippets в `env03_security`. Не объявлять исправленным.
- Кампания, boss transitions/healing, локализация, риги/LOD/VRAM, shadow atlas, аудио и installer: сверять исходный repair_plan и новые receipts. Не выставлять закрытие ID по этому конспекту.

## Ресурсы и следующий порядок

Прочитай проектный skill и references до запусков. Никакой локальной GPU-генерации/Blender GPU render. Worker CPU2threads/120s/noUnity; root CyclesCPU2threads/8samples/oneview/90s. Unity только staging `work/review_repair/live_editor.py`: private desktop20FPS/hard180s/Job Object. Сначала `python work/qa_session_state.py snapshot`; после проверить восстановление. Auto-tick true/50ms/persistfalse; Exit через delayCall при включённом ticking. Не держать Editor во время cloud jobs.

Сначала принять передачу, сверить Git/процессы/файлы, составить актуальный список findings. Параллельно поручить cloud worker checkpoint/export, CPU worker герою/Виктории и reviewer игровой/визуальной приёмке по непересекающимся файлам. Root единолично запускает Unity, принимает визуал и собирает. Сначала дефекты завершения кампании и видимые критические дефекты, затем цельность этажей. Довести цикл до точной Windows-сборки и установщика; не останавливать работу на отчёте о компиляции.

Официальный F2 референс: `C:/Users/se-20/AppData/Local/Temp/codex-clipboard-ffcd0c21-c511-4fc9-9d5b-f26c7557645b.png` (Taxelle2025: округлая светлая стойка, sage boucle, raspberry felt arch, frosted glass/carpet). Последний UI crop: `C:/Users/se-20/AppData/Local/Temp/codex-clipboard-c8818a64-223a-44e7-91d8-b3e3e2ef90c0.png`. Если TEMP исчез — не притворяться, что референс просмотрен.
