using System.Diagnostics;
using System.Text;
using Xunit;

public sealed class GeneratorTests : IDisposable
{
    private readonly DirectoryInfo scratch = Directory.CreateTempSubdirectory("cup tests ");
    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, name);
    private static string Grammar => Fixture("parser.cup");
    private string Output(string name) => Path.Combine(scratch.FullName, name);
    public void Dispose() => scratch.Delete(recursive: true);

    private async Task<string> Run(bool success, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = scratch.FullName,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
        var output = await stdout;
        var diagnostics = await stderr;
        Assert.True((process.ExitCode == 0) == success,
            $"dotnet {string.Join(' ', args)} exited {process.ExitCode}\n{output}\n{diagnostics}");
        if (!success)
        {
            Assert.Empty(output);
            Assert.False(string.IsNullOrWhiteSpace(diagnostics));
            Assert.DoesNotContain("Code written", diagnostics);
        }
        return diagnostics + output;
    }

    private Task<string> Generate(bool success, params string[] args) =>
        Run(success, [typeof(CUP.ParserGenerator).Assembly.Location, .. args]);

    [Theory]
    [InlineData("parser.cs")]
    [InlineData("sym.cs")]
    public async Task EitherDefaultFileProtectsBothOutputs(string existing)
    {
        File.WriteAllText(Output(existing), "keep");
        Assert.Contains("-force", await Generate(false, Grammar));
        Assert.Equal("keep", File.ReadAllText(Output(existing)));
        Assert.Single(scratch.GetFiles());
        await Generate(true, "-force", Grammar);
        Assert.Contains("public class parser", File.ReadAllText(Output("parser.cs")));
        Assert.Contains("public class sym", File.ReadAllText(Output("sym.cs")));
    }

    [Fact]
    public async Task ExplicitDefaultNameProtectsTheOtherCustomOutput()
    {
        File.WriteAllText(Output("Sym.cs"), "tracked");
        File.WriteAllText(Output("Calc.cs"), "previous");
        await Generate(false, "-parser", "Calc", "-symbols", "Sym", Grammar);
        Assert.Equal("tracked", File.ReadAllText(Output("Sym.cs")));
        Assert.Equal("previous", File.ReadAllText(Output("Calc.cs")));
    }

    [Fact]
    public async Task CustomNamesCanBeRegeneratedInAnotherDirectory()
    {
        string[] args = ["-parser", "Calc", "-symbols", "Tokens", "-destdir", "generated code", Grammar];
        await Generate(true, args);
        await Generate(true, args);
        Assert.Empty(scratch.GetFiles());
        Assert.Contains("public class Calc", File.ReadAllText(Output("generated code/Calc.cs")));
        Assert.Contains("public class Tokens", File.ReadAllText(Output("generated code/Tokens.cs")));
    }

    [Fact]
    public async Task FailedOutputLeavesExistingParserIntact()
    {
        File.WriteAllText(Output("Calc.cs"), "previous");
        Directory.CreateDirectory(Output("Tokens.cs"));
        await Generate(false, "-parser", "Calc", "-symbols", "Tokens", Grammar);
        Assert.Equal("previous", File.ReadAllText(Output("Calc.cs")));
        Assert.Single(scratch.GetFiles());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FailedSecondMoveRollsBackFirstOutput(bool existing)
    {
        if (existing)
            File.WriteAllText(Output("Calc.cs"), "old");
        var outputs = new CUP.OutputFiles(scratch.FullName, "Calc", "sym", Grammar, false);
        Assert.ThrowsAny<IOException>(() => outputs.Write((parser, symbols) =>
        {
            parser.Write("new");
            symbols.Write("new");
            // Another writer creates the protected file after the initial check.
            File.WriteAllText(Output("sym.cs"), "keep");
        }));
        Assert.Equal("keep", File.ReadAllText(Output("sym.cs")));
        Assert.Equal(existing, File.Exists(Output("Calc.cs")));
        if (existing)
            Assert.Equal("old", File.ReadAllText(Output("Calc.cs")));
        Assert.Equal(existing ? 2 : 1, scratch.GetFiles().Length);
    }

    [Theory]
    [InlineData("Same", "same")]
    [InlineData("../Other", "Tokens")]
    public async Task RejectsCollidingOrPathLikeClassNames(string parser, string symbols)
    {
        await Generate(false, "-parser", parser, "-symbols", symbols, Grammar);
        Assert.Empty(scratch.GetFiles());
    }

    [Fact]
    public async Task MissingInputsAndBadOptionsFailWithDiagnostics()
    {
        Assert.Contains("Usage: cupgen", await Generate(false));
        Assert.Contains("Usage: cupgen", await Generate(false, "-bogus"));
        Assert.Contains("missing.cup", await Generate(false, "missing.cup"));
        Assert.Contains("missing.cup", await Generate(false, "absent/missing.cup"));
        Assert.Contains("CUP v", await Generate(true, "-version"));
        Assert.Empty(scratch.GetFiles());
    }

    [Theory]
    [InlineData("terminal A; non terminal expr; expr ::= MISSING ;", "Error")]
    [InlineData("terminal A; non terminal expr; expr ::= A", "Error")]
    [InlineData("terminal A; non terminal expr; expr ::= expr expr | A ;", "conflict")]
    public async Task InvalidGrammarsCannotReportStaleFilesAsSuccess(string grammar, string diagnostic)
    {
        File.WriteAllText(Output("bad.cup"), grammar);
        File.WriteAllText(Output("parser.cs"), "previous");
        Assert.Contains(diagnostic, await Generate(false, "-force", "bad.cup"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("previous", File.ReadAllText(Output("parser.cs")));
        Assert.False(File.Exists(Output("sym.cs")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Utf8ActionsRoundTrip(bool bom)
    {
        const string action = "résumé – £ 😀";
        File.WriteAllText(Output("utf.cup"),
            $"terminal A; non terminal string s; s ::= A {{: RESULT = \"{action}\"; :}} ;",
            new UTF8Encoding(bom));
        Assert.Contains("0 warnings", await Generate(true, "utf.cup"));
        Assert.Contains(action, File.ReadAllText(Output("parser.cs")));
    }

    [Fact]
    public async Task MalformedUtf8Fails()
    {
        File.WriteAllBytes(Output("bad.cup"), [0xff, 0x20]);
        Assert.Contains("Invalid UTF-8", await Generate(false, "bad.cup"));
        Assert.Single(scratch.GetFiles());
    }

    [Fact]
    public async Task ReusedStatesPropagateLookaheadsThroughClosureLinks()
    {
        File.WriteAllText(Output("links.cup"), """
            terminal A,B,C,D,X,Y,Z,T;
            non terminal root, outer, inner, leaf;
            root ::= A outer X | B outer Y | C inner Z ;
            outer ::= D inner ;
            inner ::= leaf ;
            leaf ::= T ;
            """);
        var dump = await Generate(true, "-dump_states", "links.cup");
        Assert.Contains("leaf ::= T (*) , {X Y Z }", dump);
    }

    [Fact]
    public async Task CalculatorIsDeterministicAndRunsAgainstRuntime()
    {
        var summary = await Generate(true, Grammar);
        Assert.Contains("0 errors", summary);
        Assert.Contains("0 conflicts detected", summary);
        Assert.Contains("MACRO", summary);
        await Generate(true, "-destdir", "second", Grammar);
        foreach (var file in new[] { "parser.cs", "sym.cs" })
            Assert.Equal(File.ReadAllBytes(Output(file)), File.ReadAllBytes(Output("second/" + file)));
        Directory.Delete(Output("second"), true);

        File.Copy(Fixture("scanner.cs"), Output("scanner.cs"));
        File.Copy(Fixture("Calculator.cs.txt"), Output("Program.cs"));
        File.Copy(typeof(CUP.runtime.Scanner).Assembly.Location, Output("CUP.dll"));
        File.WriteAllText(Output("Calculator.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Exe</OutputType>
              </PropertyGroup>
              <ItemGroup><Reference Include="CUP" HintPath="CUP.dll" /></ItemGroup>
            </Project>
            """);
        Assert.Contains("Calculator passed", await Run(true, "run", "-c", "Release"));
    }
}
