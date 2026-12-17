using STRINGS;

namespace FrostHearth.Strings
{
    public static class FrostHearthStrings
    {
        public static class BUILDINGS
        {
            public static class PREFABS
            {
                public static class FROSTHEARTH_EXPEDITIONBRAZIER
                {
                    public static LocString NAME = UI.FormatAsLink("Expedition Brazier", "FROSTHEARTH_EXPEDITIONBRAZIER");
                    public static LocString DESC = "A rugged off-grid fire pit built for pushing into frozen, pitch-black tunnels. Burns Wood, Coal, or Tallow using surrounding Oxygen.";
                    public static LocString EFFECT = "Consumes selected solid fuel and ambient " + UI.FormatAsLink("Oxygen", "OXYGEN") + " to radiate local warmth and cast a protective circle of light, emitting " + UI.FormatAsLink("Carbon Dioxide", "CARBONDIOXIDE") + ".\n\nIf surrounding Oxygen runs dry, the flame suffocates and must be manually relit by a Duplicant.";
                }

                public static class FROSTHEARTH_ICEMELTERT0
                {
                    public static LocString NAME = UI.FormatAsLink("Crude Ice Melter (T0)", "FROSTHEARTH_ICEMELTERT0");
                    public static LocString DESC = "A primitive wood- or coal-fired cauldron for melting dug-up Ceres ice directly into liquid pipes without electricity.";
                    public static LocString EFFECT = "Burns Wood or Coal with ambient " + UI.FormatAsLink("Oxygen", "OXYGEN") + " to melt filtered solid ice (1.5 kg/s) into piped liquid output, casting small firelight while active.\n\nOutputs chilly liquid near freezing; uninsulated pipes may burst. Suffocates without Oxygen and requires manual relighting.";
                }

                public static class FROSTHEARTH_ICEMELTERT1
                {
                    public static LocString NAME = UI.FormatAsLink("Combustion Ice Melter (T1)", "FROSTHEARTH_ICEMELTERT1");
                    public static LocString DESC = "A reinforced combustion furnace with larger ice capacity, automation control, and faster melting for growing colonies.";
                    public static LocString EFFECT = "Burns Wood, Coal, or Tallow with ambient " + UI.FormatAsLink("Oxygen", "OXYGEN") + " to melt filtered solid ice (3.5 kg/s) into piped liquid output, casting 3-tile firelight while active.\n\nRequires manual relighting if Oxygen or fuel runs out.";
                }

                public static class FROSTHEARTH_ICEMELTERT2
                {
                    public static LocString NAME = UI.FormatAsLink("Electric Ice Melter (T2)", "FROSTHEARTH_ICEMELTERT2");
                    public static LocString DESC = "An enclosed resistive heating chamber that melts ice cleanly using electricity — no Oxygen consumption or exhaust gas.";
                    public static LocString EFFECT = "Consumes 360 W power to melt filtered solid ice (5.0 kg/s) directly into liquid pipes. Safe for sealed cold vaults; does not emit open-flame light.";
                }

                public static class FROSTHEARTH_ICEMELTERT3
                {
                    public static LocString NAME = UI.FormatAsLink("Waste-Heat Ice Melter (T3)", "FROSTHEARTH_ICEMELTERT3");
                    public static LocString DESC = "An energy-conserving heat exchanger that harnesses hot liquid from Thermal Scavengers or heating loops to melt mountains of ice on minimal power.";
                    public static LocString EFFECT = "Uses only 90 W power and extracts heat from an incoming hot liquid pipe (returning cooled liquid via its secondary output) to melt up to 8.0 kg/s of filtered ice.";
                }

                public static class FROSTHEARTH_ICEMELTERT4
                {
                    public static LocString NAME = UI.FormatAsLink("Arc Ice Melter Core (T4)", "FROSTHEARTH_ICEMELTERT4");
                    public static LocString DESC = "An industrial high-energy arc melter fed directly by Conveyor Rails with full-pipe output and precision temperature control.";
                    public static LocString EFFECT = "Accepts ice via Conveyor Rail or Duplicants, melting up to 10.0 kg/s (full liquid pipe) at a player-configured target temperature (5°C to 40°C).";
                }

                public static class FROSTHEARTH_THERMALCORET1
                {
                    public static LocString NAME = UI.FormatAsLink("Solid Thermal Core (T1)", "FROSTHEARTH_THERMALCORET1");
                    public static LocString DESC = "The towering solid-fuel heart of a frozen colony, radiating direct 360° air warmth through interior floors and casting bright light.";
                    public static LocString EFFECT = "Burns Wood or Coal with " + UI.FormatAsLink("Oxygen", "OXYGEN") + " (piped O2 priority, ambient fallback) to directly heat air at 140 kDTU/s across a 10-tile 360° zone (up to 28°C, penetrates normal floors, stops at Insulated Tiles) and cast 9-tile light. Requires manual relight if extinguished.";
                }

