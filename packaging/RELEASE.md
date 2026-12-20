# Local release checklist

The candidate is `2.1.0-preview.1` for both `BeyondOrdinary.Cup.Runtime` and `BeyondOrdinary.Cup.Generator`. The 2.1 preview follows the legacy `2.0.0.1` assembly version. The SDK projects preserve that assembly identity, the runtime file `CUP.dll`, the `CUP.runtime` namespace and the `cupgen` command. The old AssemblyInfo files remain for the legacy projects.

## Before public distribution

1. Obtain a rights-holder decision on the governing license for the generator, runtime and generated code. The root `LICENSE` contains GPLv2 and `license.txt` contains a proprietary EULA with restrictions on modification, redistribution and commercial use. Neither file was removed. The local `LICENSE-REVIEW.txt` metadata is a review notice only. Replace it with the approved NuGet license expression or license file, reconcile the repository terms, document applicable source or redistribution obligations and update the archive checks and README.
2. Retain and review the [Java CUP 0.10k notice](https://www.cs.princeton.edu/~appel/modern/java/CUP/) in `THIRD-PARTY-NOTICES.txt` for both packages and consumer documentation. The upstream page also discusses the runtime and the fixed portions of generated output. Confirm notice handling for distributed generated files.
3. Confirm NuGet.org account ownership, package IDs and prefix permissions. Set the shared version and release notes in `packaging/Cup.props` and update the README examples. Use a new version for each distributed build.
4. Review generated diffs with downstream maintainers. Run parser acceptance and rejection tests on real grammars. When comparing with a checked-in parser, apply the downstream project's header, accessibility and newline transformations first.

## Verify a clean candidate

From the repository root at the intended commit, with the .NET 10 SDK and PowerShell 7, run

```sh
dotnet build CUP.slnx -c Release
dotnet test CUP.slnx -c Release --no-build
dotnet pack CUP.slnx -c Release --no-build
pwsh -NoProfile -File packaging/Test-Packages.ps1
```

Review both `.nuspec` files in `artifacts/packages` for the version, source commit, license and dependency groups. Check that the runtime has only the library under `lib/net10.0` and the tool has its command settings, entry point and private runtime under `tools/net10.0/any`. Confirm the readme and notices are current. The package smoke test installs in scratch space, uses a feed with inherited sources cleared, and runs three expressions against the generated calculator.

CI runs the same checks on Linux and Windows. No workflow publishes. Keep the verified archives local until the release is approved. For an authorized release, distribute the reviewed runtime first, then the matching tool, and recheck installation from the target feed.
