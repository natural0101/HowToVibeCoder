using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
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
        private void Start() => RefreshConsumedState();
        public bool CanInteract() => Floor4Director.Instance && GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing;
        public string GetPromptText() => Kind switch
        {
            Floor4StationKind.DutyPhone => LocalizationDB.T("[E] Вызвать дежурного СБ", "[E] Call the SEC duty desk", "[E] 呼叫安保值班台"),
            Floor4StationKind.LaserNode when Floor4Director.Instance && (Floor4Director.Instance.LaserMask & (1 << Index)) != 0 =>
                LocalizationDB.T("[E] Проверить отключённый лазерный узел", "[E] Check isolated laser node", "[E] 检查已断电的激光节点"),
            Floor4StationKind.VerdictSeal or Floor4StationKind.VerdictPublish when Floor4Director.Instance && Floor4Director.Instance.Verdict != 0 =>
                LocalizationDB.T("[E] Сверить копию подписанного акта", "[E] Check the signed file copy", "[E] 核对已签署的报告副本"),
            Floor4StationKind.Exit when ExitPresentation && ExitPresentation.isActiveAndEnabled => ExitPresentation.Prompt,
            Floor4StationKind.UpgradeTerminal => LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级"),
            Floor4StationKind.AuditTerminal => string.Format(LocalizationDB.T("[E] Прочитать журнал аудита {0}", "[E] Read audit log {0}", "[E] 阅读审计日志 {0}"), Index + 1),
            Floor4StationKind.EvidenceReplay => LocalizationDB.T("[E] Вывод: повтор сервисного токена", "[E] Conclusion: service-token replay", "[E] 结论：服务令牌重放"),
            Floor4StationKind.Briefing => LocalizationDB.T("[E] Виктория: допуск в архив NDA", "[E] Viktoria: NDA archive clearance"),
            Floor4StationKind.LeakIntake => LocalizationDB.T("[E] Вывод: украдены личные ключи", "[E] Conclusion: personal keys were stolen", "[E] 结论：个人密钥被盗"),
            Floor4StationKind.BiometricKey => LocalizationDB.T("[E] Забрать биометрический ключ", "[E] Take biometric key"),
            Floor4StationKind.Polygraph => LocalizationDB.T("[E] Пройти полиграф", "[E] Complete the polygraph"),
            Floor4StationKind.LaserNode => LocalizationDB.T("[E] Обесточить лазерный узел", "[E] Disconnect laser node"),
            Floor4StationKind.Coffee => LocalizationDB.T("[E] Медстанция: здоровье и кофе", "[E] Medical station: health and coffee"),
            Floor4StationKind.ToolSupply => LocalizationDB.T("[E] Взять сервисный паяльник", "[E] Take service soldering iron"),
            Floor4StationKind.BossStart => LocalizationDB.T("[E] Открыть архив NDA", "[E] Open NDA archive"),
            Floor4StationKind.VerdictSeal => LocalizationDB.T("[E] Опечатать архив и подписать акт", "[E] Seal the archive and sign the report"),
            Floor4StationKind.VerdictPublish => LocalizationDB.T("[E] Передать архив на внутренний аудит", "[E] Release archive for internal audit"),
            _ => LocalizationDB.T("[E] Забрать пропуск: завершить этаж 4", "[E] Collect pass: complete floor 4")
        };
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            var d = Floor4Director.Instance;
            switch (Kind)
            {
                case Floor4StationKind.DutyPhone: d.CallDutyDesk(); break;
                case Floor4StationKind.UpgradeTerminal:
                    if (d.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Арсенал закрыт на время боя.", "The arsenal is locked during combat.", "战斗期间军械库关闭。"), 3f); break; }
                    GameStateManager.Instance.SetScreen(GameScreen.Shop); break;
                case Floor4StationKind.AuditTerminal: d.ReadAuditTerminal(Index); break;
                case Floor4StationKind.EvidenceReplay: d.ChooseEvidence(2); break;
                case Floor4StationKind.Briefing: d.Briefing(); break;
                case Floor4StationKind.LeakIntake: d.SubmitFrogs(); break;
                case Floor4StationKind.BiometricKey: if (d.CollectKey(Index)) gameObject.SetActive(false); break;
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
                case Floor4StationKind.ToolSupply: GameStateManager.Instance.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron; break;
                case Floor4StationKind.BossStart: d.BeginBoss(); break;
                case Floor4StationKind.VerdictSeal: d.SignVerdict(1); RefreshConsumedState(); break;
                case Floor4StationKind.VerdictPublish: d.SignVerdict(2); RefreshConsumedState(); break;
                case Floor4StationKind.Exit:
                    if (ExitPresentation && ExitPresentation.isActiveAndEnabled) ExitPresentation.RequestExit(d);
                    else d.CompleteFloor();
                    break;
            }
        }
        public void Electrify(float duration) { if (Kind == Floor4StationKind.LaserNode) Floor4Director.Instance?.DisableLaser(Index); }
        public void RefreshConsumedState()
        {
            var director = Floor4Director.Instance;
            if (!director) return;
            if (Kind == Floor4StationKind.BiometricKey && (director.KeyMask & (1 << Index)) != 0) gameObject.SetActive(false);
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
                foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
                    int slot = System.Array.FindIndex(renderer.sharedMaterials,
                        m => m && m.name.StartsWith("Printed agreement", System.StringComparison.Ordinal));
                    if (slot < 0 || slot >= filter.sharedMesh.subMeshCount) continue;
                    Bounds face = filter.sharedMesh.GetSubMesh(slot).bounds;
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
