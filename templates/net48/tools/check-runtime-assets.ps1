param(
    [Parameter(Mandatory = $true)][string]$ManifestPath,
    [Parameter(Mandatory = $true)][string]$CliExe
)

$ErrorActionPreference = 'Stop'
$manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$cli = (Resolve-Path -LiteralPath $CliExe).Path
$output = Split-Path -Parent $cli
$config = "$cli.config"
if (-not (Test-Path -LiteralPath $config -PathType Leaf)) {
    throw "binding redirect設定が見つかりません: $config"
}
[xml]$xml = Get-Content -LiteralPath $config -Raw -Encoding UTF8
$redirects = @{}
foreach ($node in $xml.SelectNodes("//*[local-name()='dependentAssembly']")) {
    $identity = $node.SelectSingleNode("*[local-name()='assemblyIdentity']")
    $redirect = $node.SelectSingleNode("*[local-name()='bindingRedirect']")
    if ($identity -and $redirect) {
        $redirects[$identity.GetAttribute('name')] = $redirect.GetAttribute('newVersion')
    }
}
$entries = @($manifest.OmniFileAccess, $manifest.ApplicationLogging) + @($manifest.dependencies)
foreach ($entry in $entries) {
    $name = [IO.Path]::GetFileName([string]$entry.path)
    $target = Join-Path $output $name
    if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
        throw "実行先に依存DLLがありません: $name"
    }
    $actualHash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
    if ($actualHash -ne $entry.sha256) {
        throw "実行先の依存DLLが台帳と異なります: $name"
    }
    Write-Output "PASS runtime $name SHA256=$actualHash"
}
$assemblies = @(
    [Reflection.Assembly]::LoadFrom($cli),
    [Reflection.Assembly]::LoadFrom((Join-Path $output 'TemplateApp.Bootstrap.dll')),
    [Reflection.Assembly]::LoadFrom((Join-Path $output 'OmniFileAccess.dll')),
    [Reflection.Assembly]::LoadFrom((Join-Path $output 'ApplicationLogging.dll'))
)
foreach ($assembly in $assemblies) {
    foreach ($reference in $assembly.GetReferencedAssemblies()) {
        $target = Join-Path $output ($reference.Name + '.dll')
        if (-not (Test-Path -LiteralPath $target -PathType Leaf)) { continue }
        $loaded = [Reflection.AssemblyName]::GetAssemblyName($target)
        if ($reference.Version -ne $loaded.Version) {
            if ($redirects[$reference.Name] -ne $loaded.Version.ToString()) {
                throw "$($assembly.GetName().Name) -> $($reference.Name) の版競合に有効なbinding redirectがありません。"
            }
            Write-Output "PASS redirect $($reference.Name) $($reference.Version) -> $($loaded.Version)"
        } else {
            Write-Output "PASS exact $($assembly.GetName().Name) -> $($reference.Name) $($loaded.Version)"
        }
    }
}
