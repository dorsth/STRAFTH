// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
namespace Strafth
{

    internal sealed class GunGameKeysPage : MenuPage
    {
        public override string[] Path => new string[2] { "settings", "gun game" };

        public override void Build(PageUI ui)
        {
            ui.Crumb();
            ui.Header("weapon keys  ·  with melee demotion on");
            ui.Key("main weapon", "takes out your gun", Cfg.GunGameKeys[0]);
            ui.Key("melee", "takes out your stylus", Cfg.GunGameKeys[1]);
        }
    }
}
