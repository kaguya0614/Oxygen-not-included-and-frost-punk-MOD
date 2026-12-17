using System;
using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;

namespace FrostHearth.Patches
{
    /// <summary>
    /// Attached to vanilla/DLC combustion buildings (optimized for ISim1000ms, O(1) O2 fast-path, zero GC).
    /// Priority: Consumes piped Oxygen from optional ConduitSecondaryInput first -> falls back to ambient O2.
    /// Extinguishes on O2 starvation (requiring manual relight) and drives standard Light2D firelight while burning.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class VanillaOxygenMonitor : KMonoBehaviour, ISim1000ms
    {
        private static readonly Operational.Flag VanillaOxygenLitFlag =
            new Operational.Flag("FrostHearth_VanillaOxygenLit", Operational.Flag.Type.Requirement);

        [MyCmpReq] private Operational operational;
        [MyCmpGet] private KSelectable selectable;
        [MyCmpGet] private RelightWorkable relightWorkable;
        [MyCmpGet] private Light2D light2D;

        [Serialize] private bool needsRelight;

        public float BaseO2KgPerSec = 0.020f;
        public float SampleRadius = 2f;
        public float SuffocationGraceSeconds = 3.0f;
        public SimHashes ConservedExhaustElement = SimHashes.CarbonDioxide;
        public float ConservedExhaustTempK = 323.15f;

        public bool ManageLight = false;
        public int BaseLightRange = 3;
        public int LightLux = 800;
        public Color LightColor = new Color(1.0f, 0.70f, 0.34f, 1.0f);

        private Storage oxygenPipeStorage;
        private bool oxygenStorageSearched;
        private int cachedAmbientO2Cell = Grid.InvalidCell;

        private float lowOxygenSeconds;
        private bool hasLowOxygenNow;
        private int lastLightRange = -1;
        private bool lastStatusNeedsRelight;
        private bool lastStatusLowO2;
        private Guid needsRelightHandle;
        private Guid lowOxygenHandle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
            oxygenStorageSearched = true;
            if (relightWorkable != null)
            {
                relightWorkable.OnRelit += HandleRelit;
            }
            operational.SetFlag(VanillaOxygenLitFlag, !needsRelight);
            SetFireLight(false);
        }

        protected override void OnCleanUp()
        {
            if (relightWorkable != null)
            {
                relightWorkable.OnRelit -= HandleRelit;
            }
            base.OnCleanUp();
        }

        private void HandleRelit()
        {
            needsRelight = false;
            lowOxygenSeconds = 0f;
            operational.SetFlag(VanillaOxygenLitFlag, true);
            UpdateStatusItems();
        }

        public void Sim1000ms(float dt)
        {
            if (!oxygenStorageSearched)
            {
                oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
                oxygenStorageSearched = true;
            }

            // Fast exit when idle and not needing relight — avoids even checking O2 on idle generators/kilns!
            if (!needsRelight && !operational.IsActive)
            {
                lowOxygenSeconds = 0f;
                hasLowOxygenNow = false;
                SetFireLight(false);
                UpdateStatusItems();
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

            if (needsRelight)
            {
                operational.SetFlag(VanillaOxygenLitFlag, false);
                hasLowOxygenNow = !hasOxygen;
                SetFireLight(false);
                if (hasOxygen)
                    relightWorkable?.EnsureRelightChore();
                else
                    relightWorkable?.CancelRelightChore("NoOxygenForVanillaRelight");

                UpdateStatusItems();
                return;
            }

            if (!hasOxygen)
            {
                hasLowOxygenNow = true;
                SetFireLight(false);
                lowOxygenSeconds += dt;
                if (lowOxygenSeconds >= SuffocationGraceSeconds)
                {
                    needsRelight = true;
                    lowOxygenSeconds = 0f;
                    operational.SetFlag(VanillaOxygenLitFlag, false);
                }
                UpdateStatusItems();
                return;
            }

            hasLowOxygenNow = false;
            lowOxygenSeconds = 0f;
            if (o2Needed > 0f)
            {
                OxygenIntakeHelper.ConsumeOxygenWithFallback(
                    oxygenPipeStorage,
                    ambientO2Cell,
                    SampleRadius,
                    o2Needed);

                // Strict mass conservation for our patch: emit exact equal mass of exhaust gas for consumed O2
                int emitCell = Grid.OffsetCell(Grid.PosToCell(this), new CellOffset(0, 1));
                if (!Grid.IsValidCell(emitCell) || Grid.Solid[emitCell])
                    emitCell = Grid.PosToCell(this);
                if (Grid.IsValidCell(emitCell))
                {
                    SimMessages.AddRemoveSubstance(
                        emitCell,
                        ConservedExhaustElement,
                        CellEventLogger.Instance.ElementEmitted,
                        o2Needed,
                        ConservedExhaustTempK,
                        byte.MaxValue,
                        0);
                }
            }

            SetFireLight(true);
            UpdateStatusItems();
        }

        private void SetFireLight(bool on)
        {
            if (!ManageLight || light2D == null)
                return;

            if (!on)
            {
                if (light2D.enabled)
                    light2D.enabled = false;
                return;
            }

            int range = Mathf.Clamp(BaseLightRange + FrostHearthOptions.Instance.LightRangeBonus, 1, 14);
            bool changed = !light2D.enabled || lastLightRange != range;
            if (changed)
            {
                light2D.Color = LightColor;
                light2D.Range = range;
                light2D.Lux = LightLux;
                light2D.shape = LightShape.Circle;
                light2D.drawOverlay = true;
                light2D.enabled = true;
                lastLightRange = range;
                light2D.FullRefresh();
            }
        }

        private void UpdateStatusItems()
        {
            if (selectable == null)
                return;

            if (lastStatusNeedsRelight != needsRelight)
            {
                lastStatusNeedsRelight = needsRelight;
                needsRelightHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.NeedsRelight, needsRelightHandle, needsRelight);
            }

            if (lastStatusLowO2 != hasLowOxygenNow)
            {
                lastStatusLowO2 = hasLowOxygenNow;
                lowOxygenHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.LowOxygen, lowOxygenHandle, hasLowOxygenNow);
            }
        }
    }
}
