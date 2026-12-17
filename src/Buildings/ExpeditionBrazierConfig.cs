using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    public sealed class ExpeditionBrazierConfig : IBuildingConfig
    {
        public const string ID = "FrostHearth_ExpeditionBrazier";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 1,
                height: 2,
                anim: "fh_brazier_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER1,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER1,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER2,
                construction_materials: MATERIALS.RAW_MINERALS_OR_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER1,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: new EffectorValues { amount = 5, radius = 2 },
                noise: NOISE_POLLUTION.NONE);

            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = false;
            def.AudioCategory = "Metal";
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

            var storage = go.AddOrGet<Storage>();
            storage.capacityKg = 60f;
            storage.showInUI = true;
            storage.allowItemRemoval = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            storage.storageFilters = new List<Tag>
            {
                SimHashes.WoodLog.CreateTag(),
                SimHashes.Carbon.CreateTag(),
                SimHashes.Tallow.CreateTag()
            };

            var delivery = go.AddOrGet<ManualDeliveryKG>();
            delivery.SetStorage(storage);
            delivery.RequestedItemTag = SimHashes.WoodLog.CreateTag();
            delivery.capacity = 60f;
            delivery.refillMass = 15f;
            delivery.choreTypeIDHash = Db.Get().ChoreTypes.FetchCritical.IdHash;
            delivery.operationalRequirement = Operational.State.None;

            var heater = go.AddOrGet<DirectAirThermalZone>();
            heater.Radius = 5;
            heater.PowerKDTUPerSec = 45f;
            heater.TargetTempK = 303.15f; // 30°C
            heater.PenetrateNormalTiles = false;
            heater.CenterOffset = new CellOffset(0, 1);
            heater.PulseIntervalSec = 1.0f;
            heater.MaxCellsPerPulse = 40;
            heater.EnableEmission = false;

            var light = go.AddOrGet<Light2D>();
            light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
            light.Color = new Color(1.0f, 0.72f, 0.35f, 1.0f);
            light.Range = 4f;
            light.Angle = 0f;
            light.Direction = LIGHT2D.DEFAULT_DIRECTION;
            light.Offset = new Vector2(0f, 0.9f);
            light.shape = LightShape.Circle;
            light.drawOverlay = true;
            light.Lux = 900;
            light.autoRespondToOperational = false;
            light.enabled = false;

            go.AddOrGet<RelightWorkable>();
            go.AddOrGet<CombustionController>();
            go.AddOrGet<ExpeditionBrazier>();
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 5, new Vector2I(0, 1), penetrateNormalTiles: false, includeWarmthProvider: true);
        }

        private static readonly CellOffset OxygenInputOffset = new CellOffset(0, 0);

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 5, new Vector2I(0, 1), penetrateNormalTiles: false, includeWarmthProvider: false);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            OxygenIntakeHelper.AttachSecondaryPortOnly(go, OxygenInputOffset);
            DirectAirThermalZone.AttachCampfireStandardWarmth(go, 5, new Vector2I(0, 1), penetrateNormalTiles: false, includeWarmthProvider: false);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            OxygenIntakeHelper.AttachFullOxygenPipeIntake(go, OxygenInputOffset);
        }
    }
}
