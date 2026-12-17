using Klei.AI;
using FrostHearth.Strings;

namespace FrostHearth.Core
{
    public static class FrostHearthEffects
    {
        public const string ToastyCoreId = "FrostHearth_ToastyCore";
        public const string ThermalStoneWarmId = "FrostHearth_ThermalStoneWarm";
        public const string ThermalStoneColdId = "FrostHearth_ThermalStoneCold";

        public static void Initialize()
        {
            var effects = Db.Get().effects;

            // 1. Toasty Core: 1-cycle morale + cold resistance buff from Communal Hearth
            var toasty = new Effect(
                id: ToastyCoreId,
                name: FrostHearthStrings.EFFECTS.TOASTY_CORE_NAME,
                description: FrostHearthStrings.EFFECTS.TOASTY_CORE_DESC,
                duration: 600f,
                show_in_ui: true,
                trigger_floating_text: true,
                is_bad: false);
            toasty.Add(new AttributeModifier("QualityOfLife", 2f, FrostHearthStrings.EFFECTS.TOASTY_CORE_NAME));
            toasty.Add(new AttributeModifier("ThermalConductivityBarrier", 0.008f, FrostHearthStrings.EFFECTS.TOASTY_CORE_NAME));
            effects.Add(toasty);

            // 2. Carrying Warm Thermal Stone (zero equipment slot conflict!)
            var warmStone = new Effect(
                id: ThermalStoneWarmId,
                name: FrostHearthStrings.EFFECTS.THERMAL_STONE_WARM_NAME,
                description: FrostHearthStrings.EFFECTS.THERMAL_STONE_WARM_DESC,
                duration: 12f,
                show_in_ui: true,
                trigger_floating_text: false,
                is_bad: false);
            warmStone.Add(new AttributeModifier("ThermalConductivityBarrier", 0.015f, FrostHearthStrings.EFFECTS.THERMAL_STONE_WARM_NAME));
            effects.Add(warmStone);

            // 3. Carrying Cooled Thermal Stone (reminder to swap at checkpoint)
            var coldStone = new Effect(
                id: ThermalStoneColdId,
                name: FrostHearthStrings.EFFECTS.THERMAL_STONE_COLD_NAME,
                description: FrostHearthStrings.EFFECTS.THERMAL_STONE_COLD_DESC,
                duration: 12f,
                show_in_ui: true,
                trigger_floating_text: false,
                is_bad: false);
            effects.Add(coldStone);
        }
    }
}
