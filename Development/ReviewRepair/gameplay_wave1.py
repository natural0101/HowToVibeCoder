from pathlib import Path
root=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Scripts\Runtime')
def edit(path, replacements):
 p=root/path;s=p.read_text(encoding='utf-8-sig')
 for old,new in replacements:
  assert s.count(old)==1,(path,old[:90],s.count(old))
  s=s.replace(old,new)
 p.write_text(s,encoding='utf-8')

edit('Floor2/HRDirectorBoss.cs',[
 ('private bool _initialized;','private bool _initialized;\n        private DepartmentBossPresentation _presentation;'),
 ('            if (CeilingHatch && !Active && !Defeated) { if (VisualRoot) VisualRoot.localPosition = _visualRest + Vector3.up * CeilingParkHeight; if (_bodyCollider) _bodyCollider.enabled = false; }\n',''),
 ('_laser.positionCount = 2; _laser.startWidth = .018f; _laser.endWidth = .008f; _laser.enabled = false;','_laser.positionCount = 2; _laser.startWidth = .018f; _laser.endWidth = .008f; _laser.enabled = false;\n            _presentation = new DepartmentBossPresentation(transform, VisualRoot);\n            if (CeilingHatch && !Active && !Defeated) Park();'),
 ('Initialize(); Active = true; _intro = 3.2f;', 'Initialize(); _presentation.Restore(); Active = true; _intro = 3.2f;'),
 ('            var gsm = GameStateManager.Instance;\n            if (!gsm', '            if (Defeated) { _presentation?.Tick(Time.deltaTime); return; }\n            var gsm = GameStateManager.Instance;\n            if (!gsm'),
 ('Defeated = true; Active = false; if (_laser) _laser.enabled = false;', 'Defeated = true; Active = false; if (_laser) _laser.enabled = false;\n                _presentation.PowerDown();'),
 ('        public void ResetEncounter()\n        {\n            Active', '        private void Park()\n        {\n            if (VisualRoot) { VisualRoot.localPosition = _visualRest + Vector3.up * CeilingParkHeight; VisualRoot.gameObject.SetActive(false); }\n            _presentation.SetColliders(false);\n        }\n        public void ResetEncounter()\n        {\n            Initialize(); _presentation.Restore();\n            Active'),
 ('            if (_bodyCollider) _bodyCollider.enabled = !CeilingHatch;', '            if (CeilingHatch) Park();\n            else if (_bodyCollider) _bodyCollider.enabled = true;'),
 ('Initialize(); Active = saved.Active && !saved.Defeated;', 'Initialize(); _presentation.Restore(); Active = saved.Active && !saved.Defeated;'),
 ('            if (_intro > 0) AnimateEntrance();','            if (Defeated) { _intro = 0; _presentation.PowerDown(true); }\n            else if (_intro > 0) AnimateEntrance();'),
 ('if (_bodyCollider) _bodyCollider.enabled = !parked; }','if (_bodyCollider) _bodyCollider.enabled = !parked; if (parked) Park(); }')])

