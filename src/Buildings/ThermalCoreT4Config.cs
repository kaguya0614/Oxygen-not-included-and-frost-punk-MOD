using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class ThermalCoreT4Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_ThermalCoreT4";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 3,
                height: 5,
                anim: "generatormethane_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER4,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER5,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER6,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER4,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: new EffectorValues { amount = 25, radius = 8 },
                noise: NOISE_POLLUTION.NOISY.TIER1);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 473.15f; // 200°C
            def.AudioCategory = "HollowMetal";
            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 1200f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.InputConduitType = ConduitType.Gas;
            def.UtilityInputOffset = new CellOffset(-1, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 1));
            def.ViewMode = OverlayModes.Power.ID;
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
            storage.capacityKg = 10f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);

            var consumer = go.AddOrGet<ConduitConsumer>();
            consumer.conduitType = ConduitType.Gas;
            consumer.consumptionRate = 1.0f;
            consumer.capacityTag = SimHashes.Hydrogen.CreateTag();
            consumer.capacityKG = 10f;
            consumer.storage = storage;
            consumer.alwaysConsume = true;
            consumer.forceAlwaysSatisfied = true;
            consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;

            // 360° Direct-to-Air Colony Heat Zone (24-tile mega-radius, penetrates normal floors/walls, blocked by Insulated Tiles)
            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 24;
            heater.PowerKDTUPerSec = 750f;
            heater.TargetTempK = 307.15f; // 34°C
            heater.PenetrateNormalTiles = true;
            heater.CenterOffset = new CellOffset(0, 2);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 52;
            heater.EnableEmission = false;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(0.90f, 0.96f, 1.0f, 1.0f);
            light.Range = 22f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0f, 2.5f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 3500;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();
            go.AddOrGet<ThermalCoreT4>();
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 24, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: true);
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(1, 0);

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 24, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 24, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            OxygenIntakeHelper.AttachFullOxygenPipeIntake(go, OxygenInputOffset);
        }
    }
}
