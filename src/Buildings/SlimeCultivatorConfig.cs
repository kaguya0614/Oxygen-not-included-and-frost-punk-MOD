using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class SlimeCultivatorConfig : IBuildingConfig
    {
        public const string ID = "FrostHearth_SlimeCultivator";
        private static readonly CellOffset OxygenInputOffset = new CellOffset(1, 1);

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 2,
                height: 3,
                anim: "fh_slimecultivator_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER3,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER4,
                construction_materials: MATERIALS.ALL_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.PENALTY.TIER1,
                noise: NOISE_POLLUTION.NOISY.TIER1);

            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 120f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 2.0f;
            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 363.15f; // 90°C
            def.AudioCategory = "HollowMetal";

            // Liquid Polluted Water input + Conveyor Rail Slime output
            def.InputConduitType = ConduitType.Liquid;
            def.UtilityInputOffset = new CellOffset(0, 0);
            def.OutputConduitType = ConduitType.Solid;
            def.UtilityOutputOffset = new CellOffset(1, 0);

            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 1));
            def.ViewMode = OverlayModes.LiquidConduits.ID;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.FlipH;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<Prioritizable>();
            go.AddOrGet<LogicOperationalController>();

            // Storage #0: Dirt input (manual / Auto-Sweeper)
            var dirtStorage = go.AddComponent<Storage>();
            dirtStorage.capacityKg = 600f;
            dirtStorage.showInUI = true;
            dirtStorage.allowItemRemoval = false;
            dirtStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            dirtStorage.storageFilters = new List<Tag> { SimHashes.Dirt.CreateTag() };

            // Storage #1: Polluted Water liquid buffer
            var waterStorage = go.AddComponent<Storage>();
            waterStorage.capacityKg = 60f;
            waterStorage.showInUI = true;
            waterStorage.allowItemRemoval = false;
            waterStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);

            // Storage #2: Sterile Slime output (conveyor rail or auto-drop)
            var outputStorage = go.AddComponent<Storage>();
            outputStorage.capacityKg = 200f;
            outputStorage.showInUI = true;
            outputStorage.allowItemRemoval = true;
            outputStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);

            var dirtDelivery = go.AddOrGet<ManualDeliveryKG>();
            dirtDelivery.SetStorage(dirtStorage);
            dirtDelivery.RequestedItemTag = SimHashes.Dirt.CreateTag();
            dirtDelivery.capacity = 600f;
            dirtDelivery.refillMass = 100f;
            dirtDelivery.choreTypeIDHash = Db.Get().ChoreTypes.Fetch.IdHash;
            dirtDelivery.operationalRequirement = Operational.State.Functional;

            var waterConsumer = go.AddOrGet<ConduitConsumer>();
            waterConsumer.conduitType = ConduitType.Liquid;
            waterConsumer.consumptionRate = 2.0f;
            waterConsumer.capacityTag = SimHashes.DirtyWater.CreateTag();
            waterConsumer.capacityKG = 60f;
            waterConsumer.storage = waterStorage;
            waterConsumer.alwaysConsume = true;
            waterConsumer.forceAlwaysSatisfied = true;
            waterConsumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;

            var solidDispenser = go.AddOrGet<SolidConduitDispenser>();
            solidDispenser.storage = outputStorage;
            solidDispenser.alwaysDispense = true;
            solidDispenser.solidOnly = true;

            var cultivator = go.AddOrGet<SlimeCultivator>();
            cultivator.DirtStorage = dirtStorage;
            cultivator.WaterStorage = waterStorage;
            cultivator.OutputStorage = outputStorage;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            OxygenIntakeHelper.AttachFullOxygenPipeIntake(go, OxygenInputOffset);
        }
    }
}
