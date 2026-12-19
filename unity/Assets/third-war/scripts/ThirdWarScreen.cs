using System;
using Chronicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace DreamGame
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class ThirdWarScreen : MonoBehaviour
    {
        private ThirdWarStory story;
        private VisualElement root;
        private ThirdWarChoice? selected;
        private bool showingAutumn;

        private ThirdWarCouncil Council => story.Spring;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            if (story == null) StartStory(ThirdWarCouncil.DefaultTreasuryMarks, true);
            else Render();
        }

        private void StartStory(int treasury, bool trustsCrown)
        {
            story = new ThirdWarStory(Guid.NewGuid(), treasury, trustsCrown);
            selected = null;
            ShowSpring();
        }

        private void StartNextSpring()
        {
            story.StartNextSpring(Guid.NewGuid(), ThirdWarCouncil.DefaultTreasuryMarks);
            selected = null;
            ShowSpring();
        }

        private void ShowSpring()
        {
            showingAutumn = false;
            Render();
        }

        private void ShowAutumn()
        {
            showingAutumn = true;
            Render();
        }

        private void Render()
        {
            root.Clear();
            root.AddToClassList("council");
            var scroll = new ScrollView { focusable = false };
            scroll.contentContainer.focusable = false;
            scroll.AddToClassList("scroll");
            root.Add(scroll);
            var page = new VisualElement();
            page.AddToClassList("page");
            scroll.Add(page);

            var preferredFocus = showingAutumn ? RenderAutumn(page) : RenderSpring(page);
            var firstAction = (preferredFocus == null ? null : page.Q<Button>(preferredFocus)) ??
                page.Query<Button>().Where(button => button.enabledSelf).First();
            scroll.RegisterCallback<FocusInEvent>(evt =>
            {
                if (evt.target is Button button) scroll.ScrollTo(button);
            });
            firstAction?.schedule.Execute(firstAction.Focus);
        }

        private string RenderSpring(VisualElement page)
        {
            page.Add(Text("БЕЛЫЙ БРОД  /  ВЕСЕННИЙ СОВЕТ", "eyebrow"));
            page.Add(Text("Третья война", "title"));
            page.Add(Text("Сосед закрыл мост. На другом берегу осталось зерно для мельницы.", "intro"));

            var council = Council;
            var result = council.GetResult(council.MeetingId);
            var stats = new VisualElement();
            stats.AddToClassList("stats");
            stats.Add(Text($"Казна · {council.TreasuryMarks} марок", "stat"));
            stats.Add(Text($"Фронты · {result?.ActiveWarsAfter ?? ThirdWarCouncil.CurrentWars}", "stat"));
            stats.Add(Text($"Ремонт · {ThirdWarCouncil.MillRepairMarks} марки", "stat"));
            page.Add(stats);

            if (result == null)
            {
                RenderChoices(page);
                return selected.HasValue ? $"choice-{selected.Value}" : null;
            }

            RenderResult(page, result);
            return story.CanResolveAutumn || story.AutumnResult != null ? "open-autumn" : "next-spring";
        }

        private void RenderChoices(VisualElement page)
        {
            page.Add(Text("До голосования есть время на одну встречу", "heading"));
            page.Add(Text($"Для новой войны нужны {ThirdWarCouncil.VotesRequired} голоса. Полная цена похода — {ThirdWarCouncil.WarCostMarks} марок.", "muted"));
            foreach (var offer in Council.Offers)
            {
                var button = Offer(() => Select(offer.Choice), $"choice-{offer.Choice}", Title(offer.Choice),
                    offer.IsAvailable ? Terms(offer) : "Недостаточно денег. " + Terms(offer));
                button.EnableInClassList("selected", selected == offer.Choice);
                button.SetEnabled(offer.IsAvailable);
                page.Add(button);
            }

            var submit = ActionButton(Submit, "submit", "Вынести на голосование", "primary");
            submit.SetEnabled(selected.HasValue);
            page.Add(submit);
            AddScenarios(page);
        }

        private void Select(ThirdWarChoice choice)
        {
            selected = choice;
            root.Query<Button>(className: "offer").ForEach(button =>
                button.EnableInClassList("selected", button.name == $"choice-{choice}"));
            root.Q<Button>("submit").SetEnabled(true);
        }

        private void Submit()
        {
            if (!selected.HasValue) return;
            Council.Resolve(Council.MeetingId, selected.Value);
            Render();
        }

        private void RenderResult(VisualElement page, ThirdWarResult result)
        {
            page.Add(Text(result.WarDeclared ? "Совет объявил войну" : "Совет отклонил войну", "heading"));
            page.Add(Text($"За — {result.VotesFor}    Против — {result.VotesAgainst}", "tally"));
            var summary = new VisualElement();
            summary.AddToClassList("report");
            summary.Add(Text($"Потрачено · {result.SpentMarks}    В залоге · {result.PledgedMarks}    Доступно · {result.AvailableMarks}", "offer-title"));
            summary.Add(Text(result.GrainSecured ? "Доставка зерна обеспечена." : "Поставка зерна остаётся под угрозой.", "offer-body"));
            summary.Add(Text(result.CanRepairMill ? "На ремонт мельницы хватает средств." : "На ремонт мельницы не хватает свободных средств.", "offer-body"));
            if (result.BridgeClaimRenounced) summary.Add(Text("Корона отказалась от притязаний на мост.", "offer-body"));
            if (result.AutumnHearingPromised) summary.Add(Text("Осенью корона обязалась провести слушание.", "offer-body"));
            if (result.RichardTollRightOnVictory) summary.Add(Text("Если корона победит, пошлина достанется дому Ричарда.", "offer-body"));
            page.Add(summary);
            var actions = new VisualElement();
            actions.AddToClassList("season-actions");
            if (story.CanResolveAutumn)
                actions.Add(ActionButton(ShowAutumn, "open-autumn", "Перейти к осеннему слушанию", "primary"));
            else if (story.AutumnResult != null)
                actions.Add(ActionButton(ShowAutumn, "open-autumn", "Итоги осеннего слушания", "secondary"));
            AddNextSpring(actions);
            page.Add(actions);
            foreach (var vote in result.Votes)
            {
                string ballot = vote.InFavor ? "за" : "против";
                page.Add(Text($"{Member(vote.Member)} · {ballot}. {Reason(vote.Reason)}", "vote"));
            }
            AddScenarios(page);
        }

        private string RenderAutumn(VisualElement page)
        {
            page.AddToClassList("autumn");
            page.Add(Text("БЕЛЫЙ БРОД  /  ОСЕНЬ", "eyebrow"));
            page.Add(Text("Осеннее слушание", "title"));

            var result = story.AutumnResult;
            if (result == null)
            {
                page.Add(Text("Весной хозяйка парома доставила зерно в обход моста. " +
                    "Теперь она просит подтвердить свои права по грамоте. Ричард хочет получить переправу для своего дома.",
                    "intro"));
                page.Add(Offer(() => ResolveAutumn(ThirdWarAutumnChoice.HoldHearing), "hold-hearing",
                    "Провести слушание", "Рассмотреть грамоту и выполнить весеннее обещание."));
                page.Add(Offer(() => ResolveAutumn(ThirdWarAutumnChoice.PostponeHearing), "postpone-hearing",
                    "Отложить ради Ричарда", "Оставить спор открытым и заручиться поддержкой герцога для следующей реформы."));
            }
            else
            {
                page.Add(Text(result.PromiseKept ? "Корона выполнила обещание" : "Корона нарушила обещание", "heading"));
                var summary = new VisualElement { name = "autumn-result" };
                summary.AddToClassList("report");
                summary.Add(Text(result.FerryRightConfirmed
                    ? "Право хозяйки на переправу подтверждено."
                    : "Право на переправу остаётся предметом спора.", "outcome-line"));
                summary.Add(Text(result.RichardSupportsReform
                    ? "Ричард обещает поддержать реформу."
                    : "Ричард отказывает в поддержке реформы.", "outcome-line"));
                summary.Add(Text(result.FerryKeeperTrustsCrown
                    ? "Хозяйка доверяет короне."
                    : "Хозяйка не доверяет короне.", "outcome-line"));
                summary.Add(Text($"Освобождено из залога · {result.ReleasedPledgeMarks}    Доступно в казне · {result.AvailableMarks}",
                    "offer-title"));
                page.Add(summary);
            }

            var actions = new VisualElement();
            actions.AddToClassList("season-actions");
            AddNextSpring(actions);
            actions.Add(ActionButton(ShowSpring, "back-to-council", "К итогам весны", "secondary"));
            page.Add(actions);
            return result == null ? "hold-hearing" : "next-spring";
        }

        private void ResolveAutumn(ThirdWarAutumnChoice choice)
        {
            story.ResolveAutumn(Council.MeetingId, choice);
            Render();
        }

        private void AddNextSpring(VisualElement actions)
        {
            if (story.CanStartNextSpring)
                actions.Add(ActionButton(StartNextSpring, "next-spring", "Начать следующую весну", "primary"));
        }

        private void AddScenarios(VisualElement page)
        {
            page.Add(Text("Начать новую пробную партию", "muted"));
            var cases = new VisualElement();
            cases.AddToClassList("cases");
            cases.Add(ActionButton(() => StartStory(ThirdWarCouncil.DefaultTreasuryMarks, true), "scenario-standard",
                "Обычная · 6 марок", "secondary"));
            cases.Add(ActionButton(() => StartStory(ThirdWarCouncil.DefaultTreasuryMarks, false), "scenario-pledge",
                "Хозяйка требует залог", "secondary"));
            cases.Add(ActionButton(() => StartStory(9, true), "scenario-rich", "Богатая казна · 9 марок", "secondary"));
            page.Add(cases);
        }

        private static Button Offer(Action action, string name, string title, string description)
        {
            var button = ActionButton(action, name, null, "offer");
            button.Add(Text(title, "offer-title"));
            button.Add(Text(description, "offer-body"));
            return button;
        }

        private static Button ActionButton(Action action, string name, string caption, string style)
        {
            var button = new Button(action) { name = name, text = caption };
            button.AddToClassList(style);
            return button;
        }

        private static Label Text(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        private static string Title(ThirdWarChoice choice) => choice switch
        {
            ThirdWarChoice.Envoy => "Посол соседа",
            ThirdWarChoice.FerryKeeper => "Хозяйка парома",
            ThirdWarChoice.DukeRichard => "Герцог Ричард",
            _ => "Вынести предложение без встречи"
        };

        private static string Terms(ThirdWarOffer offer) => offer.Choice switch
        {
            ThirdWarChoice.Envoy => $"Заплатить {offer.MeetingPaymentMarks} марки и отказаться от притязаний. Мост откроется на сезон.",
            ThirdWarChoice.FerryKeeper => offer.PledgedMarks == 0
                ? "Доставить зерно в обход моста. Взамен провести слушание осенью."
                : $"Доставить зерно в обход моста. Пообещать слушание и оставить {offer.PledgedMarks} марки в залоге.",
            ThirdWarChoice.DukeRichard => $"Герцог заплатит {offer.RichardContributionMarks} из {ThirdWarCouncil.WarCostMarks} марок. При победе он получит право на пошлину.",
            _ => "Дать совету проголосовать по исходным условиям."
        };

        private static string Member(ThirdWarMember member) => member switch
        {
            ThirdWarMember.Richard => "Ричард",
            ThirdWarMember.Albert => "Альберт",
            ThirdWarMember.Henry => "Генрих",
            ThirdWarMember.William => "Вильгельм",
            _ => "Эдмунд"
        };

        private static string Reason(ThirdWarVoteReason reason) => reason switch
        {
            ThirdWarVoteReason.AncestralClaim => "Это земля моего отца.",
            ThirdWarVoteReason.WarExhaustion => "Две мои деревни уже опустели.",
            ThirdWarVoteReason.FutureDemands => "Уступим сейчас — завтра потребуют больше.",
            ThirdWarVoteReason.TradeAtRisk => "За мостом мои склады и покупатели.",
            ThirdWarVoteReason.GrainSecured => "Зерно уже доставят.",
            ThirdWarVoteReason.RepairFunded => "После похода на мельницу хватит.",
            _ => "После оплаты похода на мельницу не хватит."
        };
    }
}
