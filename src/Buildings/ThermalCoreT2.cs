using System.Collections.Generic;
using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ThermalCoreT2 : KMonoBehaviour, ISim1000ms, FewOptionSideScreen.IFewOptionSideScreen, ISidescreenButtonControl
    {
        private static readonly Tag MethaneTag = SimHashes.Methane.CreateTag();
        private static readonly Tag HydrogenTag = SimHashes.Hydrogen.CreateTag();

        private const float BaseHeatKDTU = 260f;
        private const int BaseLightRange = 12;
        private const int LightLux = 2000;

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private Storage storage;
        [MyCmpReq] private ConduitConsumer consumer;
        [MyCmpReq] private DirectAirThermalZone heater;
        [MyCmpReq] private CombustionController combustion;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        [Serialize] private Tag selectedGas = MethaneTag;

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
            IceMelterHelper.ApplyTintSafe(kbac, new Color(1.0f, 0.90f, 0.70f, 1.0f));

            if (selectedGas != MethaneTag && selectedGas != HydrogenTag)
                selectedGas = MethaneTag;

            combustion.OxygenSampleRadius = 3f;
            combustion.SampleCellOffset = new CellOffset(0, 2);
            combustion.ExhaustCellOffset = new CellOffset(0, 4);

            ApplyGasSelection(dropMismatched: false);
            UpdateVisuals(false, force: true);
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<ThermalCoreT2>();
                if (other != null) SelectGas(other.selectedGas);
            }
        }

        public void SelectGas(Tag gasTag)
        {
            if ((gasTag != MethaneTag && gasTag != HydrogenTag) || selectedGas == gasTag)
                return;

            selectedGas = gasTag;
            ApplyGasSelection(dropMismatched: true);
        }

        private void ApplyGasSelection(bool dropMismatched)
        {
            if (dropMismatched && storage != null)
            {
                var items = new List<GameObject>(storage.items);
                foreach (var item in items)
                {
                    if (item != null && !item.HasTag(selectedGas))
                        storage.Drop(item, true);
                }
            }

            if (consumer != null)
            {
                consumer.capacityTag = selectedGas;
            }
        }

        public void Sim1000ms(float dt)
        {
            bool isHydrogen = selectedGas == HydrogenTag;
            // Exact stoichiometric ratios:
            // CH4 + 2 O2 -> CO2 (55%) + 2 H2O (45%)   [15 g/s CH4 + 60 g/s O2 = 75 g/s]
            // 2 H2 + O2  -> 2 H2O (100% Steam)        [8 g/s H2 + 64 g/s O2 = 72 g/s]
            float baseFuelRate = isHydrogen ? 0.008f : 0.015f;
            float baseO2Rate = isHydrogen ? 0.064f : 0.060f;
            float fuelNeeded = baseFuelRate * FrostHearthOptions.Instance.FuelConsumptionMultiplier * dt;
            bool hasFuel = storage != null && storage.GetAmountAvailable(selectedGas) >= Mathf.Max(0.0005f, fuelNeeded);

            SimHashes primaryElem = isHydrogen ? SimHashes.Steam : SimHashes.CarbonDioxide;
            float primaryFrac = isHydrogen ? 1.0f : 0.55f;
            SimHashes byproductElem = isHydrogen ? SimHashes.Steam : SimHashes.Water;
            float exhaustTempK = isHydrogen ? 378.15f : 315.15f; // 105°C Steam or 42°C CO2/Water
            Color lightCol = isHydrogen
                ? new Color(0.95f, 0.92f, 1.0f, 1.0f)
                : new Color(1.0f, 0.85f, 0.55f, 1.0f);

            statusData.FuelName = selectedGas.ProperName();

            bool burning = combustion.TickCombustionConserved(
                dt: dt,
                wantsToBurn: operational.IsOperational,
                hasFuel: hasFuel,
                fuelMassToConsumeKg: fuelNeeded,
                baseO2KgPerSec: baseO2Rate,
                primaryExhaustElement: primaryElem,
                primaryExhaustFraction: primaryFrac,
                byproductElement: byproductElem,
                exhaustTempK: exhaustTempK,
                baseLightRange: BaseLightRange,
                lightLux: LightLux,
                lightColor: lightCol,
                burningInfo: statusData);

            if (burning)
            {
                storage.ConsumeIgnoringDisease(selectedGas, fuelNeeded);
                heater.PowerKDTUPerSec = BaseHeatKDTU * FrostHearthOptions.Instance.HeatOutputMultiplier;
                heater.EnableEmission = true;
            }
            else
            {
                heater.EnableEmission = false;
            }

            operational.SetActive(burning);
            UpdateVisuals(burning, force: false);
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

        private void UpdateVisuals(bool burning, bool force)
        {
            if (kbac == null || (!force && lastAnimLit == burning))
                return;
            lastAnimLit = burning;
            IceMelterHelper.PlayAnimSafe(kbac, burning, "on", "off");
        }

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions() => new[]
        {
            new FewOptionSideScreen.IFewOptionSideScreen.Option(MethaneTag, FrostHearthStrings.UI_TEXT.CORE2_FUEL_METHANE, Def.GetUISprite(MethaneTag), FrostHearthStrings.UI_TEXT.CORE2_FUEL_METHANE_TOOLTIP),
            new FewOptionSideScreen.IFewOptionSideScreen.Option(HydrogenTag, FrostHearthStrings.UI_TEXT.CORE2_FUEL_HYDROGEN, Def.GetUISprite(HydrogenTag), FrostHearthStrings.UI_TEXT.CORE2_FUEL_HYDROGEN_TOOLTIP)
        };

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option) => SelectGas(option.tag);
        public Tag GetSelectedOption() => selectedGas;

        public string SidescreenTitle => (string)FrostHearthStrings.BUILDINGS.PREFABS.FROSTHEARTH_THERMALCORET2.NAME;
        public string SidescreenButtonText => combustion.NeedsRelight ? (string)FrostHearthStrings.UI_TEXT.BUTTON_RELIGHT : (string)FrostHearthStrings.UI_TEXT.BUTTON_EXTINGUISH;
        public string SidescreenButtonTooltip => combustion.NeedsRelight ? (string)FrostHearthStrings.UI_TEXT.BUTTON_RELIGHT_TOOLTIP : (string)FrostHearthStrings.UI_TEXT.BUTTON_EXTINGUISH_TOOLTIP;
        public bool SidescreenEnabled() => true;
        public bool SidescreenButtonInteractable() => combustion.NeedsRelight || combustion.IsBurning;
        public void OnSidescreenButtonPressed()
        {
            if (combustion.NeedsRelight) combustion.RequestManualRelight();
            else if (combustion.IsBurning) combustion.ForceExtinguish(requireManualRelight: true);
        }
        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride) { }
        public int HorizontalGroupID() => -1;
        public int ButtonSideScreenSortOrder() => 20;
    }
}
