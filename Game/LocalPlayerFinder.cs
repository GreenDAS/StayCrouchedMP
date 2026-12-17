// Finds THIS player (the one at this computer) through greensutil's Player class. One job only.
using GreensUtil;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;

namespace StayCrouchedMP.Game;

/// <summary>
/// The local player, as greensutil's <see cref="Player"/>, found by the game's own player id
/// (greensutil reads ClientPlayersSessionComponent.LocalPlayerIdentity once a second).
///
/// Dan's ID rule, through greensutil's <see cref="Lookup{T}"/>: once a world is loaded, look once a
/// second; every miss is logged with its reason; after 5 misses in a row, give up for this world and
/// log "Couldn't find the local player" (the plugin then does nothing until the next world).
///
/// The character itself is asked from the game on every client tick through
/// <see cref="Player.LocalCharacter"/> (the bottom of what this player controls), so a respawn or a
/// seat change is seen at once. No character (dead, loading) is normal and is not a failed lookup.
/// </summary>
internal sealed class LocalPlayerFinder
{
    private readonly PluginLog _log;
    private Lookup<Player> _lookup;
    // Read on the client tick, written on the engine thread.
    private volatile Player? _player;
    private bool _reportedGiveUp;

    public LocalPlayerFinder(PluginLog log)
    {
        _log = log;
        _lookup = NewLookup();
    }

    /// <summary>The local player, or null until found (or after giving up).</summary>
    public Player? Player => _player;

    /// <summary>Engine thread, once a second: look for the local player while a world is loaded.</summary>
    public void OnSecond(Session? client)
    {
        if (client == null)
        {
            Forget();
            return;
        }
        // greensutil makes new Player objects for each world; follow it if it changed.
        var current = _player;
        if (current != null && !ReferenceEquals(current, Player.Local) && Player.Local != null)
        {
            _log.Write($"Local player changed ({current} -> {Player.Local}).");
            Forget();
        }
        if (_player != null || _lookup.GaveUp)
            return;
        var found = _lookup.Try(() => Player.Local is { } me
            ? (me, "")
            : (null, "greensutil doesn't know the local player yet (Player.Local is null)"));
        if (found != null)
        {
            _player = found;
            _log.Write($"Local player: {found}.");
        }
        else if (_lookup.GaveUp && !_reportedGiveUp)
        {
            _reportedGiveUp = true;
            _log.Write($"{_lookup.StatusMessage}: stay-crouched is off until the next world.");
        }
    }

    /// <summary>Client thread: this player's character now, or null (none yet, dead, or player unknown).</summary>
    public Entity? Character(Session client) => _player?.LocalCharacter(client);

    /// <summary>World closed or player changed: start over.</summary>
    public void Forget()
    {
        _player = null;
        _reportedGiveUp = false;
        _lookup = NewLookup();
    }

    private Lookup<Player> NewLookup() => new("the local player", _log);
}
