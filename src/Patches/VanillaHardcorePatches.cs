using System.Collections.Generic;
using HarmonyLib;
using TUNING;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Patches
{
    /// <summary>
    /// Enforces "All Fire Burns Oxygen (Piped O2 Priority -> Ambient O2 Fallback) & Emits Light"
    /// across all 11 vanilla and DLC combustion buildings:
    /// Campfire, IceKettle, Coal Generator, Wood Burner, Natural Gas Generator, Petroleum Generator,
    /// Hydrogen Generator, Peat Burner, Kiln, Gas Range, and Smoker.
    /// Uses BuildingConfigManager.RegisterBuilding postfix so the optional Oxygen Gas Intake port
    /// renders cleanly on Blueprint Previews, Under Construction, and Completed Buildings.
    /// Strictly uses standard Light2D (never touches low-level lighting/FoW).
    /// </summary>
    public static class VanillaHardcorePatches
    {
        private struct VanillaFireSpec
        {
            public string BuildingId;
            public float O2KgPerSec;
            public float SampleRadius;
            public bool ManageLight;
            public int LightRange;
            public int LightLux;
            public Vector2 LightOffset;
            public Color LightColor;
        }

        private static readonly Color WarmFireColor = new Color(1.0f, 0.70f, 0.34f, 1.0f);
        private static readonly Color GasFlameColor = new Color(1.0f, 0.80f, 0.45f, 1.0f);
        private static readonly Color HydrogenFlameColor = new Color(0.68f, 0.86f, 1.0f, 1.0f);

        private static readonly Dictionary<string, VanillaFireSpec> VanillaSpecs = new Dictionary<string, VanillaFireSpec>
        {
            { CampfireConfig.ID, new VanillaFireSpec { BuildingId = CampfireConfig.ID, O2KgPerSec = 0.020f, SampleRadius = 2f, ManageLight = false, LightRange = 2, LightLux = 600, LightOffset = new Vector2(0f, 0.9f), LightColor = WarmFireColor } },
            { IceKettleConfig.ID, new VanillaFireSpec { BuildingId = IceKettleConfig.ID, O2KgPerSec = 0.025f, SampleRadius = 2f, ManageLight = true, LightRange = 2, LightLux = 600, LightOffset = new Vector2(0.5f, 0.8f), LightColor = WarmFireColor } },
            { GeneratorConfig.ID, new VanillaFireSpec { BuildingId = GeneratorConfig.ID, O2KgPerSec = 0.040f, SampleRadius = 2f, ManageLight = true, LightRange = 3, LightLux = 900, LightOffset = new Vector2(0.5f, 1.0f), LightColor = WarmFireColor } },
            { WoodGasGeneratorConfig.ID, new VanillaFireSpec { BuildingId = WoodGasGeneratorConfig.ID, O2KgPerSec = 0.045f, SampleRadius = 2f, ManageLight = true, LightRange = 3, LightLux = 900, LightOffset = new Vector2(0.5f, 1.0f), LightColor = WarmFireColor } },
            { MethaneGeneratorConfig.ID, new VanillaFireSpec { BuildingId = MethaneGeneratorConfig.ID, O2KgPerSec = 0.035f, SampleRadius = 3f, ManageLight = true, LightRange = 3, LightLux = 800, LightOffset = new Vector2(0.5f, 1.2f), LightColor = GasFlameColor } },
            { PetroleumGeneratorConfig.ID, new VanillaFireSpec { BuildingId = PetroleumGeneratorConfig.ID, O2KgPerSec = 0.065f, SampleRadius = 3f, ManageLight = true, LightRange = 4, LightLux = 1100, LightOffset = new Vector2(0f, 1.8f), LightColor = WarmFireColor } },
            { HydrogenGeneratorConfig.ID, new VanillaFireSpec { BuildingId = HydrogenGeneratorConfig.ID, O2KgPerSec = 0.030f, SampleRadius = 3f, ManageLight = true, LightRange = 3, LightLux = 800, LightOffset = new Vector2(0.5f, 1.2f), LightColor = HydrogenFlameColor } },
            { PeatGeneratorConfig.ID, new VanillaFireSpec { BuildingId = PeatGeneratorConfig.ID, O2KgPerSec = 0.045f, SampleRadius = 2f, ManageLight = true, LightRange = 3, LightLux = 900, LightOffset = new Vector2(0.5f, 1.0f), LightColor = WarmFireColor } },
            { KilnConfig.ID, new VanillaFireSpec { BuildingId = KilnConfig.ID, O2KgPerSec = 0.030f, SampleRadius = 2f, ManageLight = true, LightRange = 3, LightLux = 900, LightOffset = new Vector2(0.5f, 1.0f), LightColor = WarmFireColor } },
            { GourmetCookingStationConfig.ID, new VanillaFireSpec { BuildingId = GourmetCookingStationConfig.ID, O2KgPerSec = 0.020f, SampleRadius = 2f, ManageLight = true, LightRange = 3, LightLux = 800, LightOffset = new Vector2(0f, 1.0f), LightColor = GasFlameColor } },
            { SmokerConfig.ID, new VanillaFireSpec { BuildingId = SmokerConfig.ID, O2KgPerSec = 0.020f, SampleRadius = 2f, ManageLight = true, LightRange = 2, LightLux = 600, LightOffset = new Vector2(0.5f, 1.0f), LightColor = WarmFireColor } }
        };

        private static readonly Dictionary<string, float> VanillaFermentationO2 = new Dictionary<string, float>
        {
            { CompostConfig.ID, 0.010f },
            { EthanolDistilleryConfig.ID, 0.020f },
            { FertilizerMakerConfig.ID, 0.015f }
        };

        [HarmonyPatch(typeof(BuildingConfigManager), nameof(BuildingConfigManager.RegisterBuilding))]
        public static class BuildingConfigManager_RegisterBuilding_Patch
        {
            public static void Postfix(IBuildingConfig config)
            {
                if (config == null)
                    return;

                var opts = FrostHearthOptions.Instance;
                if (opts == null)
                    return;

                // Check aerobic fermentation / composting buildings (no open flame -> pause & auto-resume on O2)
                string fermId = ResolveVanillaFermentationId(config);
                if (fermId != null && opts.PatchVanillaFermentationBuildings && VanillaFermentationO2.TryGetValue(fermId, out float fermO2))
                {
                    BuildingDef fermDef = Assets.GetBuildingDef(fermId);
                    if (fermDef != null && fermDef.BuildingComplete != null)
                    {
                        CellOffset fermO2Off = OxygenIntakeHelper.PickSafeGasInputOffset(fermDef);
                        OxygenIntakeHelper.AttachSecondaryPortOnly(fermDef.BuildingPreview, fermO2Off);
                        OxygenIntakeHelper.AttachSecondaryPortOnly(fermDef.BuildingUnderConstruction, fermO2Off);
                        OxygenIntakeHelper.AttachFullOxygenPipeIntake(fermDef.BuildingComplete, fermO2Off);

                        var aerobic = fermDef.BuildingComplete.AddOrGet<AerobicOxygenMonitor>();
                        aerobic.BaseO2KgPerSec = fermO2;
                        aerobic.SampleRadius = 2f;

                        AppendEffectNote(
                            fermDef,
                            string.Format(FrostHearthStrings.UI_TEXT.VANILLA_FERMENT_NOTE, (fermO2 * 1000f).ToString("0")));
                    }
                    return;
                }

                // Match against our 11 vanilla/DLC fire buildings
                string targetId = ResolveVanillaFireId(config);
                if (targetId == null || !VanillaSpecs.TryGetValue(targetId, out var spec))
                    return;

                if (targetId == CampfireConfig.ID && !opts.PatchVanillaCampfire)
                    return;
                if (targetId == IceKettleConfig.ID && !opts.PatchVanillaIceKettle)
                    return;
                if (targetId != CampfireConfig.ID && targetId != IceKettleConfig.ID && !opts.PatchAllVanillaCombustionBuildings)
                    return;

                BuildingDef def = Assets.GetBuildingDef(targetId);
                if (def == null || def.BuildingComplete == null)
                    return;

                CellOffset o2Offset = OxygenIntakeHelper.PickSafeGasInputOffset(def);

                // Attach optional Oxygen Gas Input port icon to Preview & UnderConstruction blueprints
                OxygenIntakeHelper.AttachSecondaryPortOnly(def.BuildingPreview, o2Offset);
                OxygenIntakeHelper.AttachSecondaryPortOnly(def.BuildingUnderConstruction, o2Offset);

                // Attach full Oxygen Pipe Intake + Relight + OxygenMonitor (+ Light2D) to BuildingComplete
                GameObject complete = def.BuildingComplete;
                OxygenIntakeHelper.AttachFullOxygenPipeIntake(complete, o2Offset);
                complete.AddOrGet<RelightWorkable>();

                var monitor = complete.AddOrGet<VanillaOxygenMonitor>();
                monitor.BaseO2KgPerSec = spec.O2KgPerSec;
                monitor.SampleRadius = spec.SampleRadius;
                monitor.ManageLight = spec.ManageLight;
                monitor.BaseLightRange = spec.LightRange;
                monitor.LightLux = spec.LightLux;
                monitor.LightColor = spec.LightColor;
                if (targetId == HydrogenGeneratorConfig.ID)
                {
                    monitor.ConservedExhaustElement = SimHashes.Steam;
                    monitor.ConservedExhaustTempK = 378.15f; // 105°C Steam
                }

                if (spec.ManageLight)
                {
                    var light = complete.AddOrGet<Light2D>();
                    light.overlayColour = LIGHT2D.LIGHT_OVERLAY;
                    light.Color = spec.LightColor;
                    light.Range = spec.LightRange;
                    light.Angle = 0f;
                    light.Direction = LIGHT2D.DEFAULT_DIRECTION;
                    light.Offset = spec.LightOffset;
                    light.shape = LightShape.Circle;
                    light.drawOverlay = true;
                    light.Lux = spec.LightLux;
                    light.autoRespondToOperational = false;
                    light.enabled = false;
                }
                else if (targetId == CampfireConfig.ID)
                {
                    var light = complete.GetComponent<Light2D>();
                    if (light != null)
                    {
                        light.Range = Mathf.Clamp(opts.VanillaCampfireLightRange, 1, 5);
                        light.Lux = 600;
                    }
                }

                int shownRange = targetId == CampfireConfig.ID ? Mathf.Clamp(opts.VanillaCampfireLightRange, 1, 5) : spec.LightRange;
                AppendEffectNote(
                    def,
                    string.Format(FrostHearthStrings.UI_TEXT.VANILLA_FIRE_NOTE, (spec.O2KgPerSec * 1000f).ToString("0"), shownRange));
            }

            private static void AppendEffectNote(BuildingDef def, string note)
            {
                if (def == null || string.IsNullOrEmpty(def.PrefabID) || string.IsNullOrEmpty(note))
                    return;

                string effectKey = "STRINGS.BUILDINGS.PREFABS." + def.PrefabID.ToUpperInvariant() + ".EFFECT";
                if (global::Strings.TryGet(effectKey, out StringEntry entry) && entry != null && !string.IsNullOrEmpty(entry.String))
                {
                    if (!entry.String.Contains(note))
                    {
                        global::Strings.Add(effectKey, entry.String + "\n\n" + note);
                    }
                }
            }

            private static string ResolveVanillaFermentationId(IBuildingConfig config)
            {
                if (config is CompostConfig) return CompostConfig.ID;
                if (config is EthanolDistilleryConfig) return EthanolDistilleryConfig.ID;
                if (config is FertilizerMakerConfig) return FertilizerMakerConfig.ID;
                return null;
            }

            private static string ResolveVanillaFireId(IBuildingConfig config)
            {
                if (config is CampfireConfig) return CampfireConfig.ID;
                if (config is IceKettleConfig) return IceKettleConfig.ID;
                if (config is GeneratorConfig) return GeneratorConfig.ID;
                if (config is WoodGasGeneratorConfig) return WoodGasGeneratorConfig.ID;
                if (config is MethaneGeneratorConfig) return MethaneGeneratorConfig.ID;
                if (config is PetroleumGeneratorConfig) return PetroleumGeneratorConfig.ID;
                if (config is HydrogenGeneratorConfig) return HydrogenGeneratorConfig.ID;
                if (config is PeatGeneratorConfig) return PeatGeneratorConfig.ID;
                if (config is KilnConfig) return KilnConfig.ID;
                if (config is GourmetCookingStationConfig) return GourmetCookingStationConfig.ID;
                if (config is SmokerConfig) return SmokerConfig.ID;
                return null;
            }
        }
    }
}
