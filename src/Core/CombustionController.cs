using System;
using KSerialization;
using UnityEngine;
using FrostHearth.Config;

namespace FrostHearth.Core
{
    /// <summary>
    /// Reusable hardcore open-flame combustion helper (1s ticks, O(1) O2 fast-path, zero GC, STRICT 100% MASS CONSERVATION):
    /// - Consumes Oxygen from optional piped O2 intake first -> falls back to ambient surrounding O2
    /// - Guarantees exact conservation: primaryExhaustMass + byproductMass == fuelConsumedMass + o2ConsumedMass
    ///   (accumulates solid ash / liquid condensation in an internal buffer until >= 5 kg before spawning to avoid micro-debris lag!)
    /// - Extinguishes on O2 starvation or fuel depletion and requires manual Duplicant relighting
    /// - Drives standard Light2D safely (never touches low-level lighting/FoW)
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class CombustionController : KMonoBehaviour
    {
        public static readonly Operational.Flag FlameLitFlag = new Operational.Flag("FrostHearth_FlameLit", Operational.Flag.Type.Requirement);
        private const float SolidDropBatchKg = 5.0f;

        [MyCmpGet] private KSelectable selectable;
        [MyCmpGet] private Light2D light2D;
        [MyCmpGet] private RelightWorkable relightWorkable;

        [Serialize] private bool needsRelight;
        [Serialize] private bool wasEverLit;
        [Serialize] private float bufferedByproductKg;
        [Serialize] private SimHashes bufferedByproductElement = SimHashes.ToxicSand;

        private Storage oxygenPipeStorage;
        private bool oxygenStorageSearched;
        private int cachedAmbientO2Cell = Grid.InvalidCell;
        private int cachedEmitCell = Grid.InvalidCell;

        private float lowOxygenSeconds;
        private bool isBurningNow;
        private bool hasLowOxygenNow;
        private bool hasNoFuelNow;

        private Guid needsRelightHandle;
        private Guid lowOxygenHandle;
        private Guid noFuelHandle;
        private Guid burningHandle;

        private bool lastStatusNeedsRelight;
        private bool lastStatusLowO2;
        private bool lastStatusNoFuel;
        private bool lastStatusBurning;

        private int lastLightRange = -1;
        private int lastLightLux = -1;

        public float OxygenSampleRadius { get; set; } = 2f;
        public CellOffset SampleCellOffset { get; set; } = new CellOffset(0, 1);
        public CellOffset ExhaustCellOffset { get; set; } = new CellOffset(0, 1);
        public float SuffocationGraceSeconds { get; set; } = 3.0f;

        public bool NeedsRelight => needsRelight;
        public bool IsBurning => isBurningNow;
        public bool HasLowOxygen => hasLowOxygenNow;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
            oxygenStorageSearched = true;
            cachedEmitCell = ResolveEmitCell();

            if (relightWorkable != null)
            {
                relightWorkable.OnRelit += HandleRelit;
            }
            SetLightState(false, 0, 0, Color.clear);
        }

        protected override void OnCleanUp()
        {
            // Flush any buffered ash/water on deconstruct so zero mass is ever lost
            if (bufferedByproductKg > 0.01f)
            {
                FlushByproduct(bufferedByproductElement, bufferedByproductKg, 313.15f);
                bufferedByproductKg = 0f;
            }
            if (relightWorkable != null)
            {
                relightWorkable.OnRelit -= HandleRelit;
            }
            base.OnCleanUp();
        }

        private int ResolveEmitCell()
        {
            int emitCell = Grid.OffsetCell(Grid.PosToCell(this), ExhaustCellOffset);
            if (!Grid.IsValidCell(emitCell) || Grid.Solid[emitCell])
                emitCell = Grid.PosToCell(this);
            return emitCell;
        }

        private void HandleRelit()
        {
            needsRelight = false;
            lowOxygenSeconds = 0f;
            wasEverLit = true;
            UpdateStatusItems(null);
        }

        public void ForceExtinguish(bool requireManualRelight)
        {
            isBurningNow = false;
            lowOxygenSeconds = 0f;
            if (requireManualRelight)
                needsRelight = true;
            SetLightState(false, 0, 0, Color.clear);
            UpdateStatusItems(null);
        }

