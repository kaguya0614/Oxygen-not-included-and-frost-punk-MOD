using System.Collections.Generic;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Strings;

namespace FrostHearth.Core
{
    /// <summary>
    /// Frostpunk Planetary Radiative Heat Loss & Polar Whiteout Manager:
    /// - Runs on ISim4000ms (once every 4 seconds) with strict planetary call budget (<= 96 ModifyEnergy calls/4s = <= 24/s total!)
    /// - Only cools colonized player rooms (cavity.buildings.Count > 0) warmer than PlanetaryColdFloorC (-40°C default)
    /// - Properly rewards Insulated Tiles (up to 75% default reduction) + Drywall/Backwall (+10% bonus), capped at 88%
    ///   so Insulated Tiles dramatically cut fuel usage while still keeping a Central Thermal Core essential!
    /// - Optional periodic Polar Whiteout storms (2.2x heat drain + colony notification).
    /// </summary>
    public sealed class PlanetaryHeatDrainManager : KMonoBehaviour, ISim4000ms
    {
        private struct CachedRoomInsulation
        {
            public float HeatLossFactor; // 1.0 = uninsulated, 0.12~0.25 = heavily insulated
            public int NextRefreshTick;
        }

        private const float BaseNewtonianCoeff = 0.0022f; // Balanced: ~13.5 kDTU/s per 100 uninsulated tiles @ 22°C; ~1.6-3.4 kDTU/s insulated
        private const float WhiteoutHeatMultiplier = 2.2f;
        private const float MaxTempDropPerTickK = 4.0f;
        private const int MaxPlanetaryCallsPerTick = 96;
        private const int MaxSamplesPerRoom = 12;
        private const int MaxRoomCellsEligible = 2400;

        private static readonly Tag InsulationTileTag = new Tag(InsulationTileConfig.ID);
        private static readonly int[] NeighborDX = { 1, -1, 0, 0 };
        private static readonly int[] NeighborDY = { 0, 0, 1, -1 };

        public static PlanetaryHeatDrainManager Instance { get; private set; }
        public static bool IsWhiteoutActive { get; private set; }

        private readonly Dictionary<int, CachedRoomInsulation> insulationCache = new Dictionary<int, CachedRoomInsulation>(64);
        private int tickCounter;
        private int roomCursor;
        private Notification activeWhiteoutNotification;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Instance = this;
        }

        protected override void OnCleanUp()
        {
            if (Instance == this) Instance = null;
            ClearWhiteoutNotification();
            IsWhiteoutActive = false;
            insulationCache.Clear();
            base.OnCleanUp();
        }

        /// <summary>
        /// Returns the cached Insulated Tile + Backwall heat-loss reduction percentage (0..88) for the room at cell.
        /// </summary>
        public static int GetRoomInsulationPercent(int cell)
        {
            var opts = FrostHearthOptions.Instance;
            if (opts == null || !opts.EnablePlanetaryHeatLoss || !Grid.IsValidCell(cell))
                return 0;

            var game = Game.Instance;
            if (game == null || game.roomProber == null)
                return 0;

            CavityInfo cavity = game.roomProber.GetCavityForCell(cell);
            if (cavity == null || cavity.cells == null || cavity.cells.Count == 0 || cavity.cells.Count > MaxRoomCellsEligible)
                return 0;

            float maxTileReduction = Mathf.Clamp(opts.InsulatedTileReductionPercent / 100f, 0.1f, 0.85f);
            float lossFactor = Instance != null
                ? Instance.GetOrComputeHeatLossFactor(cavity, maxTileReduction)
                : ComputeHeatLossFactor(cavity, maxTileReduction);

            return Mathf.Clamp(Mathf.RoundToInt((1f - lossFactor) * 100f), 0, 88);
        }

        /// <summary>
        /// Returns whether a Polar Whiteout is currently active and how many cycles remain (either until end or until next storm).
        /// </summary>
        public static bool GetWhiteoutForecast(out bool isActive, out int cyclesRemaining)
        {
            isActive = false;
            cyclesRemaining = 0;

            var opts = FrostHearthOptions.Instance;
            if (opts == null || !opts.EnablePlanetaryHeatLoss || !opts.EnablePolarWhiteout || GameClock.Instance == null)
                return false;

            int cycle = GameClock.Instance.GetCycle() + 1;
            int interval = Mathf.Max(5, opts.WhiteoutIntervalCycles);
            int duration = Mathf.Clamp(opts.WhiteoutDurationCycles, 1, interval - 1);

            if (cycle < interval)
            {
                isActive = false;
                cyclesRemaining = interval - cycle;
                return true;
            }

            int phase = (cycle - interval) % interval;
            if (phase < duration)
            {
                isActive = true;
                cyclesRemaining = duration - phase;
            }
            else
            {
                isActive = false;
                cyclesRemaining = interval - phase;
            }
            return true;
        }

