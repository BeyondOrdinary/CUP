# CUP.NET

CUP.NET generates a C# LALR parser and a symbol class from a UTF-8 `.cup` grammar. Your application supplies a `CUP.runtime.Scanner` and references the runtime. You can check the generated source into your application and build without installing the generator.

## License

CUP.NET, including the generator and runtime, is licensed under the GNU General Public License version 2 only (`GPL-2.0-only`). Both NuGet packages include the full text in `LICENSE` and the [Java CUP](https://www.cs.princeton.edu/~appel/modern/java/CUP/) attribution and terms in `THIRD-PARTY-NOTICES.txt`.

For the matching source, use the repository commit recorded in each package's `.nuspec`. See `packaging/RELEASE.md` for the release checklist.

## Build and verify

From this checkout with the .NET 10 SDK, run

```sh
dotnet build CUP.slnx -c Release
dotnet test CUP.slnx -c Release --no-build
dotnet pack CUP.slnx -c Release --no-build
pwsh -NoProfile -File packaging/Test-Packages.ps1
```

The last step uses PowerShell 7. It checks the two archives in `artifacts/packages`, installs the tool in a temporary directory and builds and runs the calculator with a fresh NuGet cache and the local feed alone. The legacy solution, projects and Windows Forms sample are outside the .NET 10 build.

## Generate from source

```sh
dotnet bin/Release/net10.0/cupgen.dll -destdir artifacts/calc simple_calc/parser.cup
```

The calculator uses `simple_calc/scanner.cs` with the generated `parser.cs` and `sym.cs`. Its unused `MACRO` terminal produces one expected warning. To regenerate the same pair intentionally, add `-force` and keep `-destdir artifacts/calc`.

- `-destdir` creates the directory if necessary. The default is the working directory. **Never force generation into the CUP repository root.** The tracked `parser.cs` and `sym.cs` there parse CUP grammars.
- Existing files named `parser.cs` or `sym.cs` are protected, including case variants and explicit uses of those names. Other names supplied with `-parser` and `-symbols` are replaced on regeneration. Keep generated code in its own directory.
- Use distinct class names without paths. The grammar filename goes last. UTF-8 with or without a BOM is supported.
- Check the exit code before compiling outputs. Errors, unreadable input, invalid UTF-8, unexpected conflicts and failed writes return nonzero. Diagnostics and the summary go to stderr. Files from an earlier run can remain after failure. Allow a known conflict count only with `-expect N`.
- `cupgen -version` reports the upstream CUP version (`v0.10k`). NuGet uses a separate version for this .NET port.

## Install the local packages

For a .NET 10 console project, use a local tool manifest and a `NuGet.Config` pointing to the absolute path of the package directory. In a fresh project this configuration isolates the preview feed.

```xml
<configuration>
  <packageSources>
    <clear />
    <add key="CUP-local" value="/absolute/path/to/CUP/artifacts/packages" />
  </packageSources>
</configuration>
```

Run these commands from the consumer project. Skip the first command if you already have a tool manifest.

```sh
dotnet new tool-manifest
dotnet tool install BeyondOrdinary.Cup.Generator --version 2.1.0-preview.1 --configfile NuGet.Config
dotnet add package BeyondOrdinary.Cup.Runtime --version 2.1.0-preview.1
dotnet tool run cupgen -- -destdir Generated -parser MyParser -symbols MySymbols grammar.cup
```

Compile both generated files in your project. Implement `CUP.runtime.Scanner.next_token()` using the `MySymbols` constants, then call `new MyParser(scanner).parse()` and read the returned symbol's `Value`. The tool bundles a private copy of the runtime. Only `BeyondOrdinary.Cup.Runtime` is an application dependency.

## Regenerating existing parsers

The generator now preserves insertion order after removals and reconnects lookaheads correctly when a state is reused. Expect a one-time change to state numbers and possibly additional valid reductions. Review generated diffs and run application tests. For the same grammar, generator version, options and platform, independent processes produce byte-identical files.
