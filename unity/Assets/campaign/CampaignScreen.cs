using System;
using Chronicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace DreamGame
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class CampaignScreen : MonoBehaviour
    {
        private const float TravelSeconds = 1.1f;
        private const int EntriesPerPage = 12;

        private VisualElement root;
        private RegionalCampaign campaign;
        private RegionMap map;
        private SettlementId selected;
        private Button travelButton;
        private Button journalButton;
        private Label calendar;
        private Label location;
        private Label detailsTitle;
        private Label details;
        private Label notice;
        private string arrival = "";
        private IVisualElementScheduledItem travelTick;
        private int journalPage;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.AddToClassList("campaign-root");
            if (campaign == null) RenderStart();
            else RenderMap();
        }

        private void OnDisable()
        {
            travelTick?.Pause();
            travelTick = null;
        }

        private void RenderStart()
        {
            var page = Page();
            page.AddToClassList("campaign-start");
            page.Add(Text("Белый Брод", "campaign-title"));
            page.Add(Text("Пограничная кампания", "campaign-subtitle"));
            var start = Action(StartCampaign, "new-game", "Новая игра", primary: true);
            page.Add(start);
            Focus(start);
        }

        private void StartCampaign()
        {
            campaign = new RegionalCampaign();
            selected = campaign.Location;
            RenderMap();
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
            journalButton = Action(OpenJournal, "open-journal", "Летопись");
            header.Add(journalButton);
            page.Add(header);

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
            travelButton = Action(BeginTravel, "travel", "В путь", primary: true);
            sidebar.Add(travelButton);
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
            location.text = travelling ? "В дороге" : $"Вы здесь · {RegionMap.NameOf(campaign.Location)}";
            detailsTitle.text = RegionMap.NameOf(selected);
            string lord = CampaignChronicle.House(campaign.OwnerOf(selected));
            details.text = selected == campaign.Location ? $"Владелец · {lord}" :
                $"Владелец · {lord}\nПуть займёт {RegionalCampaign.RoadDays} дней";
            travelButton.SetEnabled(!travelling && campaign.CanTravelTo(selected));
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
                campaign.TravelTo(destination);
                int newRecords = campaign.Journal.Count - before;
                arrival = $"Прибытие · {RegionMap.NameOf(destination)}.";
                if (newRecords > 0) arrival += $" Новых записей в летописи: {newRecords}.";
                UpdateMap();
                Focus(map.ButtonFor(destination));
            }).Every(16);
            UpdateMap();
        }

        private static float RoadPosition(SettlementId id) => id == SettlementId.WhiteFord ? 0f : 1f;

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
