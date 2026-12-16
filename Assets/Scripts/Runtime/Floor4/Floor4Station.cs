using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using TMPro;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public enum Floor4StationKind { Briefing, LeakIntake, BiometricKey, Polygraph, LaserNode, Coffee, ToolSupply, BossStart, VerdictSeal, VerdictPublish, Exit, UpgradeTerminal, AuditTerminal, EvidenceReplay, DutyPhone }
    public sealed class Floor4Station : MonoBehaviour, IInteractable, IElectrifiable
    {
        public Floor4StationKind Kind;
        public int Index;
        public HowToVibeCoder.Narrative.LunEmergencyExitPresentation ExitPresentation;
        private GameObject _fileStamp;
        private bool _hiddenAfterCollection;
        private MeshRenderer _statusLens;
        private int _lensSlot;
        private MaterialPropertyBlock _lensTint;
        private Color _lastSignal;
        private bool _searchedForLens;
        private readonly StationPromptRing _promptRing = new();
        private static readonly Color ReadyInk = new(.06f, .84f, .54f);
        private static readonly Color LockedInk = new(.96f, .35f, .045f);
        private static readonly Color RecordedInk = new(.09f, .25f, .32f);

        private void Start() => RefreshConsumedState();
        private void OnDisable() => _promptRing.Hide();

        private void BindStatusLens()
        {
            _searchedForLens = true;
            string propName = Kind switch
            {
                Floor4StationKind.AuditTerminal when (uint)Index < 3 => "audit_terminal_" + Index,
                Floor4StationKind.BiometricKey when (uint)Index < 2 => "f4_biometric_reader",
                Floor4StationKind.Polygraph => "f4_polygraph",
                Floor4StationKind.UpgradeTerminal => "upgrade_terminal",
                _ => null
            };
            if (propName == null || !transform.parent) return;
            // Interaction triggers stand beside the CAD props; the nearest polygraph is 1 m away.
            string lensName = Kind == Floor4StationKind.BiometricKey ? "Cryogenic status" : "Reactor ceramic channels";
            foreach (Transform prop in transform.parent)
            {
                if (prop.name != propName || (prop.position - transform.position).sqrMagnitude > 1.21f) continue;
                foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>())
                {
                    int slot = System.Array.FindIndex(renderer.sharedMaterials,
                        m => m && m.name.StartsWith(lensName, System.StringComparison.Ordinal));
                    if (slot < 0) continue;
                    _statusLens = renderer;
                    _lensSlot = slot;
                    _lensTint = new MaterialPropertyBlock();
                    return;
                }
            }
        }

        private void LateUpdate()
        {
            var director = Floor4Director.Instance;
            if (!director)
            {
                _promptRing.Hide();
                return;
            }
            Color ink = StatusInk(director);
            bool focused = _promptRing.UpdateFor(this, Color.Lerp(ink, Color.white, .35f));
            if (!_statusLens) return;

            // Aimed lenses lift slightly without losing their ready, locked or filed hue.
            Color target = focused ? Color.Lerp(ink, Color.white, .14f) : ink;
            if (_lastSignal.Equals(target)) return;
            Color signal = Color.Lerp(_lastSignal, target, 1f - Mathf.Exp(-11f * Time.deltaTime));
            Vector4 remaining = target - signal;
            ApplyLensSignal(remaining.sqrMagnitude < .000016f ? target : signal);
        }

        private Color StatusInk(Floor4Director director)
        {
            return Kind switch
            {
                Floor4StationKind.Briefing when director.Briefed => RecordedInk,
                Floor4StationKind.AuditTerminal when (director.AuditMask & (1 << Index)) != 0 => RecordedInk,
                Floor4StationKind.BiometricKey when (director.KeyMask & (1 << Index)) != 0 => RecordedInk,
                Floor4StationKind.LaserNode when (director.LaserMask & (1 << Index)) != 0 => RecordedInk,
                Floor4StationKind.Polygraph when director.IdentityVerified => RecordedInk,
                Floor4StationKind.Polygraph when (director.KeyMask & 3) != 3 => LockedInk,
                Floor4StationKind.LeakIntake or Floor4StationKind.EvidenceReplay when director.LeaksSealed => RecordedInk,
                Floor4StationKind.LeakIntake or Floor4StationKind.EvidenceReplay when director.AuditMask != 7 => LockedInk,
                Floor4StationKind.BossStart when !director.ReadyForBoss => LockedInk,
                Floor4StationKind.VerdictSeal or Floor4StationKind.VerdictPublish when director.Verdict != 0 => RecordedInk,
                Floor4StationKind.VerdictSeal or Floor4StationKind.VerdictPublish when !director.Boss || !director.Boss.Defeated => LockedInk,
                Floor4StationKind.Exit when !director.Boss || !director.Boss.Defeated || director.Verdict == 0 => LockedInk,
                Floor4StationKind.ToolSupply when GameStateManager.Instance && GameStateManager.Instance.HasSolderingIron => RecordedInk,
                Floor4StationKind.Coffee or Floor4StationKind.UpgradeTerminal when director.BossActive => LockedInk,
                _ => ReadyInk
            };
        }

        private void ApplyLensSignal(Color signal)
        {
            if (!_statusLens || _lastSignal.Equals(signal)) return;
            _lastSignal = signal;
            _statusLens.GetPropertyBlock(_lensTint, _lensSlot);
            _lensTint.SetColor("_BaseColor", signal);
            _lensTint.SetColor("baseColorFactor", signal);
            _lensTint.SetColor("_EmissionColor", signal);
            _lensTint.SetColor("emissiveFactor", signal);
            _statusLens.SetPropertyBlock(_lensTint, _lensSlot);
        }

        public bool CanInteract()
        {
            var director = Floor4Director.Instance;
            var game = GameStateManager.Instance;
            if (!isActiveAndEnabled || !director || !game || game.CurrentScreen != GameScreen.Playing) return false;
            return Kind switch
            {
                Floor4StationKind.BiometricKey => (uint)Index < 2 && (director.KeyMask & (1 << Index)) == 0,
                Floor4StationKind.LaserNode or Floor4StationKind.AuditTerminal => (uint)Index < 3,
                Floor4StationKind.BossStart => director.Boss && !director.Boss.Active && !director.Boss.Defeated && !(director.Arena && director.Arena.IsClosing),
                _ => (uint)Kind <= (uint)Floor4StationKind.DutyPhone
            };
        }
        public string GetPromptText() => !CanInteract() ? string.Empty : Kind switch
        {
            Floor4StationKind.VerdictSeal or Floor4StationKind.VerdictPublish or Floor4StationKind.Exit
                when GameSaveSystem.HostOwnsCheckpoint => Floor4Director.HostExitHint,
            Floor4StationKind.DutyPhone when Floor4Director.Instance.Verdict != 0 =>
                LocalizationDB.T("[E] Узнать у дежурного, как там жабычи", "[E] Ask the duty desk about the frogs", "[E] 问问值班员，蛙怎么样了"),
            Floor4StationKind.DutyPhone => LocalizationDB.T("[E] Вызвать дежурного СБ", "[E] Call the SEC duty desk", "[E] 呼叫安保值班台"),
            Floor4StationKind.LaserNode when (Floor4Director.Instance.LaserMask & (1 << Index)) != 0 =>
                LocalizationDB.T("[E] Проверить отключённый лазерный узел", "[E] Check isolated laser node", "[E] 检查已断电的激光节点"),
            Floor4StationKind.VerdictSeal or Floor4StationKind.VerdictPublish when Floor4Director.Instance.Verdict != 0 =>
                LocalizationDB.T("[E] Сверить копию подписанного акта", "[E] Check the signed file copy", "[E] 核对已签署的报告副本"),
            Floor4StationKind.Exit when ExitPresentation && ExitPresentation.isActiveAndEnabled => ExitPresentation.Prompt,
            Floor4StationKind.Exit when !Floor4Director.Instance.Boss || !Floor4Director.Instance.Boss.Defeated || Floor4Director.Instance.Verdict == 0 =>
                LocalizationDB.T("[E] Проверить блокировку выхода", "[E] Check the exit lock", "[E] 检查出口门锁"),
            Floor4StationKind.UpgradeTerminal => GameStateManager.Instance.GetArsenalPrompt(Floor4Director.Instance.BossActive),
            Floor4StationKind.AuditTerminal when AuditFile.Enabled =>
                string.Format((Floor4Director.Instance.AuditMask & (1 << Index)) == 0
                    ? LocalizationDB.T("[E] Взять лист из журнала {0}", "[E] Take sheet from log {0}", "[E] 领取 {0} 号记录单")
                    : LocalizationDB.T("[E] Перечитать журнал {0}", "[E] Reread log {0}", "[E] 重读 {0} 号日志"), Index + 1),
            Floor4StationKind.AuditTerminal => string.Format(LocalizationDB.T("[E] Прочитать журнал аудита {0}", "[E] Read audit log {0}", "[E] 阅读审计日志 {0}"), Index + 1),
            Floor4StationKind.EvidenceReplay or Floor4StationKind.LeakIntake when Floor4Director.Instance.LeaksSealed =>
                LocalizationDB.T("[E] Проверить вывод аудита", "[E] Review the audit finding", "[E] 查看审计结论"),
            Floor4StationKind.EvidenceReplay or Floor4StationKind.LeakIntake
                when AuditFile.Enabled && Floor4Director.Instance.AuditMask != 7 =>
                LocalizationDB.T("[E] Узнать, какие записи нужны", "[E] Check which logs to collect", "[E] 查看需要的记录"),
            Floor4StationKind.EvidenceReplay when AuditFile.Enabled =>
                LocalizationDB.T("[E] Версия B: обед и ведомость по одному токену", "[E] B: one token for lunch and payroll", "[E] B：同一令牌领取午餐和工资表"),
            Floor4StationKind.LeakIntake when AuditFile.Enabled =>
                LocalizationDB.T("[E] Версия A: из сейфа украли личный ключ", "[E] A: a personal key was stolen from the safe", "[E] A：保险柜里的个人密钥被盗"),
            Floor4StationKind.EvidenceReplay => LocalizationDB.T("[E] Вывод: повтор сервисного токена", "[E] Conclusion: service-token replay", "[E] 结论：服务令牌重放"),
            Floor4StationKind.Briefing => LocalizationDB.T("[E] Виктория: допуск в архив NDA", "[E] Viktoria: NDA archive clearance", "[E] 维多利亚：保密档案室通行许可"),
            Floor4StationKind.LeakIntake => LocalizationDB.T("[E] Вывод: украдены личные ключи", "[E] Conclusion: personal keys were stolen", "[E] 结论：个人密钥被盗"),
            Floor4StationKind.BiometricKey when AuditFile.Enabled =>
                string.Format(LocalizationDB.T("[E] Забрать биоключ {0}", "[E] Take biometric key {0}", "[E] 取走 {0} 号密钥"), Index + 1),
            Floor4StationKind.BiometricKey => LocalizationDB.T("[E] Забрать биометрический ключ", "[E] Take biometric key", "[E] 取走生物密钥"),
            Floor4StationKind.Polygraph when Floor4Director.Instance.IdentityVerified =>
                Floor4Director.Instance.IdentityPrompt,
            Floor4StationKind.Polygraph when AuditFile.Enabled && Floor4Director.Instance.KeyMask == 3 =>
                LocalizationDB.T("[E] Вставить оба биоключа в полиграф", "[E] Insert both keys into the polygraph", "[E] 将两枚密钥插入测谎仪"),
            Floor4StationKind.Polygraph when AuditFile.Enabled =>
                LocalizationDB.T("[E] Узнать, где биоключи", "[E] Locate the missing keys", "[E] 查看缺少的密钥在哪里"),
            Floor4StationKind.Polygraph => LocalizationDB.T("[E] Пройти полиграф", "[E] Complete the polygraph", "[E] 进行测谎测试"),
            Floor4StationKind.LaserNode when AuditFile.Enabled && (Floor4Director.Instance.LaserMask & (1 << Index)) != 0 =>
                LocalizationDB.T("[E] Проверить отключённый узел", "[E] Check idle node", "[E] 查看已关闭的节点"),
            Floor4StationKind.LaserNode => LocalizationDB.T("[E] Обесточить лазерный узел", "[E] Disconnect laser node", "[E] 关闭激光节点"),
            Floor4StationKind.Coffee when Floor4Director.Instance.BossActive =>
                LocalizationDB.T("[E] Проверить запас станции", "[E] Check station supplies", "[E] 查看补给站库存"),
            Floor4StationKind.Coffee => LocalizationDB.T("[E] Выпить кофе и пополнить запас", "[E] Drink coffee and restock", "[E] 喝咖啡并补充库存"),
            Floor4StationKind.ToolSupply when GameStateManager.Instance.HasSolderingIron =>
                LocalizationDB.T("[E] Проверить запас инструментов", "[E] Check tool supply", "[E] 查看工具库存"),
            Floor4StationKind.ToolSupply => LocalizationDB.T("[E] Взять сервисный паяльник", "[E] Take service soldering iron"),
            Floor4StationKind.BossStart => LocalizationDB.T("[E] Открыть архив NDA", "[E] Open NDA archive"),
            Floor4StationKind.VerdictSeal or Floor4StationKind.VerdictPublish
                when !Floor4Director.Instance.Boss || !Floor4Director.Instance.Boss.Defeated =>
                LocalizationDB.T("[E] Проверить условия подписи", "[E] Check signing requirements", "[E] 查看签署条件"),
            Floor4StationKind.VerdictSeal or Floor4StationKind.VerdictPublish
                when FactoryShare.HasCopy(GameStateManager.Instance) =>
                FactoryShare.SignPrompt(Kind == Floor4StationKind.VerdictSeal),
            Floor4StationKind.VerdictSeal => LocalizationDB.T("[E] Опечатать архив и подписать акт", "[E] Seal the archive and sign the report"),
            Floor4StationKind.VerdictPublish => LocalizationDB.T("[E] Передать архив на внутренний аудит", "[E] Release archive for internal audit"),
            Floor4StationKind.Exit => LocalizationDB.T("[E] Забрать пропуск: завершить этаж 4", "[E] Collect pass: complete floor 4"),
            _ => string.Empty
        };
        internal static bool IsTeamTask(Floor4StationKind kind) => kind is Floor4StationKind.Briefing
            or Floor4StationKind.AuditTerminal or Floor4StationKind.BiometricKey or Floor4StationKind.Polygraph
            or Floor4StationKind.LaserNode or Floor4StationKind.EvidenceReplay;

        // Once a task is complete, replaying its explanation is local and never pays again.
        internal bool CanAdvance(Floor4Director director) => Kind switch
        {
            Floor4StationKind.Briefing => !director.Briefed,
            Floor4StationKind.AuditTerminal => (director.AuditMask & (1 << Index)) == 0,
            Floor4StationKind.BiometricKey => (director.KeyMask & (1 << Index)) == 0,
            Floor4StationKind.LaserNode => (director.LaserMask & (1 << Index)) == 0,
            Floor4StationKind.Polygraph => director.KeyMask == 3 && !director.IdentityVerified,
            Floor4StationKind.EvidenceReplay => director.AuditMask == 7 && !director.LeaksSealed,
            _ => false
        };

        private bool RequestTeamTask(Floor4Director director)
        {
            var room = LanCoopSession.Instance;
            if (!CanAdvance(director)) return false;
            if (GameSaveSystem.DetachedGuest)
            {
                GameStateManager.Instance.RequestBanner(GameSaveSystem.DisconnectedHint, 4f);
                return true;
            }
            if (!room || room.Role != CoopRole.Guest) return false;
            room.RequestSecurityTask(this);
            // Unconfirmed sheets do not belong in the guest's notebook.
            if (Kind == Floor4StationKind.AuditTerminal && !AuditFile.Enabled) Floor4Director.ShowLog(Index);
            if (Kind == Floor4StationKind.Briefing) Floor4Director.ShowBriefing();
            return true;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            var d = Floor4Director.Instance;
            if (interactor && PlayerFPSController.Instance && interactor == PlayerFPSController.Instance.gameObject &&
                UI.GameUIManager.AuditCoversInput(GameStateManager.Instance)) return;
            if (d.HasHostReport || d.Finished || RequestTeamTask(d)) return;
            switch (Kind)
            {
                case Floor4StationKind.DutyPhone: d.CallDutyDesk(); break;
                case Floor4StationKind.UpgradeTerminal:
                    GameStateManager.Instance.OpenArsenal(d.BossActive);
                    break;
                case Floor4StationKind.AuditTerminal: d.ReadAuditTerminal(Index); break;
                case Floor4StationKind.EvidenceReplay: d.ChooseEvidence(2); break;
                case Floor4StationKind.Briefing: d.Briefing(); break;
                case Floor4StationKind.LeakIntake: d.SubmitFrogs(); break;
                case Floor4StationKind.BiometricKey: if (d.CollectKey(Index)) RefreshConsumedState(); break;
                case Floor4StationKind.Polygraph: d.VerifyIdentity(); break;
                case Floor4StationKind.LaserNode:
                    d.DisableLaser(Index);
                    GameStateManager.Instance.RequestBanner(LocalizationDB.T("Питание снято. Лучи этого узла погашены.", "Power isolated. This node's beams are off.", "电源已隔离，此节点的光束已关闭。"), 3f);
                    break;
                case Floor4StationKind.Coffee: 
                    if (d.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Запас станции закрыт на время боя. Используй кофе, который уже взял.", "Station supplies are locked during combat. Use the coffee you already carry."), 3f); break; }
                    if (PlayerFPSController.Instance) PlayerFPSController.Instance.Health = PlayerFPSController.Instance.MaxHealth;
                    if (GameStateManager.Instance) GameStateManager.Instance.CoffeeCharges = GameStateManager.Instance.MaxCoffeeCharges;
                    if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("coffee_sip");
                    break;
                case Floor4StationKind.ToolSupply:
                    var game = GameStateManager.Instance;
                    if (game.HasSolderingIron)
                        game.RequestBanner(LocalizationDB.T("Паяльник уже в снаряжении.", "The soldering iron is already in your loadout.", "装备中已有电烙铁。"), 3f);
                    else game.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
                    break;
                case Floor4StationKind.BossStart: d.BeginBoss(); break;
                case Floor4StationKind.VerdictSeal: d.SignVerdict(1); RefreshConsumedState(); break;
                case Floor4StationKind.VerdictPublish: d.SignVerdict(2); RefreshConsumedState(); break;
                case Floor4StationKind.Exit:
                    if (!GameSaveSystem.HostOwnsCheckpoint && ExitPresentation && ExitPresentation.isActiveAndEnabled)
                        ExitPresentation.RequestExit(d);
                    else d.CompleteFloor();
                    break;
            }
        }
        public void Electrify(float duration)
        {
            if (Kind == Floor4StationKind.LaserNode && CanInteract() && !RequestTeamTask(Floor4Director.Instance))
                Floor4Director.Instance.DisableLaser(Index);
        }
        public void RefreshConsumedState()
        {
            var director = Floor4Director.Instance;
            if (!director) return;
            if (!_searchedForLens) BindStatusLens();
            // A collected reader's lamp lives on a sibling: settle it before hiding the trigger.
            ApplyLensSignal(StatusInk(director));
            if (Kind == Floor4StationKind.BiometricKey && (uint)Index < 2)
            {
                bool collected = (director.KeyMask & (1 << Index)) != 0;
                if (collected && gameObject.activeSelf)
                {
                    _hiddenAfterCollection = true;
                    gameObject.SetActive(false);
                }
                else if (!collected && _hiddenAfterCollection)
                {
                    _hiddenAfterCollection = false;
                    gameObject.SetActive(true);
                }
                return;
            }
            if (Kind != Floor4StationKind.VerdictSeal && Kind != Floor4StationKind.VerdictPublish) return;
            bool signedHere = director.Verdict == (Kind == Floor4StationKind.VerdictSeal ? 1 : 2);
            if (signedHere && !_fileStamp) _fileStamp = StampPrintedAgreement();
            if (_fileStamp) _fileStamp.SetActive(signedHere);
        }

        private GameObject StampPrintedAgreement()
        {
            // The interaction box and the CAD lectern are siblings, not the same
            // pivot. Put ink on the actual paper submesh rather than above the HUD hitbox.
            if (!transform.parent) return null;
            foreach (Transform prop in transform.parent)
            {
                if (prop.name != "f4_contract_lectern" || (prop.position - transform.position).sqrMagnitude > .04f) continue;
                SecurityFixtures.FitRecord(prop);
                foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
                    int slot = System.Array.FindIndex(renderer.sharedMaterials,
                        m => m && (m.name == SecurityFixtures.ReportStock ||
                                   m.name.StartsWith("Printed agreement", System.StringComparison.Ordinal)));
                    if (slot < 0 || slot >= filter.sharedMesh.subMeshCount) continue;
                    var mesh = filter.sharedMesh;
                    Bounds face = mesh.GetSubMesh(slot).bounds;
                    if (mesh.isReadable)
                    {
                        // The fitted paper has moved, but the imported submesh
                        // descriptor still contains the original print bounds.
                        var ids = mesh.GetIndices(slot);
                        if (ids.Length == 0) continue;
                        var vertices = mesh.vertices;
                        face = new Bounds(vertices[ids[0]], Vector3.zero);
                        foreach (int i in ids) face.Encapsulate(vertices[i]);
                    }
                    var stamp = new GameObject("SEC file stamp", typeof(RectTransform), typeof(TextMeshPro));
                    var ink = stamp.GetComponent<TextMeshPro>();
                    ink.transform.SetParent(renderer.transform, false);
                    ink.transform.localPosition = new Vector3(face.center.x, face.max.y + .001f, face.center.z - face.size.z * .28f);
                    ink.transform.localRotation = Quaternion.Euler(90f, -8f, 0f);
                    ink.rectTransform.sizeDelta = new Vector2(.19f, .045f);
                    ink.alignment = TextAlignmentOptions.Center;
                    ink.isOrthographic = false;
                    ink.fontSize = .26f;
                    ink.color = new Color32(123, 32, 48, 255);
                    ink.text = Kind == Floor4StationKind.VerdictSeal ? "SEC / 01" : "SEC / 02";
                    return stamp;
                }
            }
            return null;
        }
    }
}
