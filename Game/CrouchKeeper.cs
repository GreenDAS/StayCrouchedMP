// The whole "stay crouched" logic: remember who crouched, notice when they fall, and crouch them
// again when they land.
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Physics.Character;
using SE2Core;

namespace StayCrouchedMP.Game;

/// <summary>
/// How the game does it (4.1.1.97, decompiled): crouch is the CharacterCrouchTag on the character
/// entity. CharacterMovementServerComponent.CheckCrouchAfterPhysicsImpl removes it whenever the
/// physics state leaves OnGround (falling, sliding...), and nothing puts it back on landing.
///
/// This class watches characters whose crouch key was used, per server tick:
///   Crouched  --tag removed while off the ground-->  Airborne
///   Airborne  --physics state back to OnGround----->  set crouched again, Crouched
///   tag removed while on the ground (player stood up), jetpack on, seated, entity gone -> forget it.
/// Server thread only (the in-process server scene's tick).
/// </summary>
internal static class CrouchKeeper
{
    // Crouched: on the ground and crouched. Airborne: was crouched, the game stood them up because
    // they left the ground, and we owe them a re-crouch when they land.
    private enum Mode { Crouched, Airborne }

    /// <summary>What we know about one watched character.</summary>
    private sealed class Watched
    {
        public Mode Mode;
        public int AirTicks;   // server ticks spent in the air (only for the log)
    }

    // Guards Chars: crouch presses and server ticks can come from different threads.
    private static readonly object Gate = new();
    // The characters being watched (normally just the player's own; on a host, friends' too).
    private static readonly Dictionary<Entity, Watched> Chars = new();
    // Characters to stop watching after this tick (a dictionary can't be changed while looping over it).
    private static readonly List<Entity> Drop = new();
    private static bool _loggedTick;   // log the first server tick once, to prove the hook works

    /// <summary>Server, after the player's crouch key was handled.</summary>
    public static void OnCrouchToggled(Entity character)
    {
        // The game has already applied the key press, so this is the new state.
        bool crouched = character.IsCrouched();
        lock (Gate)
        {
            if (crouched)
                // Just crouched: start watching.
                Chars[character] = new Watched { Mode = Mode.Crouched };
            else if (Chars.TryGetValue(character, out var w) && w.Mode == Mode.Airborne)
                return;   // crouch key pressed mid-air: the game ignores it, so keep the pending re-crouch
            else
                // Stood up on purpose: stop watching.
                Chars.Remove(character);
        }
        Log.Write($"Crouch toggled: {(crouched ? "crouched, watching" : "standing")} ({character}).");
    }

    /// <summary>Scene.Tick postfix, every scene; acts only on the in-process server scene.</summary>
    public static void OnSceneTick(Scene scene)
    {
        // Crouch is decided on the server, so only the server's scene matters.
        var server = Sessions.Server;
        if (server == null || !ReferenceEquals(scene, server.Scene))
            return;

        lock (Gate)
        {
            if (Chars.Count == 0)
                return;   // nobody to watch: cheap early exit on every tick
            if (!_loggedTick)
            {
                _loggedTick = true;
                Log.Write("Server tick hook fired.");
            }

            // Advance every watched character by one tick; collect those to forget.
            foreach (var (entity, w) in Chars)
            {
                try
                {
                    if (!Step(entity, w, scene))
                        Drop.Add(entity);
                }
                catch (Exception ex)
                {
                    // One broken character must not stop the others (or the game).
                    Log.Write($"Dropping a character after an error: {ex.GetType().Name}: {ex.Message}");
                    Drop.Add(entity);
                }
            }
            foreach (var e in Drop)
                Chars.Remove(e);
            Drop.Clear();
        }
    }

    /// <summary>Returns false to stop watching the character.</summary>
    private static bool Step(Entity e, Watched w, Scene scene)
    {
        if (!ReferenceEquals(e.Scene, scene))
            return false;   // removed / respawned / different world

        var data = e.Data;
        // GroundModeData exists only while the character is walking (not flying a jetpack or sitting).
        if (!data.Has<CharacterMovementComponent.GroundModeData>())
        {
            if (w.Mode == Mode.Airborne)
                Log.Write("Jetpack or seat while falling - not re-crouching.");
            return false;   // jetpack or seated: the player chose something else
        }
        // The physics state says whether the character stands on something (OnGround) or not.
        if (!data.TryGet<CharacterPhysicsState>(out var ps))
            return true;   // not available this tick: try again next tick

        bool crouched = e.IsCrouched();
        switch (w.Mode)
        {
            case Mode.Crouched:
                if (crouched)
                    return true;   // still crouched: nothing to do
                if (ps.State == CharacterState.OnGround)
                    return false;   // stood up on the ground by some other route
                // Not crouched and not on the ground: the game stood them up because they left
                // the ground. Remember to crouch them again on landing.
                w.Mode = Mode.Airborne;
                w.AirTicks = 0;
                Log.Write($"Left the ground crouched ({ps.State}); will crouch again on landing.");
                return true;

            case Mode.Airborne:
                if (crouched)
                {
                    w.Mode = Mode.Crouched;   // something else crouched it already
                    return true;
                }
                w.AirTicks++;
                if (ps.State != CharacterState.OnGround)
                    return true;   // still falling
                // Landed: put the crouch back. The tag replicates to the client by itself.
                e.SetCrouched(true);
                w.Mode = Mode.Crouched;
                Log.Write($"Landed after {w.AirTicks} tick(s): crouched again.");
                return true;
        }
        return false;
    }

    /// <summary>World closed: forget every watched character.</summary>
    public static void Reset()
    {
        lock (Gate)
        {
            if (Chars.Count > 0)
                Log.Write("World closed: forgetting watched characters.");
            Chars.Clear();
        }
    }
}
