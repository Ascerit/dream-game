#nullable enable
using System;
using System.Linq;
using System.Runtime.Serialization;

namespace Chronicle
{
    // Numeric values also index the arrays in campaign saves. Append new entries only.
    public enum HeroSex { Male = 0, Female = 1 }
    public enum FamilyOrigin { Farmers = 0, Smiths = 1, Merchants = 2 }
    public enum Apprenticeship { Caravan = 0, Forge = 1, Market = 2 }
    public enum HeroAttribute { Strength, Agility, Endurance, Constitution, Intelligence, Perception, Charisma, Willpower }
    public enum HeroSkill { Athletics, Smithing, Trading, Logistics }

    /// <summary>A reversible redistribution of the background's starting budget, before entering the world.</summary>
    public sealed class StartingAttributes
    {
        public const int Budget = 77;
        public const int Minimum = 7;
        public const int Maximum = 14;
        private readonly int[] values;
        public int Remaining => Budget - values.Sum();
        public int this[HeroAttribute attribute] => values[(int)attribute];

        public StartingAttributes(FamilyOrigin family, Apprenticeship training)
        {
            values = new[]
            {
                family == FamilyOrigin.Smiths ? 11 : 9,
                training == Apprenticeship.Forge ? 11 : 9,
                family == FamilyOrigin.Farmers ? 11 : 9,
                family == FamilyOrigin.Farmers ? 9 : 10,
                family == FamilyOrigin.Merchants ? 10 : 9,
                training == Apprenticeship.Caravan ? 11 : 9,
                training == Apprenticeship.Market ? 11 : 9,
                family == FamilyOrigin.Smiths ? 9 : 10
            };
        }

        public bool CanChange(HeroAttribute attribute, int step) =>
            (uint)attribute < values.Length && (step == -1 ? this[attribute] > Minimum :
                step == 1 && Remaining > 0 && this[attribute] < Maximum);

        /// <summary>Moves one point into or out of the pool. Invalid moves leave the draft unchanged.</summary>
        public bool Change(HeroAttribute attribute, int step)
        {
            if (!CanChange(attribute, step)) return false;
            values[(int)attribute] += step;
            return true;
        }

        internal int[] Snapshot() => Remaining == 0 ? (int[])values.Clone() :
            throw new InvalidOperationException("Spend all starting attribute points before beginning the campaign.");
    }

    /// <summary>Adult background, lifetime experience and spending in the regional campaign.</summary>
    [DataContract]
    public sealed class CampaignHero
    {
        public const int MaxNameLength = 32;
        public const int MinAge = 18;
        public const int MaxAge = 40;
        public const int MaxAttribute = 20;
        public const int MaxFocus = 5;
        public const int MaxSkill = 100;
        public const int PracticePerRank = 100;
        public const int FocusStepPercent = 20;
        public const int AttributeInterval = 4;
        public const int DeliveryExperience = 100;
        private const int MaxPractice = MaxSkill * PracticePerRank;
        private const int FamilyRanks = 10;
        private const int TrainingRanks = 15;

        [DataMember(Name = "name", IsRequired = true)] public string Name { get; private set; }
        [DataMember(Name = "sex", IsRequired = true)] public HeroSex Sex { get; private set; }
        [DataMember(Name = "ageAtStart", IsRequired = true)] public int AgeAtStart { get; private set; }
        [DataMember(Name = "family", IsRequired = true)] public FamilyOrigin Family { get; private set; }
        [DataMember(Name = "training", IsRequired = true)] public Apprenticeship Training { get; private set; }
        [DataMember(Name = "logistics", EmitDefaultValue = false)] private int? LegacyLogistics { get; set; }
        [DataMember(Name = "attributes")] private int[] attributes;
        [DataMember(Name = "practice")] private int[] practice;
        [DataMember(Name = "focus")] private int[] focus = new int[4];
        [DataMember(Name = "questXp")] private int questExperience;
        [DataMember(Name = "inventory")] public Inventory Inventory { get; private set; }

        /// <summary>Total load limit including the currently worn pack. Recomputed after attribute changes.</summary>
        public int CapacityGrams => 500 * (Strength + Endurance) + Inventory.CapacityBonus;

