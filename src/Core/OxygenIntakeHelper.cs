using System.Collections.Generic;
using UnityEngine;
using FrostHearth.Config;

namespace FrostHearth.Core
{
    /// <summary>
    /// Universal helper for adding an optional piped Oxygen gas intake (ConduitSecondaryInput)
    /// to any combustion building without breaking existing primary conduits or causing
    /// "pipe disconnected" warnings when left unconnected.
    /// Priority: Piped Oxygen buffer first -> O(1) cached ambient O2 cell -> radius scan fallback.
    /// Zero per-tick heap allocations.
    /// </summary>
    public static class OxygenIntakeHelper
    {
        public static readonly Tag OxygenTag = SimHashes.Oxygen.CreateTag();
        public const float PipeBufferCapacityKg = 2.0f;

        public static CellOffset PickSafeGasInputOffset(BuildingDef def, CellOffset? preferred = null)
        {
            if (def == null)
                return preferred ?? new CellOffset(0, 0);

            bool Conflicts(CellOffset c)
            {
                if (def.InputConduitType == ConduitType.Gas && def.UtilityInputOffset == c)
                    return true;
                if (def.OutputConduitType == ConduitType.Gas && def.UtilityOutputOffset == c)
                    return true;
                return false;
            }

            if (preferred.HasValue && !Conflicts(preferred.Value))
                return preferred.Value;

            if (def.PlacementOffsets != null && def.PlacementOffsets.Length > 0)
            {
                foreach (var off in def.PlacementOffsets)
                {
                    if (!Conflicts(off))
                        return off;
                }
            }

            return new CellOffset(0, 0);
        }

        public static ConduitSecondaryInput AttachSecondaryPortOnly(GameObject go, CellOffset offset)
        {
            if (go == null)
                return null;

            var existing = go.GetComponents<ConduitSecondaryInput>();
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    var inp = existing[i];
                    if (inp != null && inp.portInfo != null && inp.portInfo.conduitType == ConduitType.Gas)
                        return inp;
                }
            }

