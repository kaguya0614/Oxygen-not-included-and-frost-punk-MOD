using System;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// Clean, strictly mass-conserving Slime Cultivator (2x3, 120W):
    /// Inputs (315 g/s total):
    ///   - Dirt: 150 g/s
    ///   - Polluted Water (Liquid Pipe): 150 g/s
    ///   - Oxygen (Piped O2 priority -> Ambient O2 fallback): 15 g/s
    /// Outputs (315 g/s total — exact 100% mass conservation):
    ///   - Sterile SlimeMold (0 germs, 32°C): 300 g/s -> Conveyor Rail Output (auto-drops at 20 kg if unconnected)
    ///   - Carbon Dioxide (35°C): 15 g/s
    /// Performance: ISim1000ms, O(1) cached O2 fast-path, zero GC allocations.
    /// </summary>
    public sealed class SlimeCultivator : KMonoBehaviour, ISim1000ms
    {
        private static readonly Tag DirtTag = SimHashes.Dirt.CreateTag();
        private static readonly Tag DirtyWaterTag = SimHashes.DirtyWater.CreateTag();

        private const float DirtRateKgPerSec = 0.150f;
        private const float WaterRateKgPerSec = 0.150f;
        private const float BaseO2RateKgPerSec = 0.015f;
        private const float SlimeOutputKgPerSec = 0.300f; // 150g Dirt + 150g Polluted Water -> 300g Slime
        private const float SlimeOutputTempK = 305.15f;   // 32°C
        private const float Co2OutputTempK = 308.15f;     // 35°C
        private const float OutputPauseThresholdKg = 160f;
        private const float AutoDropThresholdKg = 20f;

        [MyCmpReq] private Operational operational;
        [MyCmpGet] private SolidConduitDispenser solidDispenser;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage DirtStorage;
        public Storage WaterStorage;
        public Storage OutputStorage;

        private Storage oxygenPipeStorage;
        private bool oxygenStorageSearched;
        private int cachedAmbientO2Cell = Grid.InvalidCell;
        private int cachedEmitCell = Grid.InvalidCell;

        private bool lastAnimWorking;
        private bool lastStatusCultivating;
        private bool lastStatusLowO2;
        private Guid cultivatingHandle;
        private Guid lowO2Handle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveStorages();
            oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
            oxygenStorageSearched = true;
            cachedEmitCell = ResolveEmitCell();
            IceMelterHelper.ApplyTintSafe(kbac, new Color(0.72f, 0.96f, 0.78f, 1.0f));
            UpdateVisuals(false, force: true);
        }

        private void ResolveStorages()
        {
            if (DirtStorage != null && WaterStorage != null && OutputStorage != null)
                return;
            var storages = GetComponents<Storage>();
            if (storages != null && storages.Length >= 3)
            {
                DirtStorage = storages[0];
                WaterStorage = storages[1];
                OutputStorage = storages[2];
            }
        }

        private int ResolveEmitCell()
        {
            int c = Grid.OffsetCell(Grid.PosToCell(this), new CellOffset(0, 2));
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

            // Auto-drop sterile Slime chunks if no conveyor rail is attached to output
            if (OutputStorage != null && (solidDispenser == null || !solidDispenser.IsConnected) && OutputStorage.MassStored() >= AutoDropThresholdKg)
            {
                OutputStorage.DropAll(false, false, new Vector3(0.5f, 0.25f, 0f));
            }

            float dirtNeeded = DirtRateKgPerSec * dt;
            float waterNeeded = WaterRateKgPerSec * dt;
            bool hasDirt = DirtStorage != null && DirtStorage.GetAmountAvailable(DirtTag) >= dirtNeeded;
            bool hasWater = WaterStorage != null && WaterStorage.GetAmountAvailable(DirtyWaterTag) >= waterNeeded;
            bool outputHasRoom = OutputStorage != null && OutputStorage.MassStored() < OutputPauseThresholdKg;
            bool wantsToWork = operational.IsOperational && hasDirt && hasWater && outputHasRoom;

            if (!wantsToWork)
            {
                UpdateStatus(false, false);
                operational.SetActive(false);
                UpdateVisuals(false, force: false);
                return;
            }

            // Strictly mass-conserving O2 -> CO2 respiration (even if O2 multiplier is changed, CO2 matches exact O2 mass!)
            float o2Mass = BaseO2RateKgPerSec * FrostHearthOptions.Instance.OxygenConsumptionMultiplier * dt;
            bool hasOxygen = OxygenIntakeHelper.CheckOxygenAvailability(
                gameObject,
                oxygenPipeStorage,
                new CellOffset(0, 1),
                2f,
                o2Mass,
                ref cachedAmbientO2Cell,
                out int ambientO2Cell);

            if (!hasOxygen)
            {
                UpdateStatus(false, true);
                operational.SetActive(false);
                UpdateVisuals(false, force: false);
                return;
            }

            // Consume exact inputs
            DirtStorage.ConsumeIgnoringDisease(DirtTag, dirtNeeded);
            WaterStorage.ConsumeIgnoringDisease(DirtyWaterTag, waterNeeded);
            OxygenIntakeHelper.ConsumeOxygenWithFallback(oxygenPipeStorage, ambientO2Cell, 2f, o2Mass);

            // Emit exact conserved outputs: (150g Dirt + 150g Polluted Water = 300g sterile Slime) + (o2Mass CO2)
            float slimeMass = dirtNeeded + waterNeeded; // Guaranteed exact mass conservation!
            OutputStorage.AddOre(
                SimHashes.SlimeMold,
                slimeMass,
                SlimeOutputTempK,
                byte.MaxValue,
                0,
                keep_zero_mass: false,
                do_disease_transfer: false);

            if (o2Mass > 0.0001f)
            {
                if (!Grid.IsValidCell(cachedEmitCell) || Grid.Solid[cachedEmitCell])
                    cachedEmitCell = ResolveEmitCell();

                SimMessages.AddRemoveSubstance(
                    cachedEmitCell,
                    SimHashes.CarbonDioxide,
                    CellEventLogger.Instance.ElementEmitted,
                    o2Mass,
                    Co2OutputTempK,
                    byte.MaxValue,
                    0);
            }

            UpdateStatus(true, false);
            operational.SetActive(true);
            UpdateVisuals(true, force: false);
        }

        private void UpdateStatus(bool cultivating, bool lowO2)
        {
            if (selectable == null)
                return;

            if (lastStatusCultivating != cultivating)
            {
                lastStatusCultivating = cultivating;
                cultivatingHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.CultivatingSlime, cultivatingHandle, cultivating, SlimeOutputKgPerSec * 1000f);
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
