using System;
using Chronicle;
using UnityEngine;
using UnityEngine.UIElements;

namespace DreamGame
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class ThirdWarScreen : MonoBehaviour
    {
        [SerializeField] private StyleSheet theme = null;
        private ThirdWarCouncil council;
        private VisualElement root;
        private ThirdWarChoice? selected;

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            if (theme != null && !root.styleSheets.Contains(theme))
                root.styleSheets.Add(theme);
            if (council == null) StartMeeting(6, true);
            else Render();
        }

        private void StartMeeting(int treasury, bool trustsCrown)
        {
            council = new ThirdWarCouncil(Guid.NewGuid(), treasury, trustsCrown);
            selected = null;
            Render();
        }

        private void Render()
        {
            root.Clear();
            root.AddToClassList("council");
            var scroll = new ScrollView();
            scroll.AddToClassList("scroll");
            root.Add(scroll);
            var page = new VisualElement();
            page.AddToClassList("page");
            scroll.Add(page);
            page.Add(Text("БЕЛЫЙ БРОД  /  ВЕСЕННИЙ СОВЕТ", "eyebrow"));
            page.Add(Text("Третья война", "title"));
            page.Add(Text("Сосед закрыл мост. На другом берегу осталось зерно для мельницы.", "intro"));

            var result = council.GetResult(council.MeetingId);
            var stats = new VisualElement();
            stats.AddToClassList("stats");
            stats.Add(Text($"Казна · {council.TreasuryMarks} марок", "stat"));
            stats.Add(Text($"Фронты · {result?.ActiveWarsAfter ?? ThirdWarCouncil.CurrentWars}", "stat"));
            stats.Add(Text($"Ремонт · {ThirdWarCouncil.MillRepairMarks} марки", "stat"));
            page.Add(stats);

            if (result == null) RenderChoices(page);
            else RenderResult(page, result);
        }

        private void RenderChoices(VisualElement page)
        {
            page.Add(Text("До голосования есть время на одну встречу", "heading"));
            page.Add(Text($"Для новой войны нужны {ThirdWarCouncil.VotesRequired} голоса. Полная цена похода — {ThirdWarCouncil.WarCostMarks} марок.", "muted"));
            foreach (var offer in council.Offers)
            {
                var button = new Button(() => Select(offer.Choice));
                button.name = $"choice-{offer.Choice}";
                button.AddToClassList("offer");
                button.EnableInClassList("selected", selected == offer.Choice);
                button.Add(Text(Title(offer.Choice), "offer-title"));
                button.Add(Text(offer.IsAvailable ? Terms(offer) : "Недостаточно денег. " + Terms(offer), "offer-body"));
                button.SetEnabled(offer.IsAvailable);
                page.Add(button);
            }

            var submit = new Button(Submit) { text = "Вынести на голосование", name = "submit" };
            submit.AddToClassList("primary");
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
            council.Resolve(council.MeetingId, selected.Value);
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
            foreach (var vote in result.Votes)
            {
                string ballot = vote.InFavor ? "за" : "против";
                page.Add(Text($"{Member(vote.Member)} · {ballot}. {Reason(vote.Reason)}", "vote"));
            }
            AddScenarios(page);
        }

        private void AddScenarios(VisualElement page)
        {
            page.Add(Text("Начать новое заседание", "muted"));
            var cases = new VisualElement();
            cases.AddToClassList("cases");
            cases.Add(new Button(() => StartMeeting(6, true)) { text = "Обычное · 6 марок" });
            cases.Add(new Button(() => StartMeeting(6, false)) { text = "Хозяйка требует залог" });
            cases.Add(new Button(() => StartMeeting(9, true)) { text = "Богатая казна · 9 марок" });
            page.Add(cases);
        }

        private static Label Text(string text, string style)
        {
            var label = new Label(text);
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
