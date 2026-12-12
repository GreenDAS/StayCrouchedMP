// The game hooks this plugin uses, declared as one feature. SE2Core checks them against the
// installed game at startup; if an update renamed something, the feature is switched off with a
// line in the log instead of crashing the game.
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.DCS.Scenes;
using SE2Core;

namespace StayCrouchedMP.Game;

/// <summary>
/// One feature: a character that was crouched when it left the ground (walked off a ledge, slid
/// off a slope) is crouched again as soon as it lands, instead of landing standing up.
///
/// Hooks (both on the in-process server, so single player / hosting only):
///  - postfix CharacterMovementServerComponent.RequestCrouchToggleInternal: the server side of the
///    player's crouch key. Tells us which characters to watch.
///  - postfix Scene.Tick: once per server tick, after physics and the game's own
///    "lost ground -> stand up" check, re-crouch watched characters that have just landed.
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    // The plugin's only feature. Main.Run(...) runs code only while it is ON.
    public static Feature Main = null!;

    /// <summary>Called once by SE2Core at install time to declare the feature and its hooks.</summary>
    public static void Declare()
    {
        Main = Feature.Define("Stay crouched after a fall", f =>
        {
            // "Postfix" = our method runs right after the game's method.
            f.Postfix(typeof(CharacterMovementServerComponent), "RequestCrouchToggleInternal", typeof(Hooks), nameof(CrouchTogglePostfix));
            f.Postfix(typeof(Scene), "Tick", typeof(Hooks), nameof(SceneTickPostfix));
        });
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump).</summary>
    public static void Tick() => Main.Run(() =>
    {
        // No server means the world was closed (or we are a multiplayer guest): forget everyone.
        if (Sessions.Server == null)
            CrouchKeeper.Reset();
    });

    // After the server handled a crouch key press. "__instance" is the character's movement
    // component; its Entity is the character itself.
    private static void CrouchTogglePostfix(CharacterMovementServerComponent __instance) =>
        Main.Run(() => CrouchKeeper.OnCrouchToggled(__instance.Entity));

    // After every simulation tick of every scene (CrouchKeeper ignores all but the server's).
    private static void SceneTickPostfix(Scene __instance) =>
        Main.Run(() => CrouchKeeper.OnSceneTick(__instance));
}
