using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class ThermalCoreT2Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_ThermalCoreT2";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 3,
                height: 5,
                anim: "generatormethane_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER3,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER4,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER5,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER3,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: new EffectorValues { amount = 15, radius = 5 },
                noise: NOISE_POLLUTION.NOISY.TIER2);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 423.15f; // 150°C
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0f;
            def.InputConduitType = ConduitType.Gas;
            def.UtilityInputOffset = new CellOffset(-1, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(1, 0));
            def.ViewMode = OverlayModes.GasConduits.ID;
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
            consumer.capacityTag = SimHashes.Methane.CreateTag();
            consumer.capacityKG = 10f;
            consumer.storage = storage;
            consumer.alwaysConsume = true;
            consumer.forceAlwaysSatisfied = true;
            consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;

            // 360° Direct-to-Air Colony Heat Zone (penetrates normal floors/walls, blocked by Insulated Tiles)
            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 14;
            heater.PowerKDTUPerSec = 260f;
            heater.TargetTempK = 303.15f; // 30°C
            heater.PenetrateNormalTiles = true;
            heater.CenterOffset = new CellOffset(0, 2);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 44;
            heater.EnableEmission = false;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.85f, 0.55f, 1.0f);
            light.Range = 12f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0f, 2.5f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 2000;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();
            go.AddOrGet<ThermalCoreT2>();
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 14, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: true);
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(1, 1);

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 14, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 14, new Vector2I(0, 2), penetrateNormalTiles: true, includeWarmthProvider: false);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            OxygenIntakeHelper.AttachFullOxygenPipeIntake(go, OxygenInputOffset);
        }
    }
}
