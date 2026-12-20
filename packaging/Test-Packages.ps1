#requires -Version 7.0
param([string] $Feed = (Join-Path $PSScriptRoot '../artifacts/packages'))

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path $PSScriptRoot
$version = ([xml](Get-Content -Raw "$PSScriptRoot/Cup.props")).Project.PropertyGroup.Version
$runtime = 'BeyondOrdinary.Cup.Runtime'
$generator = 'BeyondOrdinary.Cup.Generator'
$feedPath = (Resolve-Path -LiteralPath $Feed).Path

function Test-PackageContents([string] $Id, [string[]] $Files) {
    $archive = [IO.Compression.ZipFile]::OpenRead((Join-Path $feedPath "$Id.$version.nupkg"))
    try {
        foreach ($file in $Files + @("$Id.nuspec", 'README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.txt')) {
            $entry = $archive.GetEntry($file)
            if (!$entry -or !$entry.Length) { throw "$Id missing $file" }
        }
        $manifest = [xml]::new()
        $stream = $archive.GetEntry("$Id.nuspec").Open()
        try { $manifest.Load($stream) }
        finally { $stream.Dispose() }
        $license = $manifest.package.metadata.license
        if ($license.type -cne 'expression' -or $license.InnerText -cne 'GPL-2.0-only') {
            throw "$Id must declare GPL-2.0-only"
        }
        $stream = $archive.GetEntry('LICENSE').Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash "$root/LICENSE").Hash) {
                throw "$Id must contain the repository LICENSE"
            }
        }
        finally { $stream.Dispose() }
        $unexpected = $archive.Entries.FullName | Where-Object {
            $_ -match '\.(snk|cs|csproj)$|(^|/)license(-review)?\.txt$'
        }
        if ($unexpected) { throw "Unexpected content in $Id ($unexpected)" }
        Write-Output "Checked $Id $version"
    }
    finally { $archive.Dispose() }
}

Test-PackageContents $runtime @('lib/net10.0/CUP.dll')
Test-PackageContents $generator @('tools/net10.0/any/DotnetToolSettings.xml',
    'tools/net10.0/any/cupgen.dll', 'tools/net10.0/any/cupgen.deps.json',
    'tools/net10.0/any/cupgen.runtimeconfig.json', 'tools/net10.0/any/CUP.dll')

$scratch = [IO.Directory]::CreateTempSubdirectory('cup-consumer-').FullName
$oldPackages = $env:NUGET_PACKAGES
$oldCert = $env:DOTNET_GENERATE_ASPNET_CERTIFICATE
$oldHome = $env:DOTNET_CLI_HOME
Push-Location $scratch
try {
    $env:NUGET_PACKAGES = Join-Path $scratch 'packages'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:DOTNET_CLI_HOME = Join-Path $scratch 'home'
    $source = [Security.SecurityElement]::Escape($feedPath)
    @"
<configuration>
  <packageSources><clear/><add key="local" value="$source"/></packageSources>
</configuration>
"@ | Set-Content NuGet.Config

    dotnet tool install $generator --version $version --tool-path ./tools --configfile NuGet.Config --no-cache
    if ($LASTEXITCODE) { throw 'Tool install failed' }

    [void](New-Item -ItemType Directory Calculator)
    Copy-Item "$root/simple_calc/parser.cup","$root/simple_calc/scanner.cs" Calculator
    Copy-Item "$root/tests/Calculator.cs.txt" Calculator/Program.cs
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="$runtime" Version="[$version]" /></ItemGroup>
</Project>
"@ | Set-Content Calculator/Calculator.csproj

    & ./tools/cupgen -destdir Calculator Calculator/parser.cup
    if ($LASTEXITCODE) { throw 'Packaged cupgen failed' }
    dotnet restore Calculator --configfile NuGet.Config --no-http-cache
    if ($LASTEXITCODE) { throw 'Runtime package restore failed' }
    dotnet run --project Calculator -c Release --no-restore
    if ($LASTEXITCODE) { throw 'Calculator failed' }
}
finally {
    Pop-Location
    $env:NUGET_PACKAGES = $oldPackages
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = $oldCert
    $env:DOTNET_CLI_HOME = $oldHome
    Remove-Item -LiteralPath $scratch -Force -Recurse
}
