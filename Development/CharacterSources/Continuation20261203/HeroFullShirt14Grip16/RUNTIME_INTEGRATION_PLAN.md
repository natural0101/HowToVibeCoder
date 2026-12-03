# План интеграции героя: read-only аудит 2026-12-03

## Граница готовности

Root принял два свежих ракурса V16. Это проверенный визуальный кандидат, ещё не установленная модель. Рабочая основа — `Neutral/Hero_FullShirt14.glb`, нейтральная поза,49костей/33семантических модуля/39glTF primitives. Поза дробовика — отдельный профиль. Animated GLB служит переносимой контрольной позой; статический posedGLB не должен заменять героя.

## Проверенное текущее подключение

| Участок | Наблюдение | Следствие |
|---|---|---|
| `GameAssetRegistry.cs:164`, `:279` | Получает prefab по scoped/base key, JSON через ConfigEntries | Формат реестра менять не требуется. Профиль хранить как TextAsset |
| `RuntimeModelLoader.cs:95` | Сначала registry, затем Resources, затем условный GLTFASTdisk fallback; сбрасывает корень экземпляра в identity | Надёжный standalone путь — prefab в registry. Не рассчитывать на доступ к Development или disk fallback |
| `GameAssetRegistryBuilder.cs:81`, `:149`, `:538` | Hero включается автоматически, glb приоритетнее prefab/fbx; Config сканируется только на верхнем уровне | JSON должен лежать непосредственно в `Assets/Config`. Prefab-wrapper с тем же basename проиграет GLB при rebuild |
| `Assets/Resources/GameAssetRegistry.asset:16` | Ключи Hero/Hero90s_Unity и Hero90s_Unity указывают на текущий импорт | Сохранение basename уменьшает область интеграции; после reimport проверить валидный root fileID |
| `LanCoopSession.cs:1193` | RemotePartnerAvatar загружает Hero90s_Unity, иначе char_partner_90s, иначе capsule | Успех fallback не является успехом нового героя |
| `LanCoopSession.cs:1220–1239` | Находит4кости рук, spine/head/rightHand и3сокета | Имена кандидата совместимы, но нет кеша36костей обеих рук/кистей/пальцев |
| `LanCoopSession.cs:1566–1638` | Каждый Update пишет простые Euler targets в4кости рук, spine/head; нет fingers и left support | Такой Update перезапишет принятую позу. Нужен один владелец pose outputs |
| `LanCoopSession.cs:1675–1691` | Монтирует shotgun в Socket_Weapon_R с localPosition0, yaw180°, scale0.88 | Это другая геометрия хвата. Принятый профиль требует отдельной калибровки сокета и scale1 |
| `CharacterWardrobeStage.cs:116`, `:448` | Тот же герой используется в гардеробе; материал обновляется через GameAppearance | Обязательна отдельная проверка neutral full-body/поворота/аксессуаров, без shotgun pose по умолчанию |
| `GameAppearance.cs:290–355` | Тонирует по именам материалов через PropertyBlock; Mat_Hero_Shirt принудительно получает(.95,.94,.91) | Имена материалов сохранены, но default shirt runtime отличается от Blender(.82,.80,.73); проверить фактический вид и outfit swaps |
| `WeaponSystem.cs:144–161` | FPSиспользует отдельные fps_hands_* и отдельное оружие | Эта интеграция не исправляет автоматически FPSруки. Не подменять FPSмодель целым персонажем |

Точные хеши прочитанных источников — `RUNTIME_SOURCE_AUDIT.json`. Код, Assets и Unity этим аудитом не изменялись.

## Последовательность изменения для root

