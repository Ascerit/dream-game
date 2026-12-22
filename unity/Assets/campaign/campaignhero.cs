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
            var kit = Text("", "inventory-note", "starting-items");
            StartingAttributes manual = null;
            var start = Action(() => StartCampaign(draft, manual), "start-campaign", "Начать путь", primary: true);
            AddChoices(form, "Пол", "sex", SexNames, (int)sex, i => { sex = (HeroSex)i; UpdatePreview(); });
            AddChoices(form, "Семья", "family", Families, (int)family, i => { family = (FamilyOrigin)i; UpdatePreview(); });
            AddChoices(form, "Занятие в юности", "training", TrainingNames, (int)training,
                i => { training = (Apprenticeship)i; UpdatePreview(); });
            form.Add(error);
            var actions = ActionRow(form);
            actions.Add(start);
            var back = Action(RenderStart, "cancel-creation", "Назад");
            actions.Add(back);
            form.Add(kit);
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
                start.SetEnabled(valid && (manual == null || manual.Remaining == 0));
                draft = new CampaignHero(validName ? trimmed : initial.Name, sex,
                    valid ? age.value : initial.AgeAtStart, family, training);
                kit.text = StartingItems(draft.Inventory);
                preview.Clear();
                if (manual == null)
                {
                    AddStats(preview, draft);
                    preview.Add(Action(() =>
                    {
                        manual = new StartingAttributes(family, training);
                        UpdatePreview();
                        Focus(preview.Q<Button>("minus-Strength"));
                    }, "manual-stats", "Распределить вручную"));
                }
                else
                {
                    AddManualStats(preview, manual, UpdatePreview);
                    preview.Add(Action(() =>
                    {
                        manual = null;
                        UpdatePreview();
                        Focus(preview.Q<Button>("manual-stats"));
                    }, "reset-stats", "Вернуть по биографии"));
                    AddInitialSkills(preview, draft);
                }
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
            AddInitialSkills(panel, hero);
            panel.Add(Text(TrainingStories[(int)hero.Training], "hero-story"));
        }

        private static void AddInitialSkills(VisualElement panel, CampaignHero hero)
        {
            panel.Add(Text("Навыки", "hero-section"));
            AddStat(panel, "Атлетика", hero.Athletics);
            AddStat(panel, "Кузнечное дело", hero.Smithing);
            AddStat(panel, "Торговля", hero.Trading);
            AddStat(panel, "Логистика", hero.Logistics, "hero-logistics");
        }

        private static void AddStat(VisualElement parent, string title, int value, string id = null)
        {
            var row = new VisualElement();
            row.AddToClassList("hero-stat");
            row.Add(Text(title, "hero-label"));
            row.Add(Text(value.ToString(), "hero-value", id));
            parent.Add(row);
        }

        private static readonly string[] AttributeNames =
            { "Сила", "Ловкость", "Выносливость", "Телосложение", "Интеллект", "Восприятие", "Харизма", "Сила воли" };
        private static readonly string[] SkillNames = { "Атлетика", "Кузнечное дело", "Торговля", "Логистика" };
        private static readonly string[] Exercises = { "Пробежка", "Ковка", "Торг на рынке", "Сбор обоза" };

        private static Button StepButton(Action click, string id, string sign, string title, bool enabled)
        {
            var button = Action(click, id, sign);
            button.AddToClassList("hero-step");
            button.tooltip = title;
            button.SetEnabled(enabled);
            return button;
        }

        private static void AddManualStats(VisualElement panel, StartingAttributes draft, Action refresh)
        {
            panel.Add(Text($"Свободно · {draft.Remaining} из {StartingAttributes.Budget}", "campaign-heading", "pool"));
            panel.Add(Text($"От {StartingAttributes.Minimum} до {StartingAttributes.Maximum}. Сними очко с одной характеристики и добавь к другой.", "campaign-prose"));
            var columns = new VisualElement();
            columns.AddToClassList("campaign-layout");
            panel.Add(columns);
            for (int c = 0; c < 2; c++)
            {
                var column = new VisualElement();
                column.AddToClassList("hero-column");
                columns.Add(column);
                for (int i = c * 4; i < (c + 1) * 4; i++)
                {
                    var attribute = (HeroAttribute)i;
                    string title = AttributeNames[i];
                    var row = StatRow(column, title);
                    void Adjust(int step)
                    {
                        if (!draft.Change(attribute, step)) return;
                        refresh();
                        var minus = panel.Q<Button>("minus-" + attribute);
                        var plus = panel.Q<Button>("plus-" + attribute);
                        var target = step < 0 ? minus : plus;
                        Focus(target.enabledSelf ? target : minus.enabledSelf ? minus : plus);
                    }
                    row.Add(StepButton(() => Adjust(-1), "minus-" + attribute, "−", "Уменьшить · " + title, draft.CanChange(attribute, -1)));
                    row.Add(Text(draft[attribute].ToString(), "hero-number", "draft-" + attribute));
                    row.Add(StepButton(() => Adjust(1), "plus-" + attribute, "+", "Увеличить · " + title, draft.CanChange(attribute, 1)));
                }
            }
        }

        private static VisualElement StatRow(VisualElement panel, string title)
        {
            var row = new VisualElement();
            row.AddToClassList("hero-stat");
            row.Add(Text(title, "hero-stat-name"));
            panel.Add(row);
            return row;
        }

        private string HeroButtonText()
        {
            var hero = campaign.Hero;
            int points = hero.FreeAttributes + hero.FreeFocus;
            return points == 0 ? "Персонаж" : $"Персонаж · +{points}";
        }

        private string DeliverySummary() =>
            $"Письмо доставлено. Награда · {campaign.DeliveryPayment} марки и {CampaignHero.DeliveryExperience} опыта. " +
            $"Логистика · до {CampaignHero.PracticePerRank} очков практики.";

        private static void AddMeter(VisualElement parent, int current, int total)
        {
            var track = new VisualElement();
            track.AddToClassList("hero-meter");
            var fill = new VisualElement();
            fill.AddToClassList("hero-fill");
            fill.style.width = Length.Percent(100f * current / total);
            track.Add(fill);
            parent.Add(track);
        }

        private void RenderHero() => ShowProgress("close-hero", "");

        private void ShowProgress(string focus, string message)
        {
            if (message.Length > 0) saveMessage = "";
            var hero = campaign.Hero;
            var page = Page();
            page.AddToClassList("hero-progress");
            var header = new VisualElement();
            header.AddToClassList("campaign-header");
            page.Add(header);
            var back = Action(RenderLocation, "close-hero", campaign.IsInsideSettlement ? "В поселение" : "К карте");
            header.Add(back);
            header.Add(Text(hero.Name, "campaign-heading", "hero-title"));
            header.Add(Text($"Год {campaign.Year} · день {campaign.Day}", "hero-label", "hero-date"));

            var summary = new VisualElement();
            summary.AddToClassList("hero-summary");
            page.Add(summary);
            var line = StatRow(summary, $"Уровень {hero.Level}     ·     Опыт {hero.LevelProgress} / {hero.LevelCost}");
            line.Add(Text($"Всего опыта · {hero.Experience}", "hero-value", "total-xp"));
            AddMeter(summary, hero.LevelProgress, hero.LevelCost);
            summary.Add(Text(message.Length == 0 ?
                $"Каждый уровень даёт 1 очко фокуса. Каждый {CampaignHero.AttributeInterval}-й — ещё и 1 очко характеристики." : message,
                "hero-label", "progress-notice"));

            var layout = new VisualElement();
            layout.AddToClassList("campaign-layout");
            page.Add(layout);
            var stats = HeroPanel(layout);
            stats.Add(Text($"Характеристики · свободно {hero.FreeAttributes}", "hero-section", "free-stats"));
            for (int i = 0; i < AttributeNames.Length; i++)
            {
                var attribute = (HeroAttribute)i;
                string title = AttributeNames[i];
                var row = StatRow(stats, title);
                row.Add(Text(hero.Attribute(attribute).ToString(), "hero-number", "stat-" + attribute));
                if (hero.FreeAttributes > 0)
                    row.Add(StepButton(() =>
                    {
                        if (hero.Raise(attribute))
                            ShowProgress("raise-" + attribute, $"{title} · теперь {hero.Attribute(attribute)}. Потрачено 1 очко характеристик.");
                    }, "raise-" + attribute, "+", "Повысить · " + title, hero.CanRaise(attribute)));
            }

            stats.Add(Text("Жизненный путь", "hero-section"));
            stats.Add(Text($"Возраст · {campaign.HeroAge}    Пол · {SexNames[(int)hero.Sex]}    Семья · {Families[(int)hero.Family]}", "hero-label"));
            stats.Add(Text(TrainingStories[(int)hero.Training], "hero-story"));
            stats.Add(Text(campaign.Delivery switch
            {
                DeliveryStage.Completed => DeliverySummary(),
                DeliveryStage.CarryingLetter => "У тебя письмо старосты Белого Брода. Адресат ждёт в Ольховом Дворе.",
                _ => "В Белом Броде староста ищет человека, которому можно доверить письмо."
            }, "hero-story"));

            var skills = HeroPanel(layout);
            skills.Add(Text($"Навыки · свободный фокус {hero.FreeFocus}", "hero-section", "free-focus"));
            skills.Add(Text($"Очко фокуса даёт +{CampaignHero.FocusStepPercent}% к практике. Вложения постоянны.", "campaign-prose"));
            if (campaign.IsInsideSettlement)
                skills.Add(Text("Одно занятие длится день. На кнопке указан опыт.", "campaign-prose"));
            for (int i = 0; i < SkillNames.Length; i++) AddSkill(skills, (HeroSkill)i);
            if (!campaign.IsInsideSettlement)
                skills.Add(Text("Войди в поселение, чтобы тренироваться. Каждое занятие занимает один день.", "hero-story"));

            var target = page.Q<Button>(focus);
            Focus(target != null && target.enabledSelf ? target : back);
        }

        private void AddSkill(VisualElement panel, HeroSkill skill)
        {
            var hero = campaign.Hero;
            string title = SkillNames[(int)skill];
            var row = new VisualElement();
            row.AddToClassList("hero-stat");
            panel.Add(row);
            row.Add(Text(title, "hero-label"));
            row.Add(Text(hero.Rank(skill).ToString(), "hero-number", "hero-" + skill.ToString().ToLowerInvariant()));
            var (first, second) = CampaignHero.Aptitudes(skill);
            row.Add(Text($"{AttributeNames[(int)first]} + {AttributeNames[(int)second]}", "hero-pair"));
            bool full = hero.Rank(skill) == CampaignHero.MaxSkill;
            int progress = full ? CampaignHero.PracticePerRank : hero.RankProgress(skill);
            row.Add(Text(full ? "Мастерство" : $"{progress} / {CampaignHero.PracticePerRank}", "hero-label"));
            AddMeter(panel, progress, CampaignHero.PracticePerRank);
            var actions = new VisualElement();
            actions.AddToClassList("hero-actions");
            panel.Add(actions);
            actions.Add(Text($"Фокус {hero.Focus(skill)}/{CampaignHero.MaxFocus}  ·  {hero.LearningPercent(skill)}%", "hero-label", "rate-" + skill));
            actions.Add(StepButton(() =>
            {
                if (hero.InvestFocus(skill))
                    ShowProgress("focus-" + skill, $"{title} · скорость обучения {hero.LearningPercent(skill)}%.");
            }, "focus-" + skill, "+", "Вложить фокус · " + title, hero.CanFocus(skill)));
            if (!campaign.IsInsideSettlement) return;
            var train = Action(() =>
            {
                int before = hero.Experience;
                int level = hero.Level;
                int rank = hero.Rank(skill);
                if (!campaign.Train(skill)) return;
                string result = $"{title} · +{hero.Experience - before} опыта.";
                if (rank != hero.Rank(skill)) result += $" Навык вырос до {hero.Rank(skill)}.";
                if (level != hero.Level) result += $" Новый уровень · {hero.Level}.";
                ShowProgress("train-" + skill, result);
            }, "train-" + skill, $"{Exercises[(int)skill]} · +{hero.PracticeGain(skill)}");
            train.SetEnabled(campaign.CanTrain(skill));
            actions.Add(train);
        }
    }
}
