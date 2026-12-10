using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Narrative
{
    public sealed class FloorOneShiftNote : MonoBehaviour, IInteractable
    {
        private bool _isPrintout;

        internal static void Bind(Scene scene)
        {
            if (scene.name != "Floor1_Entropic") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Props_And_Stations") continue;

                // Attach to the repair placard itself: restoring the lift hides the note too.
                var notice = root.transform.Find("Floor1_GroundHallAndTechStairs/ServiceNotice");
                if (notice && notice.GetComponent<IInteractable>() == null)
                {
                    var face = notice.gameObject.AddComponent<BoxCollider>();
                    face.isTrigger = true;
                    face.center = new Vector3(0f, 0f, -0.02f);
                    face.size = new Vector3(0.34f, 0.13f, 0.04f);
                    notice.gameObject.AddComponent<FloorOneShiftNote>();
                }

                // The west copier already has a solid hitbox; don't change its collision.
                var copier = root.transform.Find("OfficeProps_347/Prop_182_XeroxPhotocopier");
                if (copier && copier.GetComponent<IInteractable>() == null)
                    copier.gameObject.AddComponent<FloorOneShiftNote>()._isPrintout = true;
                break;
            }
        }

        public bool CanInteract()
        {
            var state = GameStateManager.Instance;
            return state && state.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText() => _isPrintout
            ? LocalizationDB.T("[E] Прочитать распечатку", "[E] Read the printout", "[E] 阅读打印件")
            : LocalizationDB.T("[E] Прочитать заявку", "[E] Read the repair ticket", "[E] 阅读维修工单");

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            string text = _isPrintout
                ? LocalizationDB.T(
                    "В лотке шесть копий заявки № 17. На верхней от руки: «Седьмую не печатай. Пришли механика. Вероника».",
                    "Six copies of ticket #17 sit in the tray. On top, in pen: “Don't print a seventh. Send a mechanic. Veronika.”",
                    "出纸盘里有六份 17 号工单。最上面那张手写着：“别印第七份了。派个维修工来。维罗妮卡”")
                : LocalizationDB.T(
                    "Заявка № 17. 08:42 — лифт встал. 08:43 — «Исправлено». На полях: «Не исправлено. Идите по лестнице. В.»",
                    "Ticket #17. 08:42: Lift stopped. 08:43: “Fixed.” In the margin: “It isn't. Take the stairs. V.”",
                    "17 号工单。08:42：电梯停运。08:43：“已修复”。旁边有人写道：“没修好。请走楼梯。维。”");
            GameStateManager.Instance.RequestBanner(text, 6f);
        }
    }
}
