using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace FrostHearth.Config
{
    [JsonObject(MemberSerialization.OptIn)]
    [ConfigFile(IndentOutput: true, SharedConfigLocation: true)]
    [RestartRequired]
    public sealed class FrostHearthOptions : SingletonOptions<FrostHearthOptions>
    {
        private const string CAT_VANILLA = "STRINGS.FROSTHEARTH.OPTIONS.CAT_VANILLA";
        private const string CAT_PLANET = "STRINGS.FROSTHEARTH.OPTIONS.CAT_PLANET";
        private const string CAT_BALANCE = "STRINGS.FROSTHEARTH.OPTIONS.CAT_BALANCE";
        private const string CAT_COMBUSTION = "STRINGS.FROSTHEARTH.OPTIONS.CAT_COMBUSTION";

        [Option("STRINGS.FROSTHEARTH.OPTIONS.PATCH_CAMPFIRE_NAME", "STRINGS.FROSTHEARTH.OPTIONS.PATCH_CAMPFIRE_DESC", CAT_VANILLA)]
        [JsonProperty]
        public bool PatchVanillaCampfire { get; set; } = true;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.PATCH_ICEKETTLE_NAME", "STRINGS.FROSTHEARTH.OPTIONS.PATCH_ICEKETTLE_DESC", CAT_VANILLA)]
        [JsonProperty]
        public bool PatchVanillaIceKettle { get; set; } = true;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.PATCH_ALL_FIRE_NAME", "STRINGS.FROSTHEARTH.OPTIONS.PATCH_ALL_FIRE_DESC", CAT_VANILLA)]
        [JsonProperty]
        public bool PatchAllVanillaCombustionBuildings { get; set; } = true;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.PATCH_FERMENT_NAME", "STRINGS.FROSTHEARTH.OPTIONS.PATCH_FERMENT_DESC", CAT_VANILLA)]
        [JsonProperty]
        public bool PatchVanillaFermentationBuildings { get; set; } = true;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.CAMPFIRE_RANGE_NAME", "STRINGS.FROSTHEARTH.OPTIONS.CAMPFIRE_RANGE_DESC", CAT_VANILLA)]
        [Limit(1, 5)]
        [JsonProperty]
        public int VanillaCampfireLightRange { get; set; } = 2;

        // --- Planetary Heat Loss & Polar Whiteout ---

        [Option("STRINGS.FROSTHEARTH.OPTIONS.ENABLE_HEATLOSS_NAME", "STRINGS.FROSTHEARTH.OPTIONS.ENABLE_HEATLOSS_DESC", CAT_PLANET)]
        [JsonProperty]
        public bool EnablePlanetaryHeatLoss { get; set; } = true;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.COLD_FLOOR_NAME", "STRINGS.FROSTHEARTH.OPTIONS.COLD_FLOOR_DESC", CAT_PLANET)]
        [Limit(-80f, 0f)]
        [JsonProperty]
        public float PlanetaryColdFloorC { get; set; } = -40f;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.HEATLOSS_MULT_NAME", "STRINGS.FROSTHEARTH.OPTIONS.HEATLOSS_MULT_DESC", CAT_PLANET)]
        [Limit(0.1f, 4.0f)]
        [JsonProperty]
        public float PlanetaryHeatLossMultiplier { get; set; } = 1.0f;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.INSULATION_PCT_NAME", "STRINGS.FROSTHEARTH.OPTIONS.INSULATION_PCT_DESC", CAT_PLANET)]
        [Limit(30, 85)]
        [JsonProperty]
        public int InsulatedTileReductionPercent { get; set; } = 75;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.ENABLE_WHITEOUT_NAME", "STRINGS.FROSTHEARTH.OPTIONS.ENABLE_WHITEOUT_DESC", CAT_PLANET)]
        [JsonProperty]
        public bool EnablePolarWhiteout { get; set; } = true;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.WHITEOUT_INTERVAL_NAME", "STRINGS.FROSTHEARTH.OPTIONS.WHITEOUT_INTERVAL_DESC", CAT_PLANET)]
        [Limit(5, 50)]
        [JsonProperty]
        public int WhiteoutIntervalCycles { get; set; } = 20;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.WHITEOUT_DURATION_NAME", "STRINGS.FROSTHEARTH.OPTIONS.WHITEOUT_DURATION_DESC", CAT_PLANET)]
        [Limit(1, 10)]
        [JsonProperty]
        public int WhiteoutDurationCycles { get; set; } = 3;

        // --- Balance Multipliers ---

        [Option("STRINGS.FROSTHEARTH.OPTIONS.HEAT_MULT_NAME", "STRINGS.FROSTHEARTH.OPTIONS.HEAT_MULT_DESC", CAT_BALANCE)]
        [Limit(0.25f, 3.0f)]
        [JsonProperty]
        public float HeatOutputMultiplier { get; set; } = 1.0f;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.O2_MULT_NAME", "STRINGS.FROSTHEARTH.OPTIONS.O2_MULT_DESC", CAT_BALANCE)]
        [Limit(0.25f, 3.0f)]
        [JsonProperty]
        public float OxygenConsumptionMultiplier { get; set; } = 1.0f;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.FUEL_MULT_NAME", "STRINGS.FROSTHEARTH.OPTIONS.FUEL_MULT_DESC", CAT_BALANCE)]
        [Limit(0.25f, 3.0f)]
        [JsonProperty]
        public float FuelConsumptionMultiplier { get; set; } = 1.0f;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.LIGHT_BONUS_NAME", "STRINGS.FROSTHEARTH.OPTIONS.LIGHT_BONUS_DESC", CAT_BALANCE)]
        [Limit(-2, 4)]
        [JsonProperty]
        public int LightRangeBonus { get; set; } = 0;

        [Option("STRINGS.FROSTHEARTH.OPTIONS.MIN_O2_NAME", "STRINGS.FROSTHEARTH.OPTIONS.MIN_O2_DESC", CAT_COMBUSTION)]
        [Limit(0.02f, 1.0f)]
        [JsonProperty]
        public float MinimumOxygenPressureKg { get; set; } = 0.15f;
    }
}
