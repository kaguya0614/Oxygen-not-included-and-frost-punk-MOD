using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class ThermalCoreT3Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_ThermalCoreT3";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 3,
                height: 5,
                anim: "fh_core_t3_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER4,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER5,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER5,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER3,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: new EffectorValues { amount = 15, radius = 6 },
                noise: NOISE_POLLUTION.NOISY.TIER2);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 448.15f; // 175°C
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.InputConduitType = ConduitType.Liquid;
            def.UtilityInputOffset = new CellOffset(-1, 0);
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

            var storage = go.AddOrGet<Storage>();
            storage.capacityKg = 40f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);

            var consumer = go.AddOrGet<ConduitConsumer>();
            consumer.conduitType = ConduitType.Liquid;
            consumer.consumptionRate = 2.0f;
            consumer.capacityTag = SimHashes.Petroleum.CreateTag();
            consumer.capacityKG = 40f;
            consumer.storage = storage;
            consumer.alwaysConsume = true;
            consumer.forceAlwaysSatisfied = true;
            consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;

            // 360° Direct-to-Air Colony Heat Zone (penetrates normal floors/walls, blocked by Insulated Tiles)
            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 18;
            heater.PowerKDTUPerSec = 450f;
            heater.TargetTempK = 305.15f; // 32°C
            heater.PenetrateNormalTiles = true;
            heater.CenterOffset = new CellOffset(0, 2);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 48;
            heater.EnableEmission = false;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.78f, 0.42f, 1.0f);
            light.Range = 16f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0f, 2.5f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 2600;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();
            go.AddOrGet<ThermalCoreT3>();
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 18, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: true);
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(1, 0);

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 18, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 18, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            OxygenIntakeHelper.AttachFullOxygenPipeIntake(go, OxygenInputOffset);
        }
    }
}
