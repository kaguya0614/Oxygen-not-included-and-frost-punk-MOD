using TUNING;
using UnityEngine;

namespace FrostHearth.Buildings
{
    public sealed class ThermalScavengerConfig : IBuildingConfig
    {
        public const string ID = "FrostHearth_ThermalScavenger";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 2,
                height: 2,
                anim: "fh_scavenger_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER3,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER4,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.Anywhere,
                decor: BUILDINGS.DECOR.PENALTY.TIER1,
                noise: NOISE_POLLUTION.NOISY.TIER1);

            // Background layer so it can be placed directly behind generators, transformers, and batteries!
            def.ObjectLayer = ObjectLayer.Backwall;
            def.SceneLayer = Grid.SceneLayer.Backwall;
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 120f;
            def.PowerInputOffset = new CellOffset(0, 1);
            def.Floodable = false;
            def.Entombable = false;
            def.Overheatable = true;
            def.OverheatTemperature = 423.15f; // 150°C
            def.AudioCategory = "HollowMetal";
            def.InputConduitType = ConduitType.Liquid;
            def.UtilityInputOffset = new CellOffset(0, 0);
            def.OutputConduitType = ConduitType.Liquid;
            def.UtilityOutputOffset = new CellOffset(1, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(1, 1));
            def.ViewMode = OverlayModes.Temperature.ID;
            def.PermittedRotations = PermittedRotations.FlipH;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<LogicOperationalController>();

            var inStorage = go.AddComponent<Storage>();
            inStorage.capacityKg = 20f;
            inStorage.showInUI = true;
            inStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var outStorage = go.AddComponent<Storage>();
            outStorage.capacityKg = 20f;
            outStorage.showInUI = true;
            outStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var consumer = go.AddOrGet<ConduitConsumer>();
            consumer.conduitType = ConduitType.Liquid;
            consumer.consumptionRate = 10f;
            consumer.capacityKG = 20f;
            consumer.storage = inStorage;
            consumer.alwaysConsume = true;
            consumer.forceAlwaysSatisfied = true;

            var dispenser = go.AddOrGet<ConduitDispenser>();
            dispenser.conduitType = ConduitType.Liquid;
            dispenser.storage = outStorage;
            dispenser.alwaysDispense = true;

            var scavenger = go.AddOrGet<ThermalScavenger>();
            scavenger.InputStorage = inStorage;
            scavenger.OutputStorage = outStorage;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
        }
    }
}
