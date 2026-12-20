using System;

namespace GamesSoup.Core
{
    /// Contract every game slice implements so the reel director can drive it.
    /// The director adds the implementing component right after the game's scene
    /// activates (after Awake, before Start), so Prepare can still change start-up state.
    public interface IShowcaseGame
    {
        /// Attract = the bot plays for the reel. Playable = the visitor plays.
        void Prepare(bool attract);

        /// The director fast-forwards (hidden behind the transition) until this is true,
        /// so the reel opens on the game's best moment instead of its menus.
        bool IsShowtime { get; }

        /// Showtime reached: play for the beat. Call onSegmentDone early if the beat lands sooner.
        void BeginAttract(Action onSegmentDone);

        /// Stop bots, release input and pointer overrides before the scene unloads.
        void Teardown();
    }
}
