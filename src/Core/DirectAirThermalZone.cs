using System.Collections.Generic;
using UnityEngine;
using FrostHearth.Strings;

namespace FrostHearth.Core
{
    /// <summary>
    /// High-efficiency, zero-GC 360° direct-to-air thermal zone radiator.
    /// Replaces vanilla DirectVolumeHeater (which dumps 8 kDTU/s into itself, cannot heat downward,
    /// and gets blocked by normal floors).
    /// - Injects 100% of heat directly into surrounding gas cells (no self-heating bottleneck)
    /// - True 360° circular BFS zone around CenterOffset
    /// - When PenetrateNormalTiles=true (Central Thermal Cores T1~T4), passes through constructed
    ///   normal interior floors/walls/doors while stopping at Insulated Tiles and unmined natural rock
    /// - Smoothly throttles per-tile injection to never overshoot TargetTempK
    /// - Strictly bounds SimMessages.ModifyEnergy calls per pulse via round-robin stride.
    /// </summary>
    public sealed class DirectAirThermalZone : KMonoBehaviour, ISim1000ms, IGameObjectEffectDescriptor
    {
        private struct CellEntry
        {
            public int Cell;
            public float Weight;
        }

        private static readonly Tag InsulationTileTag = new Tag(InsulationTileConfig.ID);
        private static readonly int[] DX = { 1, -1, 0, 0 };
        private static readonly int[] DY = { 0, 0, 1, -1 };

        [MyCmpGet] private Building building;

        [SerializeField] public int Radius = 5;
        [SerializeField] public float PowerKDTUPerSec = 45f;
        [SerializeField] public float TargetTempK = 303.15f;
        [SerializeField] public bool PenetrateNormalTiles;
        [SerializeField] public CellOffset CenterOffset = new CellOffset(0, 1);
        [SerializeField] public float PulseIntervalSec = 1.0f;
        [SerializeField] public int MaxCellsPerPulse = 48;

        public bool EnableEmission;

        private readonly List<CellEntry> cachedGasCells = new List<CellEntry>(128);
        private readonly List<int> coldIndices = new List<int>(128);
        private readonly List<float> coldScores = new List<float>(128);
        private readonly List<float> coldMaxKdtu = new List<float>(128);

        private int[] bfsQueue;
        private int[] bfsVisitedGen;
        private int bfsGen;
        private int gridDiameter;

        private float pulseAccum;
        private float rebuildAccum = 99f;
        private int roundRobinCursor;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            EnsureBuffers();
        }

        private void EnsureBuffers()
        {
            int r = Mathf.Clamp(Radius, 1, 28);
            int diam = r * 2 + 1;
            int total = diam * diam;
            if (bfsQueue == null || bfsQueue.Length < total)
            {
                gridDiameter = diam;
                bfsQueue = new int[total];
                bfsVisitedGen = new int[total];
                bfsGen = 0;
            }
        }

        public void Sim1000ms(float dt)
        {
            if (!EnableEmission || PowerKDTUPerSec <= 0.001f)
            {
                pulseAccum = 0f;
                return;
            }

            pulseAccum += dt;
            rebuildAccum += dt;

            float interval = Mathf.Max(0.5f, PulseIntervalSec);
            if (pulseAccum < interval)
                return;

            float effectiveDt = pulseAccum;
            pulseAccum = 0f;

            if (rebuildAccum >= 4.0f || cachedGasCells.Count == 0)
            {
                rebuildAccum = 0f;
                RebuildThermalZone();
            }

            if (cachedGasCells.Count == 0)
                return;

            DistributeHeat(PowerKDTUPerSec * effectiveDt);
        }