                public static class FROSTHEARTH_THERMALCORET2
                {
                    public static LocString NAME = UI.FormatAsLink("Gas Thermal Core (T2)", "FROSTHEARTH_THERMALCORET2");
                    public static LocString DESC = "A refined piped-gas colony heart capable of burning Natural Gas or clean Hydrogen for expansive direct-air warmth and light.";
                    public static LocString EFFECT = "Burns piped Natural Gas (CO2+Water) or Hydrogen (clean Steam) with " + UI.FormatAsLink("Oxygen", "OXYGEN") + " to directly heat air at 260 kDTU/s across a 14-tile 360° zone (up to 30°C, penetrates normal floors, stops at Insulated Tiles) and cast 12-tile light. Requires manual relight if extinguished.";
                }

                public static class FROSTHEARTH_THERMALCORET3
                {
                    public static LocString NAME = UI.FormatAsLink("Liquid-Fuel Thermal Core (T3)", "FROSTHEARTH_THERMALCORET3");
                    public static LocString DESC = "A heavy-duty industrial colony core powered by piped Petroleum or Ethanol, built to keep sprawling multi-floor bases warm through brutal Polar Whiteouts.";
                    public static LocString EFFECT = "Burns piped " + UI.FormatAsLink("Petroleum", "PETROLEUM") + " or " + UI.FormatAsLink("Ethanol", "ETHANOL") + " with " + UI.FormatAsLink("Oxygen", "OXYGEN") + " (100% mass conserved) to directly heat air at 450 kDTU/s across an 18-tile 360° zone (up to 32°C, penetrates normal floors, stops at Insulated Tiles) and cast 16-tile light (2600 Lux). Requires manual relight if extinguished.";
                }

                public static class FROSTHEARTH_THERMALCORET4
                {
                    public static LocString NAME = UI.FormatAsLink("Aurora Superconducting Core (T4)", "FROSTHEARTH_THERMALCORET4");
                    public static LocString DESC = "The ultimate Frost Hearth monument — switchable between zero-emission Pure Arc Electric heating (1200 W) and ultra-clean Hydrogen-Oxygen Superburn.";
                    public static LocString EFFECT = "Directly heats air at 750 kDTU/s across a massive 24-tile 360° zone (up to 34°C, penetrates normal floors, stops at Insulated Tiles) and casts a 22-tile aurora light (3500 Lux).\n\nSwitchable between 1200 W Pure Electric (0 O2, 0 exhaust) or 120 W + Hydrogen/O2 Superburn (100% mass-conserved clean Steam).";
                }

                public static class FROSTHEARTH_HYDRONICRADIATOR
                {
                    public static LocString NAME = UI.FormatAsLink("Hydronic Radiator", "FROSTHEARTH_HYDRONICRADIATOR");
                    public static LocString DESC = "A hardcore liquid-fed radiator column with no built-in thermostat. Distributes boiler or scavenged waste heat across rooms.";
                    public static LocString EFFECT = "Unconditionally transfers heat from piped liquid to surrounding air (energy-conserving). Glows with anti-darkness red light (3 tiles) while >= 50°C; stagnant or cold liquid will extinguish the glow and risk freezing pipes.";
                }

                public static class FROSTHEARTH_STEAMRADIATOR
                {
                    public static LocString NAME = UI.FormatAsLink("Steam Radiator", "FROSTHEARTH_STEAMRADIATOR");
                    public static LocString DESC = "A hardcore high-temperature gas/steam radiator column with no built-in thermostat.";
                    public static LocString EFFECT = "Unconditionally transfers heat from piped hot gas or steam to surrounding air. Glows with anti-darkness red light (4 tiles) while >= 110°C; cooling below condensation point extinguishes the glow and risks pipe bursts.";
                }

                public static class FROSTHEARTH_THERMALSCAVENGER
                {
                    public static LocString NAME = UI.FormatAsLink("Industrial Thermal Scavenger", "FROSTHEARTH_THERMALSCAVENGER");
                    public static LocString DESC = "A backwall heat-pump exchanger designed to be mounted directly behind generators, transformers, and batteries.";
                    public static LocString EFFECT = "Uses 120 W to strictly transfer waste heat (up to 40 kDTU/s) from overlapping buildings and ambient gas into piped liquid.\n\nCools its surroundings down to -60°C (capable of liquefying/freezing CO2 into Dry Ice) and has no anti-boiling protection on its liquid pipe.";
                }