edit('Floor3/MinerLeviathanBoss.cs',[
 ('private MaterialPropertyBlock _coreBlock;', 'private MaterialPropertyBlock _coreBlock;\n        private DepartmentBossPresentation _presentation;\n        private const float ParkDepth = 3.7f;'),
 ('            _coreBlock = new MaterialPropertyBlock();', '            _coreBlock = new MaterialPropertyBlock();\n            _presentation = new DepartmentBossPresentation(transform, VisualRoot);\n            if (!Active && !Defeated) Park();'),
 ('Initialize(); Active = true; _intro = 3.4f; Heat = 0;\n            if (VisualRoot) VisualRoot.localPosition = _visualRest - Vector3.up * 2.4f;', 'Initialize(); _presentation.Restore(); Active = true; _intro = 3.4f; Heat = 0;\n            Park();'),
 ('            if (!Active || Defeated || !GameStateManager.Instance', '            if (Defeated) { _presentation?.Tick(Time.deltaTime); return; }\n            if (!Active || !GameStateManager.Instance'),
 ('if (VisualRoot) VisualRoot.localPosition = _visualRest - Vector3.up * (1f - Mathf.Clamp01((elapsed - .65f) / 2.1f)) * 2.4f;', 'if (VisualRoot) { VisualRoot.gameObject.SetActive(elapsed >= .65f); VisualRoot.localPosition = _visualRest - Vector3.up * (1f - Mathf.Clamp01((elapsed - .65f) / 2.1f)) * ParkDepth; }\n                if (_intro <= 0) _presentation.SetColliders(true);'),
 ('Active = false; Defeated = true;\n                foreach', 'Active = false; Defeated = true; _presentation.PowerDown();\n                foreach'),
 ('        public void ResetEncounter()\n        {\n            Active', '        private void Park()\n        {\n            if (VisualRoot) { VisualRoot.localPosition = _visualRest - Vector3.up * ParkDepth; VisualRoot.gameObject.SetActive(false); }\n            _presentation.SetColliders(false);\n        }\n        public void ResetEncounter()\n        {\n            Initialize(); _presentation.Restore();\n            Active'),
 ('transform.position = _center; if (VisualRoot) VisualRoot.localPosition = _visualRest;', 'transform.position = _center; Park();'),
 ('public float Health, Heat, Frozen;', 'public float Health, Heat, Frozen, Intro;'),
 ('Frozen = _frozen, Position', 'Frozen = _frozen, Intro = _intro, Position'),
 ('if (saved == null) return; Initialize(); Active = saved.Active; Defeated = saved.Defeated;', 'if (saved == null) return; Initialize(); _presentation.Restore(); Active = saved.Active && !saved.Defeated; Defeated = saved.Defeated;'),
 ('_attack = 2f; _windup = _intro = 0;', '_attack = 2f; _windup = 0; _intro = Mathf.Clamp(saved.Intro, 0, 3.4f);'),
 ('            if (ShaftCover) ShaftCover.localPosition = _coverRest;\n        }\n    }', '            if (ShaftCover) ShaftCover.localPosition = _coverRest;\n            if (Defeated) _presentation.PowerDown(true);\n            else if (!Active || _intro > 0) Park();\n        }\n    }')])

edit('Floor4/NDAWardenBoss.cs',[
 ('private bool _initialized;', 'private bool _initialized;\n        private DepartmentBossPresentation _presentation;'),
 ('if (!GetComponent<Collider>()) { var c = gameObject.AddComponent<CapsuleCollider>(); c.height = 3.2f; c.radius = .65f; c.center = Vector3.up * 1.6f; }','if (!GetComponent<Collider>()) { var c = gameObject.AddComponent<CapsuleCollider>(); c.height = 3.2f; c.radius = .65f; c.center = Vector3.up * 1.6f; }\n            _presentation = new DepartmentBossPresentation(transform, VisualRoot);\n            transform.position = _upper; _presentation.SetColliders(false);'),
 ('Initialize(); Active = true; _intro = 3;', 'Initialize(); _presentation.Restore(); Active = true; _intro = 3;'),
 ('            if (!Active || Defeated || !GameStateManager.Instance', '            if (Defeated) { _presentation?.Tick(Time.deltaTime); return; }\n            if (!Active || !GameStateManager.Instance'),
 ('Active = false; Defeated = true; _charge = _windup = 0;', 'Active = false; Defeated = true; _charge = _windup = 0; _presentation.PowerDown();'),
 ('Initialize(); Active = Defeated = false;', 'Initialize(); _presentation.Restore(); Active = Defeated = false;'),
 ('transform.SetPositionAndRotation(_home, _homeRotation);', 'transform.SetPositionAndRotation(_upper, _homeRotation); _presentation.SetColliders(false);'),
 ('Initialize(); Active = saved.Active; Defeated = saved.Defeated;', 'Initialize(); _presentation.Restore(); Active = saved.Active && !saved.Defeated; Defeated = saved.Defeated;'),
 ('            _attack = 2; _intro = _windup = _charge = 0;\n        }\n    }', '            _attack = 2; _intro = _windup = _charge = 0;\n            if (Defeated) _presentation.PowerDown(true);\n            else if (!Active) { transform.position = _upper; _presentation.SetColliders(false); }\n        }\n    }')])

