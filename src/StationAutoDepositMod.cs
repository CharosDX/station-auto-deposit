using Kiln;

namespace StationAutoDeposit;

/// <summary>
/// Station Auto Deposit: every IntervalSeconds (config, default 60) the production stations of the chosen types move their
/// finished items and the items of an old recipe into the Magic chests of their base that take deposits: by default only
/// into a chest that already holds the item (like Quick Stack), with NewItemsToAnyChest into any chest with room
/// (Stations.CollectToBase). Queued inputs stay in the station. "Current output" opts the stations in as Kiln output
/// sources, so crafting can use what their current recipe makes while it is still inside.
/// </summary>
public sealed class StationAutoDepositMod : Mod
{
    private const int MaxChestsPerItem = 3;   // a full chest: try the next chest that holds the item, up to this many

    private ModConfig<SadConfig> _cfg = null!;
    private long _firstPassMs;      // when the first pass of this world may run
    private long _lastPassMs = -1;  // when the last pass started; -1: none yet
    private bool _running;
    private int _lastNoRoom = -1;
    private bool _lendPending = true, _lendOk;
    private int _lentSinceStart;
    private readonly HashSet<string> _warned = new();   // station/item/status already warned about this world

    /// <summary>A warning that would repeat every pass (a chest that keeps refusing) is written once per world.</summary>
    private void WarnOnce(string id, string message)
    {
        if (_warned.Add(id)) Log.Warn(message);
    }

    public override void OnLoad()
    {
        _cfg = Config.Register<SadConfig>(ConfigKind.Server);
        if (!Capabilities.Is("stations.read") || !Capabilities.Is("stations.control") || !Capabilities.Is("items.move"))
        {
            Log.Warn("mod NOT active: Kiln cannot read or empty stations on this game build (stations.read / stations.control / items.move); see kiln.log");
            return;
        }
        _firstPassMs = Environment.TickCount64 + 15_000;   // let the world load first
        _cfg.Changed += _ => _lendPending = true;
        _lendOk = Capabilities.Is("stations.output_sources");
        if (_lendOk) _ = Stations.OutputSources();   // starts kiln.stations' managed side, so kept opt-ins come back
        else Log.Warn("lending current outputs is off: Kiln's station outputs are not available on this game build");
        Context.Tick.Pre += OnPre;
        Log.Info($"{Context.Info.Name} {Context.Info.Version} loaded, every {_cfg.Value.IntervalSeconds} s");
    }

    private int Interval() => Math.Max(10, _cfg.Value.IntervalSeconds);

    [Subscribe]
    private void OnServerStarted(ServerStartedEvent e) { _lendPending = true; _lentSinceStart = 0; _lastNoRoom = -1; _warned.Clear(); }

    [Subscribe]
    private void OnStationPlaced(StationPlacedEvent e)
    {
        if (Stations.Scanned && Lend(e.Station) && ++_lentSinceStart % 10 == 0) Log.Info($"stations lending their current recipe's items: {_lentSinceStart} so far");
    }

    private void LendAll()
    {
        int on = 0;
        try
        {
            foreach (var station in Stations.All().ToList()) if (Lend(station)) on++;
        }
        catch (KilnUnavailableException) { return; }   // no world (any more): the next start lends again
        if (on > 0) Log.Info($"stations lending their current recipe's items: {on}");   // at a world's start the stations arrive later, one by one
    }

    /// <summary>Opts a station of our types in or out of Kiln's station outputs, as the config says.</summary>
    private bool Lend(EntityId station)
    {
        if (!_lendOk) return false;
        try
        {
            var template = Stations.Read(station)?.Template;
            if (template is null || !StationTypes.ByTemplate.TryGetValue(template, out var key)) return false;
            bool want = _cfg.Value.Enabled && _cfg.Value.CurrentOutput && _cfg.Value.Stations.IsOn(key);
            if (Stations.IsOutputSource(station) != want) Stations.SetOutputSource(station, want);
            return want;
        }
        catch (Exception ex)
        {
            Log.Warn($"station {station}: {ex.Message}");
            return false;
        }
    }

    private void OnPre(in TickInfo tick)
    {
        if (_lendPending && Stations.Scanned)
        {
            _lendPending = false;
            LendAll();
        }
        if (_running || !_cfg.Value.Enabled || !Stations.Scanned) return;
        long now = Environment.TickCount64;
        // Due one interval after the last pass, read from the config each time: a changed interval
        // (shorter or longer) counts at once, and changing other settings moves nothing.
        long due = _lastPassMs < 0 ? _firstPassMs : _lastPassMs + Interval() * 1000L;
        if (now < due) return;
        _lastPassMs = now;
        _ = Pass();
    }

