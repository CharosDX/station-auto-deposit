using Kiln;

namespace StationAutoDeposit;

public sealed class SadConfig
{
    [Comment("Enables or disables the mod. When disabled, stations keep their items and lend nothing.")]
    public bool Enabled { get; set; } = true;

    [Comment("How often the stations deposit into Magic chests, in seconds."), Range(10, 3600)]
    public int IntervalSeconds { get; set; } = 60;

    [Comment("Disabled: an item only goes into a Magic chest that already holds it, like Quick Stack. Items no chest holds yet stay in the station. Enabled: such items go into the first Magic chest with a free slot.")]
    public bool NewItemsToAnyChest { get; set; } = false;

    [Comment("Items a station makes with its current recipe count for crafting while they are still in the station. Other players need Kiln to use them.")]
    public bool CurrentOutput { get; set; } = true;

    [Comment("Which station types deposit and lend their items.")]
    public StationSwitches Stations { get; set; } = new();
}

public sealed class StationSwitches
{
    public bool CharcoalKiln { get; set; } = true;
    public bool DryingRack { get; set; } = true;
    public bool Forge { get; set; } = true;
    public bool GrindingStones { get; set; } = true;
    public bool Seedbed { get; set; } = true;
    public bool ColoringStation { get; set; } = true;
    public bool SkullPress { get; set; } = true;
    public bool CookingStation { get; set; } = true;
    public bool HandSpindle { get; set; } = true;
    public bool Kiln { get; set; } = true;
    public bool Smelter { get; set; } = true;
    public bool TableSaw { get; set; } = true;
    public bool AlchemicalStation { get; set; } = true;
    public bool Oven { get; set; } = true;
    public bool TanningStation { get; set; } = true;
    public bool ButterChurn { get; set; } = true;
    public bool HoneyBeeHive { get; set; } = true;
    public bool Laboratory { get; set; } = true;
    public bool Loom { get; set; } = true;
    public bool SpinningWheel { get; set; } = true;
    public bool BlastFurnace { get; set; } = true;
    public bool CardingMachine { get; set; } = true;
    public bool ImprovedGrinder { get; set; } = true;
    public bool MedievalGrill { get; set; } = true;
    public bool Brewer { get; set; } = true;
    public bool CoffeeRoastery { get; set; } = true;
    public bool AncientForceGenerator { get; set; } = true;
    public bool MagicInfusionStation { get; set; } = true;

    public bool IsOn(string key) => key switch
    {
        nameof(CharcoalKiln) => CharcoalKiln,
        nameof(DryingRack) => DryingRack,
        nameof(Forge) => Forge,
        nameof(GrindingStones) => GrindingStones,
        nameof(Seedbed) => Seedbed,
        nameof(ColoringStation) => ColoringStation,
        nameof(SkullPress) => SkullPress,
        nameof(CookingStation) => CookingStation,
        nameof(HandSpindle) => HandSpindle,
        nameof(Kiln) => Kiln,
        nameof(Smelter) => Smelter,
        nameof(TableSaw) => TableSaw,
        nameof(AlchemicalStation) => AlchemicalStation,
        nameof(Oven) => Oven,
        nameof(TanningStation) => TanningStation,
        nameof(ButterChurn) => ButterChurn,
        nameof(HoneyBeeHive) => HoneyBeeHive,
        nameof(Laboratory) => Laboratory,
        nameof(Loom) => Loom,
        nameof(SpinningWheel) => SpinningWheel,
        nameof(BlastFurnace) => BlastFurnace,
        nameof(CardingMachine) => CardingMachine,
        nameof(ImprovedGrinder) => ImprovedGrinder,
        nameof(MedievalGrill) => MedievalGrill,
        nameof(Brewer) => Brewer,
        nameof(CoffeeRoastery) => CoffeeRoastery,
        nameof(AncientForceGenerator) => AncientForceGenerator,
        nameof(MagicInfusionStation) => MagicInfusionStation,
        _ => false,
    };
}

/// <summary>The game's template debug names (StationInfo.Template) of the 28 station types, as in the EML version.</summary>
public static class StationTypes
{
    public static readonly Dictionary<string, string> ByTemplate = new(StringComparer.OrdinalIgnoreCase)
    {
        ["T1_Charcoal_Kiln_Factory"] = nameof(StationSwitches.CharcoalKiln),
        ["T1_Drying_Rack_Factory"] = nameof(StationSwitches.DryingRack),
        ["T1_Forge_Factory"] = nameof(StationSwitches.Forge),
        ["T1_HandGrinder_Factory"] = nameof(StationSwitches.GrindingStones),
        ["T1_Seedling_Factory"] = nameof(StationSwitches.Seedbed),
        ["T2_ColoringStation_Factory"] = nameof(StationSwitches.ColoringStation),
        ["T2_EctoplasmPress_Factory"] = nameof(StationSwitches.SkullPress),
        ["T2_Fireplace_Factory"] = nameof(StationSwitches.CookingStation),
        ["T2_HandSpindle_Factory"] = nameof(StationSwitches.HandSpindle),
        ["T2_Kiln_Factory"] = nameof(StationSwitches.Kiln),
        ["T2_Smelter_Factory"] = nameof(StationSwitches.Smelter),
        ["T2_Table_Saw_Factory"] = nameof(StationSwitches.TableSaw),
        ["T3_Alchemy_Station_Factory"] = nameof(StationSwitches.AlchemicalStation),
        ["T3_Oven_Factory"] = nameof(StationSwitches.Oven),
        ["T3_Tanning_Station_Factory"] = nameof(StationSwitches.TanningStation),
        ["T3_butter_churn_factory"] = nameof(StationSwitches.ButterChurn),
        ["T4_Honey_Factory"] = nameof(StationSwitches.HoneyBeeHive),
        ["T4_Laboratory_Factory"] = nameof(StationSwitches.Laboratory),
        ["T4_Loom_Factory"] = nameof(StationSwitches.Loom),
        ["T4_SpinningWheel_Factory"] = nameof(StationSwitches.SpinningWheel),
        ["T5_BlastFurnace_Factory"] = nameof(StationSwitches.BlastFurnace),
        ["T5_cardingMachine_Factory"] = nameof(StationSwitches.CardingMachine),
        ["T6_Improved_Grinder_Factory"] = nameof(StationSwitches.ImprovedGrinder),
        ["T6_Medieval_Grill_Factory"] = nameof(StationSwitches.MedievalGrill),
        ["T6_coffeemaker_brewer_Factory"] = nameof(StationSwitches.Brewer),
        ["T6_coffemaker_roaster_Factory"] = nameof(StationSwitches.CoffeeRoastery),
        ["T7_Force_Generator_Factory"] = nameof(StationSwitches.AncientForceGenerator),
        ["T7_Infusion_Station_Factory"] = nameof(StationSwitches.MagicInfusionStation),
    };
}
