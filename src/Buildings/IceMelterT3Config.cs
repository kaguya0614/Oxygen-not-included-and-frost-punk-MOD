using System.Collections.Generic;
using TUNING;
using UnityEngine;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    public sealed class IceMelterT3Config : IBuildingConfig
    {
        public const string ID = "FrostHearth_IceMelterT3";
        private static readonly ConduitPortInfo HeatReturnPort = new ConduitPortInfo(ConduitType.Liquid, new CellOffset(1, 0));

        public override string[] GetRequiredDlcIds() => DlcManager.DLC2;

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                id: ID,
                width: 3,
                height: 2,
                anim: "fh_icemelter_t3_kanim",
                hitpoints: BUILDINGS.HITPOINTS.TIER2,
                construction_time: BUILDINGS.CONSTRUCTION_TIME_SECONDS.TIER3,
                construction_mass: BUILDINGS.CONSTRUCTION_MASS_KG.TIER4,
                construction_materials: MATERIALS.REFINED_METALS,
                melting_point: BUILDINGS.MELTING_POINT_KELVIN.TIER2,
                build_location_rule: BuildLocationRule.OnFloor,
                decor: BUILDINGS.DECOR.PENALTY.TIER1,
                noise: NOISE_POLLUTION.NOISY.TIER2);

            def.RequiresPowerInput = true;
            def.EnergyConsumptionWhenActive = 90f;
            def.PowerInputOffset = new CellOffset(0, 1);
            def.Floodable = true;
            def.Entombable = true;
            def.Overheatable = true;
            def.OverheatTemperature = 398.15f; // 125°C
            def.AudioCategory = "HollowMetal";
            def.ExhaustKilowattsWhenActive = 0f;
            def.SelfHeatKilowattsWhenActive = 0.5f;

            // Left: Hot heating liquid IN; Center: Melted water OUT; Right: Cooled heating liquid RETURN
            def.InputConduitType = ConduitType.Liquid;
            def.UtilityInputOffset = new CellOffset(-1, 0);
            def.OutputConduitType = ConduitType.Liquid;
            def.UtilityOutputOffset = new CellOffset(0, 0);

            def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(-1, 1));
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

            // Storage #0: Ice storage
            var iceStorage = go.AddComponent<Storage>();
            iceStorage.capacityKg = 1000f;
            iceStorage.showInUI = true;
            iceStorage.allowItemRemoval = false;
            iceStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);
            iceStorage.storageFilters = new List<Tag>(IceMelterHelper.AcceptedIceTags);

            // Storage #1: Melted water output
            var meltedOutputStorage = go.AddComponent<Storage>();
            meltedOutputStorage.capacityKg = 100f;
            meltedOutputStorage.showInUI = true;
            meltedOutputStorage.allowItemRemoval = false;
            meltedOutputStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            // Storage #2: Incoming hot heating fluid buffer
            var heatInputStorage = go.AddComponent<Storage>();
            heatInputStorage.capacityKg = 40f;
            heatInputStorage.showInUI = true;
            heatInputStorage.allowItemRemoval = false;
            heatInputStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            // Storage #3: Cooled heating fluid return buffer
            var heatReturnStorage = go.AddComponent<Storage>();
            heatReturnStorage.capacityKg = 40f;
            heatReturnStorage.showInUI = true;
            heatReturnStorage.allowItemRemoval = false;
            heatReturnStorage.SetDefaultStoredItemModifiers(Storage.StandardInsulatedStorage);

            var heatConsumer = go.AddOrGet<ConduitConsumer>();
            heatConsumer.conduitType = ConduitType.Liquid;
            heatConsumer.consumptionRate = 10f;
            heatConsumer.capacityKG = 40f;
            heatConsumer.storage = heatInputStorage;
            heatConsumer.alwaysConsume = true;
            heatConsumer.forceAlwaysSatisfied = true;

            var meltedDispenser = go.AddComponent<ConduitDispenser>();
            meltedDispenser.conduitType = ConduitType.Liquid;
            meltedDispenser.storage = meltedOutputStorage;
            meltedDispenser.alwaysDispense = true;

            var secondaryOut = go.AddOrGet<ConduitSecondaryOutput>();
            secondaryOut.portInfo = HeatReturnPort;

            var returnDispenser = go.AddComponent<ConduitDispenser>();
            returnDispenser.conduitType = ConduitType.Liquid;
            returnDispenser.storage = heatReturnStorage;
            returnDispenser.useSecondaryOutput = true;
            returnDispenser.alwaysDispense = true;

            IceMelterHelper.AttachIceFilterComponents(go, iceStorage, FrostHearthStrings.UI_TEXT.ICE_FILTER_HEADER);

            var melter = go.AddOrGet<IceMelterT3>();
            melter.IceStorage = iceStorage;
            melter.MeltedOutputStorage = meltedOutputStorage;
            melter.HeatInputStorage = heatInputStorage;
            melter.HeatReturnStorage = heatReturnStorage;
        }

        private static void AttachSecondaryPort(GameObject go)
        {
            var secondaryOut = go.AddOrGet<ConduitSecondaryOutput>();
            secondaryOut.portInfo = HeatReturnPort;
        }

        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            base.DoPostConfigurePreview(def, go);
            AttachSecondaryPort(go);
        }

        public override void DoPostConfigureUnderConstruction(GameObject go)
        {
            base.DoPostConfigureUnderConstruction(go);
            AttachSecondaryPort(go);
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            go.AddOrGet<BuildingComplete>().isManuallyOperated = false;
            AttachSecondaryPort(go);
        }
    }
}
