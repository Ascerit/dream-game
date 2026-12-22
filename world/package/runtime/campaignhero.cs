#nullable enable
using System;
using System.Linq;
using System.Runtime.Serialization;

namespace Chronicle
{
    // Numeric values are part of the manual save format.
    public enum HeroSex { Male = 0, Female = 1 }
    public enum FamilyOrigin { Farmers = 0, Smiths = 1, Merchants = 2 }
    public enum Apprenticeship { Caravan = 0, Forge = 1, Market = 2 }

    /// <summary>Adult background and learned skills in the regional campaign.</summary>
    [DataContract]
    public sealed class CampaignHero
    {
        public const int MaxNameLength = 32;
        public const int MinAge = 18;
        public const int MaxAge = 40;

        [DataMember(Name = "name", IsRequired = true)] public string Name { get; private set; }
        [DataMember(Name = "sex", IsRequired = true)] public HeroSex Sex { get; private set; }
        [DataMember(Name = "ageAtStart", IsRequired = true)] public int AgeAtStart { get; private set; }
        [DataMember(Name = "family", IsRequired = true)] public FamilyOrigin Family { get; private set; }
        [DataMember(Name = "training", IsRequired = true)] public Apprenticeship Training { get; private set; }
        [DataMember(Name = "logistics", IsRequired = true)] public int Logistics { get; private set; }

        public int Strength => Family == FamilyOrigin.Smiths ? 11 : 9;
        public int Agility => Training == Apprenticeship.Forge ? 11 : 9;
        public int Endurance => Family == FamilyOrigin.Farmers ? 11 : 9;
        public int Intelligence => Family == FamilyOrigin.Merchants ? 10 : 9;
        public int Perception => Training == Apprenticeship.Caravan ? 11 : 9;
        public int Charisma => Training == Apprenticeship.Market ? 11 : 9;
        public int Willpower => Family == FamilyOrigin.Farmers || Family == FamilyOrigin.Merchants ? 10 : 9;
        public int Constitution => Family == FamilyOrigin.Smiths || Family == FamilyOrigin.Merchants ? 10 : 9;

        public int Smithing => StartingSkill(FamilyOrigin.Smiths, Apprenticeship.Forge);
        public int Trading => StartingSkill(FamilyOrigin.Merchants, Apprenticeship.Market);
        public int Athletics => Family == FamilyOrigin.Farmers ? 10 : 0;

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
            Logistics = training == Apprenticeship.Caravan ? 15 : 0;
            if (!IsValid()) throw new ArgumentException("Invalid hero name, age or background.");
        }

        /// <summary>Checks a trimmed personal name before it is shown in game labels.</summary>
        public static bool IsValidName(string? name) =>
            name != null && name.Length is > 0 and <= MaxNameLength &&
            char.IsLetter(name[0]) && char.IsLetter(name[name.Length - 1]) &&
            name.All(c => char.IsLetter(c) || c is ' ' or '-' or '\'' or '’');

        internal bool IsValid() => IsValidName(Name) && AgeAtStart is >= MinAge and <= MaxAge &&
            Sex is HeroSex.Male or HeroSex.Female &&
            Family is FamilyOrigin.Farmers or FamilyOrigin.Smiths or FamilyOrigin.Merchants &&
            Training is Apprenticeship.Caravan or Apprenticeship.Forge or Apprenticeship.Market &&
            Logistics is >= 0 and <= 100;

        private int StartingSkill(FamilyOrigin family, Apprenticeship training) =>
            (Family == family ? 10 : 0) + (Training == training ? 15 : 0);

        internal void PracticeDelivery() => Logistics = Math.Min(100, Logistics + 1);
    }
}
