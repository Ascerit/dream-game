using System;
using System.IO;
using System.Runtime.Serialization;
using Chronicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace DreamGame
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class CampaignScreen : MonoBehaviour
    {
        private const float TravelSeconds = 1.1f;
        private const int EntriesPerPage = 12;

        private VisualElement root;
        private RegionalCampaign campaign;
        private CampaignSaveStore saves;
        private RegionMap map;
        private SettlementId selected;
        private Button travelButton;
        private Button enterButton;
        private Button journalButton;
        private Button heroButton;
        private Button inventoryButton;
        private Button saveButton;
        private Button loadButton;
        private Label calendar;
        private Label location;
        private Label detailsTitle;
        private Label details;
        private Label notice;
        private Label saveNotice;
        private string arrival = "";
        private string saveMessage = "";
        private IVisualElementScheduledItem travelTick;
        private int journalPage;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.AddToClassList("campaign-root");
            saves ??= new CampaignSaveStore(Path.Combine(Application.persistentDataPath, "campaign-slot.json"));
            if (campaign == null) RenderStart();
            else RenderLocation();
        }

        private void OnDisable()
        {
            travelTick?.Pause();
            travelTick = null;
            CloseVillage();
        }

        private void RenderStart()
        {
            var page = Page();
            page.AddToClassList("campaign-start");
            page.Add(Text("Белый Брод", "campaign-title"));
            page.Add(Text("Пограничная кампания", "campaign-subtitle"));
            var actions = ActionRow(page);
            var start = Action(RenderCreation, "new-game", "Новая игра", primary: true);
            actions.Add(start);
            var resume = Action(LoadCampaign, "continue-game", "Продолжить");
            resume.SetEnabled(saves.HasSave);
            actions.Add(resume);
            AddSaveNotice(page);
            Focus(resume.enabledSelf ? resume : start);
        }

        private void StartCampaign(CampaignHero hero, StartingAttributes allocation)
        {
            campaign = new RegionalCampaign(hero, allocation: allocation);
            selected = campaign.Location;
            arrival = "";
            saveMessage = "";
            RenderMap();
        }

        private void RenderLocation()
        {
            if (campaign.IsInsideSettlement) RenderSettlement();
            else RenderMap();
        }

        private void RenderMap()
        {
            var page = Page();
            var header = new VisualElement();
            header.AddToClassList("campaign-header");
            var heading = new VisualElement();
            heading.Add(Text("Пограничье Белого Брода", "campaign-title"));
            calendar = Text("", "campaign-subtitle", "campaign-date");
            heading.Add(calendar);
            header.Add(heading);
            var actions = ActionRow(header);
            heroButton = Action(RenderHero, "open-hero", "Персонаж");
            actions.Add(heroButton);
            inventoryButton = InventoryButton();
            actions.Add(inventoryButton);
            journalButton = Action(OpenJournal, "open-journal", "Летопись");
            actions.Add(journalButton);
            AddSaveButtons(actions);
            page.Add(header);
            AddSaveNotice(page);

            var layout = new VisualElement();
            layout.AddToClassList("campaign-layout");
            page.Add(layout);

            map = new RegionMap(Select) { name = "region-map" };
            layout.Add(map);

            var sidebar = new VisualElement();
            sidebar.AddToClassList("campaign-sidebar");
            layout.Add(sidebar);
            location = Text("", "campaign-subtitle", "current-settlement");
            sidebar.Add(location);
            detailsTitle = Text("", "campaign-heading", "selected-settlement");
            sidebar.Add(detailsTitle);
            details = Text("", "campaign-prose");
            sidebar.Add(details);
            if (campaign.Delivery == DeliveryStage.CarryingLetter)
                sidebar.Add(Text("Поручение · доставить письмо в Ольховый Двор", "campaign-notice"));
            travelButton = Action(BeginTravel, "travel", "В путь", primary: true);
            sidebar.Add(travelButton);
            enterButton = Action(EnterSettlement, "enter-settlement", "Войти в поселение", primary: true);
            sidebar.Add(enterButton);
            notice = Text("", "campaign-notice", "travel-notice");
            sidebar.Add(notice);

            map.SetPosition(RoadPosition(campaign.Location));
            UpdateMap();
            Focus(map.ButtonFor(selected));
        }

        private void Select(SettlementId destination)
        {
            selected = destination;
            UpdateMap();
        }

        private void UpdateMap()
        {
            bool travelling = travelTick != null;
            calendar.text = $"Год {campaign.Year} · день {campaign.Day}";
            journalButton.text = $"Летопись · {campaign.Journal.Count}";
            journalButton.SetEnabled(!travelling);
            heroButton.SetEnabled(!travelling);
            inventoryButton.SetEnabled(!travelling);
            heroButton.text = HeroButtonText();
            saveButton.SetEnabled(!travelling);
            loadButton.SetEnabled(!travelling && saves.HasSave);
            location.text = travelling ? "В дороге" : $"Вы здесь · {RegionMap.NameOf(campaign.Location)}";
            detailsTitle.text = RegionMap.NameOf(selected);
            string lord = CampaignChronicle.House(campaign.OwnerOf(selected));
            details.text = selected == campaign.Location ? $"Владелец · {lord}" :
                $"Владелец · {lord}\nПуть займёт {RegionalCampaign.RoadDays} дней";
            bool atSelectedPlace = selected == campaign.Location;
            travelButton.style.display = atSelectedPlace && !travelling ? DisplayStyle.None : DisplayStyle.Flex;
            travelButton.SetEnabled(!travelling && campaign.CanTravelTo(selected));
            enterButton.style.display = atSelectedPlace && !travelling ? DisplayStyle.Flex : DisplayStyle.None;
            enterButton.SetEnabled(atSelectedPlace && !travelling);
            notice.text = travelling ? $"В пути к поселению «{RegionMap.NameOf(selected)}»…" : arrival;
            map.Show(campaign.Location, selected, travelling);
        }

        private void BeginTravel()
        {
            if (travelTick != null || !campaign.CanTravelTo(selected)) return;

            var destination = selected;
            float origin = RoadPosition(campaign.Location);
            float end = RoadPosition(destination);
            float started = Time.unscaledTime;
            travelTick = map.schedule.Execute(() =>
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - started) / TravelSeconds);
                map.SetPosition(Mathf.Lerp(origin, end, progress));
                if (progress < 1) return;

                travelTick.Pause();
                travelTick = null;
                int before = campaign.Journal.Count;
                int previousExperience = campaign.Hero.Experience;
                int previousLevel = campaign.Hero.Level;
                campaign.TravelTo(destination);
                int newRecords = campaign.Journal.Count - before;
                arrival = $"Прибытие · {RegionMap.NameOf(destination)}.";
                int gain = campaign.Hero.Experience - previousExperience;
                if (gain > 0) arrival += $" Атлетика +{gain} опыта.";
                if (previousLevel != campaign.Hero.Level) arrival += $" Новый уровень · {campaign.Hero.Level}.";
                if (newRecords > 0) arrival += $" Новых записей в летописи: {newRecords}.";
                UpdateMap();
                Focus(map.ButtonFor(destination));
            }).Every(16);
            UpdateMap();
        }

        private static float RoadPosition(SettlementId id) => id == SettlementId.WhiteFord ? 0f : 1f;

        private void EnterSettlement()
        {
            if (travelTick != null || selected != campaign.Location) return;
            campaign.EnterSettlement();
            RenderSettlement();
        }

        private void LeaveSettlement()
        {
            campaign.LeaveSettlement();
            RenderMap();
        }

        private void RenderSettlement()
        {
            bool atWhiteFord = campaign.Location == SettlementId.WhiteFord;
            var page = Page();
            page.Add(Text(RegionMap.NameOf(campaign.Location), "campaign-title", "settlement-title"));
            page.Add(Text($"Год {campaign.Year} · день {campaign.Day}", "campaign-subtitle", "campaign-date"));
            page.Add(Text($"Владелец · {CampaignChronicle.House(campaign.OwnerOf(campaign.Location))}", "campaign-prose"));
            var actions = ActionRow(page);
            var leave = Action(LeaveSettlement, "leave-settlement", "К карте");
            actions.Add(leave);
            actions.Add(Action(RenderHero, "open-hero", HeroButtonText()));
            actions.Add(InventoryButton());
            AddSaveButtons(actions);
            if (atWhiteFord)
                actions.Add(Action(OpenVillage, "walk-white-ford", "Прогуляться по поселению"));
            AddSaveNotice(page);

            var card = new VisualElement();
            card.AddToClassList("campaign-task");
            page.Add(card);
            card.Add(Text("Письмо через переправу", "campaign-heading"));
            card.Add(Text(atWhiteFord ? "Староста Белого Брода" : "Управляющий Ольхового Двора", "campaign-subtitle"));
            string task = campaign.Delivery switch
            {
                DeliveryStage.CarryingLetter when atWhiteFord => "Письмо у тебя. Отвези его управляющему Ольхового Двора.",
                DeliveryStage.CarryingLetter => "Управляющий ждёт письмо из Белого Брода. Передай ему запечатанный свёрток.",
                DeliveryStage.Completed => DeliverySummary(),
                _ when atWhiteFord => $"Староста просит доставить запечатанное письмо в Ольховый Двор. Награда · {RegionalCampaign.DeliveryRewardMarks} марки.",
                _ => "Управляющий ждёт письмо из Белого Брода. Его можно забрать у старосты."
            };
            card.Add(Text(task, "campaign-prose", "delivery-stage"));
            if (campaign.Delivery == DeliveryStage.Completed)
                card.Add(Text($"Уровень {campaign.Hero.Level} · свободный фокус {campaign.Hero.FreeFocus}. Развитие и тренировки доступны в разделе «Персонаж».", "campaign-subtitle"));

            Button next = leave;
            if (campaign.CanAcceptDelivery)
            {
                next = Action(TakeLetter, "accept-delivery", "Взять письмо", primary: true);
                card.Add(next);
            }
            else if (campaign.CanDeliverLetter)
            {
                next = Action(() => AdvanceDelivery(campaign.DeliverLetter()), "deliver-letter", "Передать письмо", primary: true);
                card.Add(next);
            }
            Focus(next);
        }

        private void AdvanceDelivery(bool changed)
        {
            if (changed) RenderSettlement();
        }

        private void TakeLetter()
        {
            if (!campaign.AcceptDelivery()) return;
            if (visit != null) RenderElderDialogue();
            else RenderSettlement();
        }

        private void AddSaveButtons(VisualElement actions)
        {
            saveButton = Action(SaveCampaign, "save-campaign", "Сохранить");
            loadButton = Action(LoadCampaign, "load-campaign", "Загрузить");
            loadButton.SetEnabled(saves.HasSave);
            actions.Add(saveButton);
            actions.Add(loadButton);
        }

        private void AddSaveNotice(VisualElement page)
        {
            saveNotice = Text("", "campaign-notice", "save-notice");
            page.Add(saveNotice);
            SetSaveMessage(saveMessage);
        }

        private void SetSaveMessage(string message)
        {
            saveMessage = message;
            saveNotice.text = message;
            saveNotice.style.display = message.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void SaveCampaign()
        {
            if (travelTick != null) return;
            try
            {
                saves.Save(campaign);
                loadButton.SetEnabled(true);
                SetSaveMessage("Кампания сохранена.");
            }
            catch (CampaignSaveVersionException)
            {
                SetSaveMessage("В слоте сохранение другой версии игры.");
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or SerializationException)
            {
                SetSaveMessage("Сохранить кампанию не удалось. Проверь доступ к папке сохранений.");
            }
        }

        private void LoadCampaign()
        {
            if (travelTick != null) return;
            try
            {
                var loaded = saves.Load(out bool usedBackup);
                campaign = loaded;
                selected = campaign.Location;
                arrival = "";
                saveMessage = usedBackup ? "Загружена резервная копия кампании." : "Кампания загружена.";
                RenderLocation();
            }
            catch (CampaignSaveVersionException)
            {
                SetSaveMessage("Для этого сохранения нужна другая версия игры.");
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                SetSaveMessage("Загрузить кампанию не удалось. Файл повреждён или недоступен.");
            }
        }

        private void OpenJournal()
        {
            journalPage = 0;
            RenderJournal("back-to-map");
        }

        private void RenderJournal(string focus)
        {
            var page = Page();
            var back = Action(RenderMap, "back-to-map", "К карте");
            page.Add(back);
            page.Add(Text("Летопись мира", "campaign-title"));

            var entries = campaign.Journal;
            int newest = entries.Count - 1 - journalPage * EntriesPerPage;
            int oldest = Math.Max(0, newest - EntriesPerPage + 1);
            page.Add(Text($"Год {campaign.Year} · записи {oldest + 1}–{newest + 1} из {entries.Count}", "campaign-subtitle"));
            for (int i = newest; i >= oldest; i--)
            {
                Entry entry = entries[i];
                var row = new VisualElement { name = "chronicle-entry" };
                row.AddToClassList("campaign-entry");
                row.Add(Text($"Год {entry.Year}", "campaign-entry-year"));
                row.Add(Text(CampaignChronicle.Describe(entry), "campaign-entry-text"));
                page.Add(row);
            }

            var actions = new VisualElement();
            actions.AddToClassList("campaign-actions");
            page.Add(actions);
            if (journalPage > 0) actions.Add(Action(() => ChangeJournalPage(-1), "newer-entries", "К свежим записям"));
            if (oldest > 0) actions.Add(Action(() => ChangeJournalPage(1), "older-entries", "К ранним записям"));
            Focus(page.Q<Button>(focus) ?? back);
        }

        private void ChangeJournalPage(int step)
        {
            journalPage += step;
            RenderJournal(step > 0 ? "older-entries" : "newer-entries");
        }

        private VisualElement Page()
        {
            root.Clear();
            var scroll = new ScrollView { focusable = false };
            scroll.AddToClassList("campaign-scroll");
            scroll.contentContainer.focusable = false;
            var page = new VisualElement();
            page.AddToClassList("campaign-page");
            scroll.RegisterCallback<FocusInEvent>(evt =>
            {
                if (evt.target is Button button) scroll.ScrollTo(button);
            });
            scroll.Add(page);
            root.Add(scroll);
            return page;
        }

        private static Label Text(string text, string style, string name = null)
        {
            var label = new Label(text) { name = name };
            label.AddToClassList(style);
            return label;
        }

        private static VisualElement ActionRow(VisualElement parent)
        {
            var actions = new VisualElement();
            actions.AddToClassList("campaign-actions");
            parent.Add(actions);
            return actions;
        }

        private static Button Action(Action clicked, string name, string text, bool primary = false)
        {
            var button = new Button(clicked) { name = name, text = text };
            button.AddToClassList("campaign-action");
            if (primary) button.AddToClassList("campaign-primary");
            return button;
        }

        private static void Focus(Button button) => button.schedule.Execute(button.Focus);
    }
}