1. Сохранить rollback текущего Hero90s_Unity.glb и его.meta/registry reference. Поставить **нейтральный** V14GLB в существующий canonical asset path с прежним.metaGUID; не импортировать рядом все rejected/animated/checkpoint assets. Проверить импорт:49уникальных joint names,33module nodes,39primitives, корректные material slots/UV/skin, ни одного SOURCE_/REF_/weapon mesh в runtime-модели. Root prefab fileID после импорта может потребовать обновления через registry builder.
2. Добавить компактный runtime DTOпрофиля в `Assets/Config/hero_shotgun_grip_v16.json`: version, modelidentity, weapon enum, ordered upper-body bone deltas, socket mount position/quaternion/scale. Взять49exporter-derived дельт из архивного профиля; сохранить только нужные runtime-поля, без QAпутей/хешей скриншотов. Registry уже умеет TextAsset; scoped runtime API в GameAssetRegistry/RuntimeModelLoader менять не нужно.
3. Новый ограниченный компонент, например `HeroWeaponPoseDriver`, кеширует49имён/neutral local TRS один раз и валидирует36upper-body bones:2upperarms+2forearms+2hands+30fingerbones. Проверить joint uniqueness и binding всех renderer bones к одному skeleton. Конкретный quaternion target: `restLocalRotation * rotationDeltaUnity`. Эти дельты уже преобразованы exporter/glTFast; повторно отражать их оси нельзя.
4. В `RemotePartnerAvatar.Initialize` после инстанцирования подключить/инициализировать driver, сохранив collider, sockets, cosmetics и nameplate. Не запускать одновременно legacy Animation/Animator с контрольной Shotgunaction и procedural driver. Нейтральная модель не имеет active action; V15показал, почему два владельца позы ломают сохранённый результат.
5. В `SwapWeapon(SawedOff)` использовать проверенный профильный mount и scale1; для остальных weapons оставить существующие пути до их собственной приёмки. Не применять старые yaw180/0.88 поверх нового mount. См. `runtime_mount_proposal.json`: это вычисленная из реальной glTFиерархии калибровка, обязательна Unityreadback до принятия.
6. В `UpdateArticulatedEmoteAndAim` сделать явную ветку `SawedOff && !IsDowned && !IsCarriedByLocal && ActiveEmote==None`. Она применяет профиль обеих рук и пальцев; старые четыре armEulerwrites в этой ветке исключить. Для aim/recoil сначала добавить общий upper-body transform через spine/chest, чтобы обе руки и weapon как childRightHand двигались согласованно. Не вращать только правую руку: левая потеряет цевьё. Если позже требуется независимое наведение, два wrist targets должны выводиться из одного weapon frame и решаться two-boneIK с неизменными длинами и сохранённым elbow pole.
7. При выходе из shotgunветки восстанавливать neutral wrists/fingers, затем применять existing downed/emote/прочие targets. Сохранить smoothing и существующие приоритеты downed/carry/emote. Профиль не должен каждый кадр сбрасывать leg/spine/head animation всем49костям; это библиотека дельт, а не обязательный overwrite полного скелета. Для нейтральных пальцев явный reset нужен: старый код их вообще не трогает.
8. PacketDTOуже передаёт weapon/pitch/yaw/downed. Для статического deterministic profile дополнительная передача49quaternions не нужна. Fire/recoil при добавлении должен синхронизироваться существующим fired/stateсобытием, а не случайным локальным offset.
9. Пересобрать registry после нужных импортов, проверить новый prefab и ConfigEntries через GetModel/GetConfigText в boundedEditor. Проверить сохранность всех33modules, named sockets и material mappings. Не объединять meshes ради старого ожидания одного renderer. Реальное число Unityrenderer/materialsections получить после импорта, а не принимать33за drawcalls.

## Точная предварительная калибровка shotgun

В координатах корня героя принятый weapon frame:position(0.04,1.30,0.16), yaw180°, scale1. Это восстановлено из Blender через glTF→Unity, не выбрано визуально заново.

Для **экспортированной V16позы** относительно текущего `Socket_Weapon_R` вычислено:

```text
localPosition = (0.045831378, -0.032166270, -0.055714641)
localRotation xyzw = (0.212846007, 0.071757940, -0.295071132, 0.928698230)
localScale = (1, 1, 1)
```

Reconstruction matrix error4.38e-7. `inspect_runtime_mount.py` читает animatedGLB TRS+action и преобразует actualsocket hierarchy. Root должен сверить фактическую Unityматрицу model/Socket/weapon при применённом профиле, потому что дополнительные import/prefab wrappers могут изменить basis. Нельзя исправлять несовпадение масштабированием оружия «на глаз».

## Проверки приёмки

- Сначала импорт и один stationarySawedOff на ровном полу,2ракурса+full-body. В readback:49bones,33modules,39primitive-derived sections учтены, all requiredbones найдены, no SOURCE/REFvisible, exact weapon mount, обе руки касаются цевья без новых прорывов одежды. Root показывает свежие реальные пиксели после последней правки.
- Руки остаются на оружии при pitch(-45,0,+45), yaw, движении/остановке и отдаче. Затем shotgun→barehands→shotgun, Uzi, net, belt, solder, emotes, downed/revive и carry/release: пальцы сбрасываются, нет shotgunpose leakage, existinginteraction/collider не ломается.
- Гардероб:neutralfront/back/profile, поворот, skin/outfit/eyes, hats/eyewear; shirt/pockets/buttons/trousers не окрашиваются случайно. Проверить физический collar и сохранённые одежные швы в новой позе; действие GameAppearance на белизну shirt принять по runtimeкадру.
- Реальная LANhost/guest пара:выбранное оружие/поза/aim/fire/downed/revive/carry видны с другой стороны;3дополнительных героя не ломают framebudget. Compile и один localpreview этого не доказывают.
- Сверить MOD-09 через существующий ModelReviewValidator:actual-format texturepayload≤12MiB, фактические skin/material/renderercosts, bounds/culling и shoulder/hem deformation. 136302triangles — характеристика кандидата, не доказательство допустимой производительности.
- Затем точный новый Windows EXE с registry+JSON, тот же затронутый LAN/wardrobe/weapon сценарий и freshpixels. Установщик — отдельный smokecheck. Только после этого status runtime/standalonePASS; публикация релиза не входит в эту передачу.
