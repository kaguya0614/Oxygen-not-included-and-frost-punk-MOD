using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class ThermalCoreT1Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_ThermalCoreT1";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 3,
                height: 5,
                anim: "fh_core_t1_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER3,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER4,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER5,
                construction_materials: MATERIALS.ALL_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: new EffectorValues { amount = 10, radius = 4 },
                noise: NOISE_POLLUTION.NOISY.TIER2);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 398.15f; // 125°C
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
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
            go.AddOrGet<LogicOperationalController>();

            var storage = go.AddOrGet<Storage>();
            storage.capacityKg = 300f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            storage.storageFilters = new List<Tag>
            {
                SimHashes.WoodLog.CreateTag(),
                SimHashes.Carbon.CreateTag()
            };

            var delivery = go.AddOrGet<ManualDeliveryKG>();
            delivery.SetStorage(storage);
            delivery.RequestedItemTag = SimHashes.WoodLog.CreateTag();
            delivery.capacity = 300f;
            delivery.refillMass = 80f;
            delivery.choreTypeIDHash = Db.Get().ChoreTypes.FetchCritical.IdHash;
            delivery.operationalRequirement = Operational.State.None;

            // 360° Direct-to-Air Colony Heat Zone (penetrates normal floors/walls, blocked by Insulated Tiles)
            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 10;
            heater.PowerKDTUPerSec = 140f;
            heater.TargetTempK = 301.15f; // 28°C
            heater.PenetrateNormalTiles = true;
            heater.CenterOffset = new CellOffset(0, 2);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 40;
            heater.EnableEmission = false;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.74f, 0.36f, 1.0f);
            light.Range = 9f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0f, 2.5f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 1600;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();
            go.AddOrGet<ThermalCoreT1>();
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 10, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: true);
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(-1, 0);

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 10, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 10, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            OxygenIntakeHelper.AttachFullOxygenPipeIntake(go, OxygenInputOffset);
        }
    }
}
