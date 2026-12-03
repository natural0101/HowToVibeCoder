from pathlib import Path
import shutil

project=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
path=project/'Assets/Scripts/Runtime/UI/GameUIManager.cs'
backup=Path(__file__).parent/'hud_simplification/before/GameUIManager.cs'
backup.parent.mkdir(parents=True,exist_ok=True)
assert not backup.exists()
shutil.copy2(path,backup)
s=path.read_text(encoding='utf-8-sig')
s=s.replace('''        private Text _hudHpText;
        private RectTransform _hudHpFill;
        private Text _hudStaminaText;
        private RectTransform _hudStaminaFill;
        private Text _hudCoffeeText;
        private Text _hudBaitText;''','''        private RectTransform _hudHpFill;
        private RectTransform _hudStaminaFill;
        private CanvasGroup _hudStaminaGroup;
        private Text _hudConsumableHint;
        private float _hudStaminaVisibleFor;
        private float _hudBaitVisibleFor;
        private int _hudSeenBaitStock = -1;
        private WeaponType _hudSeenWeapon = WeaponType.BareHands;''')
start=s.index('            // ROW 1 (y=26):')
end=s.index('            // Show the throw hint only while carrying a coder.',start)
replacement='''            // Money and health stay visible; secondary information appears when it is useful.
            RectTransform Group(string name, Vector2 position, Vector2 size)
            {
                var go = new GameObject(name, typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
                rt.anchoredPosition = position;
                rt.sizeDelta = size;
                return rt;
            }
            var vitals = Group("HudVitalsRow", new Vector2(30f, 30f), new Vector2(162f, 24f));
            var layout = vitals.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.spacing = 10f;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            CreateHudIcon(vitals, "IconHeart", _heartSprite, new Color32(236, 62, 72, 255), 20f, 20f);
            _hudHpFill = CreateHudMeterBar(vitals, "HpBar", 128f, 8f, new Color32(218, 42, 54, 255));

            var stamina = Group("HudStaminaRow", new Vector2(60f, 22f), new Vector2(128f, 4f));
            _hudStaminaGroup = stamina.gameObject.AddComponent<CanvasGroup>();
            _hudStaminaGroup.blocksRaycasts = _hudStaminaGroup.interactable = false;
            _hudStaminaGroup.alpha = 0f;
            _hudStaminaFill = CreateHudMeterBar(stamina, "StaminaBar", 128f, 4f, IndieAmber);

            var cash = Group("HudCashReadout", new Vector2(28f, 60f), new Vector2(142f, 30f));
            _hudCashText = CreateIndieText(cash, "Cash", "$0", 26, IndieEmerald,
                new Vector2(2f, 0f), new Vector2(140f, 30f), TextAnchor.MiddleLeft,
                new Vector2(0f, .5f), new Vector2(0f, .5f), heavy: true);
            _hudCashText.raycastTarget = false;

            var frogs = Group("FrogPocketBadge", new Vector2(174f, 60f), new Vector2(70f, 30f));
            _hudFrogBadgeObj = frogs.gameObject;
            var frogLayout = frogs.gameObject.AddComponent<HorizontalLayoutGroup>();
            frogLayout.childAlignment = TextAnchor.MiddleLeft;
            frogLayout.spacing = 6f;
            frogLayout.childControlWidth = frogLayout.childControlHeight = false;
            frogLayout.childForceExpandWidth = frogLayout.childForceExpandHeight = false;
            CreateHudIcon(frogs, "FrogIcon", _frogBadgeSprite, IndieEmerald, 20f, 20f);
            _hudFrogBadgeText = CreateHudRowValue(frogs, "FrogCount", "0", 40f, IndieEmerald, 22);
            _hudFrogBadgeObj.SetActive(false);

            _hudConsumableHint = CreateIndieText(parent, "HudConsumableHint", "", 18, IndieCream,
                new Vector2(30f, 104f), new Vector2(350f, 26f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.zero, heavy: false);
            _hudConsumableHint.raycastTarget = false;
            _hudConsumableHint.gameObject.SetActive(false);

            _hudCashPopupText = CreateIndieText(parent, "CashGainPopup", "", 22, IndieEmerald,
                new Vector2(250f, 60f), new Vector2(180f, 30f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.zero, heavy: true);
            _hudCashPopupRect = _hudCashPopupText.rectTransform;
            _hudCashPopupText.gameObject.SetActive(false);

'''
s=s[:start]+replacement+s[end:]
s=s.replace('hrt.anchoredPosition = new Vector2(30f, 164f);','hrt.anchoredPosition = new Vector2(30f, 138f);')
start=s.index('            int hp = Mathf.RoundToInt(player.Health);',s.index('private void UpdatePlayingHud()'))
end=s.index('            // Jaba-Frog pocket badge',start)
replacement='''            float hpRatio = Mathf.Clamp01(player.Health / Mathf.Max(1f, player.MaxHealth));
            float stRatio = Mathf.Clamp01(player.Stamina / Mathf.Max(1f, player.MaxStamina));
            if (_hudHpFill) _hudHpFill.sizeDelta = new Vector2(128f * hpRatio, 8f);
            if (_hudStaminaFill) _hudStaminaFill.sizeDelta = new Vector2(128f * stRatio, 4f);
            _hudStaminaVisibleFor = stRatio < .995f ? 1f : Mathf.Max(0f, _hudStaminaVisibleFor - dt);
            if (_hudStaminaGroup) _hudStaminaGroup.alpha = Mathf.Clamp01(_hudStaminaVisibleFor / .25f);

            var selectedWeapon = ws ? ws.EquippedWeapon : WeaponType.BareHands;
            if ((_hudSeenBaitStock >= 0 && _hudSeenBaitStock != gsm.BaitStock)
                || (selectedWeapon == WeaponType.CaptureNet && _hudSeenWeapon != selectedWeapon))
                _hudBaitVisibleFor = 2.5f;
            else _hudBaitVisibleFor = Mathf.Max(0f, _hudBaitVisibleFor - dt);
            _hudSeenBaitStock = gsm.BaitStock;
            _hudSeenWeapon = selectedWeapon;
            if (_hudConsumableHint)
            {
                bool needsCoffee = hpRatio < .7f && gsm.CoffeeCharges > 0;
                bool showBait = !combat && _hudBaitVisibleFor > 0f;
                _hudConsumableHint.gameObject.SetActive(needsCoffee || showBait);
                if (needsCoffee) _hudConsumableHint.text = "H  " + LocalizationDB.T("Кофе", "Coffee", "咖啡") + "  " + gsm.CoffeeCharges;
                else if (showBait) _hudConsumableHint.text = "G  " + LocalizationDB.T("Наживка", "Bait", "诱饵") + "  " + gsm.BaitStock;
            }

'''
s=s[:start]+replacement+s[end:]
s=s.replace('_hudFrogBadgeText.text = $"{LocalizationDB.T("Жабы", "Frogs", "毒蛙")} ×{gsm.PocketFrogCount}";', '_hudFrogBadgeText.text = gsm.PocketFrogCount.ToString();')
s=s.replace('_hudCashPopupRect.anchoredPosition = new Vector2(210f, 118f + easeOut * 44f);','_hudCashPopupRect.anchoredPosition = new Vector2(250f, 60f + easeOut * 18f);')
s=s.replace('// Bottom-left: Vitals bars, Coffee/Bait/Frog badge, Emerald Cash pill + popup, Radio/Drop hints','// Bottom-left: cash and health; stamina and consumables appear contextually.')
assert '_hudHpText' not in s and '_hudStaminaText' not in s
path.write_text(s,encoding='utf-8')
print('Simplified persistent HUD; contextual stamina and consumable hints.')
