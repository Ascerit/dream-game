using System.Linq;
using Chronicle;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DreamGame
{
    public sealed partial class CampaignScreen
    {
        private const string VillagePath = "Assets/campaign/white-ford/village.unity";
        private Scene villageScene;
        private WhiteFordVisit visit;
        private Camera mapCamera;
        private bool villageLoading;
        private bool elderDialogue;

        private void OpenVillage()
        {
            if (villageLoading || SceneManager.GetSceneByPath(VillagePath).IsValid() ||
                !campaign.IsInsideSettlement || campaign.Location != SettlementId.WhiteFord)
                return;
            if (!Application.CanStreamedLevelBeLoaded(VillagePath))
            {
                SetSaveMessage("Локация Белого Брода недоступна.");
                return;
            }

            var page = Page();
            page.Add(Text("Белый Брод", "campaign-title"));
            page.Add(Text("Загрузка поселения…", "campaign-subtitle"));
            villageLoading = true;
            SceneManager.LoadSceneAsync(VillagePath, LoadSceneMode.Additive).completed += _ => EnterVillageScene();
        }

        private void EnterVillageScene()
        {
            villageLoading = false;
            villageScene = SceneManager.GetSceneByPath(VillagePath);
            if (!this || !isActiveAndEnabled)
            {
                if (villageScene.isLoaded) SceneManager.UnloadSceneAsync(villageScene);
                return;
            }

            visit = villageScene.GetRootGameObjects().Select(item => item.GetComponent<WhiteFordVisit>())
                .FirstOrDefault(component => component != null);
            if (visit == null)
            {
                CloseVillage();
                RenderSettlement();
                SetSaveMessage("Не удалось войти в Белый Брод.");
                return;
            }

            mapCamera = Camera.main;
            if (mapCamera != null) mapCamera.enabled = false;
            SceneManager.SetActiveScene(villageScene);
            visit.BackRequested += VillageBack;
            visit.TalkRequested += OpenElderDialogue;
            visit.ProximityChanged += UpdateTalkButton;
            visit.Begin();
            RenderVillage();
        }

        private void RenderVillage()
        {
            elderDialogue = false;
            visit.SetTalking(false);
            root.Clear();
            root.AddToClassList("campaign-village");
            var hud = new VisualElement { pickingMode = PickingMode.Ignore };
            hud.AddToClassList("village-hud");
            root.Add(hud);

            var guide = new VisualElement();
            guide.AddToClassList("village-guide");
            hud.Add(guide);
            guide.Add(Text("Белый Брод", "campaign-heading"));
            guide.Add(Text("Староста ждёт у колодца за воротами.", "campaign-prose"));
            guide.Add(Text("WASD или стрелки · идти", "campaign-subtitle"));
            guide.Add(Action(VillageBack, "leave-village", "К меню поселения"));

            var talk = Action(OpenElderDialogue, "talk-elder", "E · Поговорить со старостой", primary: true);
            talk.AddToClassList("village-talk");
            hud.Add(talk);
            UpdateTalkButton(visit.CanTalk);
        }

        private void UpdateTalkButton(bool inReach)
        {
            var button = root.Q<Button>("talk-elder");
            if (button != null) button.style.display = inReach ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OpenElderDialogue()
        {
            if (visit == null || !visit.CanTalk) return;
            elderDialogue = true;
            visit.SetTalking(true);
            RenderElderDialogue();
        }

        private void RenderElderDialogue()
        {
            root.Clear();
            var overlay = new VisualElement();
            overlay.AddToClassList("village-dialogue-overlay");
            root.Add(overlay);
            var card = new VisualElement { name = "elder-dialogue" };
            card.AddToClassList("village-dialogue");
            overlay.Add(card);
            card.Add(Text("Староста Белого Брода", "campaign-heading"));
            string line = campaign.Delivery switch
            {
                DeliveryStage.CarryingLetter => "Письмо у тебя. Как перейдёшь переправу, отдай его управляющему Ольхового Двора.",
                DeliveryStage.Completed => "Управляющий получил письмо. Спасибо, что не заставил его ждать.",
                _ => $"Отнесёшь это письмо управляющему Ольхового Двора? Оно запечатано. За доставку заплатят {RegionalCampaign.DeliveryRewardMarks} марки."
            };
            card.Add(Text(line, "campaign-prose", "elder-line"));
            var actions = ActionRow(card);
            var leave = Action(RenderVillage, "close-elder-dialogue", "Закончить разговор");
            var first = leave;
            if (campaign.CanAcceptDelivery)
            {
                first = Action(TakeLetter, "accept-letter-dialogue", "Взять письмо", primary: true);
                actions.Add(first);
            }
            actions.Add(leave);
            Focus(first);
        }

        private void VillageBack()
        {
            if (elderDialogue) RenderVillage();
            else
            {
                CloseVillage();
                RenderSettlement();
            }
        }

        private void CloseVillage()
        {
            if (visit != null)
            {
                visit.BackRequested -= VillageBack;
                visit.TalkRequested -= OpenElderDialogue;
                visit.ProximityChanged -= UpdateTalkButton;
                visit.enabled = false;
                visit = null;
            }
            if (mapCamera != null) mapCamera.enabled = true;
            mapCamera = null;
            elderDialogue = false;
            root?.RemoveFromClassList("campaign-village");
            if (!villageScene.IsValid() || !villageScene.isLoaded) return;
            if (gameObject.scene.isLoaded) SceneManager.SetActiveScene(gameObject.scene);
            SceneManager.UnloadSceneAsync(villageScene);
            villageScene = default;
        }
    }
}
