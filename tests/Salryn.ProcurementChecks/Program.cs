await Salryn.Tests.LpiProcureToPayRuntimeChecks.RunAsync();

Console.WriteLine("PROCUREMENT RUNTIME REGRESSION PASSED");

await WarehouseReceivingChecks.RunAsync();
