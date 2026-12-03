param(
    [Parameter(Mandatory = $true)]
    [string]$PackagePath,
    [Parameter(Mandatory = $true)]
    [string]$RhinoCommonPath
)

$ErrorActionPreference = "Stop"
if ($PSVersionTable.PSEdition -ne "Desktop" -or [Environment]::Version.Major -ne 4) {
    throw "Run this check in Windows PowerShell under .NET Framework."
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$directory = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString("N"))
try {
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $PackagePath).Path, $directory)
    $sdk = [Reflection.Assembly]::LoadFrom((Resolve-Path $RhinoCommonPath).Path)
    $plugin = [Reflection.Assembly]::LoadFrom((Join-Path $directory "net48/Schrodinger.rhp"))
    $types = $plugin.GetExportedTypes()
    $pluginType = $sdk.GetType("Rhino.PlugIns.PlugIn", $true)
    $commandType = $sdk.GetType("Rhino.Commands.Command", $true)
    $plugins = @($types | Where-Object { $pluginType.IsAssignableFrom($_) })
    $commands = @($types | Where-Object { $commandType.IsAssignableFrom($_) })
    if ($plugins.Count -ne 1 -or $commands.Count -ne 4) {
        throw "Expected one Rhino plug-in and four exported command types."
    }
    Write-Host ("PASS: .NET Framework resolved exported types with RhinoCommon " + $sdk.GetName().Version)
}
finally {
    # The CLR holds loaded files open until this verification process exits.
    Get-ChildItem $directory -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $directory -Force -ErrorAction SilentlyContinue
}
