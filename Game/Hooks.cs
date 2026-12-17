// The game hooks this plugin uses, declared as one feature. SE2Core checks them against the
// installed game at startup; if an update renamed something, the feature is switched off with a
// line in the log instead of crashing the game.
using GreensUtil;
using Keen.Game2.Client.WorldObjects.Character;
using Keen.VRage.DCS.Scenes;
using SE2Core;

namespace StayCrouchedMP.Game;

/// <summary>
/// One feature: if your own character was crouched when it left the ground (walked off a ledge,
/// slid off a slope), it is crouched again as soon as it lands, instead of landing standing up.
///
/// CLIENT-ONLY (since 2026-12-15). Everything runs in this player's own game, on their own
/// character, and the only thing sent to the server is the same crouch toggle the crouch key sends.
/// So it works the same in single player, as host and as a guest, and the host needs no plugin.
///
/// Hooks (both in the client half of the game):
///  - postfix Scene.Tick: once per tick of every scene; <see cref="LocalCrouchWatcher"/> acts only
///    on the client scene, watching the local character and re-crouching it after a landing.
///  - postfix CharacterMovementControlComponent.RequestCrouchToggle: the client-side crouch toggle.
///    Lets the watcher tell the player's own crouch key presses apart from its own toggles.
/// Installed only once greensutil is ready (see GreensGate), so greensutil classes are safe here.
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    // The plugin's only feature. Main.Run(...) runs code only while it is ON.
    public static Feature Main = null!;

    /// <summary>Called once by SE2Core at install time to declare the feature and its hooks.</summary>
    public static void Declare()
    {
        Main = Feature.Define("Stay crouched after a fall (client)", f =>
        {
            // "Postfix" = our method runs right after the game's method.
            f.Postfix(typeof(Scene), "Tick", typeof(Hooks), nameof(SceneTickPostfix));
            f.Postfix(typeof(CharacterMovementControlComponent), nameof(CharacterMovementControlComponent.RequestCrouchToggle),
                typeof(Hooks), nameof(CrouchTogglePostfix));
        });
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump).</summary>
    public static void Tick() => Main.Run(() => LocalCrouchWatcher.OnSecond(Greens.Client));

    // After every simulation tick of every scene (the watcher ignores all but the client's).
    private static void SceneTickPostfix(Scene __instance) =>
        Main.Run(() => LocalCrouchWatcher.OnSceneTick(__instance));

    // After any client-side crouch toggle: the player's key, or the watcher's own call.
    // "__instance" is the character's crouch/movement control component; its Entity is the character.
    private static void CrouchTogglePostfix(CharacterMovementControlComponent __instance) =>
        Main.Run(() => LocalCrouchWatcher.OnCrouchToggleRequested(__instance.Entity));
}
