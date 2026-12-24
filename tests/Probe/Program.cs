// Prints what the app would show, without a window. Only reads.
using GraphicsMemory.Core;
if (args is ["close" or "end", var id])
{   // only for test windows that the tester started
    var p = System.Diagnostics.Process.GetProcessById(int.Parse(id)); var a = new AppUse { Key = "t", Name = "t", Kind = AppKind.App, MB = 0, Processes = [new(p.Id, p.StartTime.ToFileTime())] };
    Console.WriteLine(args[0] == "close" ? await Closer.AskAsync(a, TimeSpan.FromSeconds(3)) : await Closer.EndAsync(a)); return;
}
using var r = new LiveReader(); var none = new Dictionary<string, Choice>();
for (var i = 0; i < 3; i++)
{
    var w = System.Diagnostics.Stopwatch.StartNew(); var s = r.Read(none); w.Stop();
    if (i < 2) { Console.WriteLine($"read {i + 1}: {w.ElapsedMilliseconds} ms, used {s.Used:0.0}"); Thread.Sleep(1000); continue; }
    Console.WriteLine($"read 3: {w.ElapsedMilliseconds} ms\ncard {s.Card?.ShortName} {s.Card?.BoxGB} GB {s.Card?.MemoryMB:0} MB, screens {s.Card?.Screens}, second {s.Second?.ShortName}\nlimit {s.Limit}, used {s.Used:0.0}, HAGS {s.Hags}\nvalues {s.Values.Effective} key {s.Values.KeyExists} changed {s.Values.LastWrite:d MMM yyyy, HH:mm}");
    var a = Limits.Advise(s.Card?.MemoryMB ?? 0, s.Groups.WindowsMB, s.Values.Effective); Console.WriteLine($"advice {a}");
    Console.WriteLine($"Windows {s.Groups.WindowsMB:0.0}: " + string.Join(", ", s.Groups.WindowsParts.Select(p => $"{p.Name} {p.MB:0.0}")));
    foreach (var x in s.Groups.Apps) Console.WriteLine($"{x.MB,8:0.0}  {x.Kind,-8} {x.Name}  [{x.Note}] {x.Action} ticked={x.Selected} ask={x.AskChoice} intel={(x.Path is null ? null : GpuChoice.Read(x.Path))} processes={x.Processes.Count}");
}