        private void RebuildThermalZone()
        {
            EnsureBuffers();
            cachedGasCells.Clear();

            int baseCell = Grid.PosToCell(this);
            if (!Grid.IsValidCell(baseCell))
                return;

            int originCell = Grid.IsCellOffsetValid(baseCell, CenterOffset)
                ? Grid.OffsetCell(baseCell, CenterOffset)
                : baseCell;

            if (!Grid.IsValidCell(originCell))
                originCell = baseCell;

            byte worldIdx = Grid.WorldIdx[originCell];
            int r = Mathf.Clamp(Radius, 1, 28);
            int rSq = r * r;
            int diam = gridDiameter;
            int half = r;

            bfsGen++;
            if (bfsGen >= int.MaxValue - 2)
            {
                System.Array.Clear(bfsVisitedGen, 0, bfsVisitedGen.Length);
                bfsGen = 1;
            }

            int originX = Grid.CellColumn(originCell);
            int originY = Grid.CellRow(originCell);

            int head = 0;
            int tail = 0;
            int centerIdx = half * diam + half;
            bfsVisitedGen[centerIdx] = bfsGen;
            bfsQueue[tail++] = centerIdx;

            // Also seed all occupied building cells so a solid/vacuum center cell can never block BFS
            if (building != null && building.PlacementCells != null)
            {
                var pCells = building.PlacementCells;
                for (int i = 0; i < pCells.Length; i++)
                {
                    int pc = pCells[i];
                    if (!Grid.IsValidCell(pc) || Grid.WorldIdx[pc] != worldIdx) continue;
                    int pdx = Grid.CellColumn(pc) - originX;
                    int pdy = Grid.CellRow(pc) - originY;
                    if (pdx * pdx + pdy * pdy > rSq) continue;
                    int plx = pdx + half;
                    int ply = pdy + half;
                    if (plx < 0 || plx >= diam || ply < 0 || ply >= diam) continue;
                    int pidx = ply * diam + plx;
                    if (bfsVisitedGen[pidx] != bfsGen)
                    {
                        bfsVisitedGen[pidx] = bfsGen;
                        bfsQueue[tail++] = pidx;
                    }
                }
            }

            while (head < tail)
            {
                int localIdx = bfsQueue[head++];
                int ly = localIdx / diam;
                int lx = localIdx - ly * diam;
                int dx = lx - half;
                int dy = ly - half;

                int cx = originX + dx;
                int cy = originY + dy;
                int cell = Grid.XYToCell(cx, cy);
                if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != worldIdx)
                    continue;

                if (!Grid.Solid[cell] && Grid.IsGas(cell) && Grid.Mass[cell] > 0.01f)
                {
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float weight = 1f / (1f + 0.08f * dist);
                    cachedGasCells.Add(new CellEntry { Cell = cell, Weight = weight });
                }

                for (int d = 0; d < 4; d++)
                {
                    int ndx = dx + DX[d];
                    int ndy = dy + DY[d];
                    if (ndx * ndx + ndy * ndy > rSq)
                        continue;

                    int nlx = ndx + half;
                    int nly = ndy + half;
                    if (nlx < 0 || nlx >= diam || nly < 0 || nly >= diam)
                        continue;

                    int nLocalIdx = nly * diam + nlx;
                    if (bfsVisitedGen[nLocalIdx] == bfsGen)
                        continue;

                    int nx = originX + ndx;
                    int ny = originY + ndy;
                    if (nx < 0 || ny < 0 || nx >= Grid.WidthInCells || ny >= Grid.HeightInCells)
                        continue;

                    int nCell = Grid.XYToCell(nx, ny);
                    if (!Grid.IsValidCell(nCell) || Grid.WorldIdx[nCell] != worldIdx)
                        continue;

                    if (!CanHeatPassThrough(nCell))
                        continue;

                    bfsVisitedGen[nLocalIdx] = bfsGen;
                    bfsQueue[tail++] = nLocalIdx;
                }
            }
        }

        private bool CanHeatPassThrough(int cell)
        {
            if (!Grid.Solid[cell])
                return true;

            if (!PenetrateNormalTiles)
                return false;

            return IsPassableConstructedTile(cell);
        }

        private static bool IsPassableConstructedTile(int cell)
        {
            // Central Thermal Cores penetrate constructed interior tiles/doors,
            // but are blocked by natural unmined rock/ice AND by Insulated Tiles!
            GameObject tileObj = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
            if (tileObj != null)
            {
                return tileObj.PrefabID() != InsulationTileTag;
            }

            GameObject bldgObj = Grid.Objects[cell, (int)ObjectLayer.Building];
            if (bldgObj != null && bldgObj.GetComponent<Door>() != null)
                return true;

            return false;
        }

        public static bool IsSolidCellBlocked(int cell)
        {
            return !Grid.IsValidCell(cell) || Grid.Solid[cell];
        }

        public static bool IsCoreCellBlocked(int cell)
        {
            if (!Grid.IsValidCell(cell))
                return true;
            if (!Grid.Solid[cell])
                return false;
            return !IsPassableConstructedTile(cell);
        }

        /// <summary>
        /// Attaches vanilla Campfire-grade warming aura (WarmthProvider + WarmingStation tag)
        /// and placement/selection range overlay (RangeVisualizer) matching this heater's radius.
        /// </summary>
        public static void AttachCampfireStandardWarmth(
            GameObject go,
            int radius,
            Vector2I originOffset,
            bool penetrateNormalTiles,
            bool includeWarmthProvider)
        {
            if (go == null)
                return;

            int r = Mathf.Clamp(radius, 2, 24);
            var min = new Vector2I(-r, -r);
            var max = new Vector2I(r, r);
            System.Func<int, bool> blockCb = penetrateNormalTiles
                ? (System.Func<int, bool>)IsCoreCellBlocked
                : IsSolidCellBlocked;

            var vis = go.AddOrGet<RangeVisualizer>();
            vis.OriginOffset = originOffset;
            vis.RangeMin = min;
            vis.RangeMax = max;
            vis.BlockingTileVisible = false;
            vis.TestLineOfSight = !penetrateNormalTiles;
            vis.BlockingCb = blockCb;

            if (includeWarmthProvider)
            {
                go.AddTag(RoomConstraints.ConstraintTags.WarmingStation);
                var warmth = go.AddOrGetDef<WarmthProvider.Def>();
                warmth.OriginOffset = originOffset;
                warmth.RangeMin = min;
                warmth.RangeMax = max;
                warmth.blockingCellCallback = blockCb;
            }
        }

        private void DistributeHeat(float totalBudgetKDTU)
        {
            coldIndices.Clear();
            coldScores.Clear();
            coldMaxKdtu.Clear();

            int count = cachedGasCells.Count;
            int maxCalls = Mathf.Max(8, MaxCellsPerPulse);
            int stride = count > maxCalls ? Mathf.Max(1, count / maxCalls) : 1;
            int startOffset = stride > 1 ? (roundRobinCursor++ % stride) : 0;

            float totalScore = 0f;

            for (int i = startOffset; i < count; i += stride)
            {
                var entry = cachedGasCells[i];
                int cell = entry.Cell;
                if (!Grid.IsValidCell(cell) || Grid.Solid[cell] || !Grid.IsGas(cell))
                    continue;

                float mass = Grid.Mass[cell];
                if (mass <= 0.01f)
                    continue;

                float temp = Grid.Temperature[cell];
                float deficitK = TargetTempK - temp;
                if (deficitK <= 0.15f)
                    continue;

                var elem = Grid.Element[cell];
                if (elem == null)
                    continue;

                float shc = Mathf.Max(0.1f, elem.specificHeatCapacity);
                // Exact kDTU needed to bring this gas cell to TargetTempK
                float maxKdtu = mass * shc * deficitK;
                if (maxKdtu <= 0.01f)
                    continue;

                float score = Mathf.Min(maxKdtu, 30f) * entry.Weight;
                coldIndices.Add(cell);
                coldScores.Add(score);
                coldMaxKdtu.Add(maxKdtu);
                totalScore += score;

                if (coldIndices.Count >= maxCalls)
                    break;
            }

            if (coldIndices.Count == 0 || totalScore <= 0.0001f)
                return;

            float maxTempLimit = TargetTempK + 2f;
            for (int i = 0; i < coldIndices.Count; i++)
            {
                float share = totalBudgetKDTU * (coldScores[i] / totalScore);
                float inject = Mathf.Min(share, coldMaxKdtu[i]);
                if (inject > 0.01f)
                {
                    SimMessages.ModifyEnergy(
                        coldIndices[i],
                        inject,
                        maxTempLimit,
                        SimMessages.EnergySourceID.HeatBulb);
                }
            }
        }

        public List<Descriptor> GetDescriptors(GameObject go)
        {
            var list = new List<Descriptor>(1);
            CollectDescriptors(go, list);
            return list;
        }

        public void CollectDescriptors(GameObject go, List<Descriptor> list)
        {
            if (list == null)
                return;

            float targetC = TargetTempK - 273.15f;
            string title = string.Format(
                (string)FrostHearthStrings.UI_TEXT.THERMAL_ZONE_DESC,
                PowerKDTUPerSec.ToString("0"),
                Radius,
                targetC.ToString("0"));
            string tooltip = PenetrateNormalTiles
                ? (string)FrostHearthStrings.UI_TEXT.THERMAL_ZONE_TOOLTIP_CORE
                : (string)FrostHearthStrings.UI_TEXT.THERMAL_ZONE_TOOLTIP_LOCAL;

            list.Add(new Descriptor(title, tooltip, Descriptor.DescriptorType.Effect));
        }
    }
}
