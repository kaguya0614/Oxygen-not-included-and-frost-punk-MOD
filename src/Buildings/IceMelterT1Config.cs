using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    public sealed class IceMelterT1Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_IceMelterT1";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 2,
                height: 3,
                anim: "fh_icemelter_t1_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER3,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER4,
                construction_materials: MATERIALS.ALL_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.PENALTY.TIER1,
                noise: NOISE_POLLUTION.NOISY.TIER2);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 373.15f; // 100°C
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.OutputConduitType = ConduitType.Liquid;
            def.UtilityOutputOffset = new CellOffset(1, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
            def.ViewMode = OverlayModes.LiquidConduits.ID;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.FlipH;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<Prioritizable>();
            go.AddOrGet<CopyBuildingSettings>();
            go.AddOrGet<LogicOperationalController>();

            var fuelStorage = go.AddComponent<Storage>();
            fuelStorage.capacityKg = 240f;
            fuelStorage.showInUI = true;
            fuelStorage.allowItemRemoval = false;
            fuelStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            fuelStorage.storageFilters = new List<Tag>
            {
                SimHashes.WoodLog.CreateTag(),
                SimHashes.Carbon.CreateTag(),
                SimHashes.Tallow.CreateTag()
            };

            var iceStorage = go.AddComponent<Storage>();
            iceStorage.capacityKg = 800f;
            iceStorage.showInUI = true;
            iceStorage.allowItemRemoval = false;
            iceStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            iceStorage.storageFilters = new List<Tag>(IceMelterHelper.AcceptedIceTags);

            var outputStorage = go.AddComponent<Storage>();
            outputStorage.capacityKg = 100f;
            outputStorage.showInUI = true;
            outputStorage.allowItemRemoval = false;
            outputStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var fuelDelivery = go.AddOrGet<ManualDeliveryKG>();
            fuelDelivery.SetStorage(fuelStorage);
            fuelDelivery.RequestedItemTag = SimHashes.WoodLog.CreateTag();
            fuelDelivery.capacity = 240f;
            fuelDelivery.refillMass = 60f;
            fuelDelivery.choreTypeIDHash = Db.Get().ChoreTypes.FetchCritical.IdHash;
            fuelDelivery.operationalRequirement = Operational.State.None;

            IceMelterHelper.AttachIceFilterComponents(go, iceStorage, FrostHearthStrings.UI_TEXT.ICE_FILTER_HEADER);

            var dispenser = go.AddOrGet<ConduitDispenser>();
            dispenser.conduitType = ConduitType.Liquid;
            dispenser.storage = outputStorage;
            dispenser.alwaysDispense = true;

            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 4;
            heater.PowerKDTUPerSec = 18f;
            heater.TargetTempK = 301.15f; // 28°C
            heater.PenetrateNormalTiles = false;
            heater.CenterOffset = new CellOffset(0, 1);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 28;
            heater.EnableEmission = false;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.68f, 0.32f, 1.0f);
            light.Range = 3f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0.5f, 1.2f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 800;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();

            var melter = go.AddOrGet<IceMelterT1>();
            melter.FuelStorage = fuelStorage;
            melter.IceStorage = iceStorage;
            melter.OutputStorage = outputStorage;
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(0, 1);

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
