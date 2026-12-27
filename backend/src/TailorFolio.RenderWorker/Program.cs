using System.Runtime.InteropServices;
using System.Text.Json;
using TailorFolio.Contracts.Rendering;
using TailorFolio.RenderWorker.Rendering;

if (args is not [var jobText, var staging, var node, var script, var assets] ||
    !Guid.TryParseExact(jobText, "D", out var job) || !Path.IsPathFullyQualified(node))
{
    Console.Error.WriteLine("Usage: TailorFolio.RenderWorker JOB_ID PRIVATE_STAGE NODE RENDER_SCRIPT ASSET_DIRECTORY < approved-bundle.json");
    return 2;
}

using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    timeout.Cancel();
};
using var termination = OperatingSystem.IsLinux() ? PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
{
    context.Cancel = true;
    timeout.Cancel();
}) : null;
var token = timeout.Token;
try
{
    var bytes = new byte[PdfRenderPackage.MaxBytes + 1];
    await using var input = Console.OpenStandardInput();
    var length = await input.ReadAtLeastAsync(bytes, bytes.Length, false, token);
    var renderer = new BrowserRenderer(node, Path.GetFullPath(script), Path.GetFullPath(assets));
    var result = await new PdfStage(Path.GetFullPath(staging)).SaveAsync(job, bytes.AsMemory(0, length),
        renderer.RenderAsync, token);
    Console.WriteLine(JsonSerializer.Serialize(result));
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
    System.ComponentModel.Win32Exception or OperationCanceledException or JsonException)
{
    Console.Error.WriteLine("PDF staging failed. Check the approved package, renderer and private staging directory.");
    return 1;
}
