// STRAFTH - a STRAFTAT mod (BepInEx 5). Dorsth was here.
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace Strafth.Social
{
    // The profile tab: you and your scores, your Steam friends (invite them, join them), and finding other players
    // on strafth.com. It only reads: nothing here changes a run, a match or the leaderboard.
    internal sealed class SocialFeature : Feature
    {
        public override string Name { get { return "social"; } }

        public override void Init(ConfigFile config, GameObject host)
        {
            host.AddComponent<SocialRunner>();
        }

        public override IEnumerable<MenuTab> Tabs()
        {
            yield return new MenuTab("profile", () => new ProfilePage(Net.Me), 20) { InNav = false };
        }
    }

    // runs the strafth.com requests, sends a search once you stop typing, and sets the hidden STRAFTH status once
    internal sealed class SocialRunner : MonoBehaviour
    {
        private void Awake() { Profiles.Init(this); }

        private void Update()
        {
            Friends.Tick();
            Profiles.Tick();
        }
    }
}