                public static class FROSTHEARTH_COMMUNALHEARTH
                {
                    public static LocString NAME = UI.FormatAsLink("Communal Hearth & Stone Pool", "FROSTHEARTH_COMMUNALHEARTH");
                    public static LocString DESC = "A cozy gathering hearth that boosts Duplicant morale and bakes a shared pool of portable Thermal Stones.";
                    public static LocString EFFECT = "Burns Wood or Coal with ambient " + UI.FormatAsLink("Oxygen", "OXYGEN") + ", casting 5-tile campfire light and granting nearby Duplicants 'Toasty Core' (+2 Morale, Frostbite resistance).\n\nBakes up to 6 shared Thermal Stones (50 kg raw rock each) to 65°C for nearby Thermal Stone Checkpoints.";
                }

                public static class FROSTHEARTH_THERMALSTONECHECKPOINT
                {
                    public static LocString NAME = UI.FormatAsLink("Thermal Stone Checkpoint", "FROSTHEARTH_THERMALSTONECHECKPOINT");
                    public static LocString DESC = "A non-blocking checkpoint that pairs with nearby Communal Hearths (and sits cleanly beside Headlamp Checkpoints).";
                    public static LocString EFFECT = "Duplicants passing outward automatically pocket a hot Thermal Stone (>= 45°C) from a nearby Communal Hearth Pool without occupying Helmet, Coat, or Suit slots.\n\nReturning Duplicants drop their stone back into the Pool to reheat. Never blocks pathing when empty.";
                }

                public static class FROSTHEARTH_SEARCHLIGHTT1
                {
                    public static LocString NAME = UI.FormatAsLink("Searchlight Mk.I (10 Tiles)", "FROSTHEARTH_SEARCHLIGHTT1");
                    public static LocString DESC = "A directional electric spotlight that mounts on floors, walls, or ceilings and projects a focused 4×10 rectangular beam.";
                    public static LocString EFFECT = "Consumes 20 W to cast a 4-tile-wide, 10-tile-long directional beam (1800 Lux). Press O while placing or use the side screen to aim Up, Down, Left, or Right. Supports automation control.";
                }

                public static class FROSTHEARTH_SEARCHLIGHTT2
                {
                    public static LocString NAME = UI.FormatAsLink("Searchlight Mk.II (20 Tiles)", "FROSTHEARTH_SEARCHLIGHTT2");
                    public static LocString DESC = "An upgraded high-output directional searchlight projecting a crisp 4×20 beam down tunnels and shafts.";
                    public static LocString EFFECT = "Consumes 45 W to cast a 4-tile-wide, 20-tile-long directional beam (2800 Lux). Mounts on floors, walls, or ceilings; aim in any cardinal direction.";
                }

                public static class FROSTHEARTH_SEARCHLIGHTT3
                {
                    public static LocString NAME = UI.FormatAsLink("Long-Range Searchlight Mk.III (30 Tiles)", "FROSTHEARTH_SEARCHLIGHTT3");
                    public static LocString DESC = "A long-range industrial searchlight engineered to pierce deep frozen corridors up to 30 tiles away.";
                    public static LocString EFFECT = "Consumes 80 W to cast a 4-tile-wide, 30-tile-long directional beam (4000 Lux) with low falloff. Mounts on floors, walls, or ceilings.";
                }

                public static class FROSTHEARTH_SEARCHLIGHTT4
                {
                    public static LocString NAME = UI.FormatAsLink("Aurora Searchlight Mk.IV (40 Tiles)", "FROSTHEARTH_SEARCHLIGHTT4");
                    public static LocString DESC = "A precision optical-glass megabeam searchlight capable of illuminating an entire 4×40 sector in pitch-black darkness.";
                    public static LocString EFFECT = "Consumes 120 W to cast an intense 4-tile-wide, 40-tile-long directional beam (6000 Lux) with minimal falloff. Mounts on floors, walls, or ceilings.";
                }

                public static class FROSTHEARTH_AUTOCOMPOSTER
                {
                    public static LocString NAME = UI.FormatAsLink("Automated Composter", "FROSTHEARTH_AUTOCOMPOSTER");
                    public static LocString DESC = "A motorized tumbling drum that continuously aerates and sterilizes compostables into clean Dirt without Duplicant flipping.";
                    public static LocString EFFECT = "Consumes 60 W and 12 g/s " + UI.FormatAsLink("Oxygen", "OXYGEN") + " (piped O2 priority, ambient O2 fallback) to convert Polluted Dirt and Rot Piles at 200 g/s into sterilized " + UI.FormatAsLink("Dirt", "DIRT") + " (50°C), emitting 12 g/s CO2 (100% mass conserved).\n\nSupports Conveyor Rail input/output (drops Dirt on floor when rail is unconnected) and automation control.";
                }

