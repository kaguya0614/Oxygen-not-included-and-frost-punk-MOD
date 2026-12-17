using System;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;

namespace FrostHearth.Patches
{
    /// <summary>
    /// Lightweight aerobic fermentation oxygen monitor for Compost, Ethanol Distillery, and Fertilizer Synthesizer.
    /// - ISim1000ms, O(1) cached O2 fast-path, zero GC allocations
    /// - Priority: Piped O2 intake -> Ambient surrounding O2 fallback
    /// - No open flame (no Light2D, no manual relight): pauses cleanly when O2 is low and auto-resumes when O2 returns.
    /// </summary>
    public sealed class AerobicOxygenMonitor : KMonoBehaviour, ISim1000ms
    {
        private static readonly Operational.Flag AerobicOxygenFlag =
            new Operational.Flag("FrostHearth_AerobicOxygen", Operational.Flag.Type.Requirement);

        [MyCmpReq] private Operational operational;
        [MyCmpGet] private KSelectable selectable;

        public float BaseO2KgPerSec = 0.015f;
        public float SampleRadius = 2f;
        public float GraceSeconds = 3.0f;

        private Storage oxygenPipeStorage;
        private bool oxygenStorageSearched;
        private int cachedAmbientO2Cell = Grid.InvalidCell;

        private float lowOxygenSeconds;
        private bool pausedForO2;
        private bool lastStatusLowO2;
        private Guid lowOxygenHandle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
            oxygenStorageSearched = true;
            operational.SetFlag(AerobicOxygenFlag, true);
        }

        public void Sim1000ms(float dt)
        {
            if (!oxygenStorageSearched)
            {
                oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
                oxygenStorageSearched = true;
            }

            // Fast exit if building is idle and not currently paused for O2
            if (!pausedForO2 && !operational.IsActive)
            {
                lowOxygenSeconds = 0f;
                UpdateLowO2Status(false);
                return;
            }

            float o2Needed = BaseO2KgPerSec * FrostHearthOptions.Instance.OxygenConsumptionMultiplier * dt;
            bool hasOxygen = OxygenIntakeHelper.CheckOxygenAvailability(
                gameObject,
                oxygenPipeStorage,
                new CellOffset(0, 1),
                SampleRadius,
                o2Needed,
                ref cachedAmbientO2Cell,
                out int ambientO2Cell);

            if (!hasOxygen)
            {
                lowOxygenSeconds += dt;
                UpdateLowO2Status(true);
                if (lowOxygenSeconds >= GraceSeconds && !pausedForO2)
                {
                    pausedForO2 = true;
                    operational.SetFlag(AerobicOxygenFlag, false);
                }
                return;
            }

            // Oxygen is available -> auto-resume if previously paused
            lowOxygenSeconds = 0f;
            UpdateLowO2Status(false);
            if (pausedForO2)
            {
                pausedForO2 = false;
                operational.SetFlag(AerobicOxygenFlag, true);
            }

            if (operational.IsActive && o2Needed > 0f)
            {
                OxygenIntakeHelper.ConsumeOxygenWithFallback(
                    oxygenPipeStorage,
                    ambientO2Cell,
                    SampleRadius,
                    o2Needed);

                // Strict mass conservation for our patch: exact o2Needed -> exact o2Needed CO2
                int emitCell = Grid.OffsetCell(Grid.PosToCell(this), new CellOffset(0, 1));
                if (!Grid.IsValidCell(emitCell) || Grid.Solid[emitCell])
                    emitCell = Grid.PosToCell(this);
                if (Grid.IsValidCell(emitCell))
                {
                    SimMessages.AddRemoveSubstance(
                        emitCell,
                        SimHashes.CarbonDioxide,
                        CellEventLogger.Instance.ElementEmitted,
                        o2Needed,
                        313.15f,
                        byte.MaxValue,
                        0);
                }
            }
        }

        private void UpdateLowO2Status(bool low)
        {
            if (selectable == null || lastStatusLowO2 == low)
                return;
            lastStatusLowO2 = low;
            lowOxygenHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.LowOxygen, lowOxygenHandle, low);
        }
    }
}
