using TUNING;
using UnityEngine;

namespace FrostHearth.Buildings
{
    public sealed class SteamRadiatorConfig : IBuildingConfig
    {
        public const string ID = "FrostHearth_SteamRadiator";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 2,
                height: 2,
                anim: "airconditioner_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER2,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER3,
                construction_materials: MATERIALS.ALL_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: new EffectorValues { amount = 5, radius = 2 },
                noise: NOISE_POLLUTION.NONE);

            def.Floodable = false;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 473.15f; // 200°C
            def.AudioCategory = "Metal";
            def.InputConduitType = ConduitType.Gas;
            def.UtilityInputOffset = new CellOffset(0, 0);
            def.OutputConduitType = ConduitType.Gas;
            def.UtilityOutputOffset = new CellOffset(1, 0);
            def.ViewMode = OverlayModes.GasConduits.ID;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.FlipH;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<LoopingSounds>();

            var inStorage = go.AddComponent<Storage>();
            inStorage.capacityKg = 2.0f;
            inStorage.showInUI = true;
            inStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var outStorage = go.AddComponent<Storage>();
            outStorage.capacityKg = 2.0f;
            outStorage.showInUI = true;
            outStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var consumer = go.AddOrGet<ConduitConsumer>();
            consumer.conduitType = ConduitType.Gas;
            consumer.consumptionRate = 1.0f;
            consumer.capacityKG = 2.0f;
            consumer.storage = inStorage;
            consumer.alwaysConsume = true;
            consumer.forceAlwaysSatisfied = true;

            var dispenser = go.AddOrGet<ConduitDispenser>();
            dispenser.conduitType = ConduitType.Gas;
            dispenser.storage = outStorage;
            dispenser.alwaysDispense = true;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.34f, 0.16f, 1.0f);
            light.Range = 4f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0.5f, 1.0f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 600;
            light.autoRespondToOperational = false;
            light.enabled = false;

            var rad = go.AddOrGet<RadiatorController>();
            rad.InputStorage = inStorage;
            rad.OutputStorage = outStorage;
            rad.FluidType = ConduitType.Gas;
            rad.GlowThresholdK = 383.15f; // 110°C
            rad.BaseGlowRange = 4;
            rad.GlowLux = 600;
            rad.MaxTransferKdtuPerSec = 22f;
            rad.TintColor = new Color(1.0f, 0.65f, 0.45f, 1.0f);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
        }
    }
}
