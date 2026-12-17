using System;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// Automated Composter (2x2, 60W, zero Duplicant flip chore):
    /// - Converts GameTags.Compostable (Polluted Dirt, Rot Pile, etc.) at 0.2 kg/s (2x vanilla Compost)
    ///   into sterilized clean Dirt @ 50°C (kills germs)
    /// - Aerobic fermentation: requires 12 g/s Oxygen (piped O2 priority -> ambient O2 fallback), emits 6 g/s CO2
    /// - Pauses when O2 is low and auto-resumes when O2 returns (no open flame, no Light2D)
    /// - Supports both Conveyor Rail Input/Output AND Manual/Auto-Sweeper operation
    /// - ISim1000ms, O(1) O2 fast-path, zero GC allocations
    /// </summary>
    public sealed class AutoComposter : KMonoBehaviour, ISim1000ms
    {
        private const float CompostRateKgPerSec = 0.20f;
        private const float BaseO2KgPerSec = 0.012f;
        private const float DirtOutputTempK = 323.15f; // 50°C (sterilized)
        private const float Co2OutputTempK = 313.15f;  // 40°C
        private const float OutputPauseThresholdKg = 160f;
        private const float AutoDropThresholdKg = 20f;

        [MyCmpReq] private Operational operational;
        [MyCmpGet] private SolidConduitDispenser solidDispenser;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage InputStorage;
        public Storage OutputStorage;

        private Storage oxygenPipeStorage;
        private bool oxygenStorageSearched;
        private int cachedAmbientO2Cell = Grid.InvalidCell;
        private int cachedEmitCell = Grid.InvalidCell;

        private bool lastAnimWorking;
        private bool lastStatusComposting;
        private bool lastStatusLowO2;
        private Guid compostingHandle;
        private Guid lowO2Handle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveStorages();
            oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
            oxygenStorageSearched = true;
            cachedEmitCell = ResolveEmitCell();
            IceMelterHelper.ApplyTintSafe(kbac, new Color(0.76f, 0.96f, 0.84f, 1.0f));
            UpdateVisuals(false, force: true);
        }

        private void ResolveStorages()
        {
            if (InputStorage != null && OutputStorage != null)
                return;
            var storages = GetComponents<Storage>();
            if (storages != null && storages.Length >= 2)
            {
                InputStorage = storages[0];
                OutputStorage = storages[1];
            }
        }

        private int ResolveEmitCell()
        {
            int c = Grid.OffsetCell(Grid.PosToCell(this), new CellOffset(0, 1));
            if (!Grid.IsValidCell(c) || Grid.Solid[c])
                c = Grid.PosToCell(this);
            return c;
        }

        public void Sim1000ms(float dt)
        {
            ResolveStorages();
            if (!oxygenStorageSearched)
            {
                oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
                oxygenStorageSearched = true;
            }

            // If no outgoing conveyor rail is connected, periodically drop produced Dirt so it never stalls
            if (OutputStorage != null && (solidDispenser == null || !solidDispenser.IsConnected) && OutputStorage.MassStored() >= AutoDropThresholdKg)
            {
                OutputStorage.DropAll(false, false, new Vector3(0.5f, 0.25f, 0f));
            }

            // Eject any stray non-compostable item arriving on conveyor rail
            GameObject compostItem = FindCompostableItem();
            bool hasInput = compostItem != null;
            bool outputHasRoom = OutputStorage != null && OutputStorage.MassStored() < OutputPauseThresholdKg;
            bool wantsToWork = operational.IsOperational && hasInput && outputHasRoom;

            if (!wantsToWork)
            {
                UpdateStatus(false, false);
                operational.SetActive(false);
                UpdateVisuals(false, force: false);
                return;
            }

            float o2Needed = BaseO2KgPerSec * FrostHearthOptions.Instance.OxygenConsumptionMultiplier * dt;
            bool hasOxygen = OxygenIntakeHelper.CheckOxygenAvailability(
                gameObject,
                oxygenPipeStorage,
                new CellOffset(0, 1),
                2f,
                o2Needed,
                ref cachedAmbientO2Cell,
                out int ambientO2Cell);

            if (!hasOxygen)
            {
                UpdateStatus(false, true);
                operational.SetActive(false);
                UpdateVisuals(false, force: false);
                return;
            }

            // Consume Oxygen (piped priority -> ambient fallback)
            OxygenIntakeHelper.ConsumeOxygenWithFallback(oxygenPipeStorage, ambientO2Cell, 2f, o2Needed);

            // Convert compostable mass -> sterilized clean Dirt
            float convertedKg = ConsumeCompostable(compostItem, CompostRateKgPerSec * dt);
            if (convertedKg > 0.0001f)
            {
                OutputStorage.AddOre(
                    SimHashes.Dirt,
                    convertedKg,
                    DirtOutputTempK,
                    byte.MaxValue,
                    0,
                    keep_zero_mass: false,
                    do_disease_transfer: false);

                if (!Grid.IsValidCell(cachedEmitCell) || Grid.Solid[cachedEmitCell])
                    cachedEmitCell = ResolveEmitCell();

                // Strict 100% mass conservation: exact o2Needed consumed -> exact o2Needed CO2 emitted!
                SimMessages.AddRemoveSubstance(
                    cachedEmitCell,
                    SimHashes.CarbonDioxide,
                    CellEventLogger.Instance.ElementEmitted,
                    o2Needed,
                    Co2OutputTempK,
                    byte.MaxValue,
                    0);
            }

            bool working = convertedKg > 0.0001f;
            UpdateStatus(working, false);
            operational.SetActive(working);
            UpdateVisuals(working, force: false);
        }

        private GameObject FindCompostableItem()
        {
            if (InputStorage == null || InputStorage.items.Count == 0)
                return null;

            for (int i = InputStorage.items.Count - 1; i >= 0; i--)
            {
                var item = InputStorage.items[i];
                if (item == null) continue;

                if (!item.HasTag(GameTags.Compostable))
                {
                    InputStorage.Drop(item, true);
                    continue;
                }

                var pe = item.GetComponent<PrimaryElement>();
                if (pe != null && pe.Mass > 0.0001f)
                    return item;
            }
            return null;
        }

        private float ConsumeCompostable(GameObject item, float maxKg)
        {
            if (item == null || maxKg <= 0f)
                return 0f;

            var pe = item.GetComponent<PrimaryElement>();
            if (pe == null || pe.Mass <= 0.0001f)
                return 0f;

            float taken = Mathf.Min(pe.Mass, maxKg);
            if (taken >= pe.Mass - 0.0001f)
            {
                InputStorage.ConsumeIgnoringDisease(item);
            }
            else
            {
                pe.Mass -= taken;
            }
            return taken;
        }

        private void UpdateStatus(bool composting, bool lowO2)
        {
            if (selectable == null)
                return;

            if (lastStatusComposting != composting)
            {
                lastStatusComposting = composting;
                compostingHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.Composting, compostingHandle, composting, CompostRateKgPerSec * 1000f);
            }

            if (lastStatusLowO2 != lowO2)
            {
                lastStatusLowO2 = lowO2;
                lowO2Handle = selectable.ToggleStatusItem(FrostHearthStatusItems.LowOxygen, lowO2Handle, lowO2);
            }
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
