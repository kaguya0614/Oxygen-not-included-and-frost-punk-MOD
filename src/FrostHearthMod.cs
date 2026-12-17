using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;
using PeterHan.PLib.Database;
using PeterHan.PLib.Options;
using FrostHearth.Config;
using FrostHearth.Strings;

namespace FrostHearth
{
    public sealed class FrostHearthMod : UserMod2
    {
        public static FrostHearthMod Instance { get; private set; }

        public override void OnLoad(Harmony harmony)
        {
            Instance = this;
            PUtil.InitLibrary(true);
            FrostHearthStrings.RegisterBuildingStrings();
            new POptions().RegisterOptions(this, typeof(FrostHearthOptions));
            new PLocalization().Register();
            base.OnLoad(harmony);
            PUtil.LogDebug("[FrostHearth] Loaded successfully.");
        }
    }
}
