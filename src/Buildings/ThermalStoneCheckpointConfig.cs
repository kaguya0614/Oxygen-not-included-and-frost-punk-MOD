using TUNING;
using UnityEngine;

namespace FrostHearth.Buildings
{
    public sealed class ThermalStoneCheckpointConfig : IBuildingConfig
    {
        public const string ID = "FrostHearth_ThermalStoneCheckpoint";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 1,
                height: 2,
                anim: "fh_checkpoint_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER1,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER1,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER2,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER1,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.NONE,
                noise: NOISE_POLLUTION.NONE);

            def.Floodable = false;
            def.Entombable = true;
            def.Overheatable = false;
            def.AudioCategory = "Metal";
            def.SceneLayer = Grid.SceneLayer.Building;
            def.PermittedRotations = PermittedRotations.FlipH;
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            go.AddOrGet<ThermalStoneCheckpoint>();
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
        }
    }
}
