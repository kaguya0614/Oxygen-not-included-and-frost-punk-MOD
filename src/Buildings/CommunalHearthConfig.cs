using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class CommunalHearthConfig : IBuildingConfig
    {
        public const string ID = "FrostHearth_CommunalHearth";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 3,
                height: 2,
                anim: "fh_hearth_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER3,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER4,
                construction_materials: MATERIALS.RAW_MINERALS_OR_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER1,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: new EffectorValues { amount = 15, radius = 4 },
                noise: NOISE_POLLUTION.NONE);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = false;
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.ViewMode = OverlayModes.Temperature.ID;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.Unrotatable;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<Prioritizable>();
            go.AddOrGet<CopyBuildingSettings>();

            // Storage #0: Fuel (Wood / Coal)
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

            // Storage #1: Raw mineral rock delivered to forge Thermal Stones for the Pool (50 kg per stone)
            var rockStorage = go.AddComponent<Storage>();
            rockStorage.capacityKg = 300f;
            rockStorage.showInUI = true;
            rockStorage.allowItemRemoval = false;
            rockStorage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            rockStorage.storageFilters = new List<Tag> { GameTags.BuildableRaw };

            var fuelDelivery = go.AddComponent<ManualDeliveryKG>();
            fuelDelivery.SetStorage(fuelStorage);
            fuelDelivery.RequestedItemTag = SimHashes.WoodLog.CreateTag();
            fuelDelivery.capacity = 120f;
            fuelDelivery.refillMass = 30f;
            fuelDelivery.choreTypeIDHash = Db.Get().ChoreTypes.FetchCritical.IdHash;
            fuelDelivery.operationalRequirement = Operational.State.None;

            var rockDelivery = go.AddComponent<ManualDeliveryKG>();
            rockDelivery.SetStorage(rockStorage);
            rockDelivery.RequestedItemTag = GameTags.BuildableRaw;
            rockDelivery.capacity = 300f;
            rockDelivery.refillMass = 50f;
            rockDelivery.choreTypeIDHash = Db.Get().ChoreTypes.Fetch.IdHash;
            rockDelivery.operationalRequirement = Operational.State.None;

            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 6;
            heater.PowerKDTUPerSec = 50f;
            heater.TargetTempK = 303.15f; // 30°C
            heater.PenetrateNormalTiles = false;
            heater.CenterOffset = new CellOffset(0, 1);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 44;
            heater.EnableEmission = false;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.76f, 0.40f, 1.0f);
            light.Range = 5f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0f, 1.0f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 1200;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();

            var hearth = go.AddOrGet<CommunalHearth>();
            hearth.FuelStorage = fuelStorage;
            hearth.RockStorage = rockStorage;
            hearth.FuelDelivery = fuelDelivery;
            hearth.RockDelivery = rockDelivery;
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 6, new Vector2I(0, 1), penetrateNormalTiles: false, includeWarmthProvider: true);
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(-1, 0);

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 6, new Vector2I(0, 1), penetrateNormalTiles: false, includeWarmthProvider: false);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 6, new Vector2I(0, 1), penetrateNormalTiles: false, includeWarmthProvider: false);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            OxygenIntakeHelper.AttachFullOxygenPipeIntake(go, OxygenInputOffset);
        }
    }
}
