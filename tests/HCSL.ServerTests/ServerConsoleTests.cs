using HCSL.Contracts;
using HCSL.Core;
using HCSL.Frontend;
using HCSL.Infrastructure.Server;
using System.Text.Json;
namespace HCSL.ServerTests;
public static class ServerConsoleTests
{
    public static async Task RunAsync()
    {
        foreach (var command in new[] { "version", "quit", "exit", "exec test.cfg", "status; quit", "sv_password secret", "changelevel de_dust2", "mp_roundtime NaN", "alias practice \"mp_roundtime 60; mp_freezetime 0\"", "  MixedCase  \"space ; text\"  ", "clear all", "status; clear", new string('a',4096), new string('中',4096) })
            if (ServerConsoleRules.Validate(command) != command || ServerConsoleRules.Parse(command).IsMutation) throw new Exception("General console modified or rejected text.");
        foreach (var clear in new[] { "clear", " CLEAR ", "Clear" })
            if (!ServerConsoleRules.IsClearCommand(clear)) throw new Exception("Local clear command was not recognized.");
        foreach (var forwarded in new[] { "clear all", "status; clear", "clear; status" })
            if (ServerConsoleRules.IsClearCommand(forwarded)) throw new Exception("Compound clear command was intercepted.");
        foreach (var invalid in new[] { "", " ", "status\nquit", "status\rquit", "status\0", "echo\tbad", "echo\u001bbad", "echo\u007f", "echo\u2028bad", "echo\u2029bad", "echo\ud800", "echo\udc00", new string('a',4097) })
        {
            try { ServerConsoleRules.Validate(invalid); throw new Exception("Bad transport input accepted."); }
            catch (ServerException) { }
        }
        if (JsonSerializer.Deserialize<ServerConsoleCommand>("{\"Text\":\"status\"}")!.ConfirmMutation) throw new Exception("Legacy flag default changed.");
        var echoAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var echo = new ConsoleEchoWindow();
        echo.Record("ciallo", echoAt);
        if (!echo.TryConsume("ciallo", echoAt.AddMilliseconds(200), out var echoed) || echoed != "ciallo")
            throw new Exception("The engine echo of a written command was not recognized.");
        if (echo.TryConsume("ciallo", echoAt.AddMilliseconds(300), out _))
            throw new Exception("One written command marked two log lines.");
        echo.Record("status", echoAt);
        if (echo.TryConsume("status", echoAt + ConsoleEcho.Window + TimeSpan.FromSeconds(1), out _))
            throw new Exception("An echo outside the window was recognized.");
        if (!ConsoleEcho.Matches("] mp_roundtime 60  ", "mp_roundtime 60"))
            throw new Exception("Engine prompt characters defeated the echo match.");
        if (ConsoleEcho.Matches("mp_roundtime 6", "mp_roundtime 60"))
            throw new Exception("A different command was mistaken for an echo.");
        // Search rules: every occurrence, per row, with optional case matching and overlapping hits.
        var searched = LogSearch.Find(["aXa", "bb", ""], "a");
        if (searched.Count != 2 || searched[0] != new LogMatch(0, 0, 1) || searched[1] != new LogMatch(0, 2, 1))
            throw new Exception("Search must report every occurrence in row order.");
        if (LogSearch.Find(["aXa"], "A").Count != 2 || LogSearch.Find(["aXa"], "A", matchCase: true).Count != 0)
            throw new Exception("Case sensitivity must change the matches, not only the highlight.");
        var overlapping = LogSearch.Find(["aaa"], "aa");
        if (overlapping.Count != 2 || overlapping[0].Start != 0 || overlapping[1].Start != 1)
            throw new Exception("Overlapping matches must be found, like an editor's find.");
        if (LogSearch.Find(["abc"], "").Count != 0 || LogSearch.Find(["abc"], null).Count != 0)
            throw new Exception("An empty query matches nothing.");
        if (LogSearch.Step(5, -1, 1) != 0 || LogSearch.Step(5, 4, 1) != 0 || LogSearch.Step(5, 0, -1) != 4)
            throw new Exception("Match navigation must wrap at both ends.");
        if (LogSearch.Step(0, -1, 1) != -1) throw new Exception("An empty match list has no current match.");
        if (LogSearch.Counter(0, -1) != "无匹配" || LogSearch.Counter(8, 0) != "1 / 8" || LogSearch.Counter(8, 7) != "8 / 8")
            throw new Exception("The counter must show the position and the total.");
        var unknown = await new ServerClient(new BrokenClient()).SendConsoleAsync(new(Guid.NewGuid(), Guid.NewGuid(), "status"));
        if (unknown.Delivery != ConsoleDelivery.Unknown) throw new Exception("Connection loss must be unknown.");
        var fake = new FakeClient();
        using var controller = new ServerController(fake, a => a(), activeInterval: TimeSpan.FromHours(1), idleInterval: TimeSpan.FromHours(1));
        await controller.ConnectAsync();
        if (!controller.ConsoleHistoryEnabled) throw new Exception("History must default on.");
        await controller.SendConsoleAsync(Guid.NewGuid(), "status");
        if (fake.Sends != 0) throw new Exception("Wrong RunId sent.");
        // The engine echo flag must reach the view as-is, and only on the marked line.
        fake.Lines = [new ServerLogLine(1, "ciallo", null, true), new ServerLogLine(2, "Unknown command 'ciallo'!")];
        controller.SetLogsVisible(true);
        await controller.RefreshLogsAsync();
        var echoedRows = controller.ConsoleRows;
        if (echoedRows.Count != 2 || !echoedRows[0].Echo || echoedRows[1].Echo)
            throw new Exception("The server echo flag was lost or applied to the wrong row.");
        if (!echoedRows[0].DisplayText.EndsWith("ciallo", StringComparison.Ordinal))
            throw new Exception("The echo row must render as engine output.");
        // Later assertions page logs of their own; keep this fixture from leaking into them.
        fake.Lines = [];
        var loadingFake = new FakeClient { State = ServerState.LoadingMap };
        using (var loading = new ServerController(loadingFake, a => a(), activeInterval: TimeSpan.FromHours(1), idleInterval: TimeSpan.FromHours(1)))
        {
            await loading.ConnectAsync();
            if (!loading.CanInputConsole || !loading.CanSendConsole) throw new Exception("Console was locked while the PTY was active but the map was not ready.");
            await loading.SendConsoleAsync(loadingFake.Run, "host_workshop_collection 3570801975");
            if (loadingFake.Sends != 1 || loadingFake.Last!.Text != "host_workshop_collection 3570801975") throw new Exception("Loading-state console command was not sent.");
        }
        await controller.SendConsoleAsync(fake.Run, "sv_password secret");
        if (fake.Sends != 1 || controller.ConsoleHistory.Count != 0 || controller.ConsoleRows.Any(r => r.Text.Contains("secret"))) throw new Exception("Sensitive command display/history leaked.");
        await controller.SendConsoleAsync(fake.Run, "mp_roundtime 60; exec practice.cfg");
        if (fake.Sends != 2 || controller.ConsoleHistory.Count != 1 || fake.Last!.ConfirmMutation || controller.ConsoleRows.Any(r => r.Text.Contains("mp_roundtime 60"))) throw new Exception("General input/history not supported, or the host echoed the input into the log.");
        controller.ConsoleHistoryEnabled = false;
        await controller.SendConsoleAsync(fake.Run, "status");
        if (controller.ConsoleHistory.Count != 0) throw new Exception("Disabled history recorded text.");
        controller.ConsoleHistoryEnabled = true;
        for (var i=0;i<55;i++) await controller.SendConsoleAsync(fake.Run,"echo " + i);
        if (controller.ConsoleHistory.Count != 50) throw new Exception("Unbounded history.");
        controller.ClearConsoleHistory();
        if (controller.ConsoleHistory.Count != 0) throw new Exception("Clear failed.");
        var cursorBeforeClear = controller.LogCursor;
        if (!controller.TryClearConsole(" CLEAR ") || fake.Sends != 58)
            throw new Exception("Local clear command was not recognized without sending it.");
        if (controller.ConsoleRows.Count != 0 || controller.LogLineCount != 0 || controller.ConsoleStatus.Length != 0 || controller.LogCursor != cursorBeforeClear)
            throw new Exception("Local console display clear changed the cursor or retained rows.");
        if (controller.TryClearConsole("clear all") || controller.TryClearConsole("status; clear"))
            throw new Exception("Compound clear command was intercepted.");
        fake.Lines = [new ServerLogLine(cursorBeforeClear + 1, "after clear")];
        await controller.RefreshLogsAsync();
        if (controller.ConsoleRows.Count != 1 || controller.ConsoleRows[0].Text != "after clear")
            throw new Exception("New log lines did not appear after local clear.");
        fake.Lines = [];
        fake.Run=Guid.NewGuid(); await controller.RefreshAsync();
        if (controller.ConsoleRows.Count != 0 || controller.ConsoleStatus.Length != 0) throw new Exception("Run change retained input.");
        await controller.SendConsoleAsync(fake.Run, "status");
        controller.Dispose();
        if (controller.ConsoleHistory.Count != 0 || controller.ConsoleRows.Any(r => r.Id.StartsWith("input:") || r.Id.StartsWith("feedback:")))
            throw new Exception("Dispose retained command history or host-generated console rows.");
        // Status may be newer than the UI snapshot while dispatch is queued. Log paging must use
        // that returned status identity, not the old UI RunId/cursor.
        var queued = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        var pollingFake = new FakeClient();
        using (var polling = new ServerController(pollingFake, action => queued.Enqueue(action),
            activeInterval: TimeSpan.FromMilliseconds(10), idleInterval: TimeSpan.FromMilliseconds(10)))
        {
            await polling.ConnectAsync();
            while (queued.TryDequeue(out var action)) action();
            polling.SetLogsVisible(true);
            pollingFake.Run = Guid.NewGuid();
            var deadline = DateTime.UtcNow.AddSeconds(2);
            while (!pollingFake.LogRuns.Contains(pollingFake.Run) && DateTime.UtcNow < deadline) await Task.Delay(10);
            if (!pollingFake.LogRuns.Contains(pollingFake.Run)) throw new Exception("Log paging reused the stale UI RunId while dispatch was queued.");
        }
        var viewport = new ConsoleLogViewport();
        ConsoleLogRow[] rows = [new("1","same"),new("2","same"),new("3","last")];
        viewport.Capture(rows,1);
        if (viewport.Restore(rows[1..]) != 0 || viewport.ReadingPositionLost) throw new Exception("Stable anchor lost on append/shift.");
        if (viewport.Restore(rows[2..]) != 0 || !viewport.ReadingPositionLost) throw new Exception("Eviction must be explicit.");
        viewport.Reset(); if(viewport.ReadingPositionLost) throw new Exception("Latest did not clear notice.");
        var maps = new ServerMapTracker();
        maps.Observe("Created physics for de_dust2"); maps.Observe("ss_loading -> ss_active"); maps.Observe("SV: 64 player server started");
        if (!maps.Complete || maps.Map != "de_dust2") throw new Exception("Initial readiness failed.");
        maps.Observe("ss_active -> ss_dead");
        if (maps.Complete || maps.Map != null) throw new Exception("Old readiness survived map change.");
        maps.Observe("ss_dead -> ss_loading"); maps.Observe("ss_loading -> ss_active"); maps.Observe("Created physics for de_mirage");
        if (maps.Complete) throw new Exception("Map must require all evidence.");
        maps.Observe("SV: 64 player server started");
        if (!maps.Complete || maps.Map != "de_mirage") throw new Exception("New map readiness failed.");
        Console.WriteLine("PASS console.general-transport-history-markers-privacy-run-reset-scroll-anchors-map-cycle");
    }
    private sealed class BrokenClient : IDaemonClient
    {
        public Task<LocalResponse> SendAsync(LocalRequest request, CancellationToken ct=default) => throw new IOException("transport lost");
    }
    private sealed class FakeClient : IDaemonClient
    {
        public Guid Run=Guid.NewGuid(); public int Sends; public ServerConsoleCommand? Last; public ServerState State=ServerState.Running;
        public ServerLogLine[] Lines = [];
        public System.Collections.Concurrent.ConcurrentQueue<Guid> LogRuns = new();
        public Task<LocalResponse> SendAsync(LocalRequest request,CancellationToken ct=default)
        {
            if (request.Kind==RequestKind.ServerConsole)
            {
                Sends++; var c=JsonSerializer.Deserialize<ServerConsoleCommand>(request.ServerConsoleJson!)!; Last=c;
                return Task.FromResult(new LocalResponse(LocalProtocol.Version,request.Id,true,ConsoleReceiptJson:JsonSerializer.Serialize(new ServerConsoleReceipt(c.RunId,c.CommandId,ConsoleDelivery.Written,"HCSL-CONSOLE-WRITTEN",ServerConsoleRules.Display(c.Text)))));
            }
            if (request.ServerCommandJson is { } json && JsonSerializer.Deserialize<ServerCommand>(json) is { Action: ServerAction.Logs, RunId: { } logRun })
            {
                LogRuns.Enqueue(logRun);
                if (logRun != Run) throw new IOException("HCSL-SERVER-STALE: Log cursor belongs to another run.");
            }
            var snapshot=new ServerSnapshot(Run,null,State,true,"",true,false,null,0,false,Lines);
            return Task.FromResult(new LocalResponse(LocalProtocol.Version,request.Id,true,Defaults:new("/settings","/data","/library"),ServerSnapshotJson:JsonSerializer.Serialize(snapshot)));
        }
    }
}
