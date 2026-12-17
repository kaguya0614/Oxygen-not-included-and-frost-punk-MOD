using TUNING;
using UnityEngine;

namespace FrostHearth.Buildings
{
    public abstract class SearchlightConfigBase : IBuildingConfig
    {
        protected abstract string BuildingId { get; }
        protected abstract string AnimName { get; }
        protected abstract int BeamRange { get; }
        protected abstract float PowerWatts { get; }
        protected abstract float SelfHeatKw { get; }
        protected abstract int BeamLux { get; }
        protected abstract float BeamFalloff { get; }
        protected abstract string[] BuildMaterials { get; }
        protected abstract float[] BuildMassKg { get; }
        protected abstract Color BeamColor { get; }
        protected abstract Color FixtureTint { get; }

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: BuildingId,
                width: 1,
                height: 1,
                anim: AnimName,
                hitpoints: BUILDINGS.HITPOINTS.TIER1,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER1,
                construction_mass: BuildMassKg,
                construction_materials: BuildMaterials,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER1,
                build_location_rule: BuildLocationRule.NotInTiles, // Can mount on Floor, Wall, or Ceiling!
                decor: BUILDINGS.DECOR.NONE,
                noise: NOISE_POLLUTION.NONE);

            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = PowerWatts;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.SelfHeatKilowattsWhenActive = SelfHeatKw;
            def.ExhaustKilowattsWhenActive = 0f;
            def.Floodable = false;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 373.15f;
            def.AudioCategory = "Metal";
            def.ViewMode = OverlayModes.Light.ID;
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.R360;
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 0));
            return def;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            var preview = go.AddOrGet<LightShapePreview>();
            preview.lux = BeamLux;
            preview.radius = BeamRange;
            preview.width = 4;
            preview.shape = LightShape.Quad;
            preview.direction = DiscreteShadowCaster.Direction.North;
            preview.offset = new CellOffset(0, 0);
            go.AddOrGet<SearchlightPreviewRotator>();
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<LoopingSounds>();
            go.AddOrGet<CopyBuildingSettings>();
            go.AddOrGet<LogicOperationalController>();

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = BeamColor;
            light.Range = BeamRange;
            light.Width = 4;
            light.FalloffRate = BeamFalloff;
            light.shape = LightShape.Quad;
            light.LightDirection = DiscreteShadowCaster.Direction.North;
            light.Direction = DiscreteShadowCaster.DirectionToVector(DiscreteShadowCaster.Direction.North);
            light.Offset = Vector2.zero;
            light.drawOverlay = true;
            light.Lux = BeamLux;
            light.autoRespondToOperational = false;
            light.enabled = false;

            var ctrl = go.AddOrGet<SearchlightController>();
            ctrl.BaseRange = BeamRange;
            ctrl.BeamWidth = 4;
            ctrl.BeamLux = BeamLux;
            ctrl.BeamFalloff = BeamFalloff;
            ctrl.BeamColor = BeamColor;
            ctrl.FixtureTint = FixtureTint;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
        }
    }

    public sealed class SearchlightT1Config : SearchlightConfigBase
    {
        public const string ID = "FrostHearth_SearchlightT1";
        protected override string BuildingId => ID;
        protected override string AnimName => "fh_searchlight_t1_kanim";
        protected override int BeamRange => 10;
        protected override float PowerWatts => 20f;
        protected override float SelfHeatKw => 0.5f;
        protected override int BeamLux => 1800;
        protected override float BeamFalloff => 0.10f;
        protected override string[] BuildMaterials => MATERIALS.ALL_METALS;
        protected override float[] BuildMassKg => BUILDINGS.CONSTRUCTION_MASS_KG.TIER1;
        protected override Color BeamColor => new Color(1.0f, 0.92f, 0.72f, 1.0f);
        protected override Color FixtureTint => Color.white;
    }

    public sealed class SearchlightT2Config : SearchlightConfigBase
    {
        public const string ID = "FrostHearth_SearchlightT2";
        protected override string BuildingId => ID;
        protected override string AnimName => "fh_searchlight_t2_kanim";
        protected override int BeamRange => 20;
        protected override float PowerWatts => 45f;
        protected override float SelfHeatKw => 1.0f;
        protected override int BeamLux => 2800;
        protected override float BeamFalloff => 0.08f;
        protected override string[] BuildMaterials => MATERIALS.REFINED_METALS;
        protected override float[] BuildMassKg => BUILDINGS.CONSTRUCTION_MASS_KG.TIER1;
        protected override Color BeamColor => new Color(1.0f, 0.96f, 0.86f, 1.0f);
        protected override Color FixtureTint => Color.white;
    }

    public sealed class SearchlightT3Config : SearchlightConfigBase
    {
        public const string ID = "FrostHearth_SearchlightT3";
        protected override string BuildingId => ID;
        protected override string AnimName => "fh_searchlight_t3_kanim";
        protected override int BeamRange => 30;
        protected override float PowerWatts => 80f;
        protected override float SelfHeatKw => 1.5f;
        protected override int BeamLux => 4000;
        protected override float BeamFalloff => 0.06f;
        protected override string[] BuildMaterials => MATERIALS.REFINED_METALS;
        protected override float[] BuildMassKg => BUILDINGS.CONSTRUCTION_MASS_KG.TIER2;
        protected override Color BeamColor => new Color(0.90f, 0.97f, 1.0f, 1.0f);
        protected override Color FixtureTint => Color.white;
    }

    public sealed class SearchlightT4Config : SearchlightConfigBase
    {
        public const string ID = "FrostHearth_SearchlightT4";
        protected override string BuildingId => ID;
        protected override string AnimName => "fh_searchlight_t4_kanim";
        protected override int BeamRange => 40;
        protected override float PowerWatts => 120f;
        protected override float SelfHeatKw => 2.0f;
        protected override int BeamLux => 6000;
        protected override float BeamFalloff => 0.04f;
        protected override string[] BuildMaterials => new[] { "RefinedMetal", "Transparent" };
        protected override float[] BuildMassKg => new[] { 50f, 25f };
        protected override Color BeamColor => new Color(0.84f, 0.98f, 1.0f, 1.0f);
        protected override Color FixtureTint => Color.white;
    }
}
