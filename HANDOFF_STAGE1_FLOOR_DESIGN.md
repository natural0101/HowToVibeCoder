# How to Vibe Coder — Stage 1 Handoff (Pure Floor Design, Heroes Hidden)

## Текущий этап
Мы разделили левел-дизайн **Этажа 1** (`HowToVibeCoder_Unity`) на этапы:
1. **Этап 1 (ТЕКУЩИЙ): Чистый дизайн этажей** — архитектура, планировка, зоны, свет/GI, мебель, рабочие места, декор, навигация и читаемость пространства. **Все герои временно скрыты.**
2. **Этап 2 (ПОТОМ): Персонажи и боёвка** — отдельный цикл по 3 человеческим героям (HR Вероника, Вайбкодер 1, Вайбкодер 2) + Босс ИИ-Агент v0.1 + жабы-баги + входная диорама.

## Где лежат ключевые файлы
- **Unity проект (`Unity 6.3.29f1`, URP 17 Forward+):** `C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity`
- **Главная сцена Этажа 1:** `Assets/Scenes/Floor1_Entropic.unity` (пересобрана и перепечена с `HideAllCharacters = true`, активных героев `0`)
- **Единый переключатель скрытия героев:** `Assets/Scripts/Runtime/Core/LevelDesignStageConfig.cs` (`HideAllCharacters = true` — вернуть всех героев на Этапе 2 в 1 строку)
- **Сборка сцены и QA-рендер:**
  - `Assets/Scripts/Editor/Floor1SceneBuilder.cs` и `Floor1SceneBuilder.Parity.cs`
  - `Assets/Scripts/Editor/HeadlessVerifyRunner.cs` -> `RebuildFloor1LightingAndCaptureQA`
- **Команда пересборки + GPU GI + 10 чистых 1080p ракурсов:**
  `C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Unity.exe -batchmode -quit -projectPath C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity -executeMethod HowToVibeCoder.Editor.HeadlessVerifyRunner.RebuildFloor1LightingAndCaptureQA -logFile <log>`
- **Галерея чистых 1080p рендеров Этажа 1 (без героев):** `C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\Floor1_Lighting_Rerender_Showcase.md`

## Что уже сделано и зафиксировано на Этаже 1
- **1-й цокольный/уличный холл + техлестница** на 1-й этаж офиса.
- **Входной фасад 2026** из травертина («ЭНТРОПИК • ОФИС», бра, СКУД, открытый стеклянный проём).
- **Ресепшен и лобби:** пустая стойка из ореха и травертина, клавиатура/мышь/бейдж на стойке, коридор 76 см за стойкой, тёмный ковёр с бронзовым кантом, архивный стеллаж, доска, кофе-станция, стол с MacBook, служебные двери.
- **Западное и Восточное крылья Open-Space:** ровные CAD-столы из дымчатого ореха + бронзы, двойные мониторы, клавиатуры/мыши, наушники, эрго-кресла, приземлённые перегородки, линейные подвесы, панорама небоскрёбов на закате.
- **Северный лифтовый атриум:** исполнительный лифт, напольный медальон, фланговые стойки «СЕРВЕРНАЯ • NOC» и «ТЕХНИЧЕСКАЯ ЧАСТЬ» (без босса и энергощита).
- **Colab A100** (`00_GIGAMONSTER_3D_PIPELINE.ipynb`) отключён/на паузе. Сессию пользователя (`MiniMax H3 Character Swap.ipynb` / ComfyUI) не трогать.

## Накопленный вкус и ограничения (на будущее)
- Персонажи (на Этапе 2): чистый полустилизованный 3D (как *Firewatch / Dispatch*), сборка по частям, без AI-блобов и без процедурных Python-«шапочек» вместо волос.
- Все 3D-ассеты героев и бэкапы сохранены нетронутыми в `Assets/Models/Floor1_AAA/` и `3D_Handoff_Floor1/09_stage_d_rigged/`.
