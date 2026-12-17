using System.Collections.Generic;
using UnityEngine;

namespace FrostHearth.Core
{
    public struct IceConversionInfo
    {
        public SimHashes OutputElement;
        public float DefaultOutputTempK;
        public float MinSafeOutputTempK;
    }

    /// <summary>
    /// Shared utilities for all T0-T4 Ice Melter buildings:
    /// Ceres water-family ice mapping, germ-preserving melting, and safe animation playback.
    /// </summary>
    public static class IceMelterHelper
    {
        public static readonly Tag IceStorageFilterTag = new Tag("FrostHearth_IceStorage");

        /// <summary>
        /// Safely configures FlatTagFilterable together with its required TreeFilterable partner
        /// bound ONLY to iceStorage so FlatTagFilterable.OnSpawn/SelectTag never throws NullReferenceException.
        /// </summary>
        public static void AttachIceFilterComponents(GameObject go, Storage iceStorage, string headerText)
        {
            iceStorage.storageID = IceStorageFilterTag;

            var treeFilter = go.AddOrGet<TreeFilterable>();
            treeFilter.storageToFilterTag = IceStorageFilterTag;
            treeFilter.filterAllStoragesOnBuilding = false;
            treeFilter.filterByStorageCategoriesOnSpawn = false;
            treeFilter.dropIncorrectOnFilterChange = false;
            treeFilter.autoSelectStoredOnLoad = false;
            treeFilter.showUserMenu = false;
            treeFilter.tintOnNoFiltersSet = false;

            var flatFilter = go.AddOrGet<FlatTagFilterable>();
            flatFilter.headerText = headerText;
            flatFilter.displayOnlyDiscoveredTags = false;
            flatFilter.currentlyUserAssignable = true;
            flatFilter.tagOptions = new List<Tag>(AcceptedIceTags);
        }

        public static readonly Tag[] AcceptedIceTags =
        {
            SimHashes.Ice.CreateTag(),
            SimHashes.Snow.CreateTag(),
            SimHashes.CrushedIce.CreateTag(),
            SimHashes.DirtyIce.CreateTag(),
            SimHashes.BrineIce.CreateTag()
        };

        public static readonly Tag[] DefaultCleanIceTags =
        {
            SimHashes.Ice.CreateTag(),
            SimHashes.Snow.CreateTag(),
            SimHashes.CrushedIce.CreateTag()
        };

        public static readonly Dictionary<Tag, IceConversionInfo> IceMap = new Dictionary<Tag, IceConversionInfo>
        {
            { SimHashes.Ice.CreateTag(),        new IceConversionInfo { OutputElement = SimHashes.Water,      DefaultOutputTempK = 279.15f, MinSafeOutputTempK = 277.15f } }, // +6°C / min +4°C
            { SimHashes.Snow.CreateTag(),       new IceConversionInfo { OutputElement = SimHashes.Water,      DefaultOutputTempK = 279.15f, MinSafeOutputTempK = 277.15f } },
            { SimHashes.CrushedIce.CreateTag(), new IceConversionInfo { OutputElement = SimHashes.Water,      DefaultOutputTempK = 279.15f, MinSafeOutputTempK = 277.15f } },
            { SimHashes.DirtyIce.CreateTag(),   new IceConversionInfo { OutputElement = SimHashes.DirtyWater, DefaultOutputTempK = 268.15f, MinSafeOutputTempK = 268.15f } }, // -5°C
            { SimHashes.BrineIce.CreateTag(),   new IceConversionInfo { OutputElement = SimHashes.Brine,      DefaultOutputTempK = 268.15f, MinSafeOutputTempK = 268.15f } }  // -5°C
        };

        public static GameObject FindNextMeltableIceItem(Storage iceStorage, HashSet<Tag> allowedTags, out IceConversionInfo conversion)
        {
            conversion = default;
            if (iceStorage == null)
                return null;

            foreach (var item in iceStorage.items)
            {
                if (item == null) continue;
                var pe = item.GetComponent<PrimaryElement>();
                if (pe == null || pe.Mass <= 0.0001f) continue;

                Tag tag = pe.ElementID.CreateTag();
                if ((allowedTags == null || allowedTags.Contains(tag)) && IceMap.TryGetValue(tag, out conversion))
                {
                    return item;
                }
            }
            return null;
        }

        public static float MeltIceChunk(
            Storage iceStorage,
            Storage outputStorage,
            GameObject iceItem,
            IceConversionInfo conversion,
            float maxMeltKg,
            float outputTempK)
        {
            if (iceItem == null || iceStorage == null || outputStorage == null || maxMeltKg <= 0f)
                return 0f;

            var pe = iceItem.GetComponent<PrimaryElement>();
            if (pe == null || pe.Mass <= 0f)
                return 0f;

            float massToMelt = Mathf.Min(pe.Mass, maxMeltKg);
            float fraction = massToMelt / pe.Mass;

            byte diseaseIdx = pe.DiseaseIdx;
            int diseaseCount = diseaseIdx != byte.MaxValue ? Mathf.RoundToInt(pe.DiseaseCount * fraction) : 0;

            if (massToMelt >= pe.Mass - 0.0001f)
            {
                iceStorage.ConsumeIgnoringDisease(iceItem);
            }
            else
            {
                pe.Mass -= massToMelt;
                if (diseaseCount > 0)
                {
                    pe.ModifyDiseaseCount(-diseaseCount, "FrostHearth.Melt");
                }
            }

            float finalTemp = Mathf.Max(conversion.MinSafeOutputTempK, outputTempK);
            outputStorage.AddLiquid(
                conversion.OutputElement,
                massToMelt,
                finalTemp,
                diseaseIdx,
                diseaseCount,
                keep_zero_mass: false,
                do_disease_transfer: false);

            return massToMelt;
        }

        public static void PlayAnimSafe(KBatchedAnimController kbac, bool active, string activeAnim = "working_loop", string idleAnim = "off")
        {
            if (kbac == null)
                return;

            string target = active ? activeAnim : idleAnim;
            if (kbac.HasAnimation(target))
            {
                kbac.Play(target, KAnim.PlayMode.Loop);
                return;
            }

            string fallback = active ? "on" : "off";
            if (kbac.HasAnimation(fallback))
            {
                kbac.Play(fallback, KAnim.PlayMode.Loop);
            }
        }

        public static void ApplyTintSafe(KBatchedAnimController kbac, Color tint)
        {
            if (kbac != null)
            {
                kbac.TintColour = tint;
            }
        }

        private static readonly System.Reflection.FieldInfo HeaterImpulseField =
            HarmonyLib.AccessTools.Field(typeof(DirectVolumeHeater), "impulseFrequency");

        /// <summary>
        /// Sets DirectVolumeHeater.impulseFrequency (private TimeMode enum: 0=ms33, 1=ms200, 2=ms1000, 3=ms4000)
        /// once during prefab initialization to drastically reduce raycast/heat-volume CPU overhead.
        /// </summary>
        public static void SetHeaterImpulseMode(DirectVolumeHeater heater, int timeModeIndex)
        {
            if (heater == null || HeaterImpulseField == null)
                return;
            HeaterImpulseField.SetValue(heater, System.Enum.ToObject(HeaterImpulseField.FieldType, timeModeIndex));
        }
    }
}
