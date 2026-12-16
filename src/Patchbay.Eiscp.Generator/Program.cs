using System.CommandLine;
using Patchbay.Eiscp.Generator.Fetching;

var lockfileOption = new Option<FileInfo>("--lockfile") { Description = "Path to eiscp-commands.lock.json" };
var outputOption = new Option<string>("--output") { Description = "Output path" };
var yamlOption = new Option<FileInfo>("--yaml") { Description = "Path to eiscp-commands.yaml" };
var docsOption = new Option<string?>("--docs") { Description = "Directory for the generated command reference pages" };

var fetchCommand = new Command("fetch") { Description = "Fetch eiscp-commands.yaml from the pinned commit" };
fetchCommand.Add(lockfileOption);
fetchCommand.Add(outputOption);

fetchCommand.SetAction(async (parseResult, ct) =>
{
    var lockfile = parseResult.GetValue(lockfileOption)?.FullName
                   ?? throw new ArgumentException("--lockfile is required");
    var output = parseResult.GetValue(outputOption)
                 ?? throw new ArgumentException("--output is required");
    await YamlFetcher.FetchAsync(lockfile, output, ct);
});

var generateCommand = new Command("generate") { Description = "Generate C# types from eiscp-commands.yaml" };
generateCommand.Add(yamlOption);
generateCommand.Add(outputOption);
generateCommand.Add(docsOption);

generateCommand.SetAction((parseResult) =>
{
    var yaml = parseResult.GetValue(yamlOption)?.FullName
               ?? throw new ArgumentException("--yaml is required");
    var output = parseResult.GetValue(outputOption)
                 ?? throw new ArgumentException("--output is required");
    Patchbay.Eiscp.Generator.CodeGenerator.Generate(yaml, output, parseResult.GetValue(docsOption));
});

var updateCommand = new Command("update") { Description = "Fetch latest upstream and update the lockfile" };

updateCommand.SetAction((parseResult) =>
{
    Console.WriteLine("update: not yet implemented");
});

var rootCommand = new RootCommand("Patchbay.Eiscp code generator");
rootCommand.Add(fetchCommand);
rootCommand.Add(generateCommand);
rootCommand.Add(updateCommand);

var config = new CommandLineConfiguration(rootCommand);
return await config.InvokeAsync(args);
