using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.UI
{
    public sealed partial class GameUIManager
    {
        private ClosingWalk _closing;
        private GameObject _reports;
        private int _hirePairFrame = -1;
        private RectTransform _reportOne, _reportTwo, _needleOne, _needleTwo;

        private static bool CheckReports(int floor, out bool signed)
        {
            signed = false;
            if (floor == 2)
            {
                var d = Floor2Director.Instance;
                if (!d || d.BossActive || !d.Boss || !d.Boss.Defeated) return false;
                signed = d.Verdict != 0 || d.Finished;
            }
            else if (floor == 3)
            {
                var d = Floor3Director.Instance;
                if (!d || d.BossActive || !d.Boss || !d.Boss.Defeated) return false;
                signed = d.Verdict != 0 || d.Finished;
            }
            else if (floor == 4)
            {
                var d = Floor4Director.Instance;
                if (!d || d.BossActive || !d.Boss || !d.Boss.Defeated || d.Finished || d.HasHostReport ||
                    (d.ExitPresentation && d.ExitPresentation.InConversation)) return false;
                signed = d.Verdict != 0;
            }
            else return false;
            // Guests join the host by the door. Only the host chooses a desk.
            signed |= GameSaveSystem.HostOwnsCheckpoint;
            return true;
        }

        private bool PointToReports(GameStateManager game)
        {
            int floor = game.CurrentFloor;
            if (floor == 1 && game.CurrentScreen == GameScreen.Playing && _hirePairFrame == Time.frameCount)
                return false;
            if (!WalkEnabled || game.CurrentScreen != GameScreen.Playing ||
                !(floor == 2 && _agendaDesk && !_agendaDesk.activeSelf ||
                  floor == 3 && _batchDesk && !_batchDesk.activeSelf ||
                  floor == 4 && _evidenceDesk && !_evidenceDesk.activeSelf) ||
                GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive ||
                GameSaveSystem.DetachedGuest || floor == 2 && VibeCodePromptSystem.IsModalOpen ||
                !CheckReports(floor, out bool signed))
            {
                if (_reports && _reports.activeSelf) _reports.SetActive(false);
                return false;
            }

            var p = PlayerFPSController.Instance;
            if (_choicePins && _choicePins.activeSelf) _choicePins.SetActive(false);
            if (p && p.PlayerCamera && !p.IsDowned && !p.CarriedPartner &&
                _objectiveTitleText && _objectiveTitleText.gameObject.activeInHierarchy)
            {
                if (floor == 2 && signed && Floor2Director.Instance.ExitDeedOffered)
                {
                    var hr = Floor2Director.Instance;
                    if (game.ScreenChangedFrame != Time.frameCount && !JobInputBlocked() &&
                        GameInput.GetKeyDown(KeyCode.Tab) && !GameInput.GetKeyDown(KeyCode.E))
                        hr.ToggleExitDeed();
                    if (hr.DeedRequested)
                    {
                        // IntakeWalk already knows the real printer trigger.
                        // Rebuild each route once after the arena doors reopen.
                        if (_closing != null) _intakeWalk = null;
                        _closing = null;
                        if (_reports && _reports.activeSelf) _reports.SetActive(false);
                        return false;
                    }
                }
                if (_closing == null || _closing.Player != p || _closing.Floor != floor)
                {
                    _walker = null;
                    _walk = null;
                    _farmWalk = null;
                    _intakeWalk = null;
                    _closing = new ClosingWalk(p, floor);
                }
                if (!signed && _closing.ToDesk(false, out var a) && _closing.ToDesk(true, out var b))
                {
                    if ((b - a).sqrMagnitude < .04f)
                    {
                        if (_reports && _reports.activeSelf) _reports.SetActive(false);
                        ShowWaypoint(p, a, ClosingWalk.Both);
                    }
                    else
                    {
                        if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
                        ShowReports(p.PlayerCamera, floor, a, b);
                    }
                    return true;
                }
                if (signed && _closing.Leave(out var point, out string label))
                {
                    if (_reports && _reports.activeSelf) _reports.SetActive(false);
                    ShowWaypoint(p, point, label);
                    return true;
                }
            }
            if (_reports && _reports.activeSelf) _reports.SetActive(false);
            if (_jobArrow.activeSelf) _jobArrow.SetActive(false);
            return true;
        }

        private void ShowReports(Camera camera, int floor, Vector3 a, Vector3 b)
        {
            // Language changes rebuild the canvas, not the physical route.
            var parent = _jobArrow.transform.parent;
            if (!_reports || _reports.transform.parent != parent)
            {
                var text = floor == 1
                    ? (first: LocalizationDB.T("ВЕРОНИКА", "VERONIKA", "维罗妮卡"), second: LocalizationDB.T("СТОЛ", "DESK", "工位"))
                    : ClosingWalk.Captions(floor);
                _reports = CreateBox(parent, "ReportRoutes", Vector2.zero, Vector2.zero,
                    Vector2.zero, Vector2.one, Vector2.one * .5f, Color.clear);
                _reports.AddComponent<CanvasGroup>().blocksRaycasts = false;
                _reportOne = OptionPin("First", text.first, _reports);
                _reportTwo = OptionPin("Second", text.second, _reports);
                _needleOne = (RectTransform)_reportOne.Find("Arrow");
                _needleTwo = (RectTransform)_reportTwo.Find("Arrow");
            }
            var field = ((RectTransform)_reports.transform).rect;
            Vector2 Place(Vector3 aim, RectTransform needle)
            {
                var v = camera.WorldToViewportPoint(aim);
                int side = v.z <= 0 ? (camera.transform.InverseTransformPoint(aim).x < 0 ? -1 : 1)
                    : v.x < .075f ? -1 : v.x > .925f ? 1 : 0;
                needle.anchoredPosition = side == 0 ? new Vector2(0, -30) : new Vector2(side * 91, 0);
                needle.localRotation = Quaternion.Euler(0, 0, side * 90);
                return side == 0
                    ? new Vector2((v.x - .5f) * field.width, floor == 1
                        ? PathSignY(camera, aim, v.y, field.height, true, 86f)
                        : Mathf.Clamp((v.y - .5f) * field.height + 86, -194, 224))
                    : new Vector2(side * (field.width * .5f - 136), 86);
            }
            var one = Place(a, _needleOne);
            var two = Place(b, _needleTwo);
            if (Mathf.Abs(one.x - two.x) < 169 && Mathf.Abs(one.y - two.y) < 84)
            {
                // Both desks can be on the same side of the screen.
                float middle = Mathf.Clamp((one.y + two.y) * .5f, -145, 177);
                float above = one.y < two.y ? -46f : 46f;
                one.y = middle + above;
                two.y = middle - above;
            }
            if (floor == 1 && (_needleOne.anchoredPosition.x != 0 || _needleTwo.anchoredPosition.x != 0) &&
                ReceptionPortrait(camera, field, out var face))
            {
                if (_needleOne.anchoredPosition.x != 0)
                    one.y = EdgeHeight(one, _reportOne.anchoredPosition, face, two);
                if (_needleTwo.anchoredPosition.x != 0)
                    two.y = EdgeHeight(two, _reportTwo.anchoredPosition, face, one);
            }
            _reportOne.anchoredPosition = one;
            _reportTwo.anchoredPosition = two;
            if (!_reports.activeSelf) _reports.SetActive(true);
        }
    }
}