                public static class FROSTHEARTH_SLIMECULTIVATOR
                {
                    public static LocString NAME = UI.FormatAsLink("Sterile Slime Cultivator", "FROSTHEARTH_SLIMECULTIVATOR");
                    public static LocString DESC = "A temperature-controlled aerobic bioreactor that cultivates sterile Slime from Dirt and Polluted Water with strict 100% mass conservation.";
                    public static LocString EFFECT = "Consumes 120 W, 150 g/s " + UI.FormatAsLink("Dirt", "DIRT") + ", 150 g/s piped " + UI.FormatAsLink("Polluted Water", "DIRTYWATER") + ", and 15 g/s " + UI.FormatAsLink("Oxygen", "OXYGEN") + " (piped O2 priority, ambient O2 fallback) to output 300 g/s germ-free " + UI.FormatAsLink("Slime", "SLIMEMOLD") + " (32°C) and 15 g/s CO2 (100% mass conserved).\n\nSupports Conveyor Rail output (auto-drops when unconnected) and automation control.";
                }
            }
        }

        public static class BUILDING
        {
            public static class STATUSITEMS
            {
                public static class FROSTHEARTH_NEEDSRELIGHT
                {
                    public static LocString NAME = "Flame Extinguished — Needs Relight";
                    public static LocString TOOLTIP = "This flame went out due to oxygen starvation or fuel exhaustion. A Duplicant must manually relight it once fuel and Oxygen are available.";
                }

                public static class FROSTHEARTH_LOWOXYGEN
                {
                    public static LocString NAME = "Insufficient Oxygen for Combustion";
                    public static LocString TOOLTIP = "Surrounding Oxygen pressure is too low to sustain open-flame combustion. Ventilate this area or the flame will suffocate.";
                }

                public static class FROSTHEARTH_NOFUEL
                {
                    public static LocString NAME = "Awaiting Fuel ({FUEL})";
                    public static LocString TOOLTIP = "This heater currently has no {FUEL} stored. Supply {FUEL} (or switch fuel type in the side screen) to ignite and radiate warmth.";
                }

                public static class FROSTHEARTH_BURNING
                {
                    public static LocString NAME = "Burning {FUEL}";
                    public static LocString TOOLTIP = "Actively burning {FUEL}, consuming {O2} g/s Oxygen and emitting {CO2} g/s exhaust.";
                }

                public static class FROSTHEARTH_MELTING
                {
                    public static LocString NAME = "Melting Ice ({RATE} kg/s)";
                    public static LocString TOOLTIP = "Actively melting stored solid ice into piped liquid output.";
                }

                public static class FROSTHEARTH_RADIATORGLOW
                {
                    public static LocString NAME = "Radiating Warmth & Red Glow ({TEMP}°C)";
                    public static LocString TOOLTIP = "Radiator core is hot enough ({TEMP}°C) to emit anti-darkness red light.";
                }

                public static class FROSTHEARTH_SCAVENGERPUMPING
                {
                    public static LocString NAME = "Scavenging Waste Heat ({RATE} kDTU/s)";
                    public static LocString TOOLTIP = "Actively extracting {RATE} kDTU/s from overlapping machinery and surrounding air into piped liquid.";
                }

                public static class FROSTHEARTH_HEARTHSTONEPOOL
                {
                    public static LocString NAME = "Thermal Stone Pool: {READY}/{TOTAL} Ready ({TEMP}°C)";
                    public static LocString TOOLTIP = "{READY} hot stones (>= 45°C) ready out of {TOTAL} stones in this Hearth Pool. Hottest stone: {TEMP}°C.";
                }

                public static class FROSTHEARTH_CHECKPOINTLINKEDPOOL
                {
                    public static LocString NAME = "Linked Stone Pool: {READY}/{TOTAL} Ready";
                    public static LocString TOOLTIP = "Connected to nearby Communal Hearth Pool(s) with {READY} hot Thermal Stones ready out of {TOTAL}.";
                }

                public static class FROSTHEARTH_CHECKPOINTNOHEARTH
                {
                    public static LocString NAME = "No Communal Hearth Nearby";
                    public static LocString TOOLTIP = "Place a Communal Hearth within 8 tiles on the same floor to supply hot Thermal Stones to this checkpoint.";
                }

                public static class FROSTHEARTH_COMPOSTING
                {
                    public static LocString NAME = "Aerobic Composting ({RATE} g/s)";
                    public static LocString TOOLTIP = "Continuously tumbling and sterilizing compostables into clean Dirt at {RATE} g/s using Oxygen.";
                }

                public static class FROSTHEARTH_CULTIVATINGSLIME
                {
                    public static LocString NAME = "Cultivating Sterile Slime ({RATE} g/s)";
                    public static LocString TOOLTIP = "Aerobically cultivating germ-free Slime at {RATE} g/s with strict 100% mass conservation.";
                }

