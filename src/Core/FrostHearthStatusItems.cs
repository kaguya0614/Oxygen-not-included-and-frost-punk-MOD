namespace FrostHearth.Core
{
    public static class FrostHearthStatusItems
    {
        public static StatusItem NeedsRelight { get; private set; }
        public static StatusItem LowOxygen { get; private set; }
        public static StatusItem NoFuel { get; private set; }
        public static StatusItem Burning { get; private set; }
        public static StatusItem Melting { get; private set; }
        public static StatusItem RadiatorGlow { get; private set; }
        public static StatusItem ScavengerPumping { get; private set; }
        public static StatusItem HearthStonePool { get; private set; }
        public static StatusItem CheckpointLinkedPool { get; private set; }
        public static StatusItem CheckpointNoHearth { get; private set; }
        public static StatusItem Composting { get; private set; }
        public static StatusItem CultivatingSlime { get; private set; }
        public static StatusItem RoomInsulation { get; private set; }
        public static StatusItem WhiteoutForecast { get; private set; }
        public static StatusItem WhiteoutOngoing { get; private set; }

        public static void Initialize()
        {
            var items = Db.Get().BuildingStatusItems;

            NeedsRelight = items.Add(new StatusItem(
                "FROSTHEARTH_NEEDSRELIGHT",
                "BUILDING",
                "status_item_exclamation",
                StatusItem.IconType.Exclamation,
                NotificationType.BadMinor,
                false,
                OverlayModes.None.ID));

            LowOxygen = items.Add(new StatusItem(
                "FROSTHEARTH_LOWOXYGEN",
                "BUILDING",
                "status_item_no_gas_to_pump",
                StatusItem.IconType.Exclamation,
                NotificationType.Bad,
                false,
                OverlayModes.Oxygen.ID));

            NoFuel = items.Add(new StatusItem(
                "FROSTHEARTH_NOFUEL",
                "BUILDING",
                "status_item_exclamation",
                StatusItem.IconType.Exclamation,
                NotificationType.BadMinor,
                false,
                OverlayModes.None.ID));

            NoFuel.resolveStringCallback = (str, data) =>
            {
                if (data is BurningStatusData info && !string.IsNullOrEmpty(info.FuelName))
                    return str.Replace("{FUEL}", info.FuelName);
                return str.Replace("{FUEL}", "?");
            };

            Burning = items.Add(new StatusItem(
                "FROSTHEARTH_BURNING",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID));

            Burning.resolveStringCallback = (str, data) =>
            {
                if (data is BurningStatusData info)
                {
                    return str
                        .Replace("{FUEL}", info.FuelName)
                        .Replace("{O2}", info.O2GramsPerSec.ToString("0.#"))
                        .Replace("{CO2}", info.Co2GramsPerSec.ToString("0.#"));
                }
                return str;
            };

            Melting = items.Add(new StatusItem(
                "FROSTHEARTH_MELTING",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.LiquidConduits.ID));

            Melting.resolveStringCallback = (str, data) =>
            {
                if (data is float rate)
                    return str.Replace("{RATE}", rate.ToString("0.0"));
                return str;
            };

            RadiatorGlow = items.Add(new StatusItem(
                "FROSTHEARTH_RADIATORGLOW",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Good,
                false,
                OverlayModes.Light.ID));

            RadiatorGlow.resolveStringCallback = (str, data) =>
            {
                if (data is float tempC)
                    return str.Replace("{TEMP}", tempC.ToString("0.0"));
                return str;
            };

            ScavengerPumping = items.Add(new StatusItem(
                "FROSTHEARTH_SCAVENGERPUMPING",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.Temperature.ID));

            ScavengerPumping.resolveStringCallback = (str, data) =>
            {
                if (data is float kdtu)
                    return str.Replace("{RATE}", kdtu.ToString("0.0"));
                return str;
            };

            HearthStonePool = items.Add(new StatusItem(
                "FROSTHEARTH_HEARTHSTONEPOOL",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID));

            HearthStonePool.resolveStringCallback = (str, data) =>
            {
                if (data is HearthPoolStatusData pool)
                {
                    return str
                        .Replace("{READY}", pool.ReadyCount.ToString())
                        .Replace("{TOTAL}", pool.TotalCount.ToString())
                        .Replace("{TEMP}", pool.HottestTempC.ToString("0"));
                }
                return str;
            };

            CheckpointLinkedPool = items.Add(new StatusItem(
                "FROSTHEARTH_CHECKPOINTLINKEDPOOL",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID));

            CheckpointLinkedPool.resolveStringCallback = (str, data) =>
            {
                if (data is HearthPoolStatusData pool)
                {
                    return str
                        .Replace("{READY}", pool.ReadyCount.ToString())
                        .Replace("{TOTAL}", pool.TotalCount.ToString());
                }
                return str;
            };

            CheckpointNoHearth = items.Add(new StatusItem(
                "FROSTHEARTH_CHECKPOINTNOHEARTH",
                "BUILDING",
                "status_item_exclamation",
                StatusItem.IconType.Exclamation,
                NotificationType.BadMinor,
                false,
                OverlayModes.None.ID));

            Composting = items.Add(new StatusItem(
                "FROSTHEARTH_COMPOSTING",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID));

            Composting.resolveStringCallback = (str, data) =>
            {
                if (data is float gramsPerSec)
                    return str.Replace("{RATE}", gramsPerSec.ToString("0"));
                return str;
            };

            CultivatingSlime = items.Add(new StatusItem(
                "FROSTHEARTH_CULTIVATINGSLIME",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID));

            CultivatingSlime.resolveStringCallback = (str, data) =>
            {
                if (data is float gramsPerSec)
                    return str.Replace("{RATE}", gramsPerSec.ToString("0"));
                return str;
            };

            RoomInsulation = items.Add(new StatusItem(
                "FROSTHEARTH_ROOMINSULATION",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.Temperature.ID));

            RoomInsulation.resolveStringCallback = (str, data) =>
            {
                if (data is int pct)
                    return str.Replace("{PCT}", pct.ToString());
                return str;
            };

            WhiteoutForecast = items.Add(new StatusItem(
                "FROSTHEARTH_WHITEOUTFORECAST",
                "BUILDING",
                string.Empty,
                StatusItem.IconType.Info,
                NotificationType.Neutral,
                false,
                OverlayModes.None.ID));

            WhiteoutForecast.resolveStringCallback = (str, data) =>
            {
                if (data is int cycles)
                    return str.Replace("{CYCLES}", cycles.ToString());
                return str;
            };

            WhiteoutOngoing = items.Add(new StatusItem(
                "FROSTHEARTH_WHITEOUTONGOING",
                "BUILDING",
                "status_item_exclamation",
                StatusItem.IconType.Exclamation,
                NotificationType.Bad,
                false,
                OverlayModes.None.ID));

            WhiteoutOngoing.resolveStringCallback = (str, data) =>
            {
                if (data is int cycles)
                    return str.Replace("{CYCLES}", cycles.ToString());
                return str;
            };
        }
    }

    public sealed class BurningStatusData
    {
        public string FuelName;
        public float O2GramsPerSec;
        public float Co2GramsPerSec;
    }

    public sealed class HearthPoolStatusData
    {
        public int ReadyCount;
        public int TotalCount;
        public float HottestTempC;
    }
}