        public void RequestManualRelight()
        {
            if (!needsRelight)
                return;
            relightWorkable?.EnsureRelightChore();
        }

        public void ClearCombustionState()
        {
            isBurningNow = false;
            hasLowOxygenNow = false;
            hasNoFuelNow = false;
            needsRelight = false;
            lowOxygenSeconds = 0f;
            relightWorkable?.CancelRelightChore();
            UpdateStatusItems(null);
        }

        public void SetExternalLight(bool on, int baseRange, int lux, Color color)
        {
            SetLightState(on, baseRange, lux, color);
        }

        /// <summary>
        /// Executes one strictly mass-conserving combustion tick:
        /// Total Output Mass == fuelMassConsumed + o2MassConsumed (100% conserved regardless of option multipliers!).
        /// primaryRatio goes to primaryExhaustElement (e.g. CO2 or Steam); (1 - primaryRatio) goes to byproductElement
        /// (e.g. ToxicSand ash for wood/coal, or Water for tallow/methane).
        /// </summary>
        public bool TickCombustionConserved(
            float dt,
            bool wantsToBurn,
            bool hasFuel,
            float fuelMassToConsumeKg,
            float baseO2KgPerSec,
            SimHashes primaryExhaustElement,
            float primaryExhaustFraction,
            SimHashes byproductElement,
            float exhaustTempK,
            int baseLightRange,
            int lightLux,
            Color lightColor,
            BurningStatusData burningInfo)
        {
            if (!oxygenStorageSearched)
            {
                oxygenPipeStorage = OxygenIntakeHelper.FindOxygenPipeStorage(gameObject);
                oxygenStorageSearched = true;
            }

            float o2Rate = baseO2KgPerSec * FrostHearthOptions.Instance.OxygenConsumptionMultiplier;
            float o2MassNeeded = o2Rate * dt;

            bool hasOxygen = OxygenIntakeHelper.CheckOxygenAvailability(
                gameObject,
                oxygenPipeStorage,
                SampleCellOffset,
                OxygenSampleRadius,
                o2MassNeeded,
                ref cachedAmbientO2Cell,
                out int ambientO2Cell);

            hasLowOxygenNow = wantsToBurn && hasFuel && !hasOxygen;
            hasNoFuelNow = wantsToBurn && !hasFuel;

            if (!wantsToBurn)
            {
                isBurningNow = false;
                lowOxygenSeconds = 0f;
                relightWorkable?.CancelRelightChore("NotWanted");
                SetLightState(false, 0, 0, lightColor);
                UpdateStatusItems(burningInfo);
                return false;
            }

            if (!hasFuel)
            {
                if (isBurningNow || wasEverLit)
                    needsRelight = true;

                isBurningNow = false;
                lowOxygenSeconds = 0f;
                relightWorkable?.CancelRelightChore("NoFuel");
                SetLightState(false, 0, 0, lightColor);
                UpdateStatusItems(burningInfo);
                return false;
            }

            if (needsRelight)
            {
                isBurningNow = false;
                SetLightState(false, 0, 0, lightColor);
                if (hasOxygen)
                    relightWorkable?.EnsureRelightChore();
                else
                    relightWorkable?.CancelRelightChore("NoOxygenForRelight");

                UpdateStatusItems(null);
                return false;
            }

            if (!hasOxygen)
            {
                lowOxygenSeconds += dt;
                if (lowOxygenSeconds >= SuffocationGraceSeconds)
                {
                    ForceExtinguish(requireManualRelight: true);
                    relightWorkable?.CancelRelightChore("Suffocated");
                    return false;
                }

                isBurningNow = false;
                SetLightState(false, 0, 0, lightColor);
                UpdateStatusItems(null);
                return false;
            }

            // Sufficient O2 & Fuel & Lit!
            lowOxygenSeconds = 0f;
            wasEverLit = true;
            isBurningNow = true;
            relightWorkable?.CancelRelightChore("AlreadyLit");

            if (o2MassNeeded > 0f)
            {
                OxygenIntakeHelper.ConsumeOxygenWithFallback(
                    oxygenPipeStorage,
                    ambientO2Cell,
                    OxygenSampleRadius,
                    o2MassNeeded);
            }

            // Strict 100% mass conservation: Total Out == fuelMassToConsumeKg + o2MassNeeded
            float totalInMass = Mathf.Max(0f, fuelMassToConsumeKg) + Mathf.Max(0f, o2MassNeeded);
            float frac = Mathf.Clamp01(primaryExhaustFraction);
            float primaryMass = totalInMass * frac;
            float byproductMass = totalInMass - primaryMass;

            if (primaryMass > 0.0001f)
            {
                if (!Grid.IsValidCell(cachedEmitCell) || Grid.Solid[cachedEmitCell])
                    cachedEmitCell = ResolveEmitCell();

                SimMessages.AddRemoveSubstance(
                    cachedEmitCell,
                    primaryExhaustElement,
                    CellEventLogger.Instance.ElementEmitted,
                    primaryMass,
                    exhaustTempK,
                    byte.MaxValue,
                    0);
            }

            if (byproductMass > 0.0001f)
            {
                if (bufferedByproductElement != byproductElement && bufferedByproductKg > 0.01f)
                {
                    FlushByproduct(bufferedByproductElement, bufferedByproductKg, exhaustTempK);
                    bufferedByproductKg = 0f;
                }

                bufferedByproductElement = byproductElement;
                bufferedByproductKg += byproductMass;

                // Batch solid ash / liquid condensate into 5 kg drops to avoid FPS-killing micro-debris!
                if (bufferedByproductKg >= SolidDropBatchKg)
                {
                    FlushByproduct(bufferedByproductElement, bufferedByproductKg, exhaustTempK);
                    bufferedByproductKg = 0f;
                }
            }

            int finalRange = Mathf.Clamp(baseLightRange + FrostHearthOptions.Instance.LightRangeBonus, 1, 28);
            SetLightState(baseLightRange > 0 && lightLux > 0, finalRange, lightLux, lightColor);

            if (burningInfo != null)
            {
                burningInfo.O2GramsPerSec = o2Rate * 1000f;
                burningInfo.Co2GramsPerSec = dt > 0f ? (primaryMass / dt) * 1000f : 0f;
            }
            UpdateStatusItems(burningInfo);
            return true;
        }

