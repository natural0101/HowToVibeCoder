        private void BuildContractsScreen()
        {
            var root = CreateFullScreenPanel("Screen_Contracts", new Color32(10, 8, 9, 196));
            _panels[GameScreen.Contracts] = root;
            var mid = new Vector2(0.5f, 0.5f);
            var card = CreateIndieSliced(root.transform, "ContractsCard", "indie_panel_cream.png",
                new Vector4(30, 42, 38, 30), Vector2.zero, new Vector2(1600f, 940f), mid, mid, mid);

            CreateIndieText(card.transform, "ContractsTitle",
                LocalizationDB.T("ДОСКА КОНТРАКТОВ", "CONTRACT BOARD", "合约公告板"),
                34, IndieInk, new Vector2(48f, -32f), new Vector2(1360f, 48f));
            CreateIndieText(card.transform, "ContractsHint",
                LocalizationDB.T("Один контракт за раз. Награда — за выполненную работу.",
                    "One contract at a time. Finish the job to earn the reward.", "一次只能接取一个合约。完成任务后获得奖励。"),
                20, IndieMuted, new Vector2(48f, -88f), new Vector2(1400f, 32f), heavy: false);

            var close = CreateIndieSliced(card.transform, "CloseContracts", "indie_btn_crimson.png",
                new Vector4(28, 36, 32, 28), new Vector2(-60f, -56f), new Vector2(64f, 64f), Vector2.one, Vector2.one, mid);
            CreateIndieIcon(close.transform, "CloseIcon", "indie_icon_close.png", new Vector2(-2f, 2f), 24f, mid, mid);
            var closeButton = close.AddComponent<UnityEngine.UI.Button>();
            closeButton.transition = Selectable.Transition.None;
            closeButton.onClick.AddListener(() => GameStateManager.Instance?.SetScreen(GameScreen.Playing));
            close.AddComponent<MenuButtonHighlight>().ConfigureIndieJuice(2.5f);

            // Cork and authored paper remain the board's content, within the shared cream shell.
            var cork = CreateBox(card.transform, "ContractsCork", new Vector2(48f, -144f), new Vector2(1504f, 696f),
                Vector2.up, Vector2.up, Vector2.up, Color.clear);
            AddSubtleCardTexture(cork.transform, "UI", "contracts_corkboard.png", 1f);
            for (int i = 0; i < GameStateManager.Contracts.Length; i++)
            {
                int index = i;
                var contract = GameStateManager.Contracts[i];
                var note = CreateBox(cork.transform, $"ContractNote_{i}",
                    new Vector2(32f + i % 3 * 492f, -24f - i / 3 * 324f), new Vector2(456f, 300f),
                    Vector2.up, Vector2.up, Vector2.up, Color.clear);
                note.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
                AddSubtleCardTexture(note.transform, "UI", "contract_note_card.png", 1f);
                var title = CreateIndieText(note.transform, "Title", LocalizationDB.Tr(contract.TitleRu),
                    24, IndieInk, new Vector2(24f, -24f), new Vector2(408f, 56f), TextAnchor.UpperLeft);
                title.horizontalOverflow = HorizontalWrapMode.Wrap;
                var objective = CreateIndieText(note.transform, "Objective", LocalizationDB.Tr(contract.ObjectiveRu),
                    20, IndieInk, new Vector2(24f, -88f), new Vector2(408f, 64f), TextAnchor.UpperLeft, heavy: false);
                objective.horizontalOverflow = HorizontalWrapMode.Wrap;
                CreateIndieText(note.transform, "Reward", "", 24, IndieInk,
                    new Vector2(24f, -164f), new Vector2(408f, 32f));
                CreateIndieStickerButton(note.transform, $"Contract_{i}", "", "indie_btn_cream.png",
                    new Vector4(28, 36, 32, 28), IndieInk, new Vector2(24f, -216f), new Vector2(408f, 60f), () =>
                    {
                        var gsm = GameStateManager.Instance;
                        if (gsm == null) return;
                        if (gsm.AcceptContract(index)) gsm.SetScreen(GameScreen.Playing);
                        else RefreshContractsScreen(); // State may have changed since the board opened.
                    }, fontSize: 20, align: TextAnchor.MiddleCenter);
            }
            var progress = CreateIndieText(card.transform, "ContractsProgress", "", 20, IndieInk,
                new Vector2(48f, -856f), new Vector2(1504f, 56f), TextAnchor.MiddleLeft, heavy: false);
            progress.horizontalOverflow = HorizontalWrapMode.Wrap;
            RefreshContractsScreen();
        }

        private void RefreshContractsScreen()
        {
            if (!_panels.TryGetValue(GameScreen.Contracts, out var panel) || !panel) return;
            var gsm = GameStateManager.Instance;
            var card = panel.transform.Find("ContractsCard");
            if (!card) return;
            var progress = card.Find("ContractsProgress")?.GetComponent<UnityEngine.UI.Text>();
            if (progress) progress.text = gsm && gsm.ActiveContractIndex >= 0 ? gsm.ContractProgress() : "";

            for (int i = 0; i < GameStateManager.Contracts.Length; i++)
            {
                var note = card.Find($"ContractsCork/ContractNote_{i}");
                if (!note) continue;
                var button = note.Find($"Contract_{i}")?.GetComponent<UnityEngine.UI.Button>();
                if (!button) continue;
                bool completed = gsm && (gsm.CompletedMask & (1 << i)) != 0;
                bool active = gsm && gsm.ActiveContractIndex == i;
                bool available = gsm && gsm.CanAcceptContract(i);
                button.interactable = available;
                string sprite = completed ? "indie_btn_green.png" : active ? "indie_btn_amber.png" : "indie_btn_cream.png";
                var image = button.GetComponent<UnityEngine.UI.Image>();
                image.sprite = GetIndieSprite(sprite, new Vector4(28, 36, 32, 28));
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.color = Color.white;
                var label = button.GetComponentInChildren<UnityEngine.UI.Text>();
                label.color = completed ? IndieCream : available || active ? IndieInk : IndieMuted;
                label.text = completed ? LocalizationDB.T("ВЫПОЛНЕН", "COMPLETED", "已完成")
                    : active ? LocalizationDB.T("В РАБОТЕ", "IN PROGRESS", "进行中")
                    : available ? LocalizationDB.T("ВЗЯТЬ КОНТРАКТ", "ACCEPT CONTRACT", "接取合约")
                    : gsm && gsm.ActiveContractIndex >= 0 ? LocalizationDB.T("ДРУГОЙ КОНТРАКТ АКТИВЕН", "ANOTHER CONTRACT IS ACTIVE", "已有进行中的合约")
                    : LocalizationDB.T("НЕДОСТУПЕН", "UNAVAILABLE", "不可接取");
                label.fontSize = !available && !active && !completed ? 17 : 20;
                var reward = note.Find("Reward")?.GetComponent<UnityEngine.UI.Text>();
                if (reward) reward.text = "+$" + Mathf.RoundToInt(GameStateManager.Contracts[i].BaseReward * (gsm ? gsm.CashMultiplier : 1f));
            }
        }
