using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// T4 Aurora Superconducting Core (3x5, no DLC1 required):
    /// Dual operating modes selectable on side screen:
    /// - Pure Arc Electric (1200 W): Zero O2, zero exhaust, auto-resumes on power
    /// - Hydrogen-Oxygen Superburn (120 W + 20 g/s H2 + 160 g/s O2 -> 180 g/s Steam @ 105°C, 100% mass conserved)
    /// Radiates 750 kDTU/s directly into air across a 24-tile 360° zone (34°C cap) + 22-tile 3500 Lux Light2D.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ThermalCoreT4 : KMonoBehaviour, ISim1000ms, FewOptionSideScreen.IFewOptionSideScreen, ISidescreenButtonControl
    {
        private static readonly Tag ElectricModeTag = new Tag("FrostHearth_CoreT4_Electric");
        private static readonly Tag HydrogenModeTag = SimHashes.Hydrogen.CreateTag();

        private const float BaseHeatKDTU = 750f;
        private const int BaseLightRange = 22;
        private const int LightLux = 3500;
        private const float ElectricWatts = 1200f;
        private const float HydrogenControlWatts = 120f;

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private EnergyConsumer energyConsumer;
        [MyCmpReq] private Storage storage;
        [MyCmpReq] private ConduitConsumer consumer;
        [MyCmpReq] private DirectAirThermalZone heater;
        [MyCmpReq] private CombustionController combustion;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        [Serialize] private Tag selectedMode = ElectricModeTag;

        private bool lastAnimLit;
        private int lastInsulationPct = -1;
        private int lastForecastState = -999;
        private System.Guid insulationHandle;
        private System.Guid forecastHandle;
        private System.Guid ongoingHandle;
        private readonly BurningStatusData statusData = new BurningStatusData();

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            IceMelterHelper.ApplyTintSafe(kbac, new Color(0.76f, 0.94f, 1.0f, 1.0f));

            if (selectedMode != ElectricModeTag && selectedMode != HydrogenModeTag)
                selectedMode = ElectricModeTag;

            combustion.OxygenSampleRadius = 3f;
            combustion.SampleCellOffset = new CellOffset(0, 2);
            combustion.ExhaustCellOffset = new CellOffset(0, 4);

            ApplyModeSelection();
            UpdateVisuals(false, force: true);
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<ThermalCoreT4>();
                if (other != null) SelectMode(other.selectedMode);
            }
        }

        public void SelectMode(Tag modeTag)
        {
            if ((modeTag != ElectricModeTag && modeTag != HydrogenModeTag) || selectedMode == modeTag)
                return;

            selectedMode = modeTag;
            ApplyModeSelection();
        }

        private void ApplyModeSelection()
        {
            bool isElectric = selectedMode == ElectricModeTag;
            if (energyConsumer != null)
            {
                energyConsumer.BaseWattageRating = isElectric ? ElectricWatts : HydrogenControlWatts;
            }
            if (consumer != null)
            {
                consumer.SetOnState(!isElectric);
            }
            if (isElectric && combustion != null)
            {
                combustion.ClearCombustionState();
            }
        }

        public void Sim1000ms(float dt)
        {
            bool isElectric = selectedMode == ElectricModeTag;
            bool active;

            if (isElectric)
            {
                active = operational.IsOperational;
                combustion.SetExternalLight(active, BaseLightRange, LightLux, new Color(0.90f, 0.96f, 1.0f, 1.0f));
            }
            else
            {
                // Exact stoichiometric 100% mass conservation:
                // 2 H2 + O2 -> 2 H2O (Steam @ 105°C): 20 g/s H2 + 160 g/s O2 = 180 g/s Steam
                float baseFuelRate = 0.020f;
                float baseO2Rate = 0.160f;
                float fuelNeeded = baseFuelRate * FrostHearthOptions.Instance.FuelConsumptionMultiplier * dt;
                bool hasFuel = storage != null && storage.GetAmountAvailable(HydrogenModeTag) >= Mathf.Max(0.0005f, fuelNeeded);

                statusData.FuelName = HydrogenModeTag.ProperName();

                active = combustion.TickCombustionConserved(
                    dt: dt,
                    wantsToBurn: operational.IsOperational,
                    hasFuel: hasFuel,
                    fuelMassToConsumeKg: fuelNeeded,
                    baseO2KgPerSec: baseO2Rate,
                    primaryExhaustElement: SimHashes.Steam,
                    primaryExhaustFraction: 1.0f,
                    byproductElement: SimHashes.Steam,
                    exhaustTempK: 378.15f,
                    baseLightRange: BaseLightRange,
                    lightLux: LightLux,
                    lightColor: new Color(1.0f, 0.92f, 0.72f, 1.0f),
                    burningInfo: statusData);

                if (active)
                {
                    storage.ConsumeIgnoringDisease(HydrogenModeTag, fuelNeeded);
                }
            }

            if (active)
            {
                heater.PowerKDTUPerSec = BaseHeatKDTU * FrostHearthOptions.Instance.HeatOutputMultiplier;
                heater.EnableEmission = true;
            }
            else
            {
                heater.EnableEmission = false;
            }

            operational.SetActive(active);
            UpdateVisuals(active, force: false);
            UpdatePlanetaryStatus();
        }

        private void UpdatePlanetaryStatus()
        {
            if (selectable == null) return;
            var opts = FrostHearthOptions.Instance;
            if (opts == null || !opts.EnablePlanetaryHeatLoss) return;

            int pct = PlanetaryHeatDrainManager.GetRoomInsulationPercent(Grid.PosToCell(this));
            if (pct != lastInsulationPct)
            {
                lastInsulationPct = pct;
                insulationHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.RoomInsulation, insulationHandle, true, pct);
            }

            if (PlanetaryHeatDrainManager.GetWhiteoutForecast(out bool active, out int cycles))
            {
                int key = active ? -(cycles + 1) : cycles;
                if (key != lastForecastState)
                {
                    lastForecastState = key;
                    forecastHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.WhiteoutForecast, forecastHandle, !active, cycles);
                    ongoingHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.WhiteoutOngoing, ongoingHandle, active, cycles);
                }
            }
        }

        private void UpdateVisuals(bool active, bool force)
        {
            if (kbac == null || (!force && lastAnimLit == active))
                return;
            lastAnimLit = active;
            IceMelterHelper.PlayAnimSafe(kbac, active, "on", "off");
        }

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions() => new[]
        {
            new FewOptionSideScreen.IFewOptionSideScreen.Option(ElectricModeTag, FrostHearthStrings.UI_TEXT.CORE4_MODE_ELECTRIC, Def.GetUISprite(PowerTransformerConfig.ID), FrostHearthStrings.UI_TEXT.CORE4_MODE_ELECTRIC_TOOLTIP),
            new FewOptionSideScreen.IFewOptionSideScreen.Option(HydrogenModeTag, FrostHearthStrings.UI_TEXT.CORE4_MODE_HYDROGEN, Def.GetUISprite(HydrogenModeTag), FrostHearthStrings.UI_TEXT.CORE4_MODE_HYDROGEN_TOOLTIP)
        };

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option) => SelectMode(option.tag);
        public Tag GetSelectedOption() => selectedMode;

        public string SidescreenTitle => (string)FrostHearthStrings.BUILDINGS.PREFABS.FROSTHEARTH_THERMALCORET4.NAME;
        public string SidescreenButtonText => combustion.NeedsRelight ? (string)FrostHearthStrings.UI_TEXT.BUTTON_RELIGHT : (string)FrostHearthStrings.UI_TEXT.BUTTON_EXTINGUISH;
        public string SidescreenButtonTooltip => combustion.NeedsRelight ? (string)FrostHearthStrings.UI_TEXT.BUTTON_RELIGHT_TOOLTIP : (string)FrostHearthStrings.UI_TEXT.BUTTON_EXTINGUISH_TOOLTIP;
        public bool SidescreenEnabled() => selectedMode == HydrogenModeTag;
        public bool SidescreenButtonInteractable() => selectedMode == HydrogenModeTag && (combustion.NeedsRelight || combustion.IsBurning);
        public void OnSidescreenButtonPressed()
        {
            if (selectedMode != HydrogenModeTag) return;
            if (combustion.NeedsRelight) combustion.RequestManualRelight();
            else if (combustion.IsBurning) combustion.ForceExtinguish(requireManualRelight: true);
        }
        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride) { }
        public int HorizontalGroupID() => -1;
        public int ButtonSideScreenSortOrder() => 20;
    }
}
