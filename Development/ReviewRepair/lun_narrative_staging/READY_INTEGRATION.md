# Лун — полный integration staging

Готово к root-only применению. `python -X utf8 apply_integration.py` проверяет все12 контекстов до первой записи; `--apply` сохраняет preapply_backup и меняет5 исходников, добавляет4. Runtime+Editor Roslyn PASS. Unity/Player ребёнком не запускались. Native acceptance ещё OPEN.

## Поведение
- F2: новый маленький CAD laptop на левом участке реального ресепшена (-13.25,1.095,9.82), отдельный trigger и LunReserveTerminal. Существующий interview laptop не затронут. E→3 реплики, повтор через12с→короткое «Я здесь. Рассказывай». В бою недоступен. Контракт UI: `[E]` добавляет IInteractable, локализованный TerminalPrompt без управляющей клавиши; UI сам разбирает префикс в keycap.
- F3: подсказка II/III/I только после успешного исходного RepairPower и только знакомому с Луном. Quest/reward/valves неизменны.
- F4: прямые ссылки именно на exit cabin, station и director. После существующих Boss.Defeated+Verdict E запускает отказ поддержки+ответ Луна. Две настоящие створки вместе с дочерними коллайдерами разъезжаются за2с после9.5с речи. Никогда не выключает коллайдер закрытой двери. Реплика «Открыто» после замера конечных позиций. Проход за плоскость двери либо E после открытия завершает текущий CompleteFloor один раз после финального спасибо (6.3с после открытия). Повтор E во время разговора/движения — явный skip: открывает реальные створки и завершает сразу.
- Idle reload с ExitOpened восстанавливает открытые створки, обычный выход без повторного текста/задержки. Reload на середине без ExitOpened снова доступен; CorporateDenial подавляет лишь повтор разговора, не доступ. ResetAfterLoad возвращает presentation state. Finished/деньги/награды пишет только прежний director.
- Missing/disabled presenter использует исходный CompleteFloor из station; missing door refs/20с opening watchdog — fallback с диагностикой. Missing director ref восстанавливается из вызвавшей station. Вне Playing presenter не тикает.

## Портрет / UI, root
`Assets/Textures/Narrative/lun-portrait.png`: чистый landscape portrait для screen (текущая embedded screen примерно1.5:1). Материал заменяется только на новом laptop, исходный GLB/imported materials не мутируют, billboard/quad/primitive dragon не создаются. При отсутствующей картинке предупреждение: old screen остаётся, это НЕ visual acceptance. Root генерирует настоящий approved portrait, rebuild F2.

GameUIManager не изменён. Его текущий `_bannerTimer` тикает даже на Pause/Shop. Для корректной остановки субтитров root должен ограничить этот timer подходящим состоянием меню (presenter уже остановлен). Для финального receipt при желании использовать LunNarrative.FinaleReceipt только при StoryBeatsMask&ExitOpened !=0. Само спасибо воспроизводится до обычного Victory; skip намеренно сокращает речь.

## Native acceptance (root, ещё не выполнено)
1. F2 свободный E-ray из клиентской стороны стойки, правильный экран/ориентация/изображение, никакого z-fighting/пересечения бумаг/лампы; при необходимости скорректировать только новый терминал.
2. F2 first/repeat/RU+EN+ZH, без интерференции brief/intake/interview и боевых баннеров.
3. F3 успешное питание с/без знакомства, повторRepairPower без повторного Луна, II/III/I остаётся собственным вводом игрока.
4. F4 оба вердикта: прежние prereq блокируют, награда1800 ровно одна. Пропущенный F2 имеет самостоятельную реплику знакомства.
5. Снять реальные створки/коллайдеры closed/mid/open; обычный проход через существующий проём→спасибо→Victory/сохранение/OnCompleted ровно один раз.
6. ПовторE skip, ранний key-spam debounce, Pause до/во время/после движения, reload на трёх фазах и готовогоFinished.
7. Disabled presenter, missing leaf, отсутствующий optional terminal portrait: победа не softlock; missing door не выставляет ExitOpened.
8. New Game послеFinished сбрасывает StoryBeatsMask через перезагрузкуFloor1; старые save без новыхbits работают.

## Ограничения
Это полный compiled код, но физический проход и терминал ещё не проверены в Unity. Длительности banner и presenter согласованы для обычной очереди; прерывающие системные сообщения и меню требуют живой проверки. Root остаётся владельцем сцен, UI, аудио и окончательной визуальной приёмки.