                public static class FROSTHEARTH_ROOMINSULATION
                {
                    public static LocString NAME = "Room Insulation: {PCT}%";
                    public static LocString TOOLTIP = "Insulated Tiles and Backwalls around this room currently block {PCT}% of planetary deep-space heat loss.";
                }

                public static class FROSTHEARTH_WHITEOUTFORECAST
                {
                    public static LocString NAME = "Next Polar Whiteout: {CYCLES} Cycle(s)";
                    public static LocString TOOLTIP = "A Polar Whiteout storm will hit in {CYCLES} cycle(s), multiplying planetary heat loss by 2.2x. Stockpile fuel and Oxygen!";
                }

                public static class FROSTHEARTH_WHITEOUTONGOING
                {
                    public static LocString NAME = "Polar Whiteout Ongoing ({CYCLES} Cycle(s) Left)";
                    public static LocString TOOLTIP = "Severe Polar Whiteout active! Planetary heat loss is 2.2x and carried Thermal Stones cool 1.8x faster for {CYCLES} more cycle(s).";
                }
            }
        }

        public static class EFFECTS
        {
            public static LocString TOASTY_CORE_NAME = "Toasty Core";
            public static LocString TOASTY_CORE_DESC = "Warmed by a Communal Hearth. Boosts morale and resists biting cold.";

            public static LocString THERMAL_STONE_WARM_NAME = "Pocket Thermal Stone (Warm)";
            public static LocString THERMAL_STONE_WARM_DESC = "Carrying a hot Thermal Stone in their pocket, shielding this Duplicant from Frostbite without occupying equipment slots.";

            public static LocString THERMAL_STONE_COLD_NAME = "Pocket Thermal Stone (Cooled)";
            public static LocString THERMAL_STONE_COLD_DESC = "This pocket Thermal Stone has cooled down. Pass back through a Thermal Stone Checkpoint to return it to a Communal Hearth.";
        }

        public static class UI_TEXT
        {
            public static LocString FUEL_WOOD = "Wood (Balanced)";
            public static LocString FUEL_WOOD_TOOLTIP = "100% mass conserved: 20 g/s Wood + 15 g/s O2 -> 21 g/s CO2 + 14 g/s Ash (Polluted Dirt), 45 kDTU/s direct air heat, 4-tile light.";

            public static LocString FUEL_COAL = "Coal (High Heat / Heavy CO2)";
            public static LocString FUEL_COAL_TOOLTIP = "100% mass conserved: 10 g/s Coal + 25 g/s O2 -> 31.5 g/s CO2 + 3.5 g/s Ash, 60 kDTU/s direct air heat, 4-tile light.";

            public static LocString FUEL_TALLOW = "Tallow (Low Smoke / Bright Light)";
            public static LocString FUEL_TALLOW_TOOLTIP = "100% mass conserved: 8 g/s Tallow + 12 g/s O2 -> 12 g/s CO2 + 8 g/s Water, 40 kDTU/s direct air heat, 5-tile light.";

            public static LocString MELTER_FUEL_WOOD = "Wood (30 g/s)";
            public static LocString MELTER_FUEL_WOOD_TOOLTIP = "100% mass conserved: 30 g/s Wood + 20 g/s O2 -> 30 g/s CO2 + 20 g/s Ash.";

            public static LocString MELTER_FUEL_COAL = "Coal (15 g/s)";
            public static LocString MELTER_FUEL_COAL_TOOLTIP = "100% mass conserved: 15 g/s Coal + 25 g/s O2 -> 36 g/s CO2 + 4 g/s Ash.";

            public static LocString MELTER1_FUEL_WOOD = "Wood (50 g/s)";
            public static LocString MELTER1_FUEL_WOOD_TOOLTIP = "100% mass conserved: 50 g/s Wood + 35 g/s O2 -> 51 g/s CO2 + 34 g/s Ash.";

            public static LocString MELTER1_FUEL_COAL = "Coal (25 g/s)";
            public static LocString MELTER1_FUEL_COAL_TOOLTIP = "100% mass conserved: 25 g/s Coal + 40 g/s O2 -> 58.5 g/s CO2 + 6.5 g/s Ash.";

            public static LocString MELTER1_FUEL_TALLOW = "Tallow (15 g/s)";
            public static LocString MELTER1_FUEL_TALLOW_TOOLTIP = "100% mass conserved: 15 g/s Tallow + 20 g/s O2 -> 21 g/s CO2 + 14 g/s Water.";

            public static LocString MELTER4_TEMP_SLIDER_TITLE = "Target Output Temperature";
            public static LocString MELTER4_TEMP_SLIDER_TOOLTIP = "Melted liquid will exit at {0}°C (clamped safely above freezing).";

