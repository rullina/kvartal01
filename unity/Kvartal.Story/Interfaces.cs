using Kvartal.Contracts;

namespace Kvartal.Story
{
    /// <summary>
    /// Timeline's interactions with the world (game.player, hud, yarik and cameras in Godot).
    /// Unity provides an adapter for this engine-independent contract.
    /// Audio uses the shared <see cref="ISfxService"/> and <see cref="ISoundHandle"/> contracts in Kvartal.Contracts.
    /// </summary>
    public interface ITimelineHost
    {
        /// <summary>Before the scene, cancel Yarik's actions, lock player controls, hide the HUD,
        /// capture the player camera and activate the scene camera. Return a state snapshot.</summary>
        object Begin();

        /// <summary>After the scene, stop speech and restore controls, HUD, camera and other state from the snapshot.</summary>
        void End(object snapshot);

        /// <summary>Position the scene camera using look_at toward focus.</summary>
        void SetCamera(Vec3 eye, Vec3 focus, float fov);
    }

    /// <summary>
    /// Play voice recordings supplied by the owner. Never substitute synthetic speech.
    /// If a recording is missing, Play returns null and only subtitles remain.
    /// </summary>
    public interface IVoiceOutput
    {
        /// <summary>Play by key (e.g. "yarik_roll_1"). Return duration in seconds or null for a missing recording.</summary>
        float? Play(string key);
        void Stop();
    }

    public enum StoryKey
    {
        Space,
        Interact,
    }
}
