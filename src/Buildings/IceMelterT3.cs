using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// T3 Waste-Heat Exchanger Ice Melter:
    /// Strictly conserves thermal energy by extracting heat (kDTU) from incoming hot liquid
    /// and transferring it directly to melt stored Ceres ice (up to 8.0 kg/s).
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class IceMelterT3 : KMonoBehaviour, ISim1000ms
    {
        private const float MaxMeltRateKgPerSec = 8.0f;
        private const float FusionBonusKdtuPerKg = 18.0f; // Realistic latent-heat gameplay cost
        private const float OutputBufferPauseThresholdKg = 70f;
        private const float IceRefillMarginKg = 100f;

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private FlatTagFilterable flatFilter;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage IceStorage;
        public Storage MeltedOutputStorage;
        public Storage HeatInputStorage;
        public Storage HeatReturnStorage;

        [Serialize] private bool initializedDefaultFilter;

        private FetchList2 iceFetchList;
        private readonly HashSet<Tag> lastFilterSnapshot = new HashSet<Tag>();
        private bool lastAnimWorking;
        private Guid meltingStatusHandle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveStorages();
            IceMelterHelper.ApplyTintSafe(kbac, Color.white);

            if (!initializedDefaultFilter && flatFilter != null)
            {
                initializedDefaultFilter = true;
                if (flatFilter.selectedTags.Count == 0)
                {
                    foreach (var tag in IceMelterHelper.DefaultCleanIceTags)
                        flatFilter.SelectTag(tag, true);
                }
            }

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
            if (IceStorage != null && MeltedOutputStorage != null && HeatInputStorage != null && HeatReturnStorage != null)
                return;
            var storages = GetComponents<Storage>();
            if (storages != null && storages.Length >= 4)
            {
                IceStorage = storages[0];
                MeltedOutputStorage = storages[1];
                HeatInputStorage = storages[2];
                HeatReturnStorage = storages[3];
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
                    if (!lastFilterSnapshot.Contains(t)) { filterChanged = true; break; }
                }
            }

            if (filterChanged)
            {
                lastFilterSnapshot.Clear();
                foreach (var t in flatFilter.selectedTags)
                    lastFilterSnapshot.Add(t);

                var items = new List<GameObject>(IceStorage.items);
                foreach (var item in items)
                {
                    if (item == null) continue;
                    var pe = item.GetComponent<PrimaryElement>();
                    if (pe == null || !lastFilterSnapshot.Contains(pe.ElementID.CreateTag()))
                        IceStorage.Drop(item, true);
                }
                CancelIceFetch("FilterChanged");
            }

            if (lastFilterSnapshot.Count == 0 || !operational.IsFunctional)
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

            float actualMeltedKg = 0f;

            if (operational.IsOperational && HeatInputStorage != null && HeatReturnStorage != null && HeatReturnStorage.MassStored() < 30f && HeatInputStorage.items.Count > 0)
            {
                var iceItem = IceMelterHelper.FindNextMeltableIceItem(IceStorage, lastFilterSnapshot, out var conversion);
                bool canMelt = iceItem != null && MeltedOutputStorage != null && MeltedOutputStorage.MassStored() < OutputBufferPauseThresholdKg;

                // Reverse loop: zero List allocation!
                for (int i = HeatInputStorage.items.Count - 1; i >= 0; i--)
                {
                    var hotGo = HeatInputStorage.items[i];
                    if (hotGo == null) continue;
                    var hotPe = hotGo.GetComponent<PrimaryElement>();
                    if (hotPe == null || hotPe.Mass <= 0.0001f || hotPe.Element == null)
                        continue;

                    float hotTempK = hotPe.Temperature;
                    float shc = Mathf.Max(0.1f, hotPe.Element.specificHeatCapacity);
                    float safeFloorK = hotPe.Element.lowTemp + 3.0f;

                    if (canMelt && actualMeltedKg < MaxMeltRateKgPerSec * dt)
                    {
                        var icePe = iceItem.GetComponent<PrimaryElement>();
                        if (icePe != null && icePe.Mass > 0.0001f && icePe.Element != null)
                        {
                            float targetWaterTempK = Mathf.Clamp(
                                Mathf.Min(hotTempK - 2.0f, conversion.DefaultOutputTempK + 6.0f),
                                conversion.MinSafeOutputTempK,
                                308.15f);

                            float minLoopTempK = Mathf.Max(safeFloorK, targetWaterTempK + 2.0f);
                            float availDeltaT = hotTempK - minLoopTempK;

                            if (availDeltaT > 0.25f)
                            {
                                float availKdtu = hotPe.Mass * shc * availDeltaT;
                                float iceShc = Mathf.Max(1.0f, icePe.Element.specificHeatCapacity);
                                float kdtuPerKgIce = Mathf.Max(10f, iceShc * Mathf.Max(1f, targetWaterTempK - icePe.Temperature) + FusionBonusKdtuPerKg);

                                float maxByEnergy = availKdtu / kdtuPerKgIce;
                                float maxByRate = (MaxMeltRateKgPerSec * dt) - actualMeltedKg;
                                float toMelt = Mathf.Min(maxByEnergy, maxByRate);

                                if (toMelt > 0.001f)
                                {
                                    float melted = IceMelterHelper.MeltIceChunk(IceStorage, MeltedOutputStorage, iceItem, conversion, toMelt, targetWaterTempK);
                                    if (melted > 0f)
                                    {
                                        float usedKdtu = melted * kdtuPerKgIce;
                                        float dropT = usedKdtu / (hotPe.Mass * shc);
                                        hotTempK = Mathf.Max(safeFloorK, hotTempK - dropT);
                                        actualMeltedKg += melted;
                                    }
                                }
                            }
                        }
                    }

                    // Always return the (now cooled) heating fluid to the secondary return pipe
                    HeatReturnStorage.AddLiquid(
                        hotPe.ElementID,
                        hotPe.Mass,
                        hotTempK,
                        hotPe.DiseaseIdx,
                        hotPe.DiseaseCount,
                        keep_zero_mass: false,
                        do_disease_transfer: false);
                    HeatInputStorage.ConsumeIgnoringDisease(hotGo);
                }
            }

            bool working = actualMeltedKg > 0.001f;
            float rateKgPerSec = dt > 0f ? actualMeltedKg / dt : 0f;

            if (selectable != null)
                meltingStatusHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.Melting, meltingStatusHandle, working, rateKgPerSec);

            operational.SetActive(working);
            UpdateVisuals(working, force: false);
        }

        private void UpdateVisuals(bool working, bool force)
        {
            if (kbac == null || (!force && lastAnimWorking == working))
                return;
            lastAnimWorking = working;
            IceMelterHelper.PlayAnimSafe(kbac, working, "working_loop", "off");
        }
    }
}
