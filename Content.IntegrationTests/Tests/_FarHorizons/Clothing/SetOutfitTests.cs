using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._FarHorizons.Clothing;

public sealed class SetOutfitTests : GameTest
{
    [TestCase("CC-CSDGear", new[] { "MindShieldImplant", "DeathRattleImplantCentcomm" })]
    [TestCase("HC-GWSGear", new[] { "MindShieldImplantNS", "DeathRattleImplantNSHC" })]
    [TestCase("NTNCHardsuitGear", new[] { "MindShieldImplant", "DeathRattleImplantCentcomm", "RadioImplantNTNC" })]
    [TestCase("NTNCTrainerGear", new[] { "MindShieldImplant", "DeathRattleImplantCentcomm", "RadioImplantNTNC" })]
    [TestCase("NTNCBasicGear", new[] { "MindShieldImplant", "DeathRattleImplantCentcomm", "RadioImplantNTNC" })]
    [TestCase("NTNCMedicGear", new[] { "MindShieldImplant", "DeathRattleImplantCentcomm", "RadioImplantNTNC" })]
    public async Task SetOutfitAppliesAutomaticImplantsWithoutRemovingOrDuplicatingExistingOnes(
        string outfit, string[] expectedImplants)
    {
        var map = await Pair.CreateTestMap();
        EntityUid target = default;
        await Server.WaitAssertion(() =>
        {
            target = SSpawnAtPosition("MobHuman", map.GridCoords);
            Assert.That(SEntMan.System<SharedSubdermalImplantSystem>().AddImplant(target, "SadTromboneImplant"), Is.Not.Null);
        });

        for (var i = 0; i < 2; i++)
        {
            await Pair.WaitCommand($"setoutfit {SEntMan.GetNetEntity(target)} {outfit}");
            await Pair.RunTicksSync(5);
            await Server.WaitAssertion(() =>
            {
                var implanted = SEntMan.GetComponent<ImplantedComponent>(target);
                var implants = implanted.ImplantContainer.ContainedEntities.Select(Prototype).ToArray();
                Assert.That(implants, Is.EquivalentTo(expectedImplants.Prepend("SadTromboneImplant")));
                Assert.That(SEntMan.System<SharedContainerSystem>().GetContainer(target, "autoImplant").ContainedEntities, Is.Empty);
            });
        }
    }

    private string Prototype(EntityUid uid) => SEntMan.GetComponent<MetaDataComponent>(uid).EntityPrototype!.ID;
}
