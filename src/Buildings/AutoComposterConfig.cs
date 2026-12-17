using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class AutoComposterConfig : IBuildingConfig
    {
        public const string ID = "FrostHearth_AutoComposter";
        private static readonly CellOffset OxygenInputOffset = new CellOffset(1, 1);

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 2,
                height: 2,
                anim: "fh_autocomposter_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER3,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER4,
                construction_materials: MATERIALS.ALL_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.PENALTY.TIER1,
                noise: NOISE_POLLUTION.NOISY.TIER1);

            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 60f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 3.0f;
            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 373.15f;
            def.AudioCategory = "HollowMetal";

            // Conveyor Rail solid input + solid output
            def.InputConduitType = ConduitType.Solid;
            def.UtilityInputOffset = new CellOffset(0, 1);
            def.OutputConduitType = ConduitType.Solid;
            def.UtilityOutputOffset = new CellOffset(1, 0);

            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
            def.ViewMode = OverlayModes.SolidConveyor.ID;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.FlipH;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<Prioritizable>();
            go.AddOrGet<LogicOperationalController>();

            // Storage #0: Incoming compostables (Polluted Dirt, Rot Pile, etc.)
            var inputStorage = go.AddComponent<Storage>();
            inputStorage.capacityKg = 600f;
            inputStorage.showInUI = true;
            inputStorage.allowItemRemoval = false;
            inputStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            inputStorage.storageFilters = new List<Tag> { GameTags.Compostable };

            // Storage #1: Sterilized Dirt output (dispensed to conveyor rail, or dropped when unconnected)
            var outputStorage = go.AddComponent<Storage>();
            outputStorage.capacityKg = 200f;
            outputStorage.showInUI = true;
            outputStorage.allowItemRemoval = true;
            outputStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);

            // Manual / Auto-Sweeper delivery fallback
            var delivery = go.AddOrGet<ManualDeliveryKG>();
            delivery.SetStorage(inputStorage);
            delivery.RequestedItemTag = GameTags.Compostable;
            delivery.capacity = 600f;
            delivery.refillMass = 100f;
            delivery.choreTypeIDHash = Db.Get().ChoreTypes.Fetch.IdHash;
            delivery.operationalRequirement = Operational.State.Functional;

            // Conveyor Rail Input
            var solidConsumer = go.AddOrGet<SolidConduitConsumer>();
            solidConsumer.storage = inputStorage;
            solidConsumer.capacityTag = GameTags.Compostable;
            solidConsumer.capacityKG = 600f;
            solidConsumer.alwaysConsume = true;

            // Conveyor Rail Output
            var solidDispenser = go.AddOrGet<SolidConduitDispenser>();
            solidDispenser.storage = outputStorage;
            solidDispenser.alwaysDispense = true;
            solidDispenser.solidOnly = true;

            var composter = go.AddOrGet<AutoComposter>();
            composter.InputStorage = inputStorage;
            composter.OutputStorage = outputStorage;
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