        public void Sim4000ms(float dt)
        {
            var opts = FrostHearthOptions.Instance;
            if (opts == null || !opts.EnablePlanetaryHeatLoss)
            {
                if (IsWhiteoutActive)
                {
                    IsWhiteoutActive = false;
                    ClearWhiteoutNotification();
                }
                return;
            }

            tickCounter++;
            UpdateWhiteoutState(opts);

            var game = Game.Instance;
            if (game == null || game.roomProber == null || game.roomProber.rooms == null)
                return;

            var rooms = game.roomProber.rooms;
            int roomCount = rooms.Count;
            if (roomCount == 0)
                return;

            float coldFloorK = Mathf.Clamp(opts.PlanetaryColdFloorC + 273.15f, 150f, 273.15f);
            // Gentle early-game ramp (Cycles 1-10: 25% -> 100%) so Day 1 Ceres isn't punished before Insulated Tiles are researched
            int cycle = GameClock.Instance != null ? GameClock.Instance.GetCycle() + 1 : 10;
            float earlyRamp = cycle >= 10 ? 1.0f : Mathf.Lerp(0.25f, 1.0f, (cycle - 1) / 9f);
            float globalMult = opts.PlanetaryHeatLossMultiplier * earlyRamp * (IsWhiteoutActive ? WhiteoutHeatMultiplier : 1.0f);
            float maxTileReduction = Mathf.Clamp(opts.InsulatedTileReductionPercent / 100f, 0.1f, 0.85f);

            int callsUsed = 0;
            int roomsProcessed = 0;
            int startIdx = roomCursor % roomCount;

            while (roomsProcessed < roomCount && callsUsed < MaxPlanetaryCallsPerTick)
            {
                int idx = (startIdx + roomsProcessed) % roomCount;
                roomsProcessed++;

                Room room = rooms[idx];
                if (room == null) continue;
                CavityInfo cavity = room.cavity;
                if (cavity == null || cavity.cells == null) continue;

                // Only cool colonized rooms with player buildings (ignores untouched wild caverns!)
                if (cavity.buildings == null || cavity.buildings.Count == 0)
                    continue;

                int cellCount = cavity.cells.Count;
                if (cellCount <= 0 || cellCount > MaxRoomCellsEligible)
                    continue;

                float lossFactor = GetOrComputeHeatLossFactor(cavity, maxTileReduction);
                int samples = Mathf.Min(cellCount, Mathf.Min(MaxSamplesPerRoom, MaxPlanetaryCallsPerTick - callsUsed));
                if (samples <= 0)
                    break;

                // Rotating stride across room cells so every tile cools evenly over consecutive 4s ticks
                float stride = (float)cellCount / samples;
                float weight = stride; // Each sampled cell represents 'weight' cells of heat loss
                int phaseOffset = tickCounter % Mathf.Max(1, Mathf.FloorToInt(stride));

                for (int s = 0; s < samples; s++)
                {
                    int listIdx = ((int)(s * stride) + phaseOffset) % cellCount;
                    int cell = cavity.cells[listIdx];
                    if (!Grid.IsValidCell(cell) || Grid.Solid[cell])
                        continue;

                    float mass = Grid.Mass[cell];
                    if (mass < 0.05f)
                        continue;

                    float tempK = Grid.Temperature[cell];
                    float deltaT = tempK - coldFloorK;
                    if (deltaT <= 0.5f)
                        continue;

                    Element elem = Grid.Element[cell];
                    if (elem == null || !elem.IsGas)
                        continue;

                    float shc = Mathf.Max(0.1f, elem.specificHeatCapacity);
                    float rawRemoveKJ = BaseNewtonianCoeff * deltaT * lossFactor * globalMult * dt * weight;

                    // Clamp so no single sampled cell plunges more than MaxTempDropPerTickK in one 4s pulse
                    float maxSafeKJ = mass * shc * Mathf.Min(deltaT, MaxTempDropPerTickK);
                    float removeKJ = Mathf.Min(rawRemoveKJ, maxSafeKJ);

                    if (removeKJ > 0.005f)
                    {
                        SimMessages.ModifyEnergy(cell, -removeKJ, coldFloorK, SimMessages.EnergySourceID.StructureTemperature);
                        callsUsed++;
                    }
                }
            }

            roomCursor = (startIdx + roomsProcessed) % roomCount;

            // Periodic cleanup of stale cache entries
            if ((tickCounter & 31) == 0 && insulationCache.Count > 256)
            {
                insulationCache.Clear();
            }
        }

        private float GetOrComputeHeatLossFactor(CavityInfo cavity, float maxTileReduction)
        {
            int key = cavity.handle.index;
            if (!cavity.dirty && insulationCache.TryGetValue(key, out var cached) && tickCounter < cached.NextRefreshTick)
            {
                return cached.HeatLossFactor;
            }

            float lossFactor = ComputeHeatLossFactor(cavity, maxTileReduction);
            insulationCache[key] = new CachedRoomInsulation
            {
                HeatLossFactor = lossFactor,
                NextRefreshTick = tickCounter + 8 // Refresh insulation envelope every ~32 seconds
            };
            return lossFactor;
        }

