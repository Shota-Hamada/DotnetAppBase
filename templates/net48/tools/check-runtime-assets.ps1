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
# このテンプレートが参照するnet48標準アセンブリだけを実行先DLLの検査から除く。
$framework = @('mscorlib', 'System', 'System.Core')
foreach ($node in $xml.SelectNodes("//*[local-name()='dependentAssembly']")) {
    $identity = $node.SelectSingleNode("*[local-name()='assemblyIdentity']")
    $redirect = $node.SelectSingleNode("*[local-name()='bindingRedirect']")
    if ($identity -and $redirect) {
        $redirects[$identity.GetAttribute('name')] = $redirect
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
    Write-Output "PASS static runtime $name SHA256=$actualHash"
}
$assemblies = @(
    [Reflection.Assembly]::LoadFrom($cli),
    [Reflection.Assembly]::LoadFrom((Join-Path $output 'TemplateApp.Bootstrap.dll')),
    [Reflection.Assembly]::LoadFrom((Join-Path $output 'TemplateApp.Infrastructure.dll')),
    [Reflection.Assembly]::LoadFrom((Join-Path $output 'OmniFileAccess.dll')),
    [Reflection.Assembly]::LoadFrom((Join-Path $output 'ApplicationLogging.dll'))
)
foreach ($assembly in $assemblies) {
    foreach ($reference in $assembly.GetReferencedAssemblies()) {
        if ($framework -contains $reference.Name) { continue }
        $target = Join-Path $output ($reference.Name + '.dll')
        if (-not (Test-Path -LiteralPath $target -PathType Leaf)) {
            throw "実行先に必須依存DLLがありません: $($reference.Name)"
        }
        $loaded = [Reflection.AssemblyName]::GetAssemblyName($target)
        if ($loaded.Name -ne $reference.Name) {
            throw "$($assembly.GetName().Name) -> $($reference.Name) のアセンブリ名が一致しません。"
        }
        if ($reference.Version -ne $loaded.Version) {
            $redirect = $redirects[$reference.Name]
            $range = if ($redirect) { $redirect.GetAttribute('oldVersion').Split('-') } else { @() }
            $minimum = if ($range.Count -ge 1) { [Version]$range[0] } else { [Version]'0.0.0.0' }
            $maximum = if ($range.Count -eq 2) { [Version]$range[1] } else { $minimum }
            if (-not $redirect -or $redirect.GetAttribute('newVersion') -ne $loaded.Version.ToString() -or
                $reference.Version -lt $minimum -or $reference.Version -gt $maximum) {
                throw "$($assembly.GetName().Name) -> $($reference.Name) の版競合に有効なbinding redirectがありません。"
            }
            Write-Output "PASS static redirect $($reference.Name) $($reference.Version) -> $($loaded.Version)"
        } else {
            Write-Output "PASS static exact $($assembly.GetName().Name) -> $($reference.Name) $($loaded.Version)"
        }
    }
}
