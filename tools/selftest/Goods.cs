using Keen.VRage.Library.Mathematics;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Production.ItemConverters;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Library.Definitions;
using WormholeDrive.Game.Server;

namespace WormholeDrive.SelfTest;

/// <summary>What the blocks run on, put in as a player would by hand: ice in containers, fuel in reactors, hydrogen in tanks, charge in batteries.</summary>
internal static class Goods
{
    public static ItemDefinition Ice { get; } = Singleton<DefinitionManager>.Instance.TryGetDefinition<ItemDefinition>(new Guid("6ae64849-8c10-4341-88da-dbe385cbb3bb"), out ItemDefinition? ice) ? ice! : throw new StopTest("the game has no ice");

    /// <summary>Puts ice into a container. How much fitted.</summary>
    public static double PutIce(Placed box, double amount) => (double)box.Get<InventoryComponent>().AddItem(new ItemStack(Ice, (FixedPoint)amount));

    public static InventoryComponent StoreOf(Placed box) => box.Get<InventoryComponent>();

    public static double IceIn(Placed box) => (double)StoreOf(box).CountItem(Ice);

    /// <summary>Takes ice out again. How much there was.</summary>
    public static double TakeIce(Placed box, double amount) => (double)StoreOf(box).RemoveItemByDef(Ice, (FixedPoint)amount).Amount;

    /// <summary>A generator's own storage for ice, by the name the plugin finds it by. The three oldest have none.</summary>
    public static InventoryComponent? Storage(Placed drive) => drive.Block.TryGet<InventoryComponent>("WormholeIce");

    /// <summary>What is in it. It pulls ice in from the container while it cools: only both together say what was used.</summary>
    public static double IceInside(Placed drive) => (double)(Storage(drive)?.CountItem(Ice) ?? 0);

    public static double PutInside(Placed drive, double amount) => (double)(Storage(drive)?.AddItem(new ItemStack(Ice, (FixedPoint)amount)) ?? 0);

    /// <summary>Takes ice out by hand, down to so much.</summary>
    public static void Leave(InventoryComponent store, double amount)
    {
        if ((double)store.CountItem(Ice) is var has && has > amount)
            store.RemoveItemByDef(Ice, (FixedPoint)(has - amount));
    }

    /// <summary>The very item the game burns in this reactor.</summary>
    public static ItemDefinition FuelOf(Placed reactor) => reactor.Get<ItemToResourceConverterComponent>().Definition.ItemConsumed;

    public static double Fuel(Placed reactor, double amount) => (double)reactor.Get<InventoryComponent>().AddItem(new ItemStack(FuelOf(reactor), (FixedPoint)amount));

    public static double FuelLeft(Placed reactor) => (double)reactor.Get<InventoryComponent>().CountItem(FuelOf(reactor));

    /// <summary>Sets how full a tank or a battery is, from 0 to 1.</summary>
    public static void Fill(Placed store, double share)
    {
        ref var data = ref Store(store).ResourceEntity.GetWritePtr<ResourceContainerComponent.ResourceContainerData>();
        data.CurrentChargeValue = (FixedPoint)(share * (double)data.MaxCapacity);
    }

    /// <summary>
    /// Fills a battery that was flat, and switches it off and on: the game's power grid passes over an empty battery until something about
    /// it changes, and doesn't see what is put in from outside.
    /// </summary>
    public static IEnumerable<Step> Refill(Bench on, Placed battery)
    {
        Fill(battery, 1);
        PowerableBlockComponent power = battery.Get<PowerableBlockComponent>();
        power.Enabled = false;
        yield return on.Wait(0.3);
        power.Enabled = true;
        yield return on.Wait(0.3);
    }

    /// <summary>Fills a drive at once, where waiting for its power isn't what the test is about.</summary>
    public static void Charge(Panel drive) => drive.Drive.StoredKj = 3600 * new DrivePower(drive.Drive, Backstage.RulesFor(drive.Drive)).StoreKwh;

    /// <summary>What a tank or a battery holds: litres, or kilojoules.</summary>
    public static double Held(Placed store) => (double)Store(store).CurrentChargeValue;

    private static ResourceContainerComponent Store(Placed store) => store.Get<ResourceContainerComponent>();
}
