#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace Chronicle
{
    // Stable identifiers and array indices in campaign saves. Append new entries only.
    public enum ItemId { None, Knife, Hammer, Scales, Shirt, Doublet, Boots, Pack, Iron, Letter }
    public enum GearSlot { Hand, Body, Feet, Back }
    public enum ItemAction { Equip, Remove, Buy, Sell, Forge }
    public enum ItemIssue
    {
        None, Invalid, Missing, AlreadyOwned, Equipped, NotEquipped, NeedStrength,
        TooHeavy, NeedSettlement, InsufficientFunds, QuestItem, CannotTrain
    }

    /// <summary>Shared, immutable item rules. Mass is measured in grams and prices in whole marks.</summary>
    public sealed class Item
    {
        public ItemId Id { get; }
        public int Grams { get; }
        public int Price { get; }
        public int SalePrice => Price / 2;
        public GearSlot? Slot { get; }
        public int RequiredStrength { get; }
        public HeroSkill? Skill { get; }
        public int PracticeBonus { get; }
        public int ExtraCapacity { get; }

        private Item(ItemId id, int grams, int price, GearSlot? slot = null, HeroSkill? skill = null,
            int bonus = 0, int strength = 0, int extraCapacity = 0)
        {
            Id = id;
            Grams = grams;
            Price = price;
            Slot = slot;
            RequiredStrength = strength;
            Skill = skill;
            PracticeBonus = bonus;
            ExtraCapacity = extraCapacity;
        }

        public static IReadOnlyList<Item> Catalog { get; } = Array.AsReadOnly(new[]
        {
            new Item(ItemId.Knife, 500, 2, GearSlot.Hand, HeroSkill.Logistics, 5),
            new Item(ItemId.Hammer, 2000, 4, GearSlot.Hand, HeroSkill.Smithing, 10, strength: 10),
            new Item(ItemId.Scales, 1000, 4, GearSlot.Hand, HeroSkill.Trading, 10),
            new Item(ItemId.Shirt, 1000, 2, GearSlot.Body),
            new Item(ItemId.Doublet, 1500, 6, GearSlot.Body, HeroSkill.Trading, 5),
            new Item(ItemId.Boots, 1000, 4, GearSlot.Feet, HeroSkill.Athletics, 5),
            new Item(ItemId.Pack, 1000, 4, GearSlot.Back, extraCapacity: 5000),
            new Item(ItemId.Iron, 2000, 2, skill: HeroSkill.Smithing, bonus: 25),
            // A sealed letter never needs free carrying capacity.
            new Item(ItemId.Letter, 0, 0)
        });

        public static Item Get(ItemId id) => IsKnown(id) ? Catalog[(int)id - 1] :
            throw new ArgumentOutOfRangeException(nameof(id));

        internal static bool IsKnown(ItemId id) => id > ItemId.None && (int)id <= Catalog.Count;
    }

    /// <summary>All carried possessions, including worn gear. Slots reference owned items without copying them.</summary>
    [DataContract]
    public sealed class Inventory
    {
        public const int StartingMarks = 8;
        [DataMember(Name = "marks", IsRequired = true)] public int Marks { get; private set; }
        [DataMember(Name = "counts", IsRequired = true)] private int[] counts = new int[Item.Catalog.Count];
        [DataMember(Name = "slots", IsRequired = true)] private ItemId[] slots = new ItemId[4];

        internal Inventory(FamilyOrigin family, DeliveryStage delivery = DeliveryStage.Available)
        {
            Marks = StartingMarks;
            Add(ItemId.Shirt);
            slots[(int)GearSlot.Body] = ItemId.Shirt;
            Add(ItemId.Knife);
            Add(ItemId.Iron);
            Add(family switch
            {
                FamilyOrigin.Smiths => ItemId.Hammer,
                FamilyOrigin.Merchants => ItemId.Scales,
                _ => ItemId.Boots
            });
            if (delivery == DeliveryStage.CarryingLetter) TakeLetter();
            if (delivery == DeliveryStage.Completed) Marks += RegionalCampaign.DeliveryRewardMarks;
        }

        public int Count(ItemId id) => Item.IsKnown(id) ? counts[(int)id - 1] : 0;
        public ItemId Worn(GearSlot slot) => slots[(int)slot];
        public bool IsEquipped(ItemId id) => id != ItemId.None && Array.IndexOf(slots, id) >= 0;
        public int WeightGrams => Item.Catalog.Sum(item => item.Grams * Count(item.Id));
        internal int CapacityBonus => slots.Sum(id => id == ItemId.None ? 0 : Item.Get(id).ExtraCapacity);
        internal int Bonus(HeroSkill skill) => Item.Catalog.Sum(item =>
            item.Skill == skill && IsEquipped(item.Id) ? item.PracticeBonus : 0);

        private void Add(ItemId id) => counts[(int)id - 1]++;
        private void Remove(ItemId id) => counts[(int)id - 1]--;
        internal void TakeLetter() => Add(ItemId.Letter);
        internal void HandInLetter()
        {
            Remove(ItemId.Letter);
            Marks += RegionalCampaign.DeliveryRewardMarks;
        }

        internal bool IsValid(CampaignHero hero, DeliveryStage stage)
        {
            if (counts?.Length != Item.Catalog.Count || slots?.Length != 4 || Marks < 0) return false;
            foreach (var item in Item.Catalog)
            {
                int count = Count(item.Id);
                // Bound quantities before multiplying by mass, even for malformed data.
                if (count < 0 || count > (item.Id == ItemId.Iron ? 100 : 1)) return false;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                var id = slots[i];
                if (id == ItemId.None) continue;
                if (Count(id) == 0 || Item.Get(id).Slot != (GearSlot)i ||
                    hero.Strength < Item.Get(id).RequiredStrength) return false;
            }
            // Until new income or loot is introduced, trading and crafting can only reduce resale wealth.
            return ResaleWealth <= new Inventory(hero.Family, stage).ResaleWealth
                && Count(ItemId.Letter) == (stage == DeliveryStage.CarryingLetter ? 1 : 0)
                && WeightGrams <= hero.CapacityGrams;
        }

        private long ResaleWealth => (long)Marks + Item.Catalog.Sum(item => item.SalePrice * Count(item.Id));

        internal ItemIssue Check(RegionalCampaign game, ItemId id, ItemAction action)
        {
            if (!Item.IsKnown(id)) return ItemIssue.Invalid;
            if (id == ItemId.Letter) return ItemIssue.QuestItem;
            if (action != ItemAction.Buy && Count(id) == 0) return ItemIssue.Missing;
            if (!game.IsInsideSettlement && action is ItemAction.Buy or ItemAction.Sell or ItemAction.Forge)
                return ItemIssue.NeedSettlement;

            var item = Item.Get(id);
            switch (action)
            {
                case ItemAction.Buy:
                    if (item.Slot.HasValue && Count(id) > 0) return ItemIssue.AlreadyOwned;
                    if (Marks < item.Price) return ItemIssue.InsufficientFunds;
                    if (WeightGrams + item.Grams > game.Hero.CapacityGrams) return ItemIssue.TooHeavy;
                    break;
                case ItemAction.Sell:
                    if (IsEquipped(id)) return ItemIssue.Equipped;
                    break;
                case ItemAction.Equip:
                    if (!item.Slot.HasValue) return ItemIssue.Invalid;
                    if (IsEquipped(id)) return ItemIssue.Equipped;
                    if (game.Hero.Strength < item.RequiredStrength) return ItemIssue.NeedStrength;
                    break;
                case ItemAction.Remove:
                    if (!IsEquipped(id)) return ItemIssue.NotEquipped;
                    if (WeightGrams > game.Hero.CapacityGrams - item.ExtraCapacity) return ItemIssue.TooHeavy;
                    break;
                case ItemAction.Forge:
                    if (id != ItemId.Iron) return ItemIssue.Invalid;
                    if (!game.CanTrain(HeroSkill.Smithing)) return ItemIssue.CannotTrain;
                    break;
                default:
                    return ItemIssue.Invalid;
            }
            return ItemIssue.None;
        }

        internal void Apply(ItemId id, ItemAction action)
        {
            var item = Item.Get(id);
            switch (action)
            {
                case ItemAction.Buy:
                    Marks -= item.Price;
                    Add(id);
                    break;
                case ItemAction.Sell:
                    Marks += item.SalePrice;
                    Remove(id);
                    break;
                case ItemAction.Equip:
                    slots[(int)item.Slot!.Value] = id;
                    break;
                case ItemAction.Remove:
                    slots[(int)item.Slot!.Value] = ItemId.None;
                    break;
                case ItemAction.Forge:
                    Remove(id);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action));
            }
        }
    }
}
