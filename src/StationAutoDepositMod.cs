using Kiln;

namespace StationAutoDeposit;

/// <summary>
/// Station Auto Deposit: every few seconds (config, default 60) the production stations of the chosen types move their
/// finished items and the items of an old recipe into the Magic chests of their base that take deposits
/// (Stations.CollectToBase). Queued inputs stay in the station. Items then count for crafting the game's own way.
/// </summary>
public sealed class StationAutoDepositMod : Mod
{
    private ModConfig<SadConfig> _cfg = null!;
    private long _nextPassMs;
    private bool _running;
    private int _lastNoRoom = -1;
    private bool _lendPending = true, _lendOk;
    private int _lentSinceStart;

    public override void OnLoad()
    {
        _cfg = Config.Register<SadConfig>(ConfigKind.Server);
        if (!Capabilities.Is("stations.read") || !Capabilities.Is("stations.control") || !Capabilities.Is("items.move"))
        {
            Log.Warn("mod NOT active: Kiln cannot read or empty stations on this game build (stations.read / stations.control / items.move); see kiln.log");
            return;
        }
        _nextPassMs = Environment.TickCount64 + 15_000;   // let the world load first
        _cfg.Changed += _ => _lendPending = true;
        _lendOk = Capabilities.Is("stations.output_sources");
        if (_lendOk) _ = Stations.OutputSources();   // starts kiln.stations' managed side, so kept opt-ins come back
        else Log.Warn("lending current outputs is off: Kiln's station outputs are not available on this game build");
        Context.Tick.Pre += OnPre;
        Log.Info($"{Context.Info.Name} {Context.Info.Version} loaded, every {_cfg.Value.IntervalSeconds} s");
    }

    [Subscribe]
    private void OnServerStarted(ServerStartedEvent e) { _lendPending = true; _lentSinceStart = 0; }

    [Subscribe]
    private void OnStationPlaced(StationPlacedEvent e)
    {
        if (Stations.Scanned && Lend(e.Station) && ++_lentSinceStart % 10 == 0) Log.Info($"stations lending their current recipe's items: {_lentSinceStart} so far");
    }

    private void LendAll()
    {
        int on = 0;
        foreach (var station in Stations.All()) if (Lend(station)) on++;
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
        long now = Environment.TickCount64;
        if (_running || now < _nextPassMs) return;
        _nextPassMs = now + Math.Max(10, _cfg.Value.IntervalSeconds) * 1000L;
        if (!_cfg.Value.Enabled || !Stations.Scanned) return;
        _ = Pass();
    }

    private async Task Pass()
    {
        _running = true;
        int stations = 0, stacks = 0, noRoom = 0;
        try
        {
            foreach (var station in Stations.All())
            {
                var info = Stations.Read(station);
                if (info?.Template is null || !StationTypes.ByTemplate.TryGetValue(info.Template, out var key)) continue;
                if (!_cfg.Value.Stations.IsOn(key)) continue;
                if (info.Outputs.Count == 0 && info.Leftovers.Count == 0) continue;

                if (_cfg.Value.NewItemsToAnyChest)
                {
                    var r = await Stations.CollectToBase(station, null, CollectWhat.All);   // continues on the tick thread
                    Count(r, key, station, ref stations, ref stacks, ref noRoom);
                    continue;
                }

                // Like Quick Stack: each item only into a Magic chest that already holds it.
                bool movedHere = false, keptHere = false;
                var items = info.Outputs.Concat(info.Leftovers).Select(s => s.Item).Distinct().ToList();
                foreach (var item in items)
                {
                    var chest = ChestHolding(info.Base, item);
                    if (chest is null) { keptHere = true; continue; }
                    var r = await Stations.Collect(station, chest.Value, item, CollectWhat.All);
                    if (r.Status is StationActionStatus.Done or StationActionStatus.Partial) { movedHere = true; stacks += r.Changes.Count; }
                    if (r.Status is StationActionStatus.Partial or StationActionStatus.NoRoom) keptHere = true;
                    else if (r.Status is not (StationActionStatus.Done or StationActionStatus.Unchanged))
                        Log.Warn($"{key} {station}: {r.Status} {r.Message}");
                }
                if (movedHere) stations++;
                if (keptHere) noRoom++;
            }
        }
        catch (KilnUnavailableException ex)
        {
            Log.Warn($"mod NOT active: {ex.Message}");
            _cfg.Value.Enabled = false;   // for this session only; the file keeps its value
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
                break;
            default:
                Log.Warn($"{key} {station}: {r.Status} {r.Message}"); break;
        }
    }

    /// <summary>A Magic chest of the base that takes deposits, already holds <paramref name="item"/> and has room.</summary>
    private static EntityId? ChestHolding(BaseId baseId, ItemId item)
    {
        var best = Bases.FindRoomFor(baseId, item);   // the game's pick: a chest with the item and room first
        if (best is not null && (Items.Read(best.Value)?.Count(item) ?? 0) > 0) return best;
        foreach (var chest in Bases.Storage(baseId, deposit: true))
        {
            var inv = Items.Read(chest);
            if (inv is not null && inv.Count(item) > 0 && inv.FreeSlots() > 0) return chest;
        }
        return null;
    }
}
