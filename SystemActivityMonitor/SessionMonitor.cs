using Microsoft.Data.Sqlite;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace SystemActivityMonitor
{
    public class SessionMonitor
    {
        private static readonly string _dbPath = @"C:\Logs\activity_log.db";
        private static readonly TimeSpan _idleThreshold = TimeSpan.FromMinutes(3);
        private static DateTime? _idleStart = null;

        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_dbPath));

            while (true)
            {
                TimeSpan idle = GetIdleTime();

                if (idle >= _idleThreshold)
                {
                    if (_idleStart == null)
                    {
                        // točno vrijeme kada je korisnik postao neaktivan
                        _idleStart = DateTime.Now - idle;
                        Log("Neaktivnost započela", "Početak neaktivnosti");
                    }
                }
                else
                {
                    if (_idleStart != null)
                    {
                        var end = DateTime.Now;
                        var duration = end - _idleStart.Value;

                        // Trajanje u minutama i sekundama
                        string durationStr = $"{(int)duration.TotalMinutes} min {duration.Seconds} sek";

                        Log("Neaktivnost završila", $"Trajanje: {durationStr}");
                        _idleStart = null;
                    }
                }

                Thread.Sleep(1000); // provjera svake sekunde
            }
        }

        private static void Log(string type, string details)
        {
            using var conn = new SqliteConnection($"Data Source={_dbPath}");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO ActivityLog (EventType, Details, Timestamp) VALUES ($t, $d, $ts)";
            cmd.Parameters.AddWithValue("$t", type);
            cmd.Parameters.AddWithValue("$d", details);
            cmd.Parameters.AddWithValue("$ts", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.ExecuteNonQuery();
        }

        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        private static TimeSpan GetIdleTime()
        {
            LASTINPUTINFO info = new LASTINPUTINFO();
            info.cbSize = (uint)Marshal.SizeOf(info);
            GetLastInputInfo(ref info);
            uint idleTicks = (uint)Environment.TickCount - info.dwTime;
            return TimeSpan.FromMilliseconds(idleTicks);
        }
    }

}
