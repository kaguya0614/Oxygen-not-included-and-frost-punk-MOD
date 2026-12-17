using System;
using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// Shared hardcore radiator controller for Hydronic (Liquid) and Steam (Gas) Radiators.
    /// Performance-optimized:
    /// - Runs on ISim1000ms (matches ConduitFlow 1s tick rate -> 5x less CPU)
    /// - Heats ONLY the building's 2x2 occupied cells (<= 4 SimMessages instead of 25 -> ~30x less Sim pressure;
    ///   ONI's multithreaded C++ Sim handles room-wide gas convection natively!)
    /// - Zero per-tick heap allocations (no new List/HashSet)
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class RadiatorController : KMonoBehaviour, ISim1000ms
    {
        [MyCmpReq] private Operational operational;
        [MyCmpReq] private PrimaryElement buildingElement;
        [MyCmpGet] private Building building;
        [MyCmpGet] private Light2D light2D;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage InputStorage;
        public Storage OutputStorage;
        public ConduitType FluidType = ConduitType.Liquid;
        public float GlowThresholdK = 323.15f; // 50°C liquid / 110°C steam
        public int BaseGlowRange = 3;
        public int GlowLux = 500;
        public float MaxTransferKdtuPerSec = 24f;
        public Color TintColor = Color.white;

        [Serialize] private float coreTempK = 273.15f;

        private int[] cachedCells;
        private readonly float[] cellDiffs = new float[8];
        private bool lastGlowing;
        private bool lastStatusGlowing;
        private int lastGlowRange = -1;
        private Guid glowingStatusHandle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveStorages();
            cachedCells = building != null ? building.PlacementCells : new[] { Grid.PosToCell(this) };
            IceMelterHelper.ApplyTintSafe(kbac, TintColor);
            if (coreTempK < 100f && buildingElement != null)
                coreTempK = buildingElement.Temperature;

            UpdateGlow(false, force: true);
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

        public void Sim1000ms(float dt)
        {
            ResolveStorages();

            float heatBudgetKJ = MaxTransferKdtuPerSec * FrostHearthOptions.Instance.HeatOutputMultiplier * dt;
            bool movedFluid = false;
            float maxFluidTempSeen = 0f;

            if (operational.IsOperational && InputStorage != null && OutputStorage != null)
            {
                float outputLimit = FluidType == ConduitType.Liquid ? 20f : 2.0f;
                if (OutputStorage.MassStored() < outputLimit && InputStorage.items.Count > 0)
                {
                    // Reverse loop: zero List allocation!
                    for (int i = InputStorage.items.Count - 1; i >= 0; i--)
                    {
                        var item = InputStorage.items[i];
                        if (item == null) continue;
                        var pe = item.GetComponent<PrimaryElement>();
                        if (pe == null || pe.Mass <= 0.0001f || pe.Element == null)
                            continue;

                        float fluidTempK = pe.Temperature;
                        if (fluidTempK > maxFluidTempSeen) maxFluidTempSeen = fluidTempK;
                        float shc = Mathf.Max(0.1f, pe.Element.specificHeatCapacity);

                        if (heatBudgetKJ > 0.001f)
                        {
                            float transferredKJ = RadiateHeatToOccupiedCells(fluidTempK, pe.Mass * shc, heatBudgetKJ);
                            if (transferredKJ > 0f)
                            {
                                fluidTempK = Mathf.Max(10f, fluidTempK - (transferredKJ / (pe.Mass * shc)));
                                heatBudgetKJ = Mathf.Max(0f, heatBudgetKJ - transferredKJ);
                            }
                        }

                        if (FluidType == ConduitType.Liquid)
                            OutputStorage.AddLiquid(pe.ElementID, pe.Mass, fluidTempK, pe.DiseaseIdx, pe.DiseaseCount, false, false);
                        else
                            OutputStorage.AddGasChunk(pe.ElementID, pe.Mass, fluidTempK, pe.DiseaseIdx, pe.DiseaseCount, false, false);

                        InputStorage.ConsumeIgnoringDisease(item);
                        movedFluid = true;
                    }
                }
            }

            if (movedFluid)
            {
                coreTempK = Mathf.Lerp(coreTempK, maxFluidTempSeen, 0.70f);
            }
            else
            {
                float ambientK = GetOccupiedAverageTemp();
                coreTempK = Mathf.Lerp(coreTempK, ambientK, Mathf.Clamp01(dt * 0.18f));
            }

            if (buildingElement != null && buildingElement.Temperature > 10f)
            {
                buildingElement.Temperature = Mathf.Lerp(buildingElement.Temperature, coreTempK, 0.35f);
            }

            bool glowing = operational.IsFunctional && coreTempK >= GlowThresholdK;
            UpdateGlow(glowing, force: false);
            operational.SetActive(movedFluid || glowing);

            if (selectable != null && (lastStatusGlowing != glowing || glowing))
            {
                lastStatusGlowing = glowing;
                glowingStatusHandle = selectable.ToggleStatusItem(
                    FrostHearthStatusItems.RadiatorGlow,
                    glowingStatusHandle,
                    glowing,
                    coreTempK - 273.15f);
            }
        }

        private float RadiateHeatToOccupiedCells(float fluidTempK, float fluidHeatCap, float maxKJ)
        {
            if (cachedCells == null || cachedCells.Length == 0)
                return 0f;

            int count = Mathf.Min(cachedCells.Length, cellDiffs.Length);
            float totalDelta = 0f;
            int validCount = 0;

            for (int i = 0; i < count; i++)
            {
                int c = cachedCells[i];
                if (!Grid.IsValidCell(c) || Grid.Solid[c] || Grid.Mass[c] <= 0.005f)
                {
                    cellDiffs[i] = 0f;
                    continue;
                }
                float diff = fluidTempK - Grid.Temperature[c];
                if (diff > 0.5f)
                {
                    cellDiffs[i] = diff;
                    totalDelta += diff;
                    validCount++;
                }
                else
                {
                    cellDiffs[i] = 0f;
                }
            }

            if (validCount == 0 || totalDelta <= 0.1f)
                return 0f;

            float avgDelta = totalDelta / validCount;
            float desiredKJ = Mathf.Min(maxKJ, fluidHeatCap * avgDelta * 0.28f);
            if (desiredKJ <= 0.001f)
                return 0f;

            float sentKJ = 0f;
            for (int i = 0; i < count; i++)
            {
                if (cellDiffs[i] <= 0f) continue;
                float shareKJ = desiredKJ * (cellDiffs[i] / totalDelta);
                if (shareKJ <= 0.0001f) continue;

                SimMessages.ModifyEnergy(cachedCells[i], shareKJ, fluidTempK, SimMessages.EnergySourceID.StructureTemperature);
                sentKJ += shareKJ;
            }
            return sentKJ;
        }

        private float GetOccupiedAverageTemp()
        {
            if (cachedCells == null || cachedCells.Length == 0)
                return 253.15f;

            float sum = 0f;
            int n = 0;
            for (int i = 0; i < cachedCells.Length; i++)
            {
                int c = cachedCells[i];
                if (Grid.IsValidCell(c) && !Grid.Solid[c] && Grid.Mass[c] > 0.005f)
                {
                    sum += Grid.Temperature[c];
                    n++;
                }
            }
            return n > 0 ? (sum / n) : Grid.Temperature[cachedCells[0]];
        }

        private void UpdateGlow(bool glowing, bool force)
        {
            if (light2D != null)
            {
                if (glowing)
                {
                    int range = Mathf.Clamp(BaseGlowRange + FrostHearthOptions.Instance.LightRangeBonus, 1, 12);
                    if (!light2D.enabled || lastGlowRange != range)
                    {
                        light2D.Range = range;
                        light2D.Lux = GlowLux;
                        light2D.Color = new Color(1.0f, 0.36f, 0.18f, 1.0f);
                        light2D.shape = LightShape.Circle;
                        light2D.drawOverlay = true;
                        light2D.enabled = true;
                        lastGlowRange = range;
                        light2D.FullRefresh();
                    }
                }
                else if (light2D.enabled)
                {
                    light2D.enabled = false;
                }
            }

            if (kbac != null && (force || lastGlowing != glowing))
            {
                lastGlowing = glowing;
                IceMelterHelper.PlayAnimSafe(kbac, glowing, "on", "off");
            }
        }
    }
}
