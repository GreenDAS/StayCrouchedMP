// The whole "stay crouched" logic, client side: watch this player's own character, notice when it
// leaves the ground crouched, and send ONE crouch toggle after it lands.
using System.Diagnostics;
using GreensUtil;
using Keen.Game2.Client.WorldObjects.Character;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Physics.Character;

namespace StayCrouchedMP.Game;

/// <summary>
/// How the game behaves (decompiled retail 4.1.1.97 and playtest 4.2, see SE2-Lessons.md):
///  - Crouch is the CharacterCrouchTag on the character. The SERVER removes it whenever the
///    character's physics state leaves OnGround, and nothing puts it back on landing.
///  - A client cannot set crouch. All it can send is a TOGGLE
///    (CharacterMovementControlComponent.RequestCrouchToggle), exactly like the crouch key.
///  - On a guest, the client's crouch tag follows the server's about one round trip late. So on a
///    short drop the server's "stand up" can arrive AFTER the client already sees itself landed.
///
/// State machine, one character (the local one), one step per client tick:
///
///   Idle       --crouched and OnGround-------------------------------> Armed
///   Armed      --stood up on the ground (not crouched, OnGround)-----> Idle
///              --left the ground (state not OnGround)----------------> Airborne
///   Airborne   --back OnGround, not crouched--------------------------> Settling
///              --back OnGround, still crouched (server's stand-up not
///                arrived yet)-----------------------------------------> Landed
///   Landed     --tag removed (server's stand-up arrived)--------------> Settling
///              --still crouched after LandedWaitMs (server never stood
///                us up: the drop was too short for it to notice)------> Armed
///   Settling   --SettleDelayMs on the ground, not crouched: toggle ONCE-> Confirming
///   Confirming --crouched: success------------------------------------> Armed
///              --not crouched after ConfirmTimeoutMs: toggle once more,
///                or after MaxToggles give up and log------------------> Idle
///
///   Any state: jetpack or seat (no GroundModeData), or a different local character -> Idle.
///   The player's own crouch key press while landed / settling / confirming cancels our re-crouch
///   (they chose; a second toggle from us would undo theirs).
///
/// Never toggles while the character is already crouched: it is a toggle, that would stand it up.
/// Thread: the client scene's tick and the client-side crouch toggle; a lock guards the state anyway.
///
/// The local player and character come from greensutil (<see cref="LocalPlayerFinder"/>, greensutil's
/// Player); the log is greensutil's PluginLog.
/// </summary>
internal static class LocalCrouchWatcher
{
    // ---- Tuning (milliseconds). Named so they're easy to adjust after a playtest. ----

    /// <summary>
    /// How long to stay on the ground before sending the re-crouch toggle. Gives the server's own
    /// physics a moment to see the landing too: the server silently drops a toggle that arrives
    /// while it still thinks the character is not standing on anything.
    /// </summary>
    private const int SettleDelayMs = 120;

    /// <summary>
    /// How long to wait for the crouch to show up after a toggle before trying again. About one
    /// network round trip plus margin; on retail the client only sees crouch once the server's
    /// change comes back.
    /// </summary>
    private const int ConfirmTimeoutMs = 500;

    /// <summary>
    /// Landed while still showing crouched: how long to wait for the server's stand-up to arrive
    /// before deciding it never will (the fall was too short for the server to notice).
    /// </summary>
    private const int LandedWaitMs = 1500;

    /// <summary>Toggles sent per landing at most: the first, plus one retry.</summary>
    private const int MaxToggles = 2;

    private enum Mode { Idle, Armed, Airborne, Landed, Settling, Confirming }

    // The plugin's log (greensutil's PluginLog: one file, emptied each launch).
    private static readonly PluginLog Log = PluginLog.For(StayCrouchedMPPlugin.Name);
    // Finds this player through greensutil, by the game's player id.
    private static readonly LocalPlayerFinder Me = new(Log);

