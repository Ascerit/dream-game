using System.Linq;
using Chronicle;

namespace DreamGame
{
    internal static class CampaignChronicle
    {
        // The names follow the founding order used by the world atlas.
        private static readonly string[] Lords =
            ("Ардаль Берен Вальден Гарн Дорея Эссен Фальк Лирия Селвия Рундар Эйвен Торн Ордия Вельс Норвен Хельм " +
             "Ильдар Брена Ривен Карден Астэр Кельт Ондар Ферн Тирия Грейн Рошен Марен Верес Кассар").Split(' ');

        internal static string House(int id) => "дом «" + Lords[id] + "»";

        private static string Others(Entry entry) => string.Join(", ", entry.Others.Select(id => $"«{Lords[id]}»"));

        internal static string Describe(Entry entry)
        {
            string a = House(entry.A);
            string b = entry.B < 0 ? "" : House(entry.B);
            int n = entry.Value;
            return entry.Kind switch
            {
                EventKind.Succession => $"В роду «{Lords[entry.A]}» на престол вступает наследник {n + 1}-го поколения.",
                EventKind.HarvestFailure => $"Во владениях рода «{Lords[entry.A]}» неурожай.",
                EventKind.Trade => $"{a} и {b} заключают торговый договор до {entry.Year + n}-го года.",
                EventKind.Claim => $"{a} начинает войну против рода «{Lords[entry.B]}» за родовые земли.",
                EventKind.Expansion => $"{a} начинает войну за земли рода «{Lords[entry.B]}».",
                EventKind.Peace when n > 0 => $"{a} и {b} заключают мир. Передано земель: {n}.",
                EventKind.Peace => $"{a} и {b} заключают мир с сохранением границ.",
                EventKind.Annexation => $"{b} теряет независимость. Его земли получает {a}.",
                EventKind.Independence => $"{a} возвращает независимость.",
                EventKind.Seal => $"Печать основателя переходит к правителю рода «{Lords[entry.A]}».",
                EventKind.CouncilVeto => $"Совет рода «{Lords[entry.A]}» отклоняет новую войну с родом «{Lords[entry.B]}». Фронты: {n}.",
                EventKind.WarLapsed => $"Война между родами «{Lords[entry.A]}» и «{Lords[entry.B]}» прекращается.",
                EventKind.Alliance => $"{a} и {b} заключают оборонительный союз до {entry.Year + n}-го года.",
                EventKind.Coalition => $"Роды {Others(entry)} объединяются против рода «{Lords[entry.A]}».",
                EventKind.CoalitionEnd => $"Коалиция против рода «{Lords[entry.A]}» распускается.",
                EventKind.AlliedAid => $"{a} отправляет союзнику «{Lords[entry.B]}» {n} монет.",
                EventKind.CoalitionAid => $"{a} отправляет участнику коалиции «{Lords[entry.B]}» {n} монет.",
                EventKind.Compensation => $"{b} выплачивает роду «{Lords[entry.A]}» {n} монет за урегулирование спора.",
                EventKind.Mediation => $"Посредничество завершает спор между родами «{Lords[entry.A]}» и «{Lords[entry.B]}».",
                _ => $"{a}: {entry.Kind}"
            };
        }
    }
}
