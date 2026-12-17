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
    public sealed class IceMelterT0 : KMonoBehaviour, ISim1000ms, FewOptionSideScreen.IFewOptionSideScreen, ISidescreenButtonControl
    {
        private struct IceConversion
        {
            public SimHashes OutputElement;
            public float OutputTempK;
        }

        private static readonly Tag WoodTag = SimHashes.WoodLog.CreateTag();
        private static readonly Tag CoalTag = SimHashes.Carbon.CreateTag();

        private static readonly Dictionary<Tag, IceConversion> IceMap = new Dictionary<Tag, IceConversion>
        {
            { SimHashes.Ice.CreateTag(), new IceConversion { OutputElement = SimHashes.Water, OutputTempK = 279.15f } },         // +6°C
            { SimHashes.Snow.CreateTag(), new IceConversion { OutputElement = SimHashes.Water, OutputTempK = 279.15f } },        // +6°C
            { SimHashes.CrushedIce.CreateTag(), new IceConversion { OutputElement = SimHashes.Water, OutputTempK = 279.15f } },  // +6°C
            { SimHashes.DirtyIce.CreateTag(), new IceConversion { OutputElement = SimHashes.DirtyWater, OutputTempK = 268.15f } }, // -5°C
            { SimHashes.BrineIce.CreateTag(), new IceConversion { OutputElement = SimHashes.Brine, OutputTempK = 268.15f } }       // -5°C
        };

        private const float MeltRateKgPerSec = 1.5f;
        private const float OutputBufferPauseThresholdKg = 40f;
        private const float IceRefillMarginKg = 40f;

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private ManualDeliveryKG fuelDelivery;
        [MyCmpReq] private FlatTagFilterable flatFilter;
        [MyCmpReq] private DirectAirThermalZone heater;
        [MyCmpReq] private CombustionController combustion;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage FuelStorage;
        public Storage IceStorage;
        public Storage OutputStorage;

        [Serialize] private Tag selectedFuel = WoodTag;
        [Serialize] private bool initializedDefaultFilter;

        private FetchList2 iceFetchList;
        private readonly HashSet<Tag> lastFilterSnapshot = new HashSet<Tag>();
        private bool lastAnimWorking;
        private Guid meltingStatusHandle;
        private readonly BurningStatusData statusData = new BurningStatusData();

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveStorages();
            IceMelterHelper.ApplyTintSafe(kbac, Color.white);

            if (selectedFuel != WoodTag && selectedFuel != CoalTag)
                selectedFuel = WoodTag;

            if (!initializedDefaultFilter && flatFilter != null)
            {
                initializedDefaultFilter = true;
                if (flatFilter.selectedTags.Count == 0)
                {
                    foreach (var tag in IceMelterT0Config.DefaultCleanIceTags)
                    {
                        flatFilter.SelectTag(tag, true);
                    }
                }
            }

            combustion.OxygenSampleRadius = 2f;
            combustion.SampleCellOffset = new CellOffset(0, 1);
            combustion.ExhaustCellOffset = new CellOffset(0, 1);

            ApplyFuelSelection(dropMismatched: false);
            SyncIceFetchList(forceRebuild: true);
            UpdateVisuals(false, force: true);
        }

        protected override void OnCleanUp()
        {
            CancelIceFetch("CleanUp");
            base.OnCleanUp();
        }

        private void ResolveStorages()
        {
            if (FuelStorage != null && IceStorage != null && OutputStorage != null)
                return;

            var storages = GetComponents<Storage>();
            if (storages != null && storages.Length >= 3)
            {
                FuelStorage = storages[0];
                IceStorage = storages[1];
                OutputStorage = storages[2];
            }
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<IceMelterT0>();
                if (other != null)
                {
                    SelectFuel(other.selectedFuel);
                    SyncIceFetchList(forceRebuild: true);
                }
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

            if (fuelDelivery != null)
            {
                fuelDelivery.AbortDelivery("FuelChanged");
                fuelDelivery.RequestedItemTag = selectedFuel;
                fuelDelivery.capacity = 120f;
                fuelDelivery.refillMass = 30f;
            }
        }

        private void SyncIceFetchList(bool forceRebuild)
        {
            if (IceStorage == null || flatFilter == null)
                return;

            bool filterChanged = forceRebuild || flatFilter.selectedTags.Count != lastFilterSnapshot.Count;
            if (!filterChanged)
            {
                foreach (var t in flatFilter.selectedTags)
                {
                    if (!lastFilterSnapshot.Contains(t))
                    {
                        filterChanged = true;
                        break;
                    }
                }
            }

            if (filterChanged)
            {
                lastFilterSnapshot.Clear();
                foreach (var t in flatFilter.selectedTags)
                    lastFilterSnapshot.Add(t);

                // Drop ice items that are no longer accepted
                var items = new List<GameObject>(IceStorage.items);
                foreach (var item in items)
                {
                    if (item == null) continue;
                    var pe = item.GetComponent<PrimaryElement>();
                    if (pe == null || !lastFilterSnapshot.Contains(pe.ElementID.CreateTag()))
                    {
                        IceStorage.Drop(item, true);
                    }
                }

                CancelIceFetch("FilterChanged");
            }

            if (lastFilterSnapshot.Count == 0 || !operational.IsOperational)
            {
                CancelIceFetch("NoFilterOrDisabled");
                return;
            }

            float remainingSpace = IceStorage.capacityKg - IceStorage.MassStored();
            if (iceFetchList == null && remainingSpace >= IceRefillMarginKg)
            {
                iceFetchList = new FetchList2(IceStorage, Db.Get().ChoreTypes.Fetch);
                iceFetchList.Add(lastFilterSnapshot, null, remainingSpace);
                iceFetchList.Submit(() => iceFetchList = null, check_storage_contents: true);
            }
        }

        private void CancelIceFetch(string reason)
        {
            if (iceFetchList != null)
            {
                iceFetchList.Cancel(reason);
                iceFetchList = null;
            }
        }

        public void Sim1000ms(float dt)
        {
            ResolveStorages();
            SyncIceFetchList(forceRebuild: false);

            GameObject iceItem = FindNextMeltableIceItem(out IceConversion conversion);
            bool hasIce = iceItem != null;
            bool outputHasRoom = OutputStorage != null && OutputStorage.MassStored() < OutputBufferPauseThresholdKg;
            bool wantsToBurn = operational.IsOperational && hasIce && outputHasRoom;

            float baseFuelRate = selectedFuel == CoalTag ? 0.015f : 0.030f;
            float baseO2Rate = selectedFuel == CoalTag ? 0.025f : 0.020f;
            float co2Fraction = selectedFuel == CoalTag ? 0.90f : 0.60f;
            float fuelNeeded = baseFuelRate * FrostHearthOptions.Instance.FuelConsumptionMultiplier * dt;
            bool hasFuel = FuelStorage != null && FuelStorage.GetAmountAvailable(selectedFuel) >= Mathf.Max(0.001f, fuelNeeded);

            statusData.FuelName = selectedFuel.ProperName();

            bool burning = combustion.TickCombustionConserved(
                dt: dt,
                wantsToBurn: wantsToBurn,
                hasFuel: hasFuel,
                fuelMassToConsumeKg: fuelNeeded,
                baseO2KgPerSec: baseO2Rate,
                primaryExhaustElement: SimHashes.CarbonDioxide,
                primaryExhaustFraction: co2Fraction,
                byproductElement: SimHashes.ToxicSand,
                exhaustTempK: 318.15f,
                baseLightRange: 2,
                lightLux: 600,
                lightColor: new Color(1.0f, 0.65f, 0.30f, 1.0f),
                burningInfo: statusData);

            if (burning && iceItem != null)
            {
                FuelStorage.ConsumeIgnoringDisease(selectedFuel, fuelNeeded);
                MeltIceChunk(iceItem, conversion, MeltRateKgPerSec * dt);
                heater.PowerKDTUPerSec = 12f * FrostHearthOptions.Instance.HeatOutputMultiplier;
                heater.EnableEmission = true;
            }
            else
            {
                heater.EnableEmission = false;
            }

            if (selectable != null)
            {
                meltingStatusHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.Melting, meltingStatusHandle, burning, MeltRateKgPerSec);
            }

            operational.SetActive(burning);
            UpdateVisuals(burning, force: false);
        }

        private GameObject FindNextMeltableIceItem(out IceConversion conversion)
        {
            conversion = default;
            if (IceStorage == null)
                return null;

            foreach (var item in IceStorage.items)
            {
                if (item == null) continue;
                var pe = item.GetComponent<PrimaryElement>();
                if (pe == null || pe.Mass <= 0.0001f) continue;

                Tag tag = pe.ElementID.CreateTag();
                if (lastFilterSnapshot.Contains(tag) && IceMap.TryGetValue(tag, out conversion))
                {
                    return item;
                }
            }
            return null;
        }

        private void MeltIceChunk(GameObject iceItem, IceConversion conversion, float maxMeltKg)
        {
            var pe = iceItem.GetComponent<PrimaryElement>();
            if (pe == null || pe.Mass <= 0f)
                return;

            float massToMelt = Mathf.Min(pe.Mass, maxMeltKg);
            float fraction = massToMelt / pe.Mass;

            byte diseaseIdx = pe.DiseaseIdx;
            int diseaseCount = diseaseIdx != byte.MaxValue ? Mathf.RoundToInt(pe.DiseaseCount * fraction) : 0;

            if (massToMelt >= pe.Mass - 0.0001f)
            {
                IceStorage.ConsumeIgnoringDisease(iceItem);
            }
            else
            {
                pe.Mass -= massToMelt;
                if (diseaseCount > 0)
                {
                    pe.ModifyDiseaseCount(-diseaseCount, "IceMelterT0.Melt");
                }
            }

            OutputStorage.AddLiquid(
                conversion.OutputElement,
                massToMelt,
                conversion.OutputTempK,
                diseaseIdx,
                diseaseCount,
                keep_zero_mass: false,
                do_disease_transfer: false);
        }

        private void UpdateVisuals(bool working, bool force)
        {
            if (kbac == null || (!force && lastAnimWorking == working))
                return;

            lastAnimWorking = working;
            kbac.Play(working ? "working_loop" : "off", KAnim.PlayMode.Loop);
        }

        // --- FewOptionSideScreen.IFewOptionSideScreen (Wood / Coal fuel selector) ---

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            return new[]
            {
                new FewOptionSideScreen.IFewOptionSideScreen.Option(
                    WoodTag,
                    FrostHearthStrings.UI_TEXT.MELTER_FUEL_WOOD,
                    Def.GetUISprite(WoodTag),
                    FrostHearthStrings.UI_TEXT.MELTER_FUEL_WOOD_TOOLTIP),
                new FewOptionSideScreen.IFewOptionSideScreen.Option(
                    CoalTag,
                    FrostHearthStrings.UI_TEXT.MELTER_FUEL_COAL,
                    Def.GetUISprite(CoalTag),
                    FrostHearthStrings.UI_TEXT.MELTER_FUEL_COAL_TOOLTIP)
            };
        }

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            SelectFuel(option.tag);
        }

        public Tag GetSelectedOption() => selectedFuel;

        // --- ISidescreenButtonControl ---

        public string SidescreenTitle => (string)FrostHearthStrings.BUILDINGS.PREFABS.FROSTHEARTH_ICEMELTERT0.NAME;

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
                combustion.RequestManualRelight();
            else if (combustion.IsBurning)
                combustion.ForceExtinguish(requireManualRelight: true);
        }

        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride) { }

        public int HorizontalGroupID() => -1;

        public int ButtonSideScreenSortOrder() => 20;
    }
}
