using System.Collections.Generic;

namespace Content.IntegrationTests.Tests._FarHorizons.Mapping;

public sealed partial class StationFactionAccessTest
{
    private const string Baseline = "Existing mapped/generated content; not yet reviewed as intentional.";

    // Exceptions are per map, exact prototype, field and opposing access set. Counts must match exactly:
    // update them as issues are fixed, removing entries with no findings. Give intentional exceptions a reason.
    private sealed record AccessException(string Prototype, string Field, string Accesses, int Count, string Reason)
    {
        public (string Prototype, string Field, string Accesses) Key => (Prototype, Field, Accesses);
    }

    private static readonly Dictionary<string, AccessException[]> Exceptions = new()
    {
        ["FHCore"] =
        [
            new("ComputerCargoOrdersEngineering", "CargoOrderConsole.RemoveLimitAccess", "ChiefEngineer", 1, Baseline),
            new("DoorElectronicsBrig", "AccessReader.AccessLists", "Brig", 1, Baseline),
            new("DoorElectronicsChapel", "AccessReader.AccessLists", "Chapel", 2, Baseline),
            new("DoorElectronicsDetective", "AccessReader.AccessLists", "Detective", 1, Baseline),
            new("DoorElectronicsEngineering", "AccessReader.AccessLists", "Engineering", 1, Baseline),
            new("PunPunIDCard", "Access.Tags", "Bar,Maintenance,Service", 1, Baseline),
            new("WeaponEnergyTurretAIControlPanel", "TurretTargetSettings.ExemptAccessLevels", "BasicSilicon,Borg", 2, Baseline),
            new("WeaponEnergyTurretSecurityControlPanel", "TurretTargetSettings.ExemptAccessLevels", "BasicSilicon,Borg,Security", 2, Baseline),
        ],
        ["FHMeta"] =
        [
            new("DoorElectronicsNSResearch", "AccessReader.AccessLists", "ResearchNS", 1, Baseline),
        ],
        ["FHPrometheus"] =
        [
            new("ClothingShoesBootsMagAdvSec", "IdClothingBlocker.AllowedJobs", "Armory,Captain,Detective,HeadOfSecurity,Security", 1, Baseline),
            new("DoorElectronicsArmory", "AccessReader.AccessLists", "Armory", 3, Baseline),
            new("DoorElectronicsEngineering", "AccessReader.AccessLists", "Engineering", 2, Baseline),
            new("DoorElectronicsExternal", "AccessReader.AccessLists", "External", 2, Baseline),
            new("DoorElectronicsResearch", "AccessReader.AccessLists", "Research", 4, Baseline),
            new("DoorElectronicsSecurity", "AccessReader.AccessLists", "Cadet,Security", 9, Baseline),
            new("DoorElectronicsSecurityLawyer", "AccessReader.AccessLists", "Lawyer,Security", 4, Baseline),
            new("PowerArmorNTJuggernautFilled", "AccessReader.AccessLists", "Security", 1, Baseline),
            new("PowerArmorNTJuggernautFilled", "IdClothingBlocker.AllowedJobs", "Security", 1, Baseline),
            new("PunPunIDCard", "Access.Tags", "Bar,Maintenance,Service", 1, Baseline),
            new("WeaponDominator", "AccessReader.AccessLists", "Security", 1, Baseline),
        ],
        ["FHUnity"] =
        [
            new("ClothingShoesBootsMagAdvSec", "IdClothingBlocker.AllowedJobs", "Armory,Captain,Detective,HeadOfSecurity,Security", 1, Baseline),
            new("DetectiveIDCardScurret", "Access.Tags", "Brig,Cryogenics,Detective,External,Maintenance,Security", 1, Baseline),
            new("PowerArmorNTJuggernautFilled", "AccessReader.AccessLists", "Security", 1, Baseline),
            new("PowerArmorNTJuggernautFilled", "IdClothingBlocker.AllowedJobs", "Security", 1, Baseline),
            new("WeaponDominator", "AccessReader.AccessLists", "Security", 1, Baseline),
        ],
    };
}
