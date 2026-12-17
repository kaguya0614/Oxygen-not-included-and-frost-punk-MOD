using System;
using System.Collections.Generic;
using KSerialization;
using UnityEngine;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// T4 Industrial Arc Ice Melter Core:
    /// 960W electric, conveyor rail input, 10 kg/s full-pipe output,
    /// player-configurable output temperature (5°C to 40°C).
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class IceMelterT4 : KMonoBehaviour, ISim1000ms, ISingleSliderControl
    {
        private const float MeltRateKgPerSec = 10.0f;
        private const float OutputBufferPauseThresholdKg = 140f;
        private const float IceRefillMarginKg = 200f;
        private const float MinTargetTempC = 5f;
        private const float MaxTargetTempC = 40f;

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private FlatTagFilterable flatFilter;
        [MyCmpGet] private Light2D light2D;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage IceStorage;
        public Storage OutputStorage;

        [Serialize] private float targetOutputTempC = 20f;
        [Serialize] private bool initializedDefaultFilter;

        private FetchList2 iceFetchList;
        private readonly HashSet<Tag> lastFilterSnapshot = new HashSet<Tag>();
        private bool lastAnimWorking;
        private Guid meltingStatusHandle;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveStorages();
            IceMelterHelper.ApplyTintSafe(kbac, new Color(0.65f, 0.88f, 1.0f, 1.0f));

            targetOutputTempC = Mathf.Clamp(targetOutputTempC, MinTargetTempC, MaxTargetTempC);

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
            if (IceStorage != null && OutputStorage != null)
                return;
            var storages = GetComponents<Storage>();
            if (storages != null && storages.Length >= 2)
            {
                IceStorage = storages[0];
                OutputStorage = storages[1];
            }
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<IceMelterT4>();
                if (other != null)
                {
                    targetOutputTempC = Mathf.Clamp(other.targetOutputTempC, MinTargetTempC, MaxTargetTempC);
                    SyncIceFetchList(forceRebuild: true);
                }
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

                // Drop any non-accepted solids (including wrong items arriving on conveyor)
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

            // Eject any non-ice solid delivered by conveyor rail so it doesn't clog the melter
            if (IceStorage != null && IceStorage.items.Count > 0)
            {
                for (int i = IceStorage.items.Count - 1; i >= 0; i--)
                {
                    var item = IceStorage.items[i];
                    if (item == null) continue;
                    var pe = item.GetComponent<PrimaryElement>();
                    if (pe == null || !lastFilterSnapshot.Contains(pe.ElementID.CreateTag()))
                    {
                        IceStorage.Drop(item, true);
                    }
                }
            }

            var iceItem = IceMelterHelper.FindNextMeltableIceItem(IceStorage, lastFilterSnapshot, out var conversion);
            bool hasIce = iceItem != null;
            bool outputHasRoom = OutputStorage != null && OutputStorage.MassStored() < OutputBufferPauseThresholdKg;
            bool working = operational.IsOperational && hasIce && outputHasRoom;

            if (working)
            {
                float targetK = targetOutputTempC + 273.15f;
                IceMelterHelper.MeltIceChunk(IceStorage, OutputStorage, iceItem, conversion, MeltRateKgPerSec * dt, targetK);
            }

            if (light2D != null && light2D.enabled != working)
            {
                light2D.enabled = working;
                if (working) light2D.FullRefresh();
            }

            if (selectable != null)
                meltingStatusHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.Melting, meltingStatusHandle, working, MeltRateKgPerSec);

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

        // --- ISingleSliderControl (Output Temp 5°C ~ 40°C) ---

        public string SliderTitleKey => "FROSTHEARTH.UI_TEXT.MELTER4_TEMP_SLIDER_TITLE";
        public string SliderUnits => GameUtil.GetTemperatureUnitSuffix();
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => MinTargetTempC;
        public float GetSliderMax(int index) => MaxTargetTempC;
        public float GetSliderValue(int index) => targetOutputTempC;
        public void SetSliderValue(float value, int index) => targetOutputTempC = Mathf.Clamp(value, MinTargetTempC, MaxTargetTempC);
        public string GetSliderTooltipKey(int index) => "FROSTHEARTH.UI_TEXT.MELTER4_TEMP_SLIDER_TOOLTIP";
        public string GetSliderTooltip(int index) => string.Format(FrostHearthStrings.UI_TEXT.MELTER4_TEMP_SLIDER_TOOLTIP, targetOutputTempC.ToString("0"));
    }
}
