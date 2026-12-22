using System;
using Chronicle;
using UnityEngine.UIElements;

namespace DreamGame
{
    public sealed partial class CampaignScreen
    {
        private static readonly string[] SexNames = { "Мужской", "Женский" };
        private static readonly string[] Families = { "Земледельцы", "Кузнецы", "Купцы" };
        private static readonly string[] TrainingNames = { "Обоз", "Кузница", "Рынок" };
        private static readonly string[] TrainingStories =
        {
            "В обозе тебе поручали следить за запасами и выбирать места для ночлега.",
            "В кузнице мастер учил тебя определять жар металла по цвету и держать ритм удара.",
            "На торгу тебе доверяли взвешивать товар и договариваться о цене."
        };

        private void RenderCreation()
        {
            var page = Page();
            page.Add(Text("Белый Брод   /   Новая игра", "campaign-subtitle"));
            page.Add(Text("Твоя история", "campaign-title"));
            var layout = new VisualElement();
            layout.AddToClassList("campaign-layout");
            page.Add(layout);
            var form = HeroPanel(layout);
            var preview = HeroPanel(layout);
            var initial = new CampaignHero();
            var name = new TextField("Имя") { name = "hero-name", maxLength = CampaignHero.MaxNameLength, value = initial.Name };
            var age = new IntegerField($"Возраст ({CampaignHero.MinAge}–{CampaignHero.MaxAge})")
                { name = "hero-age", value = initial.AgeAtStart };
            form.Add(name);
            form.Add(age);
            var sex = initial.Sex;
            var family = initial.Family;
            var training = initial.Training;
            var draft = initial;
            var error = Text("", "campaign-notice", "creation-error");
            var start = Action(() => StartCampaign(draft), "start-campaign", "Начать путь", primary: true);
            AddChoices(form, "Пол", "sex", SexNames, (int)sex, i => { sex = (HeroSex)i; UpdatePreview(); });
            AddChoices(form, "Семья", "family", Families, (int)family, i => { family = (FamilyOrigin)i; UpdatePreview(); });
            AddChoices(form, "Занятие в юности", "training", TrainingNames, (int)training,
                i => { training = (Apprenticeship)i; UpdatePreview(); });
            form.Add(error);
            var actions = ActionRow(form);
            actions.Add(start);
            var back = Action(RenderStart, "cancel-creation", "Назад");
            actions.Add(back);
            ConnectField(name, back, age);
            ConnectField(age, name, form.Q<Button>("sex-0"));

            void UpdatePreview()
            {
                var trimmed = name.value.Trim();
                bool validName = CampaignHero.IsValidName(trimmed);
                error.text = !validName ? "Введи имя буквами. Можно использовать пробел, дефис и апостроф." :
                    age.value < CampaignHero.MinAge || age.value > CampaignHero.MaxAge ?
                    $"Выбери возраст от {CampaignHero.MinAge} до {CampaignHero.MaxAge} лет." : "";
                bool valid = error.text.Length == 0;
                error.style.display = valid ? DisplayStyle.None : DisplayStyle.Flex;
                start.SetEnabled(valid);
                draft = new CampaignHero(validName ? trimmed : initial.Name, sex,
                    valid ? age.value : initial.AgeAtStart, family, training);
                preview.Clear();
                AddStats(preview, draft);
            }

            name.RegisterValueChangedCallback(_ => UpdatePreview());
            age.RegisterValueChangedCallback(_ => UpdatePreview());
            UpdatePreview();
            name.schedule.Execute(name.Focus);
        }

        private static void ConnectField(VisualElement field, VisualElement previous, VisualElement next)
        {
            // Text editing consumes the Input System's Tab navigation before it reaches the panel.
            field.RegisterCallback<NavigationMoveEvent>(evt =>
            {
                if (evt.direction != NavigationMoveEvent.Direction.Next &&
                    evt.direction != NavigationMoveEvent.Direction.Previous) return;
                evt.StopImmediatePropagation();
                var target = evt.direction == NavigationMoveEvent.Direction.Next ? next : previous;
                target.Focus();
                target.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(target);
            }, TrickleDown.TrickleDown);
        }