        public int Strength => Attribute(HeroAttribute.Strength);
        public int Agility => Attribute(HeroAttribute.Agility);
        public int Endurance => Attribute(HeroAttribute.Endurance);
        public int Intelligence => Attribute(HeroAttribute.Intelligence);
        public int Perception => Attribute(HeroAttribute.Perception);
        public int Charisma => Attribute(HeroAttribute.Charisma);
        public int Willpower => Attribute(HeroAttribute.Willpower);
        public int Constitution => Attribute(HeroAttribute.Constitution);
        public int Smithing => Rank(HeroSkill.Smithing);
        public int Trading => Rank(HeroSkill.Trading);
        public int Athletics => Rank(HeroSkill.Athletics);
        public int Logistics => Rank(HeroSkill.Logistics);

        /// <summary>Creates a new adult. Omitted choices give earlier campaigns a standard traveller.</summary>
        /// <exception cref="ArgumentException">Invalid name, age or background.</exception>
        public CampaignHero(string name = "Эрик", HeroSex sex = HeroSex.Male, int age = 19,
            FamilyOrigin family = FamilyOrigin.Smiths, Apprenticeship training = Apprenticeship.Caravan)
        {
            Name = name?.Trim() ?? "";
            Sex = sex;
            AgeAtStart = age;
            Family = family;
            Training = training;
            if (!ValidIdentity()) throw new ArgumentException("Invalid hero name, age or background.");
            attributes = new StartingAttributes(family, training).Snapshot();
            practice = InitialPractice();
            Inventory = new Inventory(family);
        }

        private int[] InitialPractice()
        {
            var points = new int[4];
            var familySkill = Family switch
            {
                FamilyOrigin.Farmers => HeroSkill.Athletics,
                FamilyOrigin.Smiths => HeroSkill.Smithing,
                _ => HeroSkill.Trading
            };
            var trainingSkill = Training switch
            {
                Apprenticeship.Caravan => HeroSkill.Logistics,
                Apprenticeship.Forge => HeroSkill.Smithing,
                _ => HeroSkill.Trading
            };
            points[(int)familySkill] += FamilyRanks * PracticePerRank;
            points[(int)trainingSkill] += TrainingRanks * PracticePerRank;
            return points;
        }

        internal CampaignHero NewLife(StartingAttributes? allocation)
        {
            var hero = new CampaignHero(Name, Sex, AgeAtStart, Family, Training);
            if (allocation != null) hero.attributes = allocation.Snapshot();
            return hero;
        }

        /// <summary>Checks a trimmed personal name before it is shown in game labels.</summary>
        public static bool IsValidName(string? name) =>
            name != null && name.Length is > 0 and <= MaxNameLength &&
            char.IsLetter(name[0]) && char.IsLetter(name[name.Length - 1]) &&
            name.All(c => char.IsLetter(c) || c is ' ' or '-' or '\'' or '’');

        private bool ValidIdentity() => IsValidName(Name) && AgeAtStart is >= MinAge and <= MaxAge &&
            Sex is HeroSex.Male or HeroSex.Female &&
            Family is FamilyOrigin.Farmers or FamilyOrigin.Smiths or FamilyOrigin.Merchants &&
            Training is Apprenticeship.Caravan or Apprenticeship.Forge or Apprenticeship.Market;

        internal CampaignHero UpgradeVersionTwo(bool completed)
        {
            if (!ValidIdentity() || LegacyLogistics == null) throw new InvalidOperationException("Invalid legacy hero.");
            var hero = NewLife(null);
            if (completed) hero.PracticeDelivery();
            if (LegacyLogistics != hero.Logistics) throw new InvalidOperationException("Invalid legacy delivery.");
            return hero;
        }

        internal void UpgradeInventory(DeliveryStage stage) => Inventory = new Inventory(Family, stage);

        internal bool IsValid(DeliveryStage stage)
        {
            bool completed = stage == DeliveryStage.Completed;
            if (!ValidIdentity() || LegacyLogistics != null || attributes?.Length != 8 || practice?.Length != 4 ||
                focus?.Length != 4 || attributes.Any(a => a < StartingAttributes.Minimum || a > MaxAttribute) ||
                focus.Any(f => f < 0 || f > MaxFocus) || questExperience != (completed ? DeliveryExperience : 0))
                return false;
            var minimum = InitialPractice();
            if (completed) minimum[(int)HeroSkill.Logistics] += PracticePerRank;
            for (int i = 0; i < practice.Length; i++)
                if (practice[i] < minimum[i] || practice[i] > MaxPractice) return false;

            // An earned point cannot be used to fake a larger initial allocation.
            return Inventory != null && Inventory.IsValid(this, stage) && FreeFocus >= 0 && FreeAttributes >= 0 &&
                attributes.Sum(a => Math.Min(a, StartingAttributes.Maximum)) >= StartingAttributes.Budget;
        }

