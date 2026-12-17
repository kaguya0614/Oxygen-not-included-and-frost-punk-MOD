using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    public sealed class IceMelterT2Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_IceMelterT2";

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 2,
                height: 2,
                anim: "liquidconditioner_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER3,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER4,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.PENALTY.TIER1,
                noise: NOISE_POLLUTION.NOISY.TIER2);

            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 360f;
            def.PowerInputOffset = new CellOffset(0, 0);
            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 373.15f;
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 1.5f;
            def.OutputConduitType = ConduitType.Liquid;
            def.UtilityOutputOffset = new CellOffset(1, 0);
            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0, 1));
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
            iceStorage.capacityKg = 800f;
            iceStorage.showInUI = true;
            iceStorage.allowItemRemoval = false;
            iceStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            iceStorage.storageFilters = new List<Tag>(IceMelterHelper.AcceptedIceTags);

            var outputStorage = go.AddComponent<Storage>();
            outputStorage.capacityKg = 100f;
            outputStorage.showInUI = true;
            outputStorage.allowItemRemoval = false;
            outputStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            IceMelterHelper.AttachIceFilterComponents(go, iceStorage, FrostHearthStrings.UI_TEXT.ICE_FILTER_HEADER);

            var dispenser = go.AddOrGet<ConduitDispenser>();
            dispenser.conduitType = ConduitType.Liquid;
            dispenser.storage = outputStorage;
            dispenser.alwaysDispense = true;

            var melter = go.AddOrGet<IceMelterT2>();
            melter.IceStorage = iceStorage;
            melter.OutputStorage = outputStorage;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
        }
    }
}