            public static LocString CORE1_FUEL_WOOD = "Wood (60 g/s)";
            public static LocString CORE1_FUEL_WOOD_TOOLTIP = "100% mass conserved: 60 g/s Wood + 50 g/s O2 -> 66 g/s CO2 + 44 g/s Ash.";

            public static LocString CORE1_FUEL_COAL = "Coal (30 g/s)";
            public static LocString CORE1_FUEL_COAL_TOOLTIP = "100% mass conserved: 30 g/s Coal + 60 g/s O2 -> 81 g/s CO2 + 9 g/s Ash.";

            public static LocString CORE2_FUEL_METHANE = "Natural Gas (15 g/s)";
            public static LocString CORE2_FUEL_METHANE_TOOLTIP = "Stoichiometric 100% mass conserved: 15 g/s CH4 + 60 g/s O2 -> 41.25 g/s CO2 + 33.75 g/s Water.";

            public static LocString CORE2_FUEL_HYDROGEN = "Hydrogen (8 g/s -> Steam)";
            public static LocString CORE2_FUEL_HYDROGEN_TOOLTIP = "Stoichiometric 100% mass conserved: 8 g/s H2 + 64 g/s O2 -> 72 g/s clean Steam at 105°C.";

            public static LocString CORE3_FUEL_PETROLEUM = "Petroleum (40 g/s)";
            public static LocString CORE3_FUEL_PETROLEUM_TOOLTIP = "100% mass conserved: 40 g/s Petroleum + 80 g/s O2 -> 72 g/s CO2 + 48 g/s Water, 450 kDTU/s direct air heat (18-tile 360° zone).";

            public static LocString CORE3_FUEL_ETHANOL = "Ethanol (50 g/s)";
            public static LocString CORE3_FUEL_ETHANOL_TOOLTIP = "100% mass conserved: 50 g/s Ethanol + 70 g/s O2 -> 66 g/s CO2 + 54 g/s Water, 450 kDTU/s direct air heat (18-tile 360° zone).";

            public static LocString CORE4_MODE_ELECTRIC = "Pure Arc Electric (1200 W)";
            public static LocString CORE4_MODE_ELECTRIC_TOOLTIP = "Consumes 1200 W power with zero Oxygen usage and zero exhaust gas. Radiates 750 kDTU/s directly to air across a 24-tile 360° zone + 22-tile aurora light.";

            public static LocString CORE4_MODE_HYDROGEN = "Hydrogen Superburn (120 W + 20 g/s H2)";
            public static LocString CORE4_MODE_HYDROGEN_TOOLTIP = "Stoichiometric 100% mass conserved: 20 g/s H2 + 160 g/s O2 -> 180 g/s clean Steam at 105°C. Uses only 120 W control power; radiates 750 kDTU/s across 24 tiles.";

            public static LocString THERMAL_ZONE_DESC = "Direct Air Heating: +{0} kDTU/s (Radius {1}, Cap {2}°C)";
            public static LocString THERMAL_ZONE_TOOLTIP_CORE = "Injects 100% of thermal output straight into surrounding gas in a 360° zone (penetrates normal interior floors/walls; stops at Insulated Tiles and natural rock). Never overshoots the temperature cap.";
            public static LocString THERMAL_ZONE_TOOLTIP_LOCAL = "Injects 100% of thermal output straight into surrounding room gas without first overheating the building body. Automatically stops heating each tile once it reaches the temperature cap.";

            public static LocString HEARTH_FUEL_WOOD = "Wood (15 g/s)";
            public static LocString HEARTH_FUEL_WOOD_TOOLTIP = "100% mass conserved: 15 g/s Wood + 12 g/s O2 -> 16.2 g/s CO2 + 10.8 g/s Ash.";

            public static LocString HEARTH_FUEL_COAL = "Coal (8 g/s)";
            public static LocString HEARTH_FUEL_COAL_TOOLTIP = "100% mass conserved: 8 g/s Coal + 14 g/s O2 -> 19.8 g/s CO2 + 2.2 g/s Ash.";

            public static LocString ICE_FILTER_HEADER = "Accepted Ice Types";

            public static LocString BUTTON_RELIGHT = "Request Relight";
            public static LocString BUTTON_RELIGHT_TOOLTIP = "Order a Duplicant to manually ignite this flame.";
            public static LocString BUTTON_EXTINGUISH = "Extinguish Flame";
            public static LocString BUTTON_EXTINGUISH_TOOLTIP = "Manually douse the flame to conserve fuel and Oxygen.";

