using System;
using System.Globalization;
using System.Linq;
using Chronicle;
using UnityEngine.UIElements;

namespace DreamGame
{
    public sealed partial class CampaignScreen
    {
        private static readonly string[] SlotNames = { "В руке", "Одежда", "Обувь", "За спиной" };

        private static string ItemName(ItemId id) => id switch
        {
            ItemId.None => "Свободно",
            ItemId.Knife => "Походный нож",
            ItemId.Hammer => "Кузнечный молот",
            ItemId.Scales => "Торговые весы",
            ItemId.Shirt => "Рабочая рубаха",
            ItemId.Doublet => "Суконный камзол",
            ItemId.Boots => "Дорожные сапоги",
            ItemId.Pack => "Заплечная сумка",
            ItemId.Iron => "Железная заготовка",
            ItemId.Letter => "Письмо старосты",
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        private static string Kilos(int grams) => (grams / 1000m).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');

        private static string StartingItems(Inventory bag)
        {
            var items = Item.Catalog.Where(item => bag.Count(item.Id) > 0).Select(item => ItemName(item.Id).ToLowerInvariant());
            return $"На старте · {bag.Marks} марок, {string.Join(", ", items)}.";
        }

        private Button InventoryButton() => Action(() => ShowInventory(false, ItemId.None), "open-inventory",
            $"Инвентарь · {campaign.Hero.Inventory.Marks} м.");

        private void ShowInventory(bool shop, ItemId selectedItem, string message = "", string target = "")
        {
            var hero = campaign.Hero;
            var bag = hero.Inventory;
            var page = Page();
            page.AddToClassList("inventory-page");
            var header = new VisualElement();
            header.AddToClassList("campaign-header");
            page.Add(header);
            var back = Action(() =>
            {
                RenderLocation();
                Focus(root.Q<Button>("open-inventory"));
            }, "close-inventory", campaign.IsInsideSettlement ? "В поселение" : "К карте");
            header.Add(back);
            header.Add(Text($"Инвентарь · {hero.Name}", "campaign-heading"));
            header.Add(Text($"Год {campaign.Year} · день {campaign.Day}", "hero-label"));
            header.Add(Text($"Марки · {bag.Marks}", "inventory-money", "wallet"));

            var layout = new VisualElement();
            layout.AddToClassList("campaign-layout");
            page.Add(layout);
            var gear = HeroPanel(layout);
            gear.name = "equipment";
            gear.Add(Text("Снаряжение", "campaign-heading"));
            foreach (GearSlot slot in Enum.GetValues(typeof(GearSlot)))
            {
                var id = bag.Worn(slot);
                gear.Add(Text(SlotNames[(int)slot], "slot-title"));
                var slotButton = Action(() => ShowInventory(false, id, target: "item-" + id),
                    "slot-" + slot, ItemName(id));
                slotButton.SetEnabled(id != ItemId.None);
                gear.Add(slotButton);
            }
            gear.Add(Text($"Груз · {Kilos(bag.WeightGrams)} / {Kilos(hero.CapacityGrams)} кг", "hero-section", "weight"));
            AddMeter(gear, bag.WeightGrams, hero.CapacityGrams);
            gear.Add(Text($"Сила {hero.Strength}  ·  Выносливость {hero.Endurance}", "inventory-note"));

            var list = HeroPanel(layout);
            list.name = "item-list";
            var tabs = ActionRow(list);
            var owned = Action(() => ShowInventory(false, selectedItem, target: "owned"), "owned", "Мои вещи", !shop);
            tabs.Add(owned);
            if (campaign.IsInsideSettlement)
                tabs.Add(Action(() => ShowInventory(true, selectedItem, target: "shop"), "shop", "Лавка", shop));

            var shown = Item.Catalog.Where(item => shop ? item.Price > 0 : bag.Count(item.Id) > 0).ToArray();
            if (!shown.Any(item => item.Id == selectedItem))
                selectedItem = shown.FirstOrDefault()?.Id ?? ItemId.None;
            foreach (var item in shown)
            {
                var id = item.Id;
                string suffix = shop ? $"  ·  {item.Price} м." :
                    bag.IsEquipped(id) ? (item.Slot == GearSlot.Hand ? "  ·  в руке" : "  ·  надето") :
                    bag.Count(id) > 1 ? $"  × {bag.Count(id)}" : "";
                var pick = Action(() => ShowInventory(shop, id, target: "item-" + id), "item-" + id, ItemName(id) + suffix);
                pick.EnableInClassList("inventory-selected", id == selectedItem);
                list.Add(pick);
            }
            if (shown.Length == 0) list.Add(Text("Вещей пока нет.", "campaign-prose"));
            list.Add(Text(shop ? "Цена за одну вещь. Продажа доступна во вкладке «Мои вещи»." :
                campaign.IsInsideSettlement ? "Выбери вещь, чтобы использовать или продать её." :
                "Лавка доступна в поселении.", "inventory-note"));

            var detail = HeroPanel(layout);
            detail.name = "item-details";
            if (selectedItem != ItemId.None) ShowItem(detail, Item.Get(selectedItem), shop);
            detail.Add(Text(message, "hero-value", "item-result"));

            var next = page.Q<Button>(target);
            if (next == null || !next.enabledSelf) next = page.Q<Button>("item-" + selectedItem) ?? owned;
            Focus(next);
        }

        private void ShowItem(VisualElement panel, Item item, bool shop)
        {
            var hero = campaign.Hero;
            var bag = hero.Inventory;
            var id = item.Id;
            panel.Add(new ItemIcon(id));
            panel.Add(Text(ItemName(id), "campaign-heading", "item-name"));
            panel.Add(Text($"Вес · {Kilos(item.Grams)} кг    У тебя · {bag.Count(id)}", "campaign-subtitle"));
            if (id == ItemId.Letter)
            {
                panel.Add(Text("Запечатано старостой Белого Брода. Передай письмо управляющему Ольхового Двора.", "campaign-prose"));
                panel.Add(Text("Предмет поручения. Продать нельзя.", "hero-value"));
                return;
            }

            if (item.Slot is GearSlot slot)
            {
                var current = bag.Worn(slot);
                panel.Add(Text($"{SlotNames[(int)slot]} · {ItemName(current)}", "campaign-prose"));
            }
            if (item.Skill is HeroSkill skill)
                panel.Add(Text($"{SkillNames[(int)skill]} · +{item.PracticeBonus} к базовой практике", "hero-value"));
            if (item.RequiredStrength > 0)
                panel.Add(Text($"Требуется сила {item.RequiredStrength} · у тебя {hero.Strength}", "hero-label"));
            if (item.ExtraCapacity > 0)
                panel.Add(Text($"Вместимость +{Kilos(item.ExtraCapacity)} кг", "hero-value"));
            if (id == ItemId.Iron)
                panel.Add(Text("На занятие в кузнице уйдёт одна заготовка и один день.", "inventory-note"));

            if (shop)
            {
                ItemButton(panel, item, ItemAction.Buy, $"Купить · {item.Price} м.");
                return;
            }

            if (bag.IsEquipped(id))
                ItemButton(panel, item, ItemAction.Remove, "Снять");
            else
            {
                if (item.Slot.HasValue)
                    ItemButton(panel, item, ItemAction.Equip, item.Slot == GearSlot.Hand ? "Взять в руку" : "Надеть");
                if (id == ItemId.Iron)
                    ItemButton(panel, item, ItemAction.Forge, $"Практика в кузнице · +{campaign.ForgingGain}");
                if (campaign.IsInsideSettlement)
                    ItemButton(panel, item, ItemAction.Sell, $"Продать · {item.SalePrice} м.");
            }
        }

        private void ItemButton(VisualElement panel, Item item, ItemAction action, string label)
        {
            var issue = campaign.CheckItem(item.Id, action);
            var button = Action(() =>
            {
                int xp = campaign.Hero.Experience;
                if (campaign.UseItem(item.Id, action) != ItemIssue.None) return;
                saveMessage = "";
                string result = action switch
                {
                    ItemAction.Buy => $"Покупка · −{item.Price} м.",
                    ItemAction.Sell => $"Продажа · +{item.SalePrice} м.",
                    ItemAction.Forge => $"Ковка · +{campaign.Hero.Experience - xp} опыта за день.",
                    ItemAction.Equip => "Снаряжение обновлено.",
                    _ => "Вещь снята."
                };
                ShowInventory(action == ItemAction.Buy, item.Id, $"{ItemName(item.Id)}\n{result}", "item-" + item.Id);
            }, "action-" + action, label, action != ItemAction.Sell);
            button.SetEnabled(issue == ItemIssue.None);
            panel.Add(button);
            if (issue != ItemIssue.None)
                panel.Add(Text(issue switch
                {
                    ItemIssue.AlreadyOwned => "У тебя уже есть эта вещь.",
                    ItemIssue.InsufficientFunds => "Не хватает марок.",
                    ItemIssue.NeedStrength => "Пока не хватает силы.",
                    ItemIssue.TooHeavy => "Сначала уменьши вес груза.",
                    ItemIssue.NeedSettlement => "Войди в поселение.",
                    ItemIssue.CannotTrain => "Занятие сейчас недоступно.",
                    _ => "Действие недоступно."
                }, "inventory-note", "issue-" + action));
        }
    }
}
