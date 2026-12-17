using HarmonyLib;
using TUNING;
using UnityEngine;
using FrostHearth.Buildings;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Patches
{
    public static class BuildingRegistrationPatches
    {
        [HarmonyPatch(typeof(Localization), nameof(Localization.Initialize))]
        public static class Localization_Initialize_Patch
        {
            public static void Postfix()
            {
                if (FrostHearthMod.Instance != null)
                {
                    FrostHearthStrings.ApplyRuntimeTranslation(FrostHearthMod.Instance.path);
                }
            }
        }

        [HarmonyPatch(typeof(GeneratedBuildings), nameof(GeneratedBuildings.LoadGeneratedBuildings))]
        public static class GeneratedBuildings_LoadGeneratedBuildings_Patch
        {
            public static void Prefix()
            {
                // NOTE: Do NOT re-run RegisterBuildingStrings() here — Localization.Initialize() already applied zh.po!

                // --- Heating & Light (Utilities -> temperature) ---
                RegisterPlan("Utilities", ExpeditionBrazierConfig.ID, "temperature", CampfireConfig.ID);
                RegisterPlan("Utilities", CommunalHearthConfig.ID, "temperature", ExpeditionBrazierConfig.ID);
                RegisterPlan("Utilities", ThermalStoneCheckpointConfig.ID, "temperature", CommunalHearthConfig.ID);
                RegisterPlan("Utilities", ThermalCoreT1Config.ID, "temperature", ThermalStoneCheckpointConfig.ID);
                RegisterPlan("Utilities", ThermalCoreT2Config.ID, "temperature", ThermalCoreT1Config.ID);
                RegisterPlan("Utilities", ThermalCoreT3Config.ID, "temperature", ThermalCoreT2Config.ID);
                RegisterPlan("Utilities", ThermalCoreT4Config.ID, "temperature", ThermalCoreT3Config.ID);
                RegisterPlan("Utilities", HydronicRadiatorConfig.ID, "temperature", ThermalCoreT4Config.ID);
                RegisterPlan("Utilities", SteamRadiatorConfig.ID, "temperature", HydronicRadiatorConfig.ID);
                RegisterPlan("Utilities", ThermalScavengerConfig.ID, "temperature", SteamRadiatorConfig.ID);

                // --- T0~T4 Ceres Ice Melter Series (Utilities -> temperature, right after IceKettle) ---
                RegisterPlan("Utilities", IceMelterT0Config.ID, "temperature", IceKettleConfig.ID);
                RegisterPlan("Utilities", IceMelterT1Config.ID, "temperature", IceMelterT0Config.ID);
                RegisterPlan("Utilities", IceMelterT2Config.ID, "temperature", IceMelterT1Config.ID);
                RegisterPlan("Utilities", IceMelterT3Config.ID, "temperature", IceMelterT2Config.ID);
                RegisterPlan("Utilities", IceMelterT4Config.ID, "temperature", IceMelterT3Config.ID);

                // --- T1~T4 Directional Searchlights (Furniture -> lighting, right after CeilingLight) ---
                RegisterPlan("Furniture", SearchlightT1Config.ID, "lighting", CeilingLightConfig.ID);
                RegisterPlan("Furniture", SearchlightT2Config.ID, "lighting", SearchlightT1Config.ID);
                RegisterPlan("Furniture", SearchlightT3Config.ID, "lighting", SearchlightT2Config.ID);
                RegisterPlan("Furniture", SearchlightT4Config.ID, "lighting", SearchlightT3Config.ID);

                // --- Automated Composter & Slime Cultivator (Refining -> organic, right after vanilla Compost) ---
                RegisterPlan("Refining", AutoComposterConfig.ID, "organic", CompostConfig.ID);
                RegisterPlan("Refining", SlimeCultivatorConfig.ID, "organic", AutoComposterConfig.ID);
            }

            private static void RegisterPlan(string category, string buildingId, string subcategory, string afterBuildingId)
            {
                if (BUILDINGS.PLANSUBCATEGORYSORTING != null)
                {
                    BUILDINGS.PLANSUBCATEGORYSORTING[buildingId] = subcategory;
                }
                ModUtil.AddBuildingToPlanScreen(category, buildingId, subcategory, afterBuildingId, ModUtil.BuildingOrdering.After);
            }
        }

        [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
        public static class Db_Initialize_Patch
        {
            public static void Postfix()
            {
                FrostHearthStatusItems.Initialize();
                FrostHearthEffects.Initialize();

                // Day-1 unlocked (no tech required):
                // - ExpeditionBrazierConfig.ID
                // - IceMelterT0Config.ID

                AddBuildingToTech("TemperatureModulation", IceMelterT1Config.ID);
                AddBuildingToTech("TemperatureModulation", ThermalCoreT1Config.ID);
                AddBuildingToTech("TemperatureModulation", CommunalHearthConfig.ID);
                AddBuildingToTech("TemperatureModulation", ThermalStoneCheckpointConfig.ID);

                AddBuildingToTech("AdvancedPowerRegulation", IceMelterT2Config.ID);

                AddBuildingToTech("LiquidTemperature", HydronicRadiatorConfig.ID);
                AddBuildingToTech("LiquidTemperature", ThermalScavengerConfig.ID);

                AddBuildingToTech("HVAC", SteamRadiatorConfig.ID);
                AddBuildingToTech("HVAC", IceMelterT3Config.ID);

                AddBuildingToTech("ImprovedGasPiping", ThermalCoreT2Config.ID);
                AddBuildingToTech("ImprovedLiquidPiping", ThermalCoreT3Config.ID);
                AddBuildingToTech("RenewableEnergy", ThermalCoreT4Config.ID);

                AddBuildingToTech("SolidTransport", IceMelterT4Config.ID);

                // Directional Searchlights (10 / 20 / 30 / 40 tiles)
                AddBuildingToTech("InteriorDecor", SearchlightT1Config.ID);
                AddBuildingToTech("PowerRegulation", SearchlightT2Config.ID);
                AddBuildingToTech("AdvancedPowerRegulation", SearchlightT3Config.ID);
                AddBuildingToTech("GlassFurnishings", SearchlightT4Config.ID);

                // Automated Composter & Slime Cultivator
                AddBuildingToTech("Agriculture", AutoComposterConfig.ID);
                AddBuildingToTech("Agriculture", SlimeCultivatorConfig.ID);
            }

            private static void AddBuildingToTech(string techId, string buildingId)
            {
                var tech = Db.Get().Techs.TryGet(techId);
                if (tech != null && !tech.unlockedItemIDs.Contains(buildingId))
                {
                    tech.unlockedItemIDs.Add(buildingId);
                }
            }
        }

        [HarmonyPatch(typeof(BaseMinionConfig), nameof(BaseMinionConfig.BaseMinion))]
        public static class BaseMinionConfig_BaseMinion_Patch
        {
            public static void Postfix(GameObject __result)
            {
                if (__result != null)
                {
                    __result.AddOrGet<PocketThermalStone>();
                }
            }
        }

        [HarmonyPatch(typeof(Game), "OnSpawn")]
        public static class Game_OnSpawn_Patch
        {
            public static void Postfix(Game __instance)
            {
                if (__instance != null)
                {
                    __instance.gameObject.AddOrGet<PlanetaryHeatDrainManager>();
                }
            }
        }
    }
}