# Station resources are finite in a boss fight; existing carried coffee is unchanged.
for path,anchor,boss in [
 ('Floor2/Floor2InteractableStation.cs','                case Floor2StationKind.Coffee:\n','director'),
 ('Floor3/Floor3Station.cs','                case Floor3StationKind.Coffee: ','d'),
 ('Floor4/Floor4Station.cs','                case Floor4StationKind.Coffee: ','d')]:
 guard=f'''                    if ({boss}.BossActive) {{ GameStateManager.Instance.RequestBanner(LocalizationDB.T("Запас станции закрыт на время боя. Используй кофе, который уже взял.", "Station supplies are locked during combat. Use the coffee you already carry."), 3f); break; }}
'''
 edit(path,[(anchor,anchor+'\n'+guard)])

edit('Floor2/Floor2Director.cs',[
 ('            if (!Boss || !Boss.Defeated || Verdict != 0 || (choice != 1 && choice != 2)) return false;', '''            if (!Boss || !Boss.Defeated) { Banner("Сначала заверши бой с Максом, затем подпиши акт.", "Defeat Max before signing the report."); return false; }
            if (Verdict != 0) { Banner("Акт уже подписан. Северный лифт открыт.", "The report is already signed. The north lift is open."); return false; }
            if (choice != 1 && choice != 2) return false;'''),
 ('            if (Verdict == 0 || Finished) return false;', '''            if (Verdict == 0) { Banner("Для лифта нужен подписанный акт. Заверши бой и выбери решение у арены.", "The lift requires a signed report. Finish the fight and choose an arena verdict."); return false; }
            if (Finished) return false;''')])
for floor,method,condition in [(3,'Settle','FeedOnline'),(4,'SignVerdict','LeaksSealed')]:
 path=f'Floor{floor}/Floor{floor}Director.cs'
 replacements=[('            if (!Boss || !Boss.Defeated || Verdict != 0 || choice < 1 || choice > 2) return;', '''            if (!Boss || !Boss.Defeated) { Banner("Сначала победи босса отдела, затем подпиши акт.", "Defeat the department boss before signing the report."); return; }
            if (Verdict != 0) { Banner("Акт уже подписан. Пройди к северному лифту.", "The report is already signed. Head to the north lift."); return; }
            if (choice < 1 || choice > 2) return;'''),
 (f'            if (FrogsDelivered == 3) {{ {condition} = true; Reward(); }}',f'''            if (FrogsDelivered == 3) {{ {condition} = true; Reward(); }}
            Banner($"Принято жабычей: {{FrogsDelivered}}/3." , LocalizationDB.FormatT("Принято жабычей: {{0}}/3.", "Bug-frogs accepted: {{0}}/3.", FrogsDelivered));''')]
 if floor==3:replacements.append(('public void CompleteFloor() { if (Verdict == 0 || Finished) return; Finished = true; OnCompleted?.Invoke(); }','''public void CompleteFloor()
        {
            if (Verdict == 0) { Banner("Для лифта нужен подписанный расчёт. Победи Левиафана и вернись к расчётным стойкам.", "The lift requires a signed settlement. Defeat the Leviathan and return to the settlement desks."); return; }
            if (Finished) return;
            Finished = true; OnCompleted?.Invoke();
        }'''))
 else:replacements.append(('public void CompleteFloor() { if (Verdict == 0 || Finished) return; Finished = true; OnCompleted?.Invoke(); }','''public void CompleteFloor()
        {
            if (!Boss || !Boss.Defeated || Verdict == 0)
            { Banner("Сначала обезвредь Хранителя и подпиши акт архива у Виктории.", "Defeat the Warden and sign Viktoria's archive report first."); return; }
            var g = GameStateManager.Instance;
            if (!g) return;
            bool firstCompletion = !Finished;
            Finished = true;
            bool saved = GameSaveSystem.SaveNow();
            g.SetScreen(GameScreen.Victory);
            Banner(saved ? "Башня «ЭНТРОПИК» пройдена. Итоговый акт сохранён." : "Башня «ЭНТРОПИК» пройдена. Не удалось сохранить акт — проверь доступ к сохранениям.",
                saved ? "ENTROPIC tower completed. Final report saved." : "ENTROPIC tower completed. The report could not be saved — check save access.");
            if (firstCompletion) OnCompleted?.Invoke();
        }'''))
 edit(path,replacements)

