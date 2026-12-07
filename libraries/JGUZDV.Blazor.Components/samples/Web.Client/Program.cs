using JGUZDV.Blazor.Hosting;

var builder = JGUZDVWebAssemblyApplicationBuilder.CreateDefault(args);

builder.Logging.SetMinimumLevel(LogLevel.Debug);

var host = await builder.BuildAsync();
await host.RunAsync();