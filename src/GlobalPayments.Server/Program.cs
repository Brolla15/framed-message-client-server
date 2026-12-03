using GlobalPayments.Server;

var builder = ServerApplication.CreateBuilder(args);
using var host = builder.Build();
return await ServerApplication.Run(host);
