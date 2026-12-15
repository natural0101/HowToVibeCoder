using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using static HowToVibeCoder.Core.LocalizationDB;

namespace HowToVibeCoder.Floor2
{
    // One physical piece per completed job. Its trigger travels with the piece.
    public sealed class RetroMagnet : MonoBehaviour, IInteractable
    {
        public int Topic { get; internal set; }
        private BoxCollider _touch;
        private Vector3 _from, _to;
        private float _elapsed;
        private int _slot = -2;

        internal void Place(bool present, int slot, Vector3 target, bool animate)
        {
            if (!present)
            {
                _slot = -2;
                gameObject.SetActive(false);
                return;
            }
            if (!_touch)
            {
                _touch = gameObject.AddComponent<BoxCollider>();
                _touch.size = new(.264f, .130f, .040f);
                _touch.isTrigger = true;
            }
            gameObject.SetActive(true);
            if (_slot == slot) return;
            _from = transform.localPosition;
            _to = target;
            _elapsed = animate && _slot != -2 ? 0f : 1f;
            _slot = slot;
            _touch.enabled = _elapsed >= 1f;
            if (_touch.enabled) transform.localPosition = _to;
        }

        private void Update()
        {
            if (_elapsed >= 1f) return;
            _elapsed = Mathf.Min(1f, _elapsed + Time.deltaTime / .22f);
            float t = Mathf.SmoothStep(0f, 1f, _elapsed);
            transform.localPosition = Vector3.Lerp(_from, _to, t) + Vector3.back * (.095f * 4f * t * (1f - t));
            if (_elapsed >= 1f) _touch.enabled = true;
        }

        public bool CanInteract()
        {
            var game = GameStateManager.Instance;
            var d = Floor2Director.Instance;
            var p = PlayerFPSController.Instance;
            return isActiveAndEnabled && _touch && _touch.enabled && game && game.CurrentFloor == 2 &&
                game.CurrentScreen == GameScreen.Playing && RetroNotes.Available(d) && p && p.PlayerCamera &&
                !p.IsDowned && !p.CarriedPartner && d.BoardSettled && !d.Agenda.Filed &&
                (d.CompletedNodes & (1 << Topic)) != 0 && _slot == d.Agenda.Slot(Topic) &&
                !RetroNotes.Reading(game) &&
                (_touch.ClosestPoint(p.PlayerCamera.transform.position) - p.PlayerCamera.transform.position).sqrMagnitude <= 6.25f;
        }

        public string GetPromptText()
        {
            if (!CanInteract()) return "";
            var d = Floor2Director.Instance;
            if (!d.ReadyForDirector) return T("[E] Где взять остальные магниты?", "[E] Where are the other magnets?", "[E] 去哪里找其他磁贴？");
            var plan = d.Agenda;
            string action = _slot < 0
                ? T("[E] Вставить: ", "[E] Insert: ", "[E] 放入：")
                : T("[E] Снять: ", "[E] Remove: ", "[E] 取下：");
            int start = plan.Start(_slot < 0 ? plan.Count : _slot);
            return action + RetroNotes.Title(Topic) + "   " + RetroNotes.Clock(start) + " – " +
                RetroNotes.Clock(start + RetroPlan.Duration(Topic));
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract() || interactor != PlayerFPSController.Instance.gameObject) return;
            var d = Floor2Director.Instance;
            if (d.ReadyForDirector) d.MoveMagnet(Topic);
            else GameStateManager.Instance.RequestBanner(T("Зажми N: на пустых карточках есть подсказки.",
                "Hold N. The blank cards tell you where to look.", "按住 N，空卡片上有提示。"), 3f);
        }
    }
}