    private static readonly object Gate = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    private static Mode _mode = Mode.Idle;
    private static Entity? _character;    // the local character being watched (the game's own entity)
    private static long _modeSinceMs;     // Clock time when the current mode started
    private static long _airborneSinceMs; // Clock time when the character left the ground (for the log)
    private static int _toggles;          // toggles sent for the current landing
    private static bool _selfToggle;      // true only while WE call RequestCrouchToggle
    private static bool _loggedTick;      // log the first client tick once, to prove the hook works

    // ======================= hook entry points =======================

    /// <summary>Scene.Tick postfix, every scene; acts only on this game's client scene.</summary>
    public static void OnSceneTick(Scene scene)
    {
        var client = Greens.Client;
        if (client == null || !ReferenceEquals(scene, client.Scene))
            return;   // a server scene, or no world: not ours

        lock (Gate)
        {
            if (!_loggedTick)
            {
                _loggedTick = true;
                Log.Write("Client tick hook fired.");
            }
            try
            {
                Step(Me.Character(client));
            }
            catch (Exception ex)
            {
                // Never let an error escape into the game's tick. Start over from Idle.
                Log.Write($"Watcher error, starting over: {ex.GetType().Name}: {ex.Message}");
                SetMode(Mode.Idle, null);
            }
        }
    }

    /// <summary>
    /// Postfix of the client-side crouch toggle. Our own calls are ignored; a press of the player's
    /// own crouch key on the local character may cancel a pending re-crouch.
    /// </summary>
    public static void OnCrouchToggleRequested(Entity? entity)
    {
        lock (Gate)
        {
            if (_selfToggle || entity == null || !ReferenceEquals(entity, _character))
                return;   // our own toggle, or someone else's character
            switch (_mode)
            {
                case Mode.Landed:
                case Mode.Settling:
                case Mode.Confirming:
                    // The player pressed crouch themselves right after landing. Whatever they meant,
                    // a toggle from us now would undo it: stand down and re-read the state next tick.
                    SetMode(Mode.Idle, $"player pressed crouch while {_mode}: re-crouch cancelled");
                    break;
                case Mode.Airborne:
                    // The game ignores crouch in the air. Keep the pending re-crouch.
                    Log.Write("Player pressed crouch in the air: ignored by the game, re-crouch still pending.");
                    break;
                default:
                    // Idle / Armed: the tick will see the new crouch state by itself.
                    break;
            }
        }
    }

    /// <summary>
    /// Engine thread, once a second. Keeps the local player current (greensutil lookup by id); when the
    /// world is closed, forgets the character and any pending re-crouch.
    /// </summary>
    public static void OnSecond(Session? client)
    {
        lock (Gate)
        {
            if (client == null && (_character != null || _mode != Mode.Idle))
            {
                SetMode(Mode.Idle, "world closed");
                _character = null;
            }
            Me.OnSecond(client);
        }
    }

    // ======================= the state machine =======================

