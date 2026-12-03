# Изолированная QA сценария Луна

`launch-fixture.cs` выполняется root через Pipeline execute file в disposable Play. Не копировать в Assets. Fixture намеренно загружает F2/F3/F4/F1, выставляет prereq через public fields/RestoreState, вызывает публичные Interact/RepairPower/SignVerdict/LoadNow/StartNewShift и RestoreSavedPose. Это НЕ genuine input, не навигационная/боевая приёмка и не замена живому E-ray и проходу.

До первого теста сохраняет owner save/json/bak/tmp в память + копии owner-backup в fixture output; на PASS/FAIL/Stop/OnDestroy восстанавливает точные байты, возвращает language key и исходный language. Остальные prefs не меняет. Во время теста действительные SaveNow/LoadNow перезаписывают только backed save. На аварийное убийствоEditor память не полагаться: owner-backup файлы оставлены для root. Play остановить только после finalreport или штатногоStop. После запуска исходный runtime world не восстанавливается — это disposable QA, в конце остаётся новаяF1.

Контроль: `LunNarrativeFixture.Instance.report` / `.../fixture_run_20261203/report.json`; остановка `LunNarrativeFixture.Instance.Stop()`. Обычно~90–130с; globalwatchdog240с. Runner исполняет Coroutine через свой stack, ловит исключение на любом шаге, сохраняет report и восстанавливает save.

Проверяет: terminal separate+cooldown+повтор+menu; RU/EN/ZH; отсутствие награды; F3 prereq/success/once/unknown; две реальные F4 leaf references; boss/verdict gates; обаverdict reward1800 ровноодинраз; known+unknown introduction; keyspam; реально изменяющиеся door transforms+enabled moved colliders; pause; обычный fixture-переход за плоскость двери→спасибо→один OnCompleted; explicitrepeatEskip; настоящий SaveNow+LoadNow Finished/midDialogue/open; disabled/missingpresenter/leaf/director fallback; долгийdoor openingwatchdog; настоящий NewGame reset.

Снимки mid/open являются fixture screenshots и подписаны соответственно. Позы перемещены RestoreSavedPose — это НЕ доказательство collision walkability. Native movement/aim/E, bitmap UVvisual, отсутствие пересечения мебели, standalonebuild и music/performance — root проверяет отдельно.

Портретное aspect исправление separately: apply_portrait_aspect.py (--apply), затем ApplyPortrait(existingTerminal) или rebuild. .303×.203m screen, image1672×941: centralUVcrop scaleX.84004 offsetX.07998. Roslyn проверяет и этотhelper вместе сfixture.