    private async Task Pass()
    {
        _running = true;
        int stations = 0, stacks = 0, noRoom = 0;
        try
        {
            foreach (var station in Stations.All().ToList())   // a copy: the awaits below let new stations arrive
            {
                var info = Stations.Read(station);
                if (info?.Template is null || !StationTypes.ByTemplate.TryGetValue(info.Template, out var key)) continue;
                if (!_cfg.Value.Stations.IsOn(key)) continue;
                if (info.Outputs.Count == 0 && info.Leftovers.Count == 0) continue;

                if (_cfg.Value.NewItemsToAnyChest)
                {
                    var r = await Stations.CollectToBase(station, null, CollectWhat.All);   // continues on the tick thread
                    if (r.Status is StationActionStatus.Dropped) return;   // the world closed
                    Count(r, key, station, ref stations, ref stacks, ref noRoom);
                    continue;
                }

                // Like Quick Stack: each item only into a Magic chest that already holds it.
                bool movedHere = false, keptHere = false;
                var items = info.Outputs.Concat(info.Leftovers).Select(s => s.Item).Distinct().ToList();
                foreach (var item in items)
                {
                    for (int attempt = 0; ; attempt++)
                    {
                        var chest = ChestHolding(info.Base, item);
                        if (chest is null) { keptHere = true; break; }
                        int before = InStation(station, item);
                        var r = await Stations.Collect(station, chest.Value, item, CollectWhat.All);
                        if (r.Status is StationActionStatus.Dropped) return;   // the world closed
                        // Collect reports Done when the chest took only what fitted (seen in game: 1 of 198),
                        // so count what is left in the station instead of trusting the status.
                        int after = InStation(station, item);
                        bool moved = after < before;
                        if (moved) { movedHere = true; stacks += r.Changes.Count; }
                        if (moved && after > 0 && attempt + 1 < MaxChestsPerItem) continue;   // that chest is full now: the next one
                        if (after > 0 && r.Status is StationActionStatus.Done or StationActionStatus.Partial or StationActionStatus.NoRoom) keptHere = true;
                        else if (r.Status is not (StationActionStatus.Done or StationActionStatus.Partial or StationActionStatus.NoRoom
                                 or StationActionStatus.Unchanged or StationActionStatus.NotAStation))
                            WarnOnce($"{station}/{item}/{r.Status}", $"{key} {station}: {r.Status} {r.Message}");
                        break;
                    }
                    if (!Stations.IsStation(station)) break;   // torn down meanwhile
                }
                if (movedHere) stations++;
                if (keptHere) noRoom++;
            }
        }
        catch (KilnUnavailableException)
        {
            return;   // no world (any more), e.g. the host closed it during the pass; the next world starts over
        }
        catch (Exception ex)
        {
            Log.Warn($"pass failed: {ex.Message}");
        }
        finally
        {
            _running = false;
        }

        if (stations > 0) Log.Info($"moved {stacks} stack(s) from {stations} station(s) into Magic chests");
        if (noRoom != _lastNoRoom)
        {
            if (noRoom > 0) Log.Info(_cfg.Value.NewItemsToAnyChest
                ? $"{noRoom} station(s) kept items: no Magic chest with room that takes deposits in their base"
                : $"{noRoom} station(s) kept items: no Magic chest in their base holds that item yet (or it is full)");
            _lastNoRoom = noRoom;
        }
    }

    private void Count(StationResult r, string key, EntityId station, ref int stations, ref int stacks, ref int noRoom)
    {
        switch (r.Status)
        {
            case StationActionStatus.Done:
                stations++; stacks += r.Changes.Count; break;
            case StationActionStatus.Partial:
                stations++; stacks += r.Changes.Count; noRoom++; break;
            case StationActionStatus.NoRoom:
            case StationActionStatus.NoBase:
                noRoom++; break;
            case StationActionStatus.Unchanged:
            case StationActionStatus.NotAStation:   // torn down during the pass
                break;
            default:
                WarnOnce($"{station}/{r.Status}", $"{key} {station}: {r.Status} {r.Message}"); break;
        }
    }

    /// <summary>How many of <paramref name="item"/> the station holds as outputs and leftovers (0 when it is gone).</summary>
    private static int InStation(EntityId station, ItemId item)
    {
        var i = Stations.Read(station);
        return i is null ? 0 : i.Outputs.Concat(i.Leftovers).Where(s => s.Item == item).Sum(s => s.Count);
    }

    /// <summary>A Magic chest of the base that takes deposits, already holds <paramref name="item"/> and has room.</summary>
    private static EntityId? ChestHolding(BaseId baseId, ItemId item)
    {
        // The game's pick: a chest that holds the item and has room first, else one with a free slot (which we don't want).
        var best = Bases.FindRoomFor(baseId, item);
        return best is not null && (Items.Read(best.Value)?.Count(item) ?? 0) > 0 ? best : null;
    }
}
