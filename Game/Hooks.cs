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
    public static Feature Main = null!;

    public static void Declare()
    {
        Main = Feature.Define("Stay crouched after a fall", f =>
        {
            f.Postfix(typeof(CharacterMovementServerComponent), "RequestCrouchToggleInternal", typeof(Hooks), nameof(CrouchTogglePostfix));
            f.Postfix(typeof(Scene), "Tick", typeof(Hooks), nameof(SceneTickPostfix));
        });
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump).</summary>
    public static void Tick() => Main.Run(() =>
    {
        if (Sessions.Server == null)
            CrouchKeeper.Reset();
    });

    private static void CrouchTogglePostfix(CharacterMovementServerComponent __instance) =>
        Main.Run(() => CrouchKeeper.OnCrouchToggled(__instance.Entity));

    private static void SceneTickPostfix(Scene __instance) =>
        Main.Run(() => CrouchKeeper.OnSceneTick(__instance));
}
