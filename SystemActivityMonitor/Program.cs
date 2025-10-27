using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;

namespace SystemActivityMonitor
{
    public class Program
    {
        public static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "session")
            {
                SessionMonitor.Run();
                return;
            }

            Host.CreateDefaultBuilder(args)
                .UseWindowsService(options => options.ServiceName = "System Activity Monitor")
                .ConfigureServices(services =>
                {
                    services.AddHostedService<Worker>();
                })
                .Build()
                .Run();
        }
    }
}
