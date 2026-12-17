using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    public sealed class IceMelterT0Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_IceMelterT0";

        public static readonly Tag[] AcceptedIceTags =
        {
            SimHashes.Ice.CreateTag(),
            SimHashes.Snow.CreateTag(),
            SimHashes.CrushedIce.CreateTag(),
            SimHashes.DirtyIce.CreateTag(),
            SimHashes.BrineIce.CreateTag()
        };

        public static readonly Tag[] DefaultCleanIceTags =
        {
            SimHashes.Ice.CreateTag(),
            SimHashes.Snow.CreateTag(),
            SimHashes.CrushedIce.CreateTag()
        };

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 2,
                height: 2,
                anim: "fh_icemelter_t0_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER1,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER2,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER3,
                construction_materials: MATERIALS.RAW_MINERALS_OR_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER1,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.PENALTY.TIER1,
                noise: NOISE_POLLUTION.NOISY.TIER1);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = false;
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.OutputConduitType = ConduitType.Liquid;
            def.UtilityOutputOffset = new CellOffset(1, 0);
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

            // Storage #1: Fuel storage (Wood / Coal)
            var fuelStorage = go.AddComponent<Storage>();
            fuelStorage.capacityKg = 120f;
            fuelStorage.showInUI = true;
            fuelStorage.allowItemRemoval = false;
            fuelStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            fuelStorage.storageFilters = new List<Tag>
            {
                SimHashes.WoodLog.CreateTag(),
                SimHashes.Carbon.CreateTag()
            };

            // Storage #2: Solid ice storage (filtered via FlatTagFilterable + FetchList2)
            var iceStorage = go.AddComponent<Storage>();
            iceStorage.capacityKg = 400f;
            iceStorage.showInUI = true;
            iceStorage.allowItemRemoval = false;
            iceStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            iceStorage.storageFilters = new List<Tag>(AcceptedIceTags);

            // Storage #3: Liquid output buffer connected to ConduitDispenser
            var outputStorage = go.AddComponent<Storage>();
            outputStorage.capacityKg = 60f;
            outputStorage.showInUI = true;
            outputStorage.allowItemRemoval = false;
            outputStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var fuelDelivery = go.AddOrGet<ManualDeliveryKG>();
            fuelDelivery.SetStorage(fuelStorage);
            fuelDelivery.RequestedItemTag = SimHashes.WoodLog.CreateTag();
            fuelDelivery.capacity = 120f;
            fuelDelivery.refillMass = 30f;
            fuelDelivery.choreTypeIDHash = Db.Get().ChoreTypes.FetchCritical.IdHash;
            fuelDelivery.operationalRequirement = Operational.State.None;

            IceMelterHelper.AttachIceFilterComponents(go, iceStorage, FrostHearthStrings.UI_TEXT.ICE_FILTER_HEADER);

            var dispenser = go.AddOrGet<ConduitDispenser>();
            dispenser.conduitType = ConduitType.Liquid;
            dispenser.storage = outputStorage;
            dispenser.alwaysDispense = true;
            dispenser.elementFilter = null;

            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 3;
            heater.PowerKDTUPerSec = 12f;
            heater.TargetTempK = 301.15f; // 28°C
            heater.PenetrateNormalTiles = false;
            heater.CenterOffset = new CellOffset(0, 1);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 24;
            heater.EnableEmission = false;

            // Fire emits small light while actively melting (honors "fire always emits light")
            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.65f, 0.30f, 1.0f);
            light.Range = 2f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0.5f, 0.8f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 600;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();

            var melter = go.AddOrGet<IceMelterT0>();
            melter.FuelStorage = fuelStorage;
            melter.IceStorage = iceStorage;
            melter.OutputStorage = outputStorage;
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(0, 0);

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
