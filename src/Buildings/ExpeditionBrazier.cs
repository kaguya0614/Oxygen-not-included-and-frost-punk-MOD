using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class ExpeditionBrazier : KMonoBehaviour, ISim1000ms, FewOptionSideScreen.IFewOptionSideScreen, ISidescreenButtonControl
    {
        public struct FuelProfile
        {
            public Tag FuelTag;
            public float FuelKgPerSec;
            public float CapacityKg;
            public float O2KgPerSec;
            public float PrimaryCo2Fraction;
            public SimHashes ByproductElement;
            public float HeatKDTUPerSec;
            public float TargetTempK;
            public int LightRange;
            public int LightLux;
            public Color LightColor;
        }

        private static readonly Tag WoodTag = SimHashes.WoodLog.CreateTag();
        private static readonly Tag CoalTag = SimHashes.Carbon.CreateTag();
        private static readonly Tag TallowTag = SimHashes.Tallow.CreateTag();

        private static readonly Dictionary<Tag, FuelProfile> Profiles = new Dictionary<Tag, FuelProfile>
        {
            {
                WoodTag,
                new FuelProfile
                {
                    FuelTag = WoodTag,
                    FuelKgPerSec = 0.020f,
                    CapacityKg = 60f,
                    O2KgPerSec = 0.015f,
                    PrimaryCo2Fraction = 0.60f,
                    ByproductElement = SimHashes.ToxicSand,
                    HeatKDTUPerSec = 45f,
                    TargetTempK = 303.15f,
                    LightRange = 4,
                    LightLux = 900,
                    LightColor = new Color(1.0f, 0.72f, 0.35f, 1.0f)
                }
            },
            {
                CoalTag,
                new FuelProfile
                {
                    FuelTag = CoalTag,
                    FuelKgPerSec = 0.010f,
                    CapacityKg = 60f,
                    O2KgPerSec = 0.025f,
                    PrimaryCo2Fraction = 0.90f,
                    ByproductElement = SimHashes.ToxicSand,
                    HeatKDTUPerSec = 60f,
                    TargetTempK = 308.15f,
                    LightRange = 4,
                    LightLux = 1000,
                    LightColor = new Color(1.0f, 0.58f, 0.25f, 1.0f)
                }
            },
            {
                TallowTag,
                new FuelProfile
                {
                    FuelTag = TallowTag,
                    FuelKgPerSec = 0.008f,
                    CapacityKg = 40f,
                    O2KgPerSec = 0.012f,
                    PrimaryCo2Fraction = 0.60f,
                    ByproductElement = SimHashes.Water,
                    HeatKDTUPerSec = 40f,
                    TargetTempK = 303.15f,
                    LightRange = 5,
                    LightLux = 1400,
                    LightColor = new Color(1.0f, 0.86f, 0.52f, 1.0f)
                }
            }
        };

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
        private Guid insulationHandle;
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
            if (!Profiles.ContainsKey(selectedFuel))
                selectedFuel = WoodTag;

            combustion.OxygenSampleRadius = 2f;
            combustion.SampleCellOffset = new CellOffset(0, 1);
            combustion.ExhaustCellOffset = new CellOffset(0, 1);

            ApplyFuelSelection(dropMismatched: false);
            UpdateVisuals(false, force: true);
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<ExpeditionBrazier>();
                if (other != null && Profiles.ContainsKey(other.selectedFuel))
                {
                    SelectFuel(other.selectedFuel);
                }
            }
        }

        public void SelectFuel(Tag fuelTag)
        {
            if (!Profiles.ContainsKey(fuelTag) || selectedFuel == fuelTag)
                return;

            selectedFuel = fuelTag;
            ApplyFuelSelection(dropMismatched: true);
        }

        private void ApplyFuelSelection(bool dropMismatched)
        {
            var profile = Profiles[selectedFuel];

            if (dropMismatched && storage != null)
            {
                var items = new List<GameObject>(storage.items);
                foreach (var item in items)
                {
                    if (item != null && !item.HasTag(selectedFuel))
                    {
                        storage.Drop(item, true);
                    }
                }
            }

            if (storage != null)
            {
                storage.capacityKg = profile.CapacityKg;
            }

            if (delivery != null)
            {
                delivery.AbortDelivery("FuelChanged");
                delivery.RequestedItemTag = selectedFuel;
                delivery.capacity = profile.CapacityKg;
                delivery.refillMass = Mathf.Max(5f, profile.CapacityKg * 0.25f);
            }

            if (heater != null)
            {
                heater.PowerKDTUPerSec = profile.HeatKDTUPerSec * FrostHearthOptions.Instance.HeatOutputMultiplier;
                heater.TargetTempK = profile.TargetTempK;
            }
        }

        public void Sim1000ms(float dt)
        {
            var profile = Profiles[selectedFuel];
            float fuelRate = profile.FuelKgPerSec * FrostHearthOptions.Instance.FuelConsumptionMultiplier;
            float fuelNeeded = fuelRate * dt;
            bool hasFuel = storage != null && storage.GetAmountAvailable(selectedFuel) >= Mathf.Max(0.001f, fuelNeeded);

            statusData.FuelName = selectedFuel.ProperName();

            bool burning = combustion.TickCombustionConserved(
                dt: dt,
                wantsToBurn: operational.IsOperational,
                hasFuel: hasFuel,
                fuelMassToConsumeKg: fuelNeeded,
                baseO2KgPerSec: profile.O2KgPerSec,
                primaryExhaustElement: SimHashes.CarbonDioxide,
                primaryExhaustFraction: profile.PrimaryCo2Fraction,
                byproductElement: profile.ByproductElement,
                exhaustTempK: 318.15f,
                baseLightRange: profile.LightRange,
                lightLux: profile.LightLux,
                lightColor: profile.LightColor,
                burningInfo: statusData);

            if (burning)
            {
                storage.ConsumeIgnoringDisease(selectedFuel, fuelNeeded);
                heater.PowerKDTUPerSec = profile.HeatKDTUPerSec * FrostHearthOptions.Instance.HeatOutputMultiplier;
                heater.TargetTempK = profile.TargetTempK;
                heater.EnableEmission = true;
            }
            else
            {
                heater.EnableEmission = false;
            }

            operational.SetActive(burning);
            UpdateVisuals(burning, force: false);

            if (selectable != null && FrostHearthOptions.Instance != null && FrostHearthOptions.Instance.EnablePlanetaryHeatLoss)
            {
                int pct = PlanetaryHeatDrainManager.GetRoomInsulationPercent(Grid.PosToCell(this));
                if (pct != lastInsulationPct)
                {
                    lastInsulationPct = pct;
                    insulationHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.RoomInsulation, insulationHandle, true, pct);
                }
            }
        }

        private void UpdateVisuals(bool burning, bool force)
        {
            if (kbac == null || (!force && lastAnimLit == burning))
                return;

            lastAnimLit = burning;
            kbac.Play(burning ? "on" : "off", KAnim.PlayMode.Loop);
        }

        // --- FewOptionSideScreen.IFewOptionSideScreen ---

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            return new[]
            {
                MakeFuelOption(WoodTag, FrostHearthStrings.UI_TEXT.FUEL_WOOD, FrostHearthStrings.UI_TEXT.FUEL_WOOD_TOOLTIP),
                MakeFuelOption(CoalTag, FrostHearthStrings.UI_TEXT.FUEL_COAL, FrostHearthStrings.UI_TEXT.FUEL_COAL_TOOLTIP),
                MakeFuelOption(TallowTag, FrostHearthStrings.UI_TEXT.FUEL_TALLOW, FrostHearthStrings.UI_TEXT.FUEL_TALLOW_TOOLTIP)
            };
        }

        private static FewOptionSideScreen.IFewOptionSideScreen.Option MakeFuelOption(Tag tag, LocString label, LocString tooltip)
        {
            var sprite = Def.GetUISprite(tag);
            return new FewOptionSideScreen.IFewOptionSideScreen.Option(tag, label, sprite, tooltip);
        }

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            SelectFuel(option.tag);
        }

        public Tag GetSelectedOption() => selectedFuel;

        // --- ISidescreenButtonControl (Manual Extinguish / Relight) ---

        public string SidescreenTitle => (string)FrostHearthStrings.BUILDINGS.PREFABS.FROSTHEARTH_EXPEDITIONBRAZIER.NAME;

        public string SidescreenButtonText =>
            combustion.NeedsRelight
                ? (string)FrostHearthStrings.UI_TEXT.BUTTON_RELIGHT
                : (string)FrostHearthStrings.UI_TEXT.BUTTON_EXTINGUISH;

        public string SidescreenButtonTooltip =>
            combustion.NeedsRelight
                ? (string)FrostHearthStrings.UI_TEXT.BUTTON_RELIGHT_TOOLTIP
                : (string)FrostHearthStrings.UI_TEXT.BUTTON_EXTINGUISH_TOOLTIP;

        public bool SidescreenEnabled() => true;

        public bool SidescreenButtonInteractable() => combustion.NeedsRelight || combustion.IsBurning;

        public void OnSidescreenButtonPressed()
        {
            if (combustion.NeedsRelight)
            {
                combustion.RequestManualRelight();
            }
            else if (combustion.IsBurning)
            {
                combustion.ForceExtinguish(requireManualRelight: true);
            }
        }

        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride) { }

        public int HorizontalGroupID() => -1;

        public int ButtonSideScreenSortOrder() => 20;
    }
}
