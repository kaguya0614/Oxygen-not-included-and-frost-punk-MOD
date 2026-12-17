using Klei.AI;
using KSerialization;
using UnityEngine;

namespace FrostHearth.Core
{
    /// <summary>
    /// Zero-equipment-slot-conflict pocket Thermal Stone carried by a Duplicant.
    /// Compatible with Fear the Darkness Headlamp Helmet, Warm Coat, and Atmo Suits.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PocketThermalStone : KMonoBehaviour, ISim1000ms
    {
        public const float WarmThresholdK = 293.15f; // 20°C
        private const float CoolingCoefficient = 0.0016f; // ~0.75 cycle from 65°C -> 20°C in -40°C Ceres

        [MyCmpGet] private Effects effects;

        [Serialize] private bool hasStone;
        [Serialize] private float stoneTempK = 273.15f;

        public bool HasStone => hasStone;
        public float StoneTempK => stoneTempK;
        public bool IsWarm => hasStone && stoneTempK >= WarmThresholdK;

        public void GiveStone(float tempK)
        {
            hasStone = true;
            stoneTempK = Mathf.Clamp(tempK, 200f, 360f);
            RefreshEffects();
        }

        public float RemoveStone()
        {
            float temp = stoneTempK;
            hasStone = false;
            stoneTempK = 273.15f;
            ClearEffects();
            return temp;
        }

        public void Sim1000ms(float dt)
        {
            if (!hasStone)
                return;

            int cell = Grid.PosToCell(this);
            if (Grid.IsValidCell(cell))
            {
                float ambientK = Grid.Temperature[cell];
                if (ambientK > 1f && stoneTempK > ambientK)
                {
                    float whiteoutMult = PlanetaryHeatDrainManager.IsWhiteoutActive ? 1.8f : 1.0f;
                    float delta = (stoneTempK - ambientK) * CoolingCoefficient * whiteoutMult * dt;
                    stoneTempK = Mathf.Max(ambientK, stoneTempK - delta);
                }
            }

            RefreshEffects();
        }

        private void RefreshEffects()
        {
            if (effects == null)
                return;

            if (!hasStone)
            {
                ClearEffects();
                return;
            }

            if (stoneTempK >= WarmThresholdK)
            {
                effects.Remove(FrostHearthEffects.ThermalStoneColdId);
                effects.Add(FrostHearthEffects.ThermalStoneWarmId, false);
                // Refresh DLC2 native frostbite immunity while stone stays warm
                if (Db.Get().effects.TryGet(ColdImmunityProvider.PROVIDED_IMMUNITY_EFFECT_NAME) != null)
                {
                    effects.Add(ColdImmunityProvider.PROVIDED_IMMUNITY_EFFECT_NAME, false);
                }
            }
            else
            {
                effects.Remove(FrostHearthEffects.ThermalStoneWarmId);
                effects.Add(FrostHearthEffects.ThermalStoneColdId, false);
            }
        }

        private void ClearEffects()
        {
            if (effects == null)
                return;
            effects.Remove(FrostHearthEffects.ThermalStoneWarmId);
            effects.Remove(FrostHearthEffects.ThermalStoneColdId);
        }
    }
}
