using System.Collections.Generic;
using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ThermalCoreT1 : KMonoBehaviour, ISim1000ms, FewOptionSideScreen.IFewOptionSideScreen, ISidescreenButtonControl
    {
        private static readonly Tag WoodTag = SimHashes.WoodLog.CreateTag();
        private static readonly Tag CoalTag = SimHashes.Carbon.CreateTag();

        private const float BaseHeatKDTU = 140f;
        private const int BaseLightRange = 9;
        private const int LightLux = 1600;

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private Storage storage;
        [MyCmpReq] private ManualDeliveryKG delivery;
        [MyCmpReq] private DirectAirThermalZone heater;
        [MyCmpReq] private CombustionController combustion;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        [Serialize] private Tag selectedFuel = WoodTag;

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
            IceMelterHelper.ApplyTintSafe(kbac, Color.white);

            if (selectedFuel != WoodTag && selectedFuel != CoalTag)
                selectedFuel = WoodTag;

            combustion.OxygenSampleRadius = 3f;
            combustion.SampleCellOffset = new CellOffset(0, 2);
            combustion.ExhaustCellOffset = new CellOffset(0, 4);

            ApplyFuelSelection(dropMismatched: false);
            UpdateVisuals(false, force: true);
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<ThermalCoreT1>();
                if (other != null) SelectFuel(other.selectedFuel);
            }
        }

        public void SelectFuel(Tag fuelTag)
        {
            if ((fuelTag != WoodTag && fuelTag != CoalTag) || selectedFuel == fuelTag)
                return;

            selectedFuel = fuelTag;
            ApplyFuelSelection(dropMismatched: true);
        }

        private void ApplyFuelSelection(bool dropMismatched)
        {
            if (dropMismatched && storage != null)
            {
                var items = new List<GameObject>(storage.items);
                foreach (var item in items)
                {
                    if (item != null && !item.HasTag(selectedFuel))
                        storage.Drop(item, true);
                }
            }

            if (delivery != null)
            {
                delivery.AbortDelivery("FuelChanged");
                delivery.RequestedItemTag = selectedFuel;
                delivery.capacity = 300f;
                delivery.refillMass = 80f;
            }
        }

        public void Sim1000ms(float dt)
        {
            float baseFuelRate = selectedFuel == CoalTag ? 0.030f : 0.060f;
            float baseO2Rate = selectedFuel == CoalTag ? 0.060f : 0.050f;
            float co2Fraction = selectedFuel == CoalTag ? 0.90f : 0.60f;
            float fuelNeeded = baseFuelRate * FrostHearthOptions.Instance.FuelConsumptionMultiplier * dt;
            bool hasFuel = storage != null && storage.GetAmountAvailable(selectedFuel) >= Mathf.Max(0.001f, fuelNeeded);

            statusData.FuelName = selectedFuel.ProperName();

            bool burning = combustion.TickCombustionConserved(
                dt: dt,
                wantsToBurn: operational.IsOperational,
                hasFuel: hasFuel,
                fuelMassToConsumeKg: fuelNeeded,
                baseO2KgPerSec: baseO2Rate,
                primaryExhaustElement: SimHashes.CarbonDioxide,
                primaryExhaustFraction: co2Fraction,
                byproductElement: SimHashes.ToxicSand,
                exhaustTempK: 313.15f,
                baseLightRange: BaseLightRange,
                lightLux: LightLux,
                lightColor: new Color(1.0f, 0.74f, 0.36f, 1.0f),
                burningInfo: statusData);

            if (burning)
            {
                storage.ConsumeIgnoringDisease(selectedFuel, fuelNeeded);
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
            new FewOptionSideScreen.IFewOptionSideScreen.Option(WoodTag, FrostHearthStrings.UI_TEXT.CORE1_FUEL_WOOD, Def.GetUISprite(WoodTag), FrostHearthStrings.UI_TEXT.CORE1_FUEL_WOOD_TOOLTIP),
            new FewOptionSideScreen.IFewOptionSideScreen.Option(CoalTag, FrostHearthStrings.UI_TEXT.CORE1_FUEL_COAL, Def.GetUISprite(CoalTag), FrostHearthStrings.UI_TEXT.CORE1_FUEL_COAL_TOOLTIP)
        };

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option) => SelectFuel(option.tag);
        public Tag GetSelectedOption() => selectedFuel;

        public string SidescreenTitle => (string)FrostHearthStrings.BUILDINGS.PREFABS.FROSTHEARTH_THERMALCORET1.NAME;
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
