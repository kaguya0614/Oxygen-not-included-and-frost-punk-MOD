using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    public sealed class IceMelterT4Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_IceMelterT4";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 3,
                height: 3,
                anim: "fh_icemelter_t4_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER3,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER4,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER5,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER3,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.PENALTY.TIER2,
                noise: NOISE_POLLUTION.NOISY.TIER3);

            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 960f;
            def.PowerInputOffset = new CellOffset(-1, 0);
            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 398.15f;
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 4.0f;

            // Conveyor solid ice input + full 10 kg/s liquid output
            def.InputConduitType = ConduitType.Solid;
            def.UtilityInputOffset = new CellOffset(-1, 1);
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

            var iceStorage = go.AddComponent<Storage>();
            iceStorage.capacityKg = 2000f;
            iceStorage.showInUI = true;
            iceStorage.allowItemRemoval = false;
            iceStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            iceStorage.storageFilters = new List<Tag>(IceMelterHelper.AcceptedIceTags);

            var outputStorage = go.AddComponent<Storage>();
            outputStorage.capacityKg = 200f;
            outputStorage.showInUI = true;
            outputStorage.allowItemRemoval = false;
            outputStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var solidConsumer = go.AddOrGet<SolidConduitConsumer>();
            solidConsumer.storage = iceStorage;
            solidConsumer.capacityKG = 2000f;
            solidConsumer.alwaysConsume = true;

            var dispenser = go.AddOrGet<ConduitDispenser>();
            dispenser.conduitType = ConduitType.Liquid;
            dispenser.storage = outputStorage;
            dispenser.alwaysDispense = true;

            IceMelterHelper.AttachIceFilterComponents(go, iceStorage, FrostHearthStrings.UI_TEXT.ICE_FILTER_HEADER);

            // Subtle electric-arc glow when actively melting
            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(0.60f, 0.88f, 1.0f, 1.0f);
            light.Range = 2f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0f, 1.2f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 400;
            light.autoRespondToOperational = false;
            light.enabled = false;

            var melter = go.AddOrGet<IceMelterT4>();
            melter.IceStorage = iceStorage;
            melter.OutputStorage = outputStorage;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
        }
    }
}
