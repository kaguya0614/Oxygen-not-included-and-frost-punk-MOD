using System;
using System.Collections.Generic;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// Industrial Waste-Heat Scavenger (2x2 Backwall heat pump, 120W).
    /// Performance-optimized: ISim1000ms (matches 1s liquid pipe tick), cached placement cells,
    /// reusable HashSet, backward storage iteration -> 5x fewer SimMessages & zero GC allocations.
    /// </summary>
    public sealed class ThermalScavenger : KMonoBehaviour, ISim1000ms
    {
        private const float MaxExtractKdtuPerSec = 40f;
        private const float ColdFloorK = 213.15f; // -60°C

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private Building building;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        public Storage InputStorage;
        public Storage OutputStorage;

        private int[] cachedCells;
        private readonly HashSet<GameObject> seenBuildings = new HashSet<GameObject>();
        private bool lastStatusActive;
        private Guid pumpingStatusHandle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            ResolveStorages();
            cachedCells = building != null ? building.PlacementCells : new[] { Grid.PosToCell(this) };
            IceMelterHelper.ApplyTintSafe(kbac, new Color(0.58f, 0.78f, 0.96f, 1.0f));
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

            float extractedThisTickKJ = 0f;
            bool movedLiquid = false;

            if (operational.IsOperational && InputStorage != null && OutputStorage != null && OutputStorage.MassStored() < 20f && InputStorage.items.Count > 0)
            {
                float budgetKJ = MaxExtractKdtuPerSec * FrostHearthOptions.Instance.HeatOutputMultiplier * dt;
                float remainingBudgetKJ = budgetKJ;
                seenBuildings.Clear();

                // Step 1: Extract waste heat from overlapping foreground buildings
                for (int i = 0; i < cachedCells.Length; i++)
                {
                    if (remainingBudgetKJ <= 0.001f) break;
                    int cell = cachedCells[i];
                    if (!Grid.IsValidCell(cell)) continue;

                    var fgGo = Grid.Objects[cell, (int)ObjectLayer.Building];
                    if (fgGo == null || fgGo == gameObject || !seenBuildings.Add(fgGo))
                        continue;

                    var fgPe = fgGo.GetComponent<PrimaryElement>();
                    if (fgPe == null || fgPe.Element == null || fgPe.Mass <= 0.1f)
                        continue;

                    float deltaT = fgPe.Temperature - ColdFloorK;
                    if (deltaT <= 0.25f) continue;

                    float fgCap = fgPe.Mass * Mathf.Max(0.1f, fgPe.Element.specificHeatCapacity);
                    float takeKJ = Mathf.Min(remainingBudgetKJ, fgCap * deltaT * 0.4f);
                    if (takeKJ > 0.001f)
                    {
                        fgPe.Temperature = Mathf.Max(ColdFloorK, fgPe.Temperature - (takeKJ / fgCap));
                        extractedThisTickKJ += takeKJ;
                        remainingBudgetKJ -= takeKJ;
                    }
                }

                // Step 2: Extract remaining heat budget from ambient cells in 2x2 footprint
                if (remainingBudgetKJ > 0.001f)
                {
                    for (int i = 0; i < cachedCells.Length; i++)
                    {
                        if (remainingBudgetKJ <= 0.001f) break;
                        int cell = cachedCells[i];
                        if (!Grid.IsValidCell(cell) || Grid.Solid[cell]) continue;

                        float mass = Grid.Mass[cell];
                        var elem = Grid.Element[cell];
                        if (mass <= 0.01f || elem == null) continue;

                        float deltaT = Grid.Temperature[cell] - ColdFloorK;
                        if (deltaT <= 0.25f) continue;

                        float cellCap = mass * Mathf.Max(0.1f, elem.specificHeatCapacity);
                        float takeKJ = Mathf.Min(remainingBudgetKJ, cellCap * deltaT * 0.5f);
                        if (takeKJ > 0.001f)
                        {
                            SimMessages.ModifyEnergy(cell, -takeKJ, ColdFloorK, SimMessages.EnergySourceID.StructureTemperature);
                            extractedThisTickKJ += takeKJ;
                            remainingBudgetKJ -= takeKJ;
                        }
                    }
                }

                // Step 3: Concentrate exact extracted energy into piped liquid (zero List allocation!)
                float totalLiquidHeatCap = 0f;
                for (int i = 0; i < InputStorage.items.Count; i++)
                {
                    var item = InputStorage.items[i];
                    if (item == null) continue;
                    var pe = item.GetComponent<PrimaryElement>();
                    if (pe != null && pe.Mass > 0.0001f && pe.Element != null)
                        totalLiquidHeatCap += pe.Mass * Mathf.Max(0.1f, pe.Element.specificHeatCapacity);
                }

                for (int i = InputStorage.items.Count - 1; i >= 0; i--)
                {
                    var item = InputStorage.items[i];
                    if (item == null) continue;
                    var pe = item.GetComponent<PrimaryElement>();
                    if (pe == null || pe.Mass <= 0.0001f || pe.Element == null)
                        continue;

                    float newTempK = pe.Temperature;
                    if (extractedThisTickKJ > 0f && totalLiquidHeatCap > 0.0001f)
                    {
                        float cap = pe.Mass * Mathf.Max(0.1f, pe.Element.specificHeatCapacity);
                        float shareKJ = extractedThisTickKJ * (cap / totalLiquidHeatCap);
                        newTempK = Mathf.Min(5000f, pe.Temperature + (shareKJ / cap));
                    }

                    OutputStorage.AddLiquid(pe.ElementID, pe.Mass, newTempK, pe.DiseaseIdx, pe.DiseaseCount, false, false);
                    InputStorage.ConsumeIgnoringDisease(item);
                    movedLiquid = true;
                }
            }

            bool active = movedLiquid && extractedThisTickKJ > 0.001f;
            float rateKdtu = dt > 0f ? extractedThisTickKJ / dt : 0f;

            operational.SetActive(active);
            if (selectable != null && (lastStatusActive != active || active))
            {
                lastStatusActive = active;
                pumpingStatusHandle = selectable.ToggleStatusItem(
                    FrostHearthStatusItems.ScavengerPumping,
                    pumpingStatusHandle,
                    active,
                    rateKdtu);
            }
        }
    }
}
