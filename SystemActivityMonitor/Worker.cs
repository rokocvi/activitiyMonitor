using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Data.Sqlite;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SystemActivityMonitor
{
    public class Worker : BackgroundService
    {
        private readonly ILogger<Worker> _logger;
        private readonly string _dbPath = @"C:\Logs\activity_log.db";
        private Process _sessionProcess;

        public Worker(ILogger<Worker> logger)
        {
            _logger = logger;
            Directory.CreateDirectory(Path.GetDirectoryName(_dbPath));

            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText =
                @"CREATE TABLE IF NOT EXISTS ActivityLog (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    EventType TEXT NOT NULL,
                    Details TEXT,
                    Timestamp TEXT NOT NULL
                );";
            cmd.ExecuteNonQuery();
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            LogEvent("Računalo upaljeno", $"Servis pokrenut u {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            // pokreni helper proces u aktivnoj korisničkoj sesiji
            StartUserSessionMonitor();

            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
        }

        private void StartUserSessionMonitor()
        {
            try
            {
                uint sessionId = WTSGetActiveConsoleSessionId();
                IntPtr userToken = IntPtr.Zero;

                if (WTSQueryUserToken(sessionId, out userToken))
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = Path.Combine(AppContext.BaseDirectory, "SystemActivityMonitor.exe"),
                        Arguments = "session",
                        UseShellExecute = false,
                        LoadUserProfile = true
                    };

                    CreateProcessAsUser(userToken, null, psi.FileName + " " + psi.Arguments, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, new STARTUPINFO(), out PROCESS_INFORMATION procInfo);
                    _logger.LogInformation("Pokrenut helper proces u korisničkoj sesiji.");
                }
                else
                {
                    _logger.LogWarning("Nije moguće dohvatiti korisnički token.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Greška pri pokretanju helper procesa.");
            }
        }

        private void LogEvent(string eventType, string details)
        {
            using var connection = new SqliteConnection($"Data Source={_dbPath}");
            connection.Open();
            var cmd = connection.CreateCommand();
            cmd.CommandText = "INSERT INTO ActivityLog (EventType, Details, Timestamp) VALUES ($e, $d, $t)";
            cmd.Parameters.AddWithValue("$e", eventType);
            cmd.Parameters.AddWithValue("$d", details);
            cmd.Parameters.AddWithValue("$t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.ExecuteNonQuery();
        }

        [DllImport("wtsapi32.dll", SetLastError = true)]
        static extern bool WTSQueryUserToken(uint sessionId, out IntPtr Token);

        [DllImport("kernel32.dll")]
        static extern uint WTSGetActiveConsoleSessionId();

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CreateProcessAsUser(
            IntPtr hToken,
            string lpApplicationName,
            string lpCommandLine,
            IntPtr lpProcessAttributes,
            IntPtr lpThreadAttributes,
            bool bInheritHandles,
            int dwCreationFlags,
            IntPtr lpEnvironment,
            string lpCurrentDirectory,
            [In] STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [StructLayout(LayoutKind.Sequential)]
        struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public uint dwProcessId;
            public uint dwThreadId;
        }
    }
}