        // Derive level and unspent points after both play and load. A level needs 100 * (level - 1)^2 lifetime XP.
        private const int FirstLevelCost = 100;
        /// <summary>Earned practice and quest XP, excluding the starting ranks.</summary>
        public int Experience => practice.Sum() - (FamilyRanks + TrainingRanks) * PracticePerRank + questExperience;
        public int Level => 1 + (int)Math.Sqrt(Experience / FirstLevelCost);
        private static int Threshold(int level) => FirstLevelCost * (level - 1) * (level - 1);
        public int LevelProgress => Experience - Threshold(Level);
        public int LevelCost => Threshold(Level + 1) - Threshold(Level);
        public int FreeFocus => Level - 1 - focus.Sum();
        public int FreeAttributes => StartingAttributes.Budget + Level / AttributeInterval - attributes.Sum();

        public int Attribute(HeroAttribute attribute) => attributes[(int)attribute];
        public int Rank(HeroSkill skill) => practice[(int)skill] / PracticePerRank;
        public int RankProgress(HeroSkill skill) => practice[(int)skill] % PracticePerRank;
        public int Focus(HeroSkill skill) => focus[(int)skill];
        public int LearningPercent(HeroSkill skill) => 100 + Focus(skill) * FocusStepPercent;

        public bool CanRaise(HeroAttribute attribute) =>
            (uint)attribute < attributes.Length && FreeAttributes > 0 && Attribute(attribute) < MaxAttribute;

        /// <summary>Spends one earned point permanently if both the budget and attribute limit allow it.</summary>
        public bool Raise(HeroAttribute attribute)
        {
            if (!CanRaise(attribute)) return false;
            attributes[(int)attribute]++;
            return true;
        }

        public bool CanFocus(HeroSkill skill) =>
            (uint)skill < focus.Length && FreeFocus > 0 && Focus(skill) < MaxFocus && Rank(skill) < MaxSkill;

        /// <summary>Spends one focus point on future practice, leaving existing progress unchanged.</summary>
        public bool InvestFocus(HeroSkill skill)
        {
            if (!CanFocus(skill)) return false;
            focus[(int)skill]++;
            return true;
        }

        /// <summary>Attributes used by both the learning calculation and the character sheet.</summary>
        public static (HeroAttribute first, HeroAttribute second) Aptitudes(HeroSkill skill) => skill switch
        {
            HeroSkill.Athletics => (HeroAttribute.Endurance, HeroAttribute.Constitution),
            HeroSkill.Smithing => (HeroAttribute.Strength, HeroAttribute.Agility),
            HeroSkill.Trading => (HeroAttribute.Charisma, HeroAttribute.Perception),
            HeroSkill.Logistics => (HeroAttribute.Intelligence, HeroAttribute.Willpower),
            _ => throw new ArgumentOutOfRangeException(nameof(skill))
        };

        /// <summary>Exact gain for the next practice, with diminishing returns and no rounding of focus bonuses.</summary>
        public int PracticeGain(HeroSkill skill) => PracticeGain(skill, 0);

        internal int PracticeGain(HeroSkill skill, int materialBonus)
        {
            var (first, second) = Aptitudes(skill);
            int aptitude = Attribute(first) + Attribute(second);
            int units = Math.Max(2, aptitude - 8 - Rank(skill) / 10);
            int baseGain = units * 5 + Inventory.Bonus(skill) + materialBonus;
            return Math.Min(MaxPractice - practice[(int)skill], baseGain * LearningPercent(skill) / 100);
        }

        internal void Practice(HeroSkill skill, int materialBonus = 0) =>
            practice[(int)skill] += PracticeGain(skill, materialBonus);

        internal void PracticeDelivery()
        {
            questExperience += DeliveryExperience;
            practice[(int)HeroSkill.Logistics] = Math.Min(MaxPractice, practice[(int)HeroSkill.Logistics] + PracticePerRank);
        }
    }
}
