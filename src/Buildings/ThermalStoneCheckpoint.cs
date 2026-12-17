using System;
using System.Collections.Generic;
using UnityEngine;
using FrostHearth.Core;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// Thermal Stone Checkpoint (1x2, rotatable FlipH):
    /// Performance-optimized: caches linked hearths via CommunalHearth.ActiveHearthsVersion (zero per-tick List alloc),
    /// throttles status updates to 1s, and early-exits minions not on the checkpoint floor.
    /// </summary>
    public sealed class ThermalStoneCheckpoint : KMonoBehaviour, ISim200ms
    {
        private const int HearthSearchRangeX = 8;
        private const int HearthSearchRangeY = 2;

        [MyCmpGet] private Rotatable rotatable;
        [MyCmpGet] private KBatchedAnimController kbac;
        [MyCmpGet] private KSelectable selectable;

        private readonly Dictionary<int, int> lastMinionX = new Dictionary<int, int>();
        private readonly List<CommunalHearth> cachedHearths = new List<CommunalHearth>(4);
        private readonly HearthPoolStatusData linkedStatusData = new HearthPoolStatusData();

        private int cpX;
        private int cpY;
        private int cachedHearthsVersion = -1;
        private float statusTimer;
        private bool lastHasHearth;
        private int lastReadyCount = -1;
        private int lastTotalCount = -1;
        private Guid linkedPoolHandle;
        private Guid noHearthHandle;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            int cpCell = Grid.PosToCell(this);
            if (Grid.IsValidCell(cpCell))
                Grid.CellToXY(cpCell, out cpX, out cpY);

            IceMelterHelper.ApplyTintSafe(kbac, Color.white);
            IceMelterHelper.PlayAnimSafe(kbac, true, "on", "off");
            RefreshNearbyHearths();
            UpdateStatusItems(force: true);
        }

        public void Sim200ms(float dt)
        {
            if (cachedHearthsVersion != CommunalHearth.ActiveHearthsVersion)
            {
                RefreshNearbyHearths();
                UpdateStatusItems(force: true);
            }

            statusTimer += dt;
            if (statusTimer >= 1.0f)
            {
                statusTimer = 0f;
                UpdateStatusItems(force: false);
            }

            if (cachedHearths.Count == 0)
                return;

            bool outwardIsRight = rotatable == null || !rotatable.IsRotated;
            var minions = Components.LiveMinionIdentities.Items;

            for (int i = 0; i < minions.Count; i++)
            {
                var minion = minions[i];
                if (minion == null) continue;

                int mCell = Grid.PosToCell(minion);
                if (!Grid.IsValidCell(mCell)) continue;
                Grid.CellToXY(mCell, out int mx, out int my);

                // Fast spatial reject before dictionary lookup
                if (Mathf.Abs(my - cpY) > 1 || Mathf.Abs(mx - cpX) > 3)
                {
                    int farId = minion.GetInstanceID();
                    if (lastMinionX.ContainsKey(farId))
                        lastMinionX[farId] = mx;
                    continue;
                }

                int id = minion.GetInstanceID();
                if (!lastMinionX.TryGetValue(id, out int prevX))
                {
                    lastMinionX[id] = mx;
                    continue;
                }

                if (prevX != mx)
                {
                    bool crossedRight = prevX <= cpX && mx > cpX;
                    bool crossedLeft = prevX >= cpX && mx < cpX;

                    if (crossedRight || crossedLeft)
                    {
                        bool goingOutward = (crossedRight && outwardIsRight) || (crossedLeft && !outwardIsRight);
                        HandleMinionCrossing(minion, goingOutward);
                    }
                    lastMinionX[id] = mx;
                }
            }
        }

        private void HandleMinionCrossing(MinionIdentity minion, bool goingOutward)
        {
            var pocket = minion.GetComponent<PocketThermalStone>();
            if (pocket == null)
                pocket = minion.gameObject.AddOrGet<PocketThermalStone>();

            if (goingOutward)
            {
                if (pocket.HasStone && pocket.StoneTempK >= 308.15f)
                    return;

                for (int i = 0; i < cachedHearths.Count; i++)
                {
                    var h = cachedHearths[i];
                    if (h != null && h.TryTakeHotStone(out float hotTempK))
                    {
                        if (pocket.HasStone)
                        {
                            float oldTemp = pocket.RemoveStone();
                            h.TryReturnStone(oldTemp);
                        }
                        pocket.GiveStone(hotTempK);
                        return;
                    }
                }
            }
            else
            {
                if (!pocket.HasStone)
                    return;

                for (int i = 0; i < cachedHearths.Count; i++)
                {
                    var h = cachedHearths[i];
                    if (h != null && h.TryReturnStone(pocket.StoneTempK))
                    {
                        pocket.RemoveStone();
                        return;
                    }
                }
            }
        }

        private void RefreshNearbyHearths()
        {
            cachedHearthsVersion = CommunalHearth.ActiveHearthsVersion;
            cachedHearths.Clear();

            var all = CommunalHearth.ActiveHearths;
            for (int i = 0; i < all.Count; i++)
            {
                var h = all[i];
                if (h == null) continue;
                int hCell = Grid.PosToCell(h);
                if (!Grid.IsValidCell(hCell)) continue;
                Grid.CellToXY(hCell, out int hx, out int hy);

                if (Mathf.Abs(hx - cpX) <= HearthSearchRangeX && Mathf.Abs(hy - cpY) <= HearthSearchRangeY)
                {
                    cachedHearths.Add(h);
                }
            }
        }

        private void UpdateStatusItems(bool force)
        {
            if (selectable == null)
                return;

            bool hasHearth = cachedHearths.Count > 0;
            if (force || lastHasHearth != hasHearth)
            {
                lastHasHearth = hasHearth;
                noHearthHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.CheckpointNoHearth, noHearthHandle, !hasHearth);
            }

            if (hasHearth)
            {
                int ready = 0;
                int total = 0;
                for (int i = 0; i < cachedHearths.Count; i++)
                {
                    var h = cachedHearths[i];
                    if (h == null) continue;
                    ready += h.ReadyHotStoneCount;
                    total += h.TotalStonesInPool;
                }

                if (force || lastReadyCount != ready || lastTotalCount != total)
                {
                    lastReadyCount = ready;
                    lastTotalCount = total;
                    linkedStatusData.ReadyCount = ready;
                    linkedStatusData.TotalCount = total;
                    linkedPoolHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.CheckpointLinkedPool, linkedPoolHandle, true, linkedStatusData);
                }
            }
            else if (force || lastReadyCount != -1)
            {
                lastReadyCount = -1;
                lastTotalCount = -1;
                linkedPoolHandle = selectable.ToggleStatusItem(FrostHearthStatusItems.CheckpointLinkedPool, linkedPoolHandle, false);
            }
        }
    }
}