            var secIn = go.AddComponent<ConduitSecondaryInput>();
            secIn.portInfo = new ConduitPortInfo(ConduitType.Gas, offset);
            go.AddOrGet<BuildingCellVisualizer>();
            return secIn;
        }

        public static Storage AttachFullOxygenPipeIntake(GameObject go, CellOffset offset)
        {
            if (go == null)
                return null;

            var existingStorage = FindOxygenPipeStorage(go);
            if (existingStorage != null)
                return existingStorage;

            var secIn = AttachSecondaryPortOnly(go, offset);

            var o2Storage = go.AddComponent<Storage>();
            o2Storage.capacityKg = PipeBufferCapacityKg;
            o2Storage.showInUI = true;
            o2Storage.allowItemRemoval = false;
            o2Storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);
            o2Storage.storageFilters = new List<Tag> { OxygenTag };

            var consumer = go.AddComponent<ConduitConsumer>();
            consumer.conduitType = ConduitType.Gas;
            consumer.useSecondaryInput = true;
            consumer.targetSecondaryInput = secIn;
            consumer.capacityTag = OxygenTag;
            consumer.capacityKG = PipeBufferCapacityKg;
            consumer.consumptionRate = 1.0f;
            consumer.storage = o2Storage;
            consumer.alwaysConsume = true;
            consumer.forceAlwaysSatisfied = true;
            consumer.wrongElementResult = ConduitConsumer.WrongElementResult.Dump;

            return o2Storage;
        }

        public static Storage FindOxygenPipeStorage(GameObject go)
        {
            if (go == null)
                return null;

            var consumers = go.GetComponents<ConduitConsumer>();
            if (consumers == null)
                return null;

            for (int i = 0; i < consumers.Length; i++)
            {
                var c = consumers[i];
                if (c != null && c.useSecondaryInput && c.conduitType == ConduitType.Gas && c.capacityTag == OxygenTag && c.storage != null)
                    return c.storage;
            }
            return null;
        }

        /// <summary>
        /// Checks Oxygen availability with O(1) fast-path:
        /// 1) Piped O2 buffer
        /// 2) Cached ambient O2 cell (avoids 25-49 tile scan on ~95% of ticks)
        /// 3) Radius scan fallback only when cached cell runs low
        /// </summary>
        public static bool CheckOxygenAvailability(
            GameObject go,
            Storage o2PipeStorage,
            CellOffset sampleOffset,
            float sampleRadius,
            float neededMassKg,
            ref int cachedAmbientCell,
            out int ambientCell)
        {
            if (o2PipeStorage != null && o2PipeStorage.GetAmountAvailable(OxygenTag) >= Mathf.Max(0.0005f, neededMassKg))
            {
                ambientCell = Grid.InvalidCell;
                return true;
            }

            float minPressure = FrostHearthOptions.Instance.MinimumOxygenPressureKg;

            // O(1) fast-path check on previously known Oxygen cell
            if (Grid.IsValidCell(cachedAmbientCell) && !Grid.Solid[cachedAmbientCell])
            {
                Element el = Grid.Element[cachedAmbientCell];
                if (el != null && el.id == SimHashes.Oxygen && Grid.Mass[cachedAmbientCell] >= minPressure)
                {
                    ambientCell = cachedAmbientCell;
                    return true;
                }
            }

            // Fallback radius scan only when cached cell is depleted or changed element
            ambientCell = FindBestAmbientOxygenCell(go, sampleOffset, sampleRadius, minPressure);
            cachedAmbientCell = ambientCell;
            return Grid.IsValidCell(ambientCell);
        }

        public static bool ConsumeOxygenWithFallback(
            Storage o2PipeStorage,
            int ambientCell,
            float sampleRadius,
            float neededMassKg)
        {
            if (neededMassKg <= 0f)
                return true;

            float remaining = neededMassKg;
            if (o2PipeStorage != null)
            {
                float pipedAvail = o2PipeStorage.GetAmountAvailable(OxygenTag);
                if (pipedAvail > 0.0001f)
                {
                    float fromPipe = Mathf.Min(pipedAvail, remaining);
                    o2PipeStorage.ConsumeIgnoringDisease(OxygenTag, fromPipe);
                    remaining -= fromPipe;
                }
            }

            if (remaining <= 0.0001f)
                return true;

            if (Grid.IsValidCell(ambientCell))
            {
                SimMessages.ConsumeMass(
                    ambientCell,
                    SimHashes.Oxygen,
                    remaining,
                    (byte)Mathf.Clamp(Mathf.RoundToInt(sampleRadius), 1, 4),
                    -1);
            }

            return false;
        }

        public static int FindBestAmbientOxygenCell(GameObject go, CellOffset sampleOffset, float sampleRadius, float minPressure)
        {
            int bestCell = Grid.InvalidCell;
            float bestMass = 0f;
            int baseCell = Grid.OffsetCell(Grid.PosToCell(go), sampleOffset);
            if (!Grid.IsValidCell(baseCell))
                baseCell = Grid.PosToCell(go);

            int r = Mathf.Max(1, Mathf.RoundToInt(sampleRadius));
            int r2 = r * r + 1;
            Grid.CellToXY(baseCell, out int cx, out int cy);

            for (int dy = -r; dy <= r; dy++)
            {
                int dy2 = dy * dy;
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy2 > r2)
                        continue;
                    int cell = Grid.XYToCell(cx + dx, cy + dy);
                    if (!Grid.IsValidCell(cell) || Grid.Solid[cell])
                        continue;

                    Element el = Grid.Element[cell];
                    if (el != null && el.id == SimHashes.Oxygen)
                    {
                        float mass = Grid.Mass[cell];
                        if (mass >= minPressure && mass > bestMass)
                        {
                            bestMass = mass;
                            bestCell = cell;
                        }
                    }
                }
            }

            return bestCell;
        }
    }
}