        private void FlushByproduct(SimHashes elementId, float massKg, float tempK)
        {
            if (massKg <= 0.0001f)
                return;

            Element elem = ElementLoader.FindElementByHash(elementId);
            if (elem == null)
                return;

            int cell = Grid.PosToCell(this);
            if (!Grid.IsValidCell(cell))
                return;

            if (elem.IsSolid)
            {
                Vector3 pos = Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore);
                elem.substance.SpawnResource(pos, massKg, tempK, byte.MaxValue, 0);
            }
            else
            {
                int emitCell = Grid.IsValidCell(cachedEmitCell) && !Grid.Solid[cachedEmitCell] ? cachedEmitCell : cell;
                SimMessages.AddRemoveSubstance(
                    emitCell,
                    elementId,
                    CellEventLogger.Instance.ElementEmitted,
                    massKg,
                    tempK,
                    byte.MaxValue,
                    0);
            }
        }

        private void SetLightState(bool on, int range, int lux, Color color)
        {
            if (light2D == null)
                return;

            if (!on)
            {
                if (light2D.enabled)
                    light2D.enabled = false;
                return;
            }

            bool changed = !light2D.enabled || lastLightRange != range || lastLightLux != lux;
            if (changed)
            {
                light2D.Color = color;
                light2D.Range = range;
                light2D.Lux = lux;
                light2D.shape = LightShape.Circle;
                light2D.drawOverlay = true;
                light2D.enabled = true;
                lastLightRange = range;
                lastLightLux = lux;
                light2D.FullRefresh();
            }
        }

        private void UpdateStatusItems(BurningStatusData burningInfo)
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

            bool showNoFuel = hasNoFuelNow && burningInfo != null;
            if (lastStatusNoFuel != showNoFuel)
            {
                lastStatusNoFuel = showNoFuel;
                noFuelHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.NoFuel, noFuelHandle, showNoFuel, burningInfo);
            }

            bool showBurning = isBurningNow && burningInfo != null;
            if (lastStatusBurning != showBurning)
            {
                lastStatusBurning = showBurning;
                burningHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.Burning, burningHandle, showBurning, burningInfo);
            }
        }
    }
}
