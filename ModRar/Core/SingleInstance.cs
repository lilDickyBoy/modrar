using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

namespace ModRar.Core
{
    /// <summary>
    /// When several files are right-clicked, Explorer may start ModRar once per file.
    /// The first one collects the others' paths for a moment, so "Compress" makes ONE archive of all of them.
    /// </summary>
    public static class SingleInstance
    {
        public static List<string> Collect(string verb, List<string> mine)
        {
            var name = "ModRar." + verb + "." + Process.GetCurrentProcess().SessionId;
            bool leader;
            var mutex = new Mutex(true, @"Local\" + name, out leader);
            if (!leader)
            {
                mutex.Dispose();
                for (int i = 0; i < 30; i++)
                {
                    try
                    {
                        using (var c = new NamedPipeClientStream(".", name, PipeDirection.Out))
                        {
                            c.Connect(150);
                            var data = Encoding.UTF8.GetBytes(string.Join("\n", mine) + "\n");
                            c.Write(data, 0, data.Length);
                            c.Flush();
                        }
                        return null;   // handed over – this process just exits
                    }
                    catch { Thread.Sleep(40); }
                }
                return mine;           // couldn't reach the first one: work alone
            }

            var all = new List<string>(mine);
            var quietUntil = DateTime.UtcNow.AddMilliseconds(700);
            try
            {
                while (DateTime.UtcNow < quietUntil)
                {
                    var server = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    try
                    {
                        var wait = server.WaitForConnectionAsync();
                        var left = (int)Math.Max(1, (quietUntil - DateTime.UtcNow).TotalMilliseconds);
                        if (!wait.Wait(left)) break;
                        using (var r = new StreamReader(server, Encoding.UTF8))
                        {
                            string l;
                            while ((l = r.ReadLine()) != null) if (l.Trim().Length > 0) all.Add(l.Trim());
                        }
                        quietUntil = DateTime.UtcNow.AddMilliseconds(600);
                    }
                    catch { break; }
                    finally { try { server.Dispose(); } catch { } }
                }
            }
            finally
            {
                try { mutex.ReleaseMutex(); } catch { }
                mutex.Dispose();
            }
            // de-duplicate, keep order
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<string>();
            foreach (var p in all) if (seen.Add(p)) result.Add(p);
            return result;
        }
    }
}