        /// <summary>
        /// Samples perimeter solid tiles and backwalls of the room to measure real Insulated Tile coverage.
        /// Full Insulated Tile enclosure reduces heat loss by InsulatedTileReductionPercent (default 75%),
        /// and Drywall/Backwall adds up to +10% bonus (capped at 88% max reduction so Thermal Core stays needed).
        /// </summary>
        private static float ComputeHeatLossFactor(CavityInfo cavity, float maxTileReduction)
        {
            var cells = cavity.cells;
            int n = cells.Count;
            int step = Mathf.Max(1, n / 40); // Sample up to ~40 cells per room (ultra fast)

            float totalBoundary = 0f;
            float insulatedBoundary = 0f;
            int backwallChecked = 0;
            int backwallCount = 0;

            for (int i = 0; i < n; i += step)
            {
                int cell = cells[i];
                if (!Grid.IsValidCell(cell)) continue;

                backwallChecked++;
                if (Grid.Objects[cell, (int)ObjectLayer.Backwall] != null)
                    backwallCount++;

                Grid.CellToXY(cell, out int cx, out int cy);
                for (int d = 0; d < 4; d++)
                {
                    int adj = Grid.XYToCell(cx + NeighborDX[d], cy + NeighborDY[d]);
                    if (!Grid.IsValidCell(adj)) continue;

                    // Check if adjacent cell is a boundary (solid tile OR airlock/door)
                    var foundation = Grid.Objects[adj, (int)ObjectLayer.FoundationTile];
                    if (foundation != null)
                    {
                        totalBoundary += 1f;
                        var kpid = foundation.GetComponent<KPrefabID>();
                        if (kpid != null && kpid.PrefabTag == InsulationTileTag)
                        {
                            insulatedBoundary += 1f;
                        }
                        continue;
                    }

                    if (Grid.Solid[adj])
                    {
                        // Natural rock or non-foundation solid wall -> uninsulated boundary
                        totalBoundary += 1f;
                        continue;
                    }

                    // Check if adjacent cell is a Door (counts as partial 0.75 insulated boundary so doors don't punish insulated rooms)
                    var bldg = Grid.Objects[adj, (int)ObjectLayer.Building];
                    if (bldg != null && bldg.GetComponent<Door>() != null)
                    {
                        totalBoundary += 1f;
                        insulatedBoundary += 0.75f;
                    }
                }
            }

            float tileCoverage = totalBoundary > 0.5f ? Mathf.Clamp01(insulatedBoundary / totalBoundary) : 0f;
            float backwallRatio = backwallChecked > 0 ? (float)backwallCount / backwallChecked : 0f;
            float totalReduction = Mathf.Clamp(tileCoverage * maxTileReduction + backwallRatio * 0.10f, 0f, 0.88f);
            return 1f - totalReduction;
        }

        private void UpdateWhiteoutState(FrostHearthOptions opts)
        {
            if (!opts.EnablePolarWhiteout || GameClock.Instance == null)
            {
                if (IsWhiteoutActive)
                {
                    IsWhiteoutActive = false;
                    ClearWhiteoutNotification();
                }
                return;
            }

            int cycle = GameClock.Instance.GetCycle() + 1; // 1-indexed player-facing cycle
            int interval = Mathf.Max(5, opts.WhiteoutIntervalCycles);
            int duration = Mathf.Clamp(opts.WhiteoutDurationCycles, 1, interval - 1);

            bool shouldBeActive = cycle >= interval && ((cycle - interval) % interval) < duration;
            if (shouldBeActive != IsWhiteoutActive)
            {
                IsWhiteoutActive = shouldBeActive;
                if (IsWhiteoutActive)
                    ShowWhiteoutNotification();
                else
                    ClearWhiteoutNotification();
            }
        }

        private void ShowWhiteoutNotification()
        {
            ClearWhiteoutNotification();
            if (NotificationScreen.Instance == null)
                return;

            activeWhiteoutNotification = new Notification(
                title: FrostHearthStrings.UI_TEXT.WHITEOUT_ALERT_TITLE,
                type: NotificationType.Bad,
                tooltip: (list, data) => FrostHearthStrings.UI_TEXT.WHITEOUT_ALERT_TOOLTIP,
                expires: false,
                clear_on_click: false);
            NotificationScreen.Instance.AddNotification(activeWhiteoutNotification);
        }

        private void ClearWhiteoutNotification()
        {
            if (activeWhiteoutNotification != null && NotificationScreen.Instance != null)
            {
                NotificationScreen.Instance.RemoveNotification(activeWhiteoutNotification);
            }
            activeWhiteoutNotification = null;
        }
    }
}