    /// <summary>One client tick for the local character (null when there is none).</summary>
    private static void Step(Entity? character)
    {
        // A new character (respawn, other world) or none at all: start fresh with it.
        if (!ReferenceEquals(character, _character))
        {
            if (_mode != Mode.Idle)
                SetMode(Mode.Idle, "local character changed");
            _character = character;
            Log.Write(character != null ? $"Watching local character {character}." : "No local character.");
        }
        if (character == null)
            return;

        var data = character.Data;
        // GroundModeData exists only while walking: not in jetpack mode, not seated.
        if (!data.Has<CharacterMovementComponent.GroundModeData>())
        {
            if (_mode != Mode.Idle)
                SetMode(Mode.Idle, "jetpack on or seated");
            return;
        }
        // Physics state: OnGround, or Falling / Jumping / Sliding / ... Missing for a tick: try again next tick.
        if (!data.TryGet<CharacterPhysicsState>(out var physics))
            return;

        bool onGround = physics.State == CharacterState.OnGround;
        bool crouched = character.IsCrouched();
        long inMode = Clock.ElapsedMilliseconds - _modeSinceMs;

        switch (_mode)
        {
            case Mode.Idle:
                if (crouched && onGround)
                    SetMode(Mode.Armed, "crouched on the ground");
                break;

            case Mode.Armed:
                if (!onGround)
                {
                    _airborneSinceMs = Clock.ElapsedMilliseconds;
                    SetMode(Mode.Airborne, $"left the ground while crouched ({physics.State})");
                }
                else if (!crouched)
                    SetMode(Mode.Idle, "stood up on the ground");
                break;

            case Mode.Airborne:
                if (!onGround)
                    break;   // still in the air
                long airMs = Clock.ElapsedMilliseconds - _airborneSinceMs;
                if (crouched)
                    SetMode(Mode.Landed, $"landed after {airMs} ms, still showing crouched: waiting for the server's stand-up");
                else
                    SetMode(Mode.Settling, $"landed after {airMs} ms, standing: re-crouch in {SettleDelayMs} ms");
                break;

            case Mode.Landed:
                if (!onGround)
                    SetMode(Mode.Airborne, $"left the ground again ({physics.State})");
                else if (!crouched)
                    SetMode(Mode.Settling, $"server stood the character up: re-crouch in {SettleDelayMs} ms");
                else if (inMode >= LandedWaitMs)
                    SetMode(Mode.Armed, $"still crouched {LandedWaitMs} ms after landing: the server never stood us up");
                break;

            case Mode.Settling:
                if (!onGround)
                    SetMode(Mode.Airborne, $"left the ground again ({physics.State})");
                else if (crouched)
                    SetMode(Mode.Armed, "crouched again by something else: no toggle needed");
                else if (inMode >= SettleDelayMs)
                {
                    _toggles = 0;
                    if (SendToggle(character, crouched))
                        SetMode(Mode.Confirming, $"re-crouch toggle 1 of {MaxToggles} sent");
                    else
                        SetMode(Mode.Idle, "no crouch control on the character: giving up");
                }
                break;

            case Mode.Confirming:
                if (crouched)
                    SetMode(Mode.Armed, $"re-crouch confirmed after {inMode} ms (toggle {_toggles} of {MaxToggles})");
                else if (!onGround)
                    // The toggle may be lost (the server ignores crouch in the air). Owe another one on landing.
                    SetMode(Mode.Airborne, $"left the ground before the re-crouch showed up ({physics.State})");
                else if (inMode >= ConfirmTimeoutMs)
                {
                    if (_toggles >= MaxToggles)
                        SetMode(Mode.Idle, $"re-crouch FAILED: still standing after {_toggles} toggle(s); giving up");
                    else
                    {
                        Log.Write($"Re-crouch not seen after {ConfirmTimeoutMs} ms (server may have dropped it): toggling once more.");
                        if (SendToggle(character, crouched))
                            SetMode(Mode.Confirming, $"re-crouch toggle {_toggles} of {MaxToggles} sent");
                        else
                            SetMode(Mode.Idle, "no crouch control on the character: giving up");
                    }
                }
                break;
        }
    }

    /// <summary>
    /// Sends one crouch toggle for the character, the same call the crouch key makes. Refuses (and
    /// logs) if the character is already crouched, because a toggle would then stand it up.
    /// Returns false if the character has no crouch control component.
    /// </summary>
    private static bool SendToggle(Entity character, bool crouchedNow)
    {
        if (crouchedNow)
        {
            Log.Write("Toggle IGNORED: character is already crouched (a toggle would stand it up).");
            return true;   // nothing to send, and nothing wrong: Confirming will see the crouch
        }
        var control = character.TryGet<CharacterMovementControlComponent>();
        if (control == null)
        {
            Log.Write("Toggle FAILED: the character has no CharacterMovementControlComponent.");
            return false;
        }
        _selfToggle = true;   // so our own toggle postfix knows this one is ours
        try
        {
            control.RequestCrouchToggle();
            _toggles++;
        }
        catch (Exception ex)
        {
            Log.Write($"Toggle FAILED: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
        finally
        {
            _selfToggle = false;
        }
        return true;
    }

    /// <summary>Changes mode, restarts the mode timer and logs the change (if a reason is given).</summary>
    private static void SetMode(Mode mode, string? why)
    {
        if (why != null)
            Log.Write($"{_mode} -> {mode}: {why}.");
        _mode = mode;
        _modeSinceMs = Clock.ElapsedMilliseconds;
    }
}