            public static LocString DIR_UP = "Aim Up (↑)";
            public static LocString DIR_UP_TOOLTIP = "Project the 4-tile-wide searchlight beam straight upward.";
            public static LocString DIR_RIGHT = "Aim Right (→)";
            public static LocString DIR_RIGHT_TOOLTIP = "Project the 4-tile-wide searchlight beam to the right.";
            public static LocString DIR_DOWN = "Aim Down (↓)";
            public static LocString DIR_DOWN_TOOLTIP = "Project the 4-tile-wide searchlight beam straight downward.";
            public static LocString DIR_LEFT = "Aim Left (←)";
            public static LocString DIR_LEFT_TOOLTIP = "Project the 4-tile-wide searchlight beam to the left.";

            public static LocString WHITEOUT_ALERT_TITLE = "Polar Whiteout Active!";
            public static LocString WHITEOUT_ALERT_TOOLTIP = "A brutal Polar Whiteout is sweeping the asteroid! Planetary heat loss is multiplied by 2.2x and carried Thermal Stones cool 1.8x faster. Keep your Central Thermal Core burning and shelter behind Insulated Tiles!";

            public static LocString VANILLA_FIRE_NOTE = "[Frost Hearth] Requires {0} g/s Oxygen (optional O2 Gas Pipe priority -> ambient air fallback) with conserved exhaust, suffocates without O2 (manual relight required), and emits {1}-tile firelight while active.";
            public static LocString VANILLA_FERMENT_NOTE = "[Frost Hearth] Aerobic process requires {0} g/s Oxygen (optional O2 Gas Pipe priority -> ambient air fallback) with conserved CO2 exhaust; pauses automatically when O2 is low.";
        }

        public static class OPTIONS
        {
            public static LocString CAT_VANILLA = "Vanilla Hardcore Patches";
            public static LocString CAT_PLANET = "Planetary Heat Loss";
            public static LocString CAT_BALANCE = "Balance Multipliers";
            public static LocString CAT_COMBUSTION = "Combustion Rules";

            public static LocString PATCH_CAMPFIRE_NAME = "Hardcore Vanilla Wood Heater (Campfire)";
            public static LocString PATCH_CAMPFIRE_DESC = "Require O2 (piped or ambient), manual relight on extinction, and shrink light radius on DLC2 vanilla Wood Heater.";

            public static LocString PATCH_ICEKETTLE_NAME = "Hardcore Vanilla Ice Liquefier (Ice Kettle)";
            public static LocString PATCH_ICEKETTLE_DESC = "Require O2, manual relight, and emit 2-tile firelight while DLC2 vanilla Ice Liquefier is actively burning wood.";

            public static LocString PATCH_ALL_FIRE_NAME = "Hardcore All Vanilla Fire Buildings";
            public static LocString PATCH_ALL_FIRE_DESC = "Require O2 (piped or ambient), manual relight, and emit Light2D firelight on all vanilla fuel-burning generators, Kiln, Gas Range, and Smoker.";

            public static LocString PATCH_FERMENT_NAME = "Aerobic Vanilla Fermentation & Compost";
            public static LocString PATCH_FERMENT_DESC = "Require O2 (piped or ambient) on vanilla Compost, Ethanol Distillery, and Fertilizer Synthesizer. Auto-pauses when O2 is low.";

            public static LocString CAMPFIRE_RANGE_NAME = "Vanilla Campfire Light Radius";
            public static LocString CAMPFIRE_RANGE_DESC = "Light radius (tiles) for vanilla Wood Heater when the hardcore patch is enabled.";

            public static LocString ENABLE_HEATLOSS_NAME = "Enable Planetary Heat Loss";
            public static LocString ENABLE_HEATLOSS_DESC = "Colonized rooms warmer than the Cold Floor continuously radiate heat into deep space, keeping your Thermal Core essential.";

            public static LocString COLD_FLOOR_NAME = "Planetary Cold Floor (°C)";
            public static LocString COLD_FLOOR_DESC = "Baseline temperature that unheated colonized rooms cool toward.";

            public static LocString HEATLOSS_MULT_NAME = "Planetary Heat Loss Multiplier";
            public static LocString HEATLOSS_MULT_DESC = "Global intensity multiplier for planetary radiative cooling.";

            public static LocString INSULATION_PCT_NAME = "Insulated Tile Protection (%)";
            public static LocString INSULATION_PCT_DESC = "Percentage of planetary heat loss blocked by a full Insulated Tile room enclosure (Drywall adds up to +10% extra).";

            public static LocString ENABLE_WHITEOUT_NAME = "Enable Polar Whiteout Storms";
            public static LocString ENABLE_WHITEOUT_DESC = "Every N cycles, a severe Polar Whiteout multiplies planetary heat loss by 2.2x and chills Thermal Stones 1.8x faster.";

            public static LocString WHITEOUT_INTERVAL_NAME = "Whiteout Interval (Cycles)";
            public static LocString WHITEOUT_INTERVAL_DESC = "Cycles between Polar Whiteout storms (first storm arrives on this cycle).";

