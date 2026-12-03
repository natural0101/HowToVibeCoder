from pathlib import Path
import shutil

repo=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
stage=Path(__file__).parent/'ui_secondary'
stage.mkdir(exist_ok=True)
def edit(rel,replacements):
    path=repo/rel
    backup=stage/'before'/path.name
    backup.parent.mkdir(exist_ok=True)
    if not backup.exists(): shutil.copy2(path,backup)
    text=path.read_text(encoding='utf-8-sig')
    for old,new in replacements:
        assert text.count(old)==1,(path.name,old[:90],text.count(old))
        text=text.replace(old,new)
    path.write_text(text,encoding='utf-8')

edit('Assets/Scripts/Runtime/UI/ShellTheme.cs',[
('        public static void Apply(GameObject panel, Font font)', '''        private static bool IsSwatch(string name) => name == "Swatch" || name == "RarityStripe"
            || name.StartsWith("Skin_", StringComparison.Ordinal) || name.StartsWith("Outfit_", StringComparison.Ordinal);

        public static void Apply(GameObject panel, Font font)'''),
('                string name = image.name;','''                string name = image.name;
                // Appearance colors are product data, not shell decoration.
                if (IsSwatch(name)) continue;
                if (name.StartsWith("SkinRing_", StringComparison.Ordinal) || name.StartsWith("OutfitRing_", StringComparison.Ordinal))
                { image.color = Brass; continue; }'''),
('                if (name == "Fill" || name == "Thumb") image.color = Brass;', '                if (name == "Fill" || name == "Thumb" || name == "Handle") image.color = Brass;'),
('                bool primary = button.name == "Btn_Play" || button.name == "Btn_Resume" || button.name == "Btn_SettingsDone";', '''                if (IsSwatch(button.name)) continue;
                bool primary = button.name == "Btn_Play" || button.name == "Btn_Resume" || button.name == "Btn_SettingsDone"
                    || button.name == "BtnDone" || button.name == "Btn_SoloStart";'''),
])

edit('Assets/Scripts/Runtime/UI/GameUIManager.cs',[
('                if (visible) _shiftModeModal.transform.SetAsLastSibling();','''                if (visible)
                {
                    _shiftModeModal.transform.SetAsLastSibling();
                    ShellTheme.Apply(_shiftModeModal, GetIndieBoldFont());
                }'''),
('            if (screen != GameScreen.Pause && screen != GameScreen.Settings) return;', '            if (screen != GameScreen.Pause && screen != GameScreen.Settings && screen != GameScreen.Wardrobe) return;'),
('            if (screen == GameScreen.Settings) { SelectSettingsTab(_settingsTab); RefreshVideoSettingsUI(); }','''            if (screen == GameScreen.Settings) { SelectSettingsTab(_settingsTab); RefreshVideoSettingsUI(); }
            if (screen == GameScreen.Wardrobe) RefreshWardrobeShell();'''),
('''        private void SelectWardrobeTab(int tabIndex)
''','''        private void RefreshWardrobeShell()
        {
            if (!_panels.TryGetValue(GameScreen.Wardrobe, out var panel) || !panel) return;
            ShellTheme.Apply(panel, GetIndieBoldFont());
            for (int i = 0; i < _wardrobeTabBgs.Length; i++)
                if (_wardrobeTabBgs[i]) ShellTheme.SetButton(_wardrobeTabBgs[i].GetComponent<Button>(), i == _wardrobeTab);
            if (_wardrobeWeaponPillsRoot)
                for (int i = 0; i < _wardrobeWeaponPillsRoot.childCount; i++)
                    ShellTheme.SetButton(_wardrobeWeaponPillsRoot.GetChild(i).GetComponent<Button>(), i == _wardrobeSkinWeaponIdx);
            foreach (var image in panel.GetComponentsInChildren<Image>(true))
                if (image.name == "EquippedBadge") image.color = new Color32(38, 89, 62, 255);
        }

        private void SelectWardrobeTab(int tabIndex)
'''),
('''            if (_wardrobeTab == 1)
            {
                RebuildWardrobeWeaponSkinsUI();
            }
        }

        private void RebuildWardrobeWeaponSkinsUI()''', '''            if (_wardrobeTab == 1)
            {
                RebuildWardrobeWeaponSkinsUI();
            }
            RefreshWardrobeShell();
        }

        private void RebuildWardrobeWeaponSkinsUI()'''),
('''            ((RectTransform)_wardrobeSkinsGridRoot).sizeDelta = new Vector2(0f, contentHeight);
        }''', '''            ((RectTransform)_wardrobeSkinsGridRoot).sizeDelta = new Vector2(0f, contentHeight);
            RefreshWardrobeShell();
        }'''),
('            // Wardrobe dynamic elements (2026 Indie Cardstock + Look / Weapon Skins tabs)','            // Wardrobe dynamic elements (enamel shell with appearance swatches).') if False else
('        // Wardrobe dynamic elements (2026 Indie Cardstock + Look / Weapon Skins tabs)','        // Wardrobe dynamic elements (enamel shell with appearance swatches).'),
])
print('Applied secondary shell theme; main-menu construction unchanged; swatches preserved.')
