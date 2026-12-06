using ApecShield.Infrastructure.Compliance;

// Usage: dotnet run --project tools/DataInventory [-- <output path>]
var output = args.Length > 0 ? args[0] : Path.Combine(FindRoot(), "docs", "DATA_INVENTORY.md");
await File.WriteAllTextAsync(output, DataInventoryGenerator.Markdown(DataInventoryGenerator.DesignModel()));
await Console.Out.WriteLineAsync($"Wrote {output}");

static string FindRoot()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "apec-shield-backend.slnx")))
    {
        directory = directory.Parent;
    }

    return directory?.FullName ?? throw new InvalidOperationException("Run inside the apec-shield-backend repository.");
}