            public static LocString WHITEOUT_DURATION_NAME = "Whiteout Duration (Cycles)";
            public static LocString WHITEOUT_DURATION_DESC = "How many cycles each Polar Whiteout storm lasts.";

            public static LocString HEAT_MULT_NAME = "Heat Output Multiplier";
            public static LocString HEAT_MULT_DESC = "Global multiplier applied to heating output (DTU/s) of Frost Hearth buildings.";

            public static LocString O2_MULT_NAME = "Oxygen Consumption Multiplier";
            public static LocString O2_MULT_DESC = "Global multiplier applied to O2 consumption of combustion and fermentation buildings.";

            public static LocString FUEL_MULT_NAME = "Fuel Consumption Multiplier";
            public static LocString FUEL_MULT_DESC = "Global multiplier applied to fuel burn rate of Frost Hearth buildings.";

            public static LocString LIGHT_BONUS_NAME = "Light Radius Bonus";
            public static LocString LIGHT_BONUS_DESC = "Flat tile bonus (or penalty) added to Light2D radius of Frost Hearth & patched fire buildings.";

            public static LocString MIN_O2_NAME = "Minimum O2 Pressure (kg/tile)";
            public static LocString MIN_O2_DESC = "Ambient Oxygen mass (kg/tile) required to sustain open-flame combustion or aerobic fermentation.";
        }

        private static bool registered;

        public static void RegisterBuildingStrings()
        {
            if (registered)
                return;
            registered = true;

            LocString.CreateLocStringKeys(typeof(BUILDINGS), "STRINGS.");
            LocString.CreateLocStringKeys(typeof(BUILDING), "STRINGS.");
            LocString.CreateLocStringKeys(typeof(EFFECTS), "FROSTHEARTH.");
            LocString.CreateLocStringKeys(typeof(UI_TEXT), "FROSTHEARTH.");
            LocString.CreateLocStringKeys(typeof(OPTIONS), "STRINGS.FROSTHEARTH.");
        }

        /// <summary>
        /// Explicitly loads the mod's .po translation after Localization.Initialize() and syncs both
        /// ONI's global Strings table and all static LocString fields in FrostHearthStrings.
        /// </summary>
        public static void ApplyRuntimeTranslation(string modDir)
        {
            if (string.IsNullOrEmpty(modDir))
                return;

            var locale = Localization.GetLocale();
            if (locale == null)
                return;

            string code = locale.Code ?? string.Empty;
            string transDir = System.IO.Path.Combine(modDir, "translations");
            if (!System.IO.Directory.Exists(transDir))
                return;

            string poPath = System.IO.Path.Combine(transDir, code + ".po");
            if (!System.IO.File.Exists(poPath) && (locale.Lang == Localization.Language.Chinese || code.StartsWith("zh")))
            {
                poPath = System.IO.Path.Combine(transDir, "zh.po");
            }
            if (!System.IO.File.Exists(poPath))
                return;

            var dict = Localization.LoadStringsFile(poPath, false);
            if (dict == null || dict.Count == 0)
                return;

            // Directly write every translated entry into ONI's global Strings table
            // (Localization.OverloadStrings alone does NOT populate global::Strings!)
            int applied = 0;
            foreach (var kv in dict)
            {
                if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value))
                {
                    global::Strings.Add(kv.Key, kv.Value);
                    applied++;
                }
            }

            RewriteLocStringsRecursive(typeof(FrostHearthStrings));

            string sample = global::Strings.TryGet("STRINGS.BUILDINGS.PREFABS.FROSTHEARTH_EXPEDITIONBRAZIER.NAME", out StringEntry se) ? se.String : "?";
            PeterHan.PLib.Core.PUtil.LogDebug("[FrostHearth] Applied translation '" + System.IO.Path.GetFileName(poPath) + "' (" + applied + " keys) for locale '" + code + "'. Sample=" + sample);
        }

        private static void RewriteLocStringsRecursive(System.Type type)
        {
            var fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            for (int i = 0; i < fields.Length; i++)
            {
                var f = fields[i];
                if (f.FieldType == typeof(LocString))
                {
                    if (f.GetValue(null) is LocString loc && !string.IsNullOrEmpty(loc.key.String))
                    {
                        if (global::Strings.TryGet(loc.key, out StringEntry entry) && entry != null && !string.IsNullOrEmpty(entry.String))
                        {
                            f.SetValue(null, new LocString(entry.String, loc.key.String));
                        }
                    }
                }
            }

            var nested = type.GetNestedTypes(System.Reflection.BindingFlags.Public);
            for (int i = 0; i < nested.Length; i++)
            {
                RewriteLocStringsRecursive(nested[i]);
            }
        }
    }
}