edit('Core/GameSaveSystem.cs',[('GameScreen screen = gsm.CurrentFloor > 1 ? GameScreen.Playing', 'GameScreen screen = gsm.CurrentFloor == 4 && CampaignProgress.Active?.FloorFinished == true ? GameScreen.Victory\n                : gsm.CurrentFloor > 1 ? GameScreen.Playing')])

# Keep the discovered objects held each frame, but scan only at scene lifecycle boundaries.
edit('Core/CampaignLiftTransition.cs',[
 ('private bool _queued, _arrived, _cleaned, _success;', 'private bool _queued, _arrived, _cleaned, _success;\n        private bool _discoverAfterSceneStart;'),
 ('        private void SceneLoaded(Scene scene, LoadSceneMode mode)\n        {', '        private void SceneLoaded(Scene scene, LoadSceneMode mode)\n        {\n            _discoverAfterSceneStart = true;'),
 ('            HoldScene(); Time.timeScale = 0;\n            float dt', '''            if (_discoverAfterSceneStart) { HoldScene(); _discoverAfterSceneStart = false; }
            foreach (var entry in _behaviours) if (entry.Key && entry.Key.enabled) entry.Key.enabled = false;
            foreach (var entry in _renderers) if (entry.Key && entry.Key.enabled) entry.Key.enabled = false;
            Time.timeScale = 0;
            float dt''')])
edit('Floor4/F4LaserHazard.cs',[
 ('private float _time, _hitCooldown;', 'private float _time, _hitCooldown;\n        private PlayerFPSController _cachedPlayer;\n        private CharacterController _capsule;'),
 ('            var capsule = p.GetComponent<CharacterController>();', '            if (_cachedPlayer != p) { _cachedPlayer = p; _capsule = p.GetComponent<CharacterController>(); }\n            var capsule = _capsule;')])

# Immutable value tuple avoids per-poll allocations; live combat hints remain live.
edit('Floor2/Floor2Director.cs',[
 ('        public string Objective\n', '''        private (bool finished, bool defeated, bool briefed, int verdict, int nodes, int records, int frogs, bool interview, string language) _objectiveKey;
        private string _objectiveCache;
        public string Objective
        {
            get
            {
                if (BossActive) return Boss.Hint;
                var key = (Finished, Boss && Boss.Defeated, Briefed, Verdict, CompletedNodes, EmployeeRecords, FrogsDelivered, InterviewVerified, LocalizationDB.CurrentLanguage);
                if (_objectiveCache == null || !_objectiveKey.Equals(key)) { _objectiveKey = key; _objectiveCache = BuildObjective(); }
                return _objectiveCache;
            }
        }
        private string BuildObjective()
'''),
 ('        private string BuildObjective()\n        {\n            get\n            {','        private string BuildObjective()\n        {'),
 ('                return string.Join("   ", tasks);\n            }\n        }','                return string.Join("   ", tasks);\n        }')])
print('Applied gameplay wave1 edits only to owned source files')