        private static void AddChoices(VisualElement parent, string title, string prefix, string[] options,
            int current, Action<int> select)
        {
            parent.Add(Text(title, "hero-label"));
            var row = ActionRow(parent);
            var buttons = new Button[options.Length];
            void Highlight(int index)
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i].EnableInClassList("hero-selected", index == i);
                    buttons[i].text = index == i ? "• " + options[i] : options[i];
                }
            }
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                buttons[i] = Action(() => { Highlight(index); select(index); }, prefix + "-" + i, options[i]);
                row.Add(buttons[i]);
            }
            Highlight(current);
        }

        private static VisualElement HeroPanel(VisualElement parent)
        {
            var panel = new VisualElement();
            panel.AddToClassList("hero-panel");
            parent.Add(panel);
            return panel;
        }

        private static void AddStats(VisualElement panel, CampaignHero hero)
        {
            panel.Add(Text("Характеристики", "campaign-heading"));
            var columns = new VisualElement();
            columns.AddToClassList("campaign-layout");
            panel.Add(columns);
            var left = new VisualElement();
            var right = new VisualElement();
            columns.Add(left);
            columns.Add(right);
            left.AddToClassList("hero-column");
            right.AddToClassList("hero-column");
            AddStat(left, "Сила", hero.Strength);
            AddStat(left, "Ловкость", hero.Agility);
            AddStat(left, "Выносливость", hero.Endurance);
            AddStat(left, "Телосложение", hero.Constitution);
            AddStat(right, "Интеллект", hero.Intelligence);
            AddStat(right, "Восприятие", hero.Perception);
            AddStat(right, "Харизма", hero.Charisma);
            AddStat(right, "Сила воли", hero.Willpower);
            panel.Add(Text("Навыки", "hero-section"));
            AddStat(panel, "Атлетика", hero.Athletics);
            AddStat(panel, "Кузнечное дело", hero.Smithing);
            AddStat(panel, "Торговля", hero.Trading);
            AddStat(panel, "Логистика", hero.Logistics, "hero-logistics");
            panel.Add(Text(TrainingStories[(int)hero.Training], "hero-story"));
        }

        private static void AddStat(VisualElement parent, string title, int value, string id = null)
        {
            var row = new VisualElement();
            row.AddToClassList("hero-stat");
            row.Add(Text(title, "hero-label"));
            row.Add(Text(value.ToString(), "hero-value", id));
            parent.Add(row);
        }

        private void RenderHero()
        {
            var hero = campaign.Hero;
            var page = Page();
            var back = Action(RenderLocation, "close-hero", campaign.IsInsideSettlement ? "В поселение" : "К карте");
            page.Add(back);
            page.Add(Text(hero.Name, "campaign-title", "hero-title"));
            page.Add(Text($"Возраст · {campaign.HeroAge}    Пол · {SexNames[(int)hero.Sex]}    Семья · {Families[(int)hero.Family]}",
                "campaign-subtitle"));
            var layout = new VisualElement();
            layout.AddToClassList("campaign-layout");
            page.Add(layout);
            AddStats(HeroPanel(layout), hero);
            var journal = HeroPanel(layout);
            journal.Add(Text("Жизненный путь", "campaign-heading"));
            journal.Add(Text($"Юность · {TrainingNames[(int)hero.Training]}", "campaign-subtitle"));
            journal.Add(Text(campaign.Delivery switch
            {
                DeliveryStage.Completed => $"Письмо из Белого Брода доставлено управляющему Ольхового Двора. Награда · {campaign.DeliveryPayment} марки. Логистика +1.",
                DeliveryStage.CarryingLetter => "У тебя письмо старосты Белого Брода. Адресат ждёт в Ольховом Дворе.",
                _ => "В Белом Броде староста ищет человека, которому можно доверить письмо."
            }, "campaign-prose"));
            Focus(back);
        }
    }
}
