using PropertyHub.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddJsonConsole(options => options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffK");
builder.Services.AddHostedService<Worker>();
await builder.Build().RunAsync();
