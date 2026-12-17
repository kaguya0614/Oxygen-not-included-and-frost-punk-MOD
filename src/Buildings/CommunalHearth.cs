using System;
using System.Collections.Generic;
using Klei.AI;
using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// Communal Hearth & Shared Thermal Stone Pool (3x2):
    /// - Burns Wood/Coal with ambient O2 (manual relight on extinction), casts 5-tile campfire light
    /// - Grants nearby Duplicants the "Toasty Core" (+2 Morale, cold resistance) + WarmTouch buff
    /// - Maintains a shared Pool of up to 6 Thermal Stones (heated toward 65°C when lit, cools when unlit)
    ///   accessible by nearby Thermal Stone Checkpoints.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class CommunalHearth : KMonoBehaviour, ISim1000ms, FewOptionSideScreen.IFewOptionSideScreen, ISidescreenButtonControl
    {
        public static readonly List<CommunalHearth> ActiveHearths = new List<CommunalHearth>();
        public static int ActiveHearthsVersion { get; private set; }

        public const int TargetPoolCapacity = 6;
        public const int MaxPoolOverflowCapacity = 12;
        public const float KgRockPerStone = 50f;
        public const float TargetStoneTempK = 338.15f; // 65°C
        public const float ReadyStoneTempK = 318.15f;  // 45°C

        private static readonly Tag WoodTag = SimHashes.WoodLog.CreateTag();
        private static readonly Tag CoalTag = SimHashes.Carbon.CreateTag();

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private DirectAirThermalZone heater;
        [MyCmpReq] private CombustionController combustion;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage FuelStorage;
        public Storage RockStorage;
        public ManualDeliveryKG FuelDelivery;
        public ManualDeliveryKG RockDelivery;

        [Serialize] private Tag selectedFuel = WoodTag;
        [Serialize] private List<float> stoneTempsK = new List<float>();
        [Serialize] private int checkedOutStones;

        private bool lastAnimLit;
        private float auraTimer;
        private int lastInsulationPct = -1;
        private Guid insulationHandle;
        private Guid poolStatusHandle;
        private readonly BurningStatusData statusData = new BurningStatusData();
        private readonly HearthPoolStatusData poolStatusData = new HearthPoolStatusData();

        public int TotalStonesInPool => stoneTempsK.Count;

        public int ReadyHotStoneCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < stoneTempsK.Count; i++)
                {
                    if (stoneTempsK[i] >= ReadyStoneTempK) count++;
                }
                return count;
            }
        }

        public float HottestStoneTempC
        {
            get
            {
                if (stoneTempsK.Count == 0) return 0f;
                float best = stoneTempsK[0];
                for (int i = 1; i < stoneTempsK.Count; i++)
                {
                    if (stoneTempsK[i] > best) best = stoneTempsK[i];
                }
                return best - 273.15f;
            }
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveComponents();
            IceMelterHelper.ApplyTintSafe(kbac, Color.white);

            if (stoneTempsK == null) stoneTempsK = new List<float>();
            if (checkedOutStones < 0) checkedOutStones = 0;
            if (selectedFuel != WoodTag && selectedFuel != CoalTag)
                selectedFuel = WoodTag;

            combustion.OxygenSampleRadius = 2f;
            combustion.SampleCellOffset = new CellOffset(0, 1);
            combustion.ExhaustCellOffset = new CellOffset(0, 1);

            if (!ActiveHearths.Contains(this))
            {
                ActiveHearths.Add(this);
                ActiveHearthsVersion++;
            }

            ApplyFuelSelection(dropMismatched: false);
            UpdateRockDeliveryTarget();
            UpdateVisuals(false, force: true);
        }

        protected override void OnCleanUp()
        {
            if (ActiveHearths.Remove(this))
                ActiveHearthsVersion++;
            base.OnCleanUp();
        }

        private void ResolveComponents()
        {
            if (FuelStorage == null || RockStorage == null)
            {
                var storages = GetComponents<Storage>();
                if (storages != null && storages.Length >= 2)
                {
                    FuelStorage = storages[0];
                    RockStorage = storages[1];
                }
            }
            if (FuelDelivery == null || RockDelivery == null)
            {
                var deliveries = GetComponents<ManualDeliveryKG>();
                if (deliveries != null && deliveries.Length >= 2)
                {
                    FuelDelivery = deliveries[0];
                    RockDelivery = deliveries[1];
                }
            }
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<CommunalHearth>();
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
            if (dropMismatched && FuelStorage != null)
            {
                var items = new List<GameObject>(FuelStorage.items);
                foreach (var item in items)
                {
                    if (item != null && !item.HasTag(selectedFuel))
                        FuelStorage.Drop(item, true);
                }
            }

            if (FuelDelivery != null)
            {
                FuelDelivery.AbortDelivery("FuelChanged");
                FuelDelivery.RequestedItemTag = selectedFuel;
                FuelDelivery.capacity = 120f;
                FuelDelivery.refillMass = 30f;
            }
        }

        private void UpdateRockDeliveryTarget()
        {
            if (RockDelivery == null)
                return;

            int ownedStones = stoneTempsK.Count + checkedOutStones;
            int missing = Mathf.Max(0, TargetPoolCapacity - ownedStones);
            float neededKg = missing * KgRockPerStone;

            if (neededKg <= 0f)
            {
                RockDelivery.Pause(true, "PoolFull");
            }
            else
            {
                RockDelivery.capacity = neededKg;
                RockDelivery.refillMass = Mathf.Min(KgRockPerStone, neededKg);
                RockDelivery.Pause(false, "NeedStones");
            }
        }

        private void ConvertDeliveredRockToStones()
        {
            if (RockStorage == null)
                return;

            int ownedStones = stoneTempsK.Count + checkedOutStones;
            while (ownedStones < TargetPoolCapacity && RockStorage.MassStored() >= KgRockPerStone - 0.01f)
            {
                float taken = 0f;
                float tempSum = 0f;
                for (int i = RockStorage.items.Count - 1; i >= 0 && taken < KgRockPerStone; i--)
                {
                    var item = RockStorage.items[i];
                    if (item == null) continue;
                    var pe = item.GetComponent<PrimaryElement>();
                    if (pe == null || pe.Mass <= 0.0001f) continue;

                    float need = KgRockPerStone - taken;
                    float take = Mathf.Min(pe.Mass, need);
                    tempSum += take * pe.Temperature;
                    taken += take;

                    if (take >= pe.Mass - 0.0001f)
                        RockStorage.ConsumeIgnoringDisease(item);
                    else
                        pe.Mass -= take;
                }

                if (taken >= KgRockPerStone - 0.1f)
                {
                    float avgTemp = Mathf.Clamp(tempSum / taken, 210f, 330f);
                    stoneTempsK.Add(avgTemp);
                    ownedStones++;
                }
                else
                {
                    break;
                }
            }

            UpdateRockDeliveryTarget();
        }

        public bool TryTakeHotStone(out float stoneTempK)
        {
            stoneTempK = 0f;
            int bestIdx = -1;
            float bestTemp = ReadyStoneTempK;

            for (int i = 0; i < stoneTempsK.Count; i++)
            {
                if (stoneTempsK[i] >= bestTemp)
                {
                    bestTemp = stoneTempsK[i];
                    bestIdx = i;
                }
            }

            if (bestIdx < 0)
                return false;

            stoneTempK = stoneTempsK[bestIdx];
            stoneTempsK.RemoveAt(bestIdx);
            checkedOutStones++;
            UpdateRockDeliveryTarget();
            return true;
        }

        public bool TryReturnStone(float stoneTempK)
        {
            if (stoneTempsK.Count >= MaxPoolOverflowCapacity)
                return false;

            stoneTempsK.Add(Mathf.Clamp(stoneTempK, 200f, TargetStoneTempK));
            if (checkedOutStones > 0) checkedOutStones--;
            UpdateRockDeliveryTarget();
            return true;
        }

        public void Sim1000ms(float dt)
        {
            ResolveComponents();
            ConvertDeliveredRockToStones();

            float baseFuelRate = selectedFuel == CoalTag ? 0.008f : 0.015f;
            float baseO2Rate = selectedFuel == CoalTag ? 0.014f : 0.012f;
            float co2Fraction = selectedFuel == CoalTag ? 0.90f : 0.60f;
            float fuelNeeded = baseFuelRate * FrostHearthOptions.Instance.FuelConsumptionMultiplier * dt;
            bool hasFuel = FuelStorage != null && FuelStorage.GetAmountAvailable(selectedFuel) >= Mathf.Max(0.0005f, fuelNeeded);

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
                baseLightRange: 5,
                lightLux: 1200,
                lightColor: new Color(1.0f, 0.76f, 0.40f, 1.0f),
                burningInfo: statusData);

            if (burning)
            {
                FuelStorage.ConsumeIgnoringDisease(selectedFuel, fuelNeeded);
                heater.PowerKDTUPerSec = 50f * FrostHearthOptions.Instance.HeatOutputMultiplier;
                heater.EnableEmission = true;

                // Heat stones in the Pool toward 65°C (~1.5°C/sec)
                for (int i = 0; i < stoneTempsK.Count; i++)
                {
                    if (stoneTempsK[i] < TargetStoneTempK)
                    {
                        stoneTempsK[i] = Mathf.Min(TargetStoneTempK, stoneTempsK[i] + 1.5f * dt);
                    }
                }

                // Grant Toasty Core + WarmTouch to Duplicants warming near the Hearth
                auraTimer += dt;
                if (auraTimer >= 1.0f)
                {
                    auraTimer = 0f;
                    ApplyWarmAuraToNearbyMinions();
                }
            }
            else
            {
                heater.EnableEmission = false;
                auraTimer = 0f;

                // Stones cool gradually toward ambient when Hearth is out
                int cell = Grid.PosToCell(this);
                float ambientK = Grid.IsValidCell(cell) ? Grid.Temperature[cell] : 253.15f;
                for (int i = 0; i < stoneTempsK.Count; i++)
                {
                    if (stoneTempsK[i] > ambientK)
                    {
                        stoneTempsK[i] = Mathf.Max(ambientK, stoneTempsK[i] - 0.15f * dt);
                    }
                }
            }

            if (selectable != null)
            {
                poolStatusData.ReadyCount = ReadyHotStoneCount;
                poolStatusData.TotalCount = stoneTempsK.Count;
                poolStatusData.HottestTempC = HottestStoneTempC;
                poolStatusHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.HearthStonePool, poolStatusHandle, true, poolStatusData);

                if (FrostHearthOptions.Instance != null && FrostHearthOptions.Instance.EnablePlanetaryHeatLoss)
                {
                    int pct = PlanetaryHeatDrainManager.GetRoomInsulationPercent(Grid.PosToCell(this));
                    if (pct != lastInsulationPct)
                    {
                        lastInsulationPct = pct;
                        insulationHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.RoomInsulation, insulationHandle, true, pct);
                    }
                }
            }

            operational.SetActive(burning);
            UpdateVisuals(burning, force: false);
        }

        private void ApplyWarmAuraToNearbyMinions()
        {
            int myCell = Grid.PosToCell(this);
            Grid.CellToXY(myCell, out int hx, out int hy);

            var minions = Components.LiveMinionIdentities.Items;
            for (int i = 0; i < minions.Count; i++)
            {
                var minion = minions[i];
                if (minion == null) continue;

                int mCell = Grid.PosToCell(minion);
                if (!Grid.IsValidCell(mCell)) continue;
                Grid.CellToXY(mCell, out int mx, out int my);

                if (Mathf.Abs(mx - hx) <= 3 && Mathf.Abs(my - hy) <= 2)
                {
                    var eff = minion.GetComponent<Effects>();
                    if (eff != null)
                    {
                        eff.Add(FrostHearthEffects.ToastyCoreId, true);
                        if (Db.Get().effects.TryGet(ColdImmunityProvider.PROVIDED_IMMUNITY_EFFECT_NAME) != null)
                        {
                            eff.Add(ColdImmunityProvider.PROVIDED_IMMUNITY_EFFECT_NAME, true);
                        }
                    }
                }
            }
        }

        private void UpdateVisuals(bool burning, bool force)
        {
            if (kbac == null || (!force && lastAnimLit == burning))
                return;
            lastAnimLit = burning;
            IceMelterHelper.PlayAnimSafe(kbac, burning, "working_loop", "off");
        }

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions() => new[]
        {
            new FewOptionSideScreen.IFewOptionSideScreen.Option(WoodTag, FrostHearthStrings.UI_TEXT.HEARTH_FUEL_WOOD, Def.GetUISprite(WoodTag), FrostHearthStrings.UI_TEXT.HEARTH_FUEL_WOOD_TOOLTIP),
            new FewOptionSideScreen.IFewOptionSideScreen.Option(CoalTag, FrostHearthStrings.UI_TEXT.HEARTH_FUEL_COAL, Def.GetUISprite(CoalTag), FrostHearthStrings.UI_TEXT.HEARTH_FUEL_COAL_TOOLTIP)
        };

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option) => SelectFuel(option.tag);
        public Tag GetSelectedOption() => selectedFuel;

        public string SidescreenTitle => (string)FrostHearthStrings.BUILDINGS.PREFABS.FROSTHEARTH_COMMUNALHEARTH.NAME;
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
