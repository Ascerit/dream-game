#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace Chronicle
{
    /// <summary>The saved campaign uses a format this version of the game cannot read.</summary>
    public sealed class CampaignSaveVersionException : InvalidOperationException
    {
        internal CampaignSaveVersionException(int version) : base($"Unsupported campaign save version {version}.") { }
    }

    /// <summary>One local manual slot with an atomic replacement and the previous valid save as a backup.</summary>
    public sealed class CampaignSaveStore
    {
        private const int Version = 4;
        private const int MaxBytes = 4_000_000;
        private readonly string path;
        private string BackupPath => path + ".bak";

        [DataContract]
        private class Header
        {
            [DataMember(Name = "version", IsRequired = true)] public int Version { get; set; }
        }

        [DataContract]
        private sealed class Checkpoint : Header
        {
            [DataMember(Name = "rules", IsRequired = true)] public int Rules { get; set; }
            [DataMember(Name = "world", IsRequired = true)] public World? World { get; set; }
            [DataMember(Name = "day", IsRequired = true)] public int Day { get; set; }
            [DataMember(Name = "location", IsRequired = true)] public SettlementId Location { get; set; }
            [DataMember(Name = "inside", IsRequired = true)] public bool Inside { get; set; }
            [DataMember(Name = "delivery", IsRequired = true)] public DeliveryStage Delivery { get; set; }
            [DataMember(Name = "hero")] public CampaignHero? Hero { get; set; }
        }

        /// <summary>Uses the supplied file path for the manual slot and adds .bak for its backup.</summary>
        public CampaignSaveStore(string path) => this.path = Path.GetFullPath(path);

        public bool HasSave => File.Exists(path) || File.Exists(BackupPath);

        /// <summary>Flushes a complete snapshot before replacing the slot. I/O failures leave the prior file intact.</summary>
        public void Save(RegionalCampaign campaign)
        {
            var checkpoint = new Checkpoint
            {
                Version = Version, Rules = World.Rules, World = campaign.World, Day = campaign.Day,
                Location = campaign.Location, Inside = campaign.IsInsideSettlement, Delivery = campaign.Delivery,
                Hero = campaign.Hero
            };
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    Serializer(typeof(Checkpoint)).WriteObject(stream, checkpoint);
                    if (stream.Length > MaxBytes) throw new InvalidDataException("Campaign save is too large.");
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(path))
                    File.Replace(temp, path, CanBackUpPrimary() ? BackupPath : null);
                else
                    File.Move(temp, path);
            }
            finally
            {
                try { File.Delete(temp); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // A cleanup failure must not hide the original write or replacement error.
                }
            }
        }

        /// <summary>Restores a complete validated campaign. Tries the backup if the primary is unreadable.</summary>
        /// <param name="usedBackup">True when the returned state came from the backup.</param>
        /// <exception cref="CampaignSaveVersionException">The save version or world rules are unsupported.</exception>
        public RegionalCampaign Load(out bool usedBackup)
        {
            usedBackup = false;
            try
            {
                return Read(path);
            }
            catch (Exception ex) when ((ex is IOException or InvalidDataException or UnauthorizedAccessException) &&
                File.Exists(BackupPath))
            {
                var campaign = Read(BackupPath);
                usedBackup = true;
                return campaign;
            }
        }

        private bool CanBackUpPrimary()
        {
            try
            {
                Read(path);
                return true;
            }
            catch (InvalidDataException)
            {
                return false; // Preserve a valid backup when replacing a damaged main file.
            }
        }

        private static RegionalCampaign Read(string file)
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length is 0 or > MaxBytes) throw new InvalidDataException("Invalid campaign save size.");
            try
            {
                if (Serializer(typeof(Header)).ReadObject(stream) is not Header header)
                    throw new InvalidDataException("Missing campaign save version.");
                if (header.Version is < 1 or > Version) throw new CampaignSaveVersionException(header.Version);

                stream.Position = 0;
                if (Serializer(typeof(Checkpoint)).ReadObject(stream) is not Checkpoint { World: World world } data)
                    throw new InvalidDataException("Missing campaign world.");
                if (data.Rules != World.Rules) throw new CampaignSaveVersionException(data.Rules);
                ValidateWorldData(world);
                if (data.Version == 1)
                {
                    data.Hero = new CampaignHero();
                    if (data.Delivery == DeliveryStage.Completed) data.Hero.PracticeDelivery();
                }
                else if (data.Version == 2)
                    data.Hero = data.Hero?.UpgradeVersionTwo(data.Delivery == DeliveryStage.Completed);
                if (data.Version < 4) data.Hero?.UpgradeInventory(data.Delivery);
                return RegionalCampaign.Restore(world, data.Day, data.Location, data.Inside, data.Delivery,
                    data.Hero ?? throw new InvalidDataException("Missing campaign hero."));
            }
            catch (Exception ex) when (ex is SerializationException or XmlException ||
                ex is InvalidOperationException and not CampaignSaveVersionException)
            {
                throw new InvalidDataException("Invalid campaign save.", ex);
            }
        }

        private static DataContractJsonSerializer Serializer(Type type) =>
            new DataContractJsonSerializer(type, new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 250_000 });

        private static void ValidateWorldData(World world)
        {
            if (world.Realms == null || world.Realms.Length != RegionalCampaign.RealmCount || world.Provinces == null ||
                world.Diplomacy == null || world.Journal == null || world.Wars == null || world.Pacts == null ||
                world.Realms.Any(r => r == null || r.Line == null || r.Line.Any(p => p == null)) ||
                world.Provinces.Any(p => p == null) || world.Wars.Any(w => w == null) || world.Pacts.Any(p => p == null))
                throw new InvalidDataException("Incomplete campaign world.");

            int previousYear = 0;
            foreach (var entry in world.Journal)
            {
                if (entry == null || entry.Year < previousYear || entry.Year > world.Year ||
                    !Enum.IsDefined(typeof(EventKind), entry.Kind) || !ValidHouse(entry.A) ||
                    (entry.B == -1 ? RequiresCounterpart(entry.Kind) : !ValidHouse(entry.B)) ||
                    (entry.Kind == EventKind.Coalition && entry.Others == null) ||
                    (entry.Others != null && entry.Others.Any(id => !ValidHouse(id))))
                    throw new InvalidDataException("Invalid campaign journal.");
                previousYear = entry.Year;
            }

            bool ValidHouse(int id) => id >= 0 && id < world.Realms.Length;
        }

        private static bool RequiresCounterpart(EventKind kind) => kind is EventKind.Trade or EventKind.Claim or
            EventKind.Expansion or EventKind.Peace or EventKind.Annexation or EventKind.Independence or EventKind.CouncilVeto or
            EventKind.WarLapsed or EventKind.Alliance or EventKind.AlliedAid or EventKind.CoalitionAid or
            EventKind.Compensation or EventKind.Mediation;
    }
}
